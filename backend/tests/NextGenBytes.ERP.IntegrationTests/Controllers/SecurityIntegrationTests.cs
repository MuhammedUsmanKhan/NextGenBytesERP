using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace NextGenBytes.ERP.IntegrationTests.Controllers;

public sealed class SecurityIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestJwtSecret = "THIS_IS_A_TEST_ONLY_SECRET_KEY_AT_LEAST_32_BYTES_0123456789";
    private readonly WebApplicationFactory<Program> _factory;

    public SecurityIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.UseSetting("UseInMemoryDatabase", "true");
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
        });
    }

    [Theory]
    [InlineData("GET", "/api/v1/payroll-runs")]
    [InlineData("GET", "/api/v1/audit-logs")]
    [InlineData("GET", "/api/v1/attendance/biometric/devices")]
    [InlineData("POST", "/hubs/attendance/negotiate?negotiateVersion=1")]
    public async Task ProtectedEndpoints_WithoutAuth_Return401(string method, string path)
    {
        var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/v1/payroll-runs")]
    [InlineData("GET", "/api/v1/audit-logs")]
    [InlineData("GET", "/api/v1/employees")]
    [InlineData("POST", "/api/v1/attendance/biometric/devices")]
    public async Task ProtectedEndpoints_WithoutRequiredPermission_Return403(string method, string path)
    {
        var client = _factory.CreateClient();
        var token = GenerateToken(permissions: ["Orders.View"]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
        {
            request.Content = new StringContent("{\"name\":\"Test\",\"ipAddress\":\"192.168.1.50\",\"port\":4370}", Encoding.UTF8, "application/json");
        }

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ApprovePayrollRun_WithOverrideQueryWithoutOverridePermission_Returns403()
    {
        var client = _factory.CreateClient();
        var token = GenerateToken(permissions: ["Payroll.Approve"]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsync($"/api/v1/payroll-runs/{Guid.NewGuid()}/approve?allowOverride=true", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static string GenerateToken(string[] permissions)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, "sec-test@example.com"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var perm in permissions)
        {
            claims.Add(new Claim("permission", perm));
        }

        var token = new JwtSecurityToken(
            issuer: "NextGenBytes.ERP",
            audience: "NextGenBytes.ERP",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
