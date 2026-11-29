
using LetsTalk.Domain.Entities;
using LetsTalk.DTOs.Conversations;
using LetsTalk.Persistence;
using LetsTalk.Services;
using LetsTalk.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;


namespace LetsTalk.Tests.Integration.Controllers
{
    public class ConversationsControllerTests
    {
        [Fact]
        public async Task CreateConversation_WithValidData_ReturnsCreated()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            string token;
            Guid bobId;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
                var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

                var userAlice = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "Alice",
                    Email = "Alice@example.com",
                    PasswordHash = "AlicePassword",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                var userBob = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "Bob",
                    Email = "Bob@example.com",
                    PasswordHash = "BobPassword",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                userAlice.PasswordHash = hasher.HashPassword(userAlice, userAlice.PasswordHash);
                db.Add(userAlice);

                userBob.PasswordHash = hasher.HashPassword(userBob, userBob.PasswordHash);
                db.Add(userBob);

                await db.SaveChangesAsync();

                var tokenResult = tokenService.GenerateToken(userAlice);
                token = tokenResult.AccessToken;
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

                bobId = userBob.Id;
            }

            var request = new CreateConversationRequest
            {
                ConnectToId = bobId
            };

            var response = await client.PostAsJsonAsync("api/conversations", request);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task GetConversationById_WithValidData_RetursSuccess()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();
            string token;
            Guid conversationId;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
                var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

                var userAlice = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "Alice",
                    Email = "Alice@example.com",
                    PasswordHash = "AlicePassword",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                var userBob = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "Bob",
                    Email = "Bob@example.com",
                    PasswordHash = "BobPassword",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                userAlice.PasswordHash = hasher.HashPassword(userAlice, userAlice.PasswordHash);
                db.Add(userAlice);

                userBob.PasswordHash = hasher.HashPassword(userBob, userBob.PasswordHash);
                db.Add(userBob);

                var aliceIdStr = userAlice.Id.ToString("D");
                var bobIdStr = userBob.Id.ToString("D");

                string directParticipantKey;

                if (string.CompareOrdinal(aliceIdStr, bobIdStr) < 0)
                {
                    directParticipantKey = $"{aliceIdStr}_{bobIdStr}";
                }
                else
                {
                    directParticipantKey = $"{aliceIdStr}_{bobIdStr}";
                }

                var now = DateTimeOffset.UtcNow;
                conversationId = Guid.NewGuid();

                var conversation = new Conversation
                {
                    Id = conversationId,
                    CreatedAt = now,
                    DirectParticipantKey = directParticipantKey,
                    Participants = new List<ConversationParticipant>
                {
                    new ConversationParticipant
                    {
                        ConversationId = conversationId,
                        UserId = userAlice.Id,
                        JoinedAt = now
                    },
                    new ConversationParticipant
                    {
                        ConversationId = conversationId,
                        UserId = userBob.Id,
                        JoinedAt = now
                    }
                }
                };

                db.Add(conversation);
                await db.SaveChangesAsync();

                var tokenResult = tokenService.GenerateToken(userAlice);
                token = tokenResult.AccessToken;
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }


            var response = await client.GetAsync($"api/conversations/{conversationId}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task GetUserConversations_WithValidUser_ReturnsSuccess()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();

            string token;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
                var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

                var userAlice = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "Alice",
                    Email = "Alice@example.com",
                    PasswordHash = "AlicePassword",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                userAlice.PasswordHash = hasher.HashPassword(userAlice, userAlice.PasswordHash);

                db.Add(userAlice);
                await db.SaveChangesAsync();

                var tokenResult = tokenService.GenerateToken(userAlice);
                token = tokenResult.AccessToken;
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }

            var response = await client.GetAsync("api/conversations");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var conversations = await response.Content.ReadFromJsonAsync<List<ConversationResponse>>();
            Assert.NotNull(conversations);
            Assert.Empty(conversations);

        }
    }
}
