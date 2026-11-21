# LetsTalk

A RESTful messaging backend API built with **ASP.NET Core**, **Entity Framework Core**, and **SQLite**, designed with stateless JWT Bearer authentication, server-authoritative ownership enforcement, idempotent resource creation, and atomic data consistency.

---

## Tech Stack

* **Framework:** ASP.NET Core Web API (.NET 10)
* **Authentication & Security:** JWT Bearer Authentication, `PasswordHasher<AppUser>` (PBKDF2), User Secrets
* **ORM & Data Access:** Entity Framework Core (Code-First Migrations, LINQ Projections)
* **Database:** SQLite
* **API Documentation & Testing:** Swagger / OpenAPI (`Swashbuckle` with Bearer Auth)
* **Validation:** DataAnnotations & explicit domain invariant guards

---

## Architecture & Key Engineering Decisions

Rather than exposing raw database entities or trusting client-supplied identity fields, **LetsTalk** implements several production-oriented backend patterns:

* **Stateless JWT Authentication & Server-Authoritative Identity:**
  Registration and login issue signed JWTs (`sub` / `NameIdentifier`) backed by ASP.NET Core `PasswordHasher<AppUser>` credential hashing. Protected endpoints extract the caller's `Guid` directly from `HttpContext.User` via `ClaimsPrincipalExtensions.GetUserId()` rather than accepting spoofable `SenderId` or `userId` parameters from request payloads or query strings.
* **Participant-Scoped Authorization (IDOR Prevention):**
  Conversation and message endpoints enforce participant membership checks (`ConversationParticipants`) on every read and write operation, preventing authenticated users from enumerating or accessing private threads they do not belong to.
* **Idempotent 1:1 Conversations (`DirectParticipantKey`):**
  Direct conversations generate a deterministic canonical key by sorting the two participant GUIDs (`minGuid_maxGuid`). A unique constraint combined with a get-or-create flow guarantees that concurrent or repeated requests between the same two users always resolve to a single conversation thread rather than creating duplicates.
* **Denormalized Sidebar Metadata & Atomic Updates:**
  `Conversation` stores `LastMessageAt` and `LastMessagePreview` directly on the parent record. When a message is sent via `POST /api/conversations/{conversationId}/messages`, the API inserts the new `Message` and updates the conversation's preview metadata within a single `SaveChangesAsync()` transaction—eliminating expensive `JOIN` and `MAX()` aggregations when loading a user's inbox list.
* **Strict DTO Boundaries & Read/Write Query Separation:**
  Domain entities (`Domain/Entities`) are never exposed directly over HTTP. Read endpoints use `AsNoTracking()` with `Select(...)` projections directly into immutable C# `record` DTOs to minimize memory overhead, while state-mutating endpoints load tracked entity graphs (`Include` / `ThenInclude`) to enforce participant authorization and persist atomic updates.
* **Relational Join Table for Participants:**
  Users and conversations are linked through an explicit `ConversationParticipant` join entity (`ConversationId`, `UserId`, `JoinedAt`), establishing a clean foundation for future group chats, unread counters, and role-based permissions.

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
│   └── MessagesController.cs         # Participant-scoped message sending & history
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
├── Persistence/
│   ├── AppDbContext.cs               # EF Core DbContext, fluent constraints & indexes
│   └── Migrations/                   # EF Core schema migrations
├── Services/
│   └── JwtTokenService.cs            # JWT generation & signing configuration
└── Program.cs                        # DI, JWT Bearer auth, Swagger Bearer & middleware pipeline
```

---

## API Endpoints

All endpoints except `/api/auth/register` and `/api/auth/login` require an `Authorization: Bearer <token>` header.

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
| `POST` | `/api/conversations/{conversationId:guid}/messages` | Bearer | Validate caller participation, persist a message, and update conversation preview metadata |
| `GET` | `/api/conversations/{conversationId:guid}/messages` | Bearer | Retrieve chronological message history for a conversation (participants only) |

---

## Getting Started

### Prerequisites
* [.NET 10 SDK](https://dotnet.microsoft.com/download) (net10.0)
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
- [ ] **Stage 4:** Real-time bi-directional messaging via **ASP.NET Core SignalR** (`ChatHub`) over JWT
- [ ] **Stage 5:** Automated backend integration tests (`WebApplicationFactory` & `xUnit`)
- [ ] **Stage 6:** Client application consuming the REST & SignalR backend (`.NET MAUI` / `React`)