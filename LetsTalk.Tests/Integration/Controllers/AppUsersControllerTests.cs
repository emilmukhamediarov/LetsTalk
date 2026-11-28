using LetsTalk.Domain.Entities;
using LetsTalk.DTOs.Auth;
using LetsTalk.Persistence;
using LetsTalk.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace LetsTalk.Tests.Integration.Controllers
{
    public class AppUsersControllerTests : IClassFixture<CustomWebApplicationFactory>
    {
        private readonly HttpClient _client;
        private readonly CustomWebApplicationFactory _factory;
        public AppUsersControllerTests(CustomWebApplicationFactory factory)
        {
            _factory = factory;
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task Register_WithValidData_ReturnsCreated()
        {
            var registerRequest = new RegisterRequest
            {
                UserName = "RegisterTestUser",
                Email = "RegisterTestUser@example.com",
                Password = "RegisterTestPassword123"
            };

            var response = await _client.PostAsJsonAsync("api/auth/register", registerRequest);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task Login_WithValidData_ReturnsSucess()
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

                var user = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "LoginTestUser",
                    Email = "LoginTestUser@example.com",
                    PasswordHash = "LoginTestPassword123",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                user.PasswordHash = hasher.HashPassword(user, user.PasswordHash);
                db.Add(user);
                await db.SaveChangesAsync();
            }

            var loginRequest = new LoginRequest
            {
                Email = "LoginTestUser@example.com",
                Password = "LoginTestPassword123"
            };

            var response = await _client.PostAsJsonAsync("api/auth/login", loginRequest);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        }
    }
}
