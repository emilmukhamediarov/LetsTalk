# LetsTalk

A real-time messaging backend API built with **ASP.NET Core (.NET 10)**, **SignalR**, **Entity Framework Core**, and **SQLite**, designed with a hybrid REST + WebSocket architecture, stateless JWT Bearer authentication, server-authoritative ownership enforcement, idempotent resource creation, and atomic data consistency.

---

## Tech Stack

* **Framework:** ASP.NET Core Web API (.NET 10)
* **Real-Time Communication:** ASP.NET Core SignalR (WebSockets with JWT Bearer Auth)
* **Authentication & Security:** JWT Bearer Authentication, `PasswordHasher<AppUser>` (PBKDF2), User Secrets
* **ORM & Data Access:** Entity Framework Core (Code-First Migrations, LINQ Projections)
* **Database:** SQLite
* **API Documentation & Testing:** Swagger / OpenAPI (`Swashbuckle` with Bearer Auth)
* **Validation:** DataAnnotations & explicit domain invariant guards

---

## Architecture & Key Engineering Decisions

Rather than exposing raw database entities or trusting client-supplied identity fields, **LetsTalk** implements several production-oriented backend patterns:

* **Hybrid REST + SignalR Messaging Pipeline:**
  Message persistence and real-time delivery are decoupled by responsibility. Clients send messages over HTTP (`POST /api/conversations/{conversationId}/messages`), where `MessagesController` validates participation, persists the `Message`, and updates conversation preview metadata inside a single atomic `SaveChangesAsync()` transaction. Only after durable persistence succeeds does the controller broadcast the `MessageResponse` DTO to active conversation participants via `IHubContext<ChatHub>` (`Clients.Users(participantIds)`).
* **Stateless JWT Authentication & WebSocket Handshake Resolution:**
  Registration and login issue signed JWTs (`sub` / `NameIdentifier`) backed by ASP.NET Core `PasswordHasher<AppUser>` credential hashing. Protected REST endpoints extract the caller's `Guid` from `HttpContext.User` via `ClaimsPrincipalExtensions.GetUserId()`. Because browser WebSocket APIs cannot send custom `Authorization` headers during the initial upgrade handshake, `JwtBearerEvents.OnMessageReceived` extracts the `?access_token` query parameter specifically for `/hubs/chat` requests, allowing SignalR's `DefaultUserIdProvider` to map `Context.UserIdentifier` directly to the caller's user ID.
* **Participant-Scoped Authorization (IDOR Prevention):**
  Conversation and message endpoints enforce participant membership checks (`ConversationParticipants`) on every read and write operation, and real-time broadcasts are strictly scoped to verified conversation participants rather than global channels.
* **Idempotent 1:1 Conversations (`DirectParticipantKey`):**
  Direct conversations generate a deterministic canonical key by sorting the two participant GUIDs (`minGuid_maxGuid`). A unique constraint combined with a get-or-create flow guarantees that concurrent or repeated requests between the same two users always resolve to a single conversation thread rather than creating duplicates.
* **Denormalized Sidebar Metadata & Atomic Updates:**
  `Conversation` stores `LastMessageAt` and `LastMessagePreview` directly on the parent record, eliminating expensive `JOIN` and `MAX()` aggregations when loading a user's inbox list.
* **Strict DTO Boundaries & Read/Write Query Separation:**
  Domain entities (`Domain/Entities`) are never exposed directly over HTTP or SignalR. Read endpoints use `AsNoTracking()` with `Select(...)` projections directly into immutable C# `record` DTOs, while state-mutating endpoints load tracked entity graphs (`Include` / `ThenInclude`) to enforce participant authorization and persist atomic updates.

---

## Database Schema

```mermaid
erDiagram
    AppUser ||--o{ ConversationParticipant : "joins"
    Conversation ||--o{ ConversationParticipant : "has"
    Conversation ||--o{ Message : "contains"
    AppUser ||--o{ Message : "sends"

    AppUser {
        Guid Id PK
        string UserName UK
        string PasswordHash
        DateTimeOffset CreatedAt
        DateTimeOffset LastSeenAt
    }

    Conversation {
        Guid Id PK
        string DirectParticipantKey UK
        DateTimeOffset CreatedAt
        DateTimeOffset LastMessageAt
        string LastMessagePreview
    }

    ConversationParticipant {
        Guid ConversationId PK, FK
        Guid UserId PK, FK
        DateTimeOffset JoinedAt
        Guid LastReadMessageId
        DateTimeOffset LastReadAt
    }

    Message {
        Guid Id PK
        Guid ConversationId FK
        Guid SenderId FK
        string Content
        MessageStatus Status
        DateTimeOffset SentAt
        DateTimeOffset EditedAt
    }
```

---

## Project Structure

