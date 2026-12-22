using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Linksy.Services.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Linksy.Tests.Unit;

[TestFixture]
public class JwtServiceTests
{
    private const string Key = "unit-test-signing-key-that-is-long-enough-123456";

    private static JwtService CreateService(string expiryMinutes = "60")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = Key,
                ["Jwt:Issuer"] = "Linksy.Tests",
                ["Jwt:Audience"] = "Linksy.Tests.Client",
                ["Jwt:ExpiryMinutes"] = expiryMinutes
            })
            .Build();

        return new JwtService(config);
    }

    [Test]
    public void GenerateToken_CarriesTheUserIdAndUsername()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(CreateService().GenerateToken("user-123", "martin", "stamp-1"));

        Assert.That(token.Subject, Is.EqualTo("user-123"));
        Assert.That(token.Claims.Single(c => c.Type == JwtRegisteredClaimNames.UniqueName).Value, Is.EqualTo("martin"));
        Assert.That(token.Issuer, Is.EqualTo("Linksy.Tests"));
        Assert.That(token.Audiences, Is.EqualTo(new[] { "Linksy.Tests.Client" }));
    }

    [Test]
    public void GenerateToken_ExpiresAfterTheConfiguredMinutes()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(CreateService("15").GenerateToken("u", "n", "stamp-1"));

        Assert.That(token.ValidTo, Is.EqualTo(DateTime.UtcNow.AddMinutes(15)).Within(TimeSpan.FromSeconds(30)));
    }

    [Test]
    public void GenerateToken_ProducesATokenThatValidatesWithTheSameKey_AndOnlyThatKey()
    {
        var jwt = CreateService().GenerateToken("user-123", "martin", "stamp-1");

        TokenValidationParameters Parameters(string key) => new()
        {
            ValidIssuer = "Linksy.Tests",
            ValidAudience = "Linksy.Tests.Client",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
        };

        var handler = new JwtSecurityTokenHandler();

        Assert.DoesNotThrow(() => handler.ValidateToken(jwt, Parameters(Key), out _));
        Assert.Throws<SecurityTokenSignatureKeyNotFoundException>(
            () => handler.ValidateToken(jwt, Parameters("a-completely-different-signing-key-9876543210"), out _));
    }

    [Test]
    public void GenerateToken_CarriesTheSecurityStamp_SoOldSessionsCanBeRejected()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(CreateService().GenerateToken("user-123", "martin", "stamp-1"));

        Assert.That(token.Claims.Single(c => c.Type == JwtService.SecurityStampClaim).Value, Is.EqualTo("stamp-1"));
    }
}
