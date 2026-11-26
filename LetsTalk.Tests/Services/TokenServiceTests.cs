using System.Text;
using LetsTalk.Domain.Entities;
using LetsTalk.Options;
using LetsTalk.Services;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace LetsTalk.Tests.Services;

public class TokenServiceTests
{
    private readonly JwtOptions _jwtOptions;
    private readonly TokenService _sut;

    public TokenServiceTests()
    {
        _jwtOptions = new JwtOptions
        {
            SecretKey = "super-secret-signing-key-at-least-32-chars!",
            Issuer = "LetsTalk.Api",
            Audience = "LetsTalk.Client",
            ExpiryMinutes = 60
        };

        var optionsWrapper = Microsoft.Extensions.Options.Options.Create(_jwtOptions);
        _sut = new TokenService(optionsWrapper);
    }

    [Fact]
    public async Task GenerateToken_WithValidUser_ReturnsSignedJwtWithExpectedClaims()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = "EmilMukhamediarov",
            Email = "EmilMukhamediarov@example.com",
            PasswordHash = "hashed_password"
        };

        var response = _sut.GenerateToken(user);

        Assert.False(string.IsNullOrWhiteSpace(response.AccessToken));

        var handler = new JsonWebTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = _jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SecretKey)),
            ValidateLifetime = true
        };

        var validationResult = await handler.ValidateTokenAsync(response.AccessToken, validationParameters);

        Assert.True(validationResult.IsValid);
        Assert.Equal(user.Id.ToString(), validationResult.Claims[JwtRegisteredClaimNames.Sub]);
        Assert.Equal(user.Email, validationResult.Claims[JwtRegisteredClaimNames.Email]);
        Assert.Equal(user.UserName, validationResult.Claims[JwtRegisteredClaimNames.UniqueName]);
        Assert.True(Guid.TryParse(validationResult.Claims[JwtRegisteredClaimNames.Jti]?.ToString(), out _));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    [InlineData(1440)]
    public void GenerateToken_WithConfiguredExpiryMinutes_SetsAccurateExpiration(int expiryMinutes)
    {
        _jwtOptions.ExpiryMinutes = expiryMinutes;
        var service = new TokenService(Microsoft.Extensions.Options.Options.Create(_jwtOptions));
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = "EmilMukhamediarov",
            Email = "EmilMukhamediarov@example.com",
            PasswordHash = "hashed_password"
        };

        var expectedBefore = DateTimeOffset.UtcNow.AddMinutes(expiryMinutes);

        var response = service.GenerateToken(user);

        var expectedAfter = DateTimeOffset.UtcNow.AddMinutes(expiryMinutes);

        Assert.InRange(response.ExpiresAt, expectedBefore, expectedAfter);
    }

    [Fact]
    public void GenerateToken_CalledTwiceForSameUser_GeneratesUniqueTokens()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = "EmilMukhamediarov",
            Email = "EmilMukhamediarov@example.com",
            PasswordHash = "hashed_password"
        };

        var firstResponse = _sut.GenerateToken(user);
        var secondResponse = _sut.GenerateToken(user);

        Assert.NotEqual(firstResponse.AccessToken, secondResponse.AccessToken);
    }
}