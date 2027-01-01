using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using APIAggregator.API.Features.Aggregation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace APIAggregator.API.Tests.Infrastructure.Authentication;

/// <summary>
/// Sends real requests with real tokens through the whole pipeline. Only the aggregation itself is replaced.
/// </summary>
public class AuthenticationTests : IClassFixture<AuthenticationTests.ApiFactory>
{
    private const string Aggregation = "/api/aggregation?ip=8.8.8.8";
    private const string Statistics = "/api/statistics";

    private readonly ApiFactory _factory;

    public AuthenticationTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(Aggregation)]
    [InlineData(Statistics)]
    public async Task WithoutToken_Returns401AsProblemDetails(string url)
    {
        var response = await SendAsync(url, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ExpiredToken_Returns401()
    {
        var token = CreateToken(scope: "aggregation.read", expiresIn: TimeSpan.FromHours(-1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(Aggregation, token)).StatusCode);
    }

    [Fact]
    public async Task TokenForAnotherApi_Returns401()
    {
        var token = CreateToken(scope: "aggregation.read", audience: "another-api");

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(Aggregation, token)).StatusCode);
    }

    [Fact]
    public async Task TokenSignedWithAnotherKey_Returns401()
    {
        var token = CreateToken(scope: "aggregation.read", key: RandomNumberGenerator.GetBytes(32));

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(Aggregation, token)).StatusCode);
    }

    [Theory]
    [InlineData(Aggregation, "aggregation.read", null, HttpStatusCode.OK)]
    [InlineData(Aggregation, "profile aggregation.read", null, HttpStatusCode.OK)]
    [InlineData(Aggregation, "profile", "admin", HttpStatusCode.Forbidden)]
    [InlineData(Statistics, "aggregation.read", null, HttpStatusCode.Forbidden)]
    [InlineData(Statistics, "aggregation.read", "admin", HttpStatusCode.OK)]
    public async Task ValidToken_GivesAccessOnlyToWhatItAllows(
        string url, string scope, string? role, HttpStatusCode expected)
    {
        Assert.Equal(expected, (await SendAsync(url, CreateToken(scope, role))).StatusCode);
    }

    [Fact]
    public async Task SwaggerDocument_NeedsNoToken()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAsync("/swagger/v1/swagger.json", token: null)).StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(string url, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await _factory.CreateClient().SendAsync(request);
    }

    internal static string CreateToken(
        string scope,
        string? role = null,
        string audience = ApiFactory.Audience,
        TimeSpan? expiresIn = null,
        byte[]? key = null,
        string user = "test-user")
    {
        var claims = new Dictionary<string, object> { ["sub"] = user, ["scope"] = scope };
        if (role != null)
            claims["role"] = role;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = ApiFactory.Issuer,
            Audience = audience,
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(5)),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key ?? ApiFactory.Key), SecurityAlgorithms.HmacSha256)
        });
    }

    public class ApiFactory : WebApplicationFactory<Program>
    {
        public const string Issuer = "test-issuer";
        public const string Audience = "test-audience";

        public static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Not Development, so the settings and secrets of the developer's machine are not used
            builder.UseEnvironment("Testing");
            builder.UseSetting("Authentication:Schemes:Bearer:ValidIssuer", Issuer);
            builder.UseSetting("Authentication:Schemes:Bearer:ValidAudiences:0", Audience);
            builder.UseSetting("Authentication:Schemes:Bearer:SigningKeys:0:Issuer", Issuer);
            builder.UseSetting("Authentication:Schemes:Bearer:SigningKeys:0:Value", Convert.ToBase64String(Key));

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAggregationService>();
                services.AddSingleton<IAggregationService, FixedAggregationService>();
            });
        }
    }

    private class FixedAggregationService : IAggregationService
    {
        public Task<AggregatedItemDto> GetAggregatedData(
            string ip,
            string? category = null,
            SortField? sortBy = null,
            bool descending = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AggregatedItemDto("Athens", "Greece", 37.98, 23.73, new()));
    }
}
