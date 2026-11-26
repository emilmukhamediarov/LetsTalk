using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LetsTalk.Tests.Infrastructure;
using LetsTalk.DTOs.Auth;

namespace LetsTalk.Tests.Integration.Controllers
{
    public class AppUsersControllerTests : IClassFixture<CustomWebApplicationFactory>
    {
        private readonly HttpClient _client;
        public AppUsersControllerTests(CustomWebApplicationFactory factory)
        {
            _client = factory.CreateClient();
        }

        [Fact]
        public async Task Register_WithValidData_ReturnsSucess()
        {
            var registerRequest = new RegisterRequest
            {
                UserName = "TestUser",
                Email = "TestUser@example.com",
                Password = "TestPassword123"
            };

            var response = await _client.PostAsJsonAsync("api/auth/register", registerRequest);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }
    }
}