```text
LetsTalk/
├── Controllers/
│   ├── AuthController.cs             # User registration & JWT login endpoints
│   ├── AppUsersController.cs         # Authenticated user directory & profile lookup
│   ├── ConversationsController.cs    # Idempotent conversation creation & user inbox queries
│   └── MessagesController.cs         # Participant-scoped message persistence & SignalR broadcast
├── Domain/
│   ├── Entities/                     # AppUser, Conversation, ConversationParticipant, Message
│   └── Enums/                        # MessageStatus
├── DTOs/
│   ├── Auth/                         # RegisterRequest, LoginRequest, AuthResponse
│   ├── Users/                        # User response contracts
│   ├── Conversations/                # CreateConversationRequest, ConversationResponse
│   ├── ConversationParticipants/     # ConversationParticipantResponse
│   └── Messages/                     # SendMessageRequest, MessageResponse
├── Extensions/
│   └── ClaimsPrincipalExtensions.cs  # JWT claim extraction helper (GetUserId)
├── Hubs/
│   └── ChatHub.cs                    # [Authorize] SignalR hub for authenticated real-time connections
├── Options/
│   └── JwtOptions.cs                 # Strongly typed JWT configuration options
├── Persistence/
│   ├── AppDbContext.cs               # EF Core DbContext, fluent constraints & indexes
│   └── Migrations/                   # EF Core schema migrations
├── Services/
│   ├── ITokenService.cs              # Token generation abstraction
│   └── TokenService.cs               # JWT generation & HMAC-SHA256 signing
└── Program.cs                        # DI, JWT Bearer + SignalR query auth, Swagger & middleware pipeline
```

---

## API & Real-Time Endpoints

All endpoints except `/api/auth/register` and `/api/auth/login` require JWT authentication (`Authorization: Bearer <token>` for HTTP, or `?access_token=<token>` during the SignalR WebSocket handshake).

### Authentication
| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | Register a new user account with hashed credentials and return a JWT |
| `POST` | `/api/auth/login` | Public | Authenticate credentials and issue a signed JWT Bearer token |

### Users
| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/users/{id:guid}` | Bearer | Retrieve a user profile by ID |
| `GET` | `/api/users` | Bearer | Retrieve all registered users ordered alphabetically by username |

### Conversations
| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/conversations` | Bearer | Create a direct conversation with `ConnectToId` or return the existing thread (idempotent) |
| `GET` | `/api/conversations/{id:guid}` | Bearer | Retrieve conversation metadata and participants (participants only) |
| `GET` | `/api/conversations` | Bearer | Retrieve all conversations for the authenticated caller |

### Messages
| Method | Endpoint | Auth | Description |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/conversations/{conversationId:guid}/messages` | Bearer | Validate participation, persist a message, update conversation preview metadata, and push `ReceiveMessage` via SignalR |
| `GET` | `/api/conversations/{conversationId:guid}/messages` | Bearer | Retrieve chronological message history for a conversation (participants only) |

### SignalR Hub
| Protocol | Endpoint | Auth | Server-to-Client Events |
| :--- | :--- | :--- | :--- |
| `WebSocket` / `SSE` | `/hubs/chat` | Bearer (`?access_token=`) | `ReceiveMessage(MessageResponse)` — pushed to active connections of all conversation participants after DB persistence |

---

## Getting Started

### Prerequisites
* [.NET 10 SDK](https://dotnet.microsoft.com/download) (`net10.0`)
* EF Core CLI tools (`dotnet tool install --global dotnet-ef`)

### Local Setup

1. **Clone the repository**
   ```bash
   git clone https://github.com/emilmukhamediarov/LetsTalk.git
   cd LetsTalk
   ```

2. **Configure the JWT signing key via User Secrets**
   ```bash
   dotnet user-secrets init
   dotnet user-secrets set "Jwt:SecretKey" "<your-minimum-32-character-secret-key>"
   ```

3. **Apply Entity Framework Core migrations**
   ```bash
   dotnet ef database update
   ```

4. **Run the application**
   ```bash
   dotnet run
   ```

5. **Explore & test via Swagger UI**
   Open your browser to `https://localhost:<port>/swagger`, call `POST /api/auth/register` or `POST /api/auth/login` to obtain a token, click **Authorize**, and enter your token to test protected endpoints.

---

## Roadmap

- [x] **Stage 1:** Domain modeling, EF Core schema configuration, composite keys, and SQLite migrations
- [x] **Stage 2:** RESTful API endpoints for Users, Idempotent Direct Conversations, and Messages
- [x] **Stage 3:** JWT Bearer authentication, `PasswordHasher` credential security, Swagger Bearer auth, and participant-scoped authorization
- [x] **Stage 4:** Real-time messaging via **ASP.NET Core SignalR** (`ChatHub` + `IHubContext` hybrid broadcast over JWT)
- [ ] **Stage 5:** Automated backend integration tests (`WebApplicationFactory` & `xUnit`)
- [ ] **Stage 6:** Client application consuming the REST & SignalR backend (`.NET MAUI` / `React`)