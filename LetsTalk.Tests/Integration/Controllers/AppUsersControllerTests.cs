using LetsTalk.Domain.Entities;
using LetsTalk.DTOs.Auth;
using LetsTalk.Persistence;
using LetsTalk.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace LetsTalk.Tests.Integration.Controllers
{
    public class AppUsersControllerTests
    {
        [Fact]
        public async Task Register_WithValidData_ReturnsCreated()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();

            var registerRequest = new RegisterRequest
            {
                UserName = "RegisterTestUser",
                Email = "RegisterTestUser@example.com",
                Password = "RegisterTestPassword123"
            };

            var response = await client.PostAsJsonAsync("api/auth/register", registerRequest);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var user = await db.AppUsers.FirstOrDefaultAsync(u => u.UserName == "RegisterTestUser");

                Assert.NotNull(user);
                Assert.NotEqual("RegisterTestPassword123", user.PasswordHash);

            }
        }

        [Fact]
        public async Task Login_WithValidData_ReturnsSuccess()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();

            using (var scope = factory.Services.CreateScope())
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

            var response = await client.PostAsJsonAsync("api/auth/login", loginRequest);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        }

        [Fact]
        public async Task Login_WithInvalidPassword_ReturnsUnauthorised()
        {
            using var factory = new CustomWebApplicationFactory();
            using var client = factory.CreateClient();

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();

                var user = new AppUser
                {
                    Id = Guid.NewGuid(),
                    UserName = "InvalidTestUser",
                    Email = "InvalidTestUser@example.com",
                    PasswordHash = "InvalidTestPassword123",
                    CreatedAt = DateTimeOffset.UtcNow
                };

                user.PasswordHash = hasher.HashPassword(user, user.PasswordHash);
                db.Add(user);
                await db.SaveChangesAsync();
            }

            var loginRequest = new LoginRequest
            {
                Email = "InvalidTestUser@example.com",
                Password = "InvalidTestPassword1234"
            };

            var response = await client.PostAsJsonAsync("api/auth/login", loginRequest);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        }
    }
}
