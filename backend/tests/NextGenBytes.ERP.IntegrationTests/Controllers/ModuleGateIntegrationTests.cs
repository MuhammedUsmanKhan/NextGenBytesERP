using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using NextGenBytes.ERP.Api.Authorization;
using NextGenBytes.ERP.Api.Controllers.V1;

namespace NextGenBytes.ERP.IntegrationTests.Controllers;

public sealed class ModuleGateIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestJwtSecret = "THIS_IS_A_TEST_ONLY_SECRET_KEY_AT_LEAST_32_BYTES_0123456789";
    private readonly WebApplicationFactory<Program> _baseFactory;

    public ModuleGateIntegrationTests(WebApplicationFactory<Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    [Fact]
    public void DefinitionsController_AllHttpEndpoints_DeclareExplicitModuleGate()
    {
        var endpoints = typeof(DefinitionsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>(inherit: false).Any())
            .ToList();

        endpoints.Should().NotBeEmpty();

        foreach (var method in endpoints)
        {
            method.GetCustomAttributes<ModuleGateAttribute>(inherit: false)
                .Should()
                .NotBeEmpty($"endpoint {method.Name} must declare a sub-module [ModuleGate(...)]");
        }
    }

    [Theory]
    [InlineData("GET", "/api/v1/definitions/departments", HttpStatusCode.OK)]
    [InlineData("GET", "/api/v1/definitions/warehouses", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/definitions/brands", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/definitions/vendors", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v1/definitions/customers", HttpStatusCode.NotFound)]
    [InlineData("POST", "/api/v1/definitions/warehouses", HttpStatusCode.NotFound)]
    public async Task Definitions_PayrollOnly_EnforcesSubModuleGates(
        string method, string path, HttpStatusCode expectedStatus)
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "true",
            ["Modules:Payroll"] = "true",
            ["Modules:Inventory"] = "false",
            ["Modules:Purchases"] = "false",
            ["Modules:SalesOrders"] = "false"
        });

        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
        {
            request.Content = new StringContent("{\"name\":\"Blocked\",\"location\":\"HQ\",\"status\":\"Active\"}", Encoding.UTF8, "application/json");
        }

        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(expectedStatus);
    }

    [Fact]
    public async Task Definitions_PayrollOnly_BlocksInvalidPayloadWith404BeforeValidation()
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "true",
            ["Modules:Payroll"] = "true",
            ["Modules:Inventory"] = "false"
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/definitions/warehouses")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };

        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/v1/definitions/vendors", HttpStatusCode.OK)]
    [InlineData("/api/v1/definitions/customers", HttpStatusCode.NotFound)]
    [InlineData("/api/v1/definitions/warehouses", HttpStatusCode.NotFound)]
    public async Task Definitions_PurchasesWithoutInventory_AllowsVendorsOnly(string path, HttpStatusCode expectedStatus)
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "true",
            ["Modules:Payroll"] = "false",
            ["Modules:Inventory"] = "false",
            ["Modules:Purchases"] = "true",
            ["Modules:SalesOrders"] = "false"
        });

        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(expectedStatus);
    }

    [Theory]
    [InlineData("/api/v1/definitions/customers", HttpStatusCode.OK)]
    [InlineData("/api/v1/definitions/vendors", HttpStatusCode.NotFound)]
    [InlineData("/api/v1/definitions/warehouses", HttpStatusCode.NotFound)]
    public async Task Definitions_SalesOrdersWithoutInventory_AllowsCustomersOnly(string path, HttpStatusCode expectedStatus)
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "true",
            ["Modules:Payroll"] = "false",
            ["Modules:Inventory"] = "false",
            ["Modules:Purchases"] = "false",
            ["Modules:SalesOrders"] = "true"
        });

        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(expectedStatus);
    }

    [Theory]
    [InlineData("/api/v1/definitions/departments", HttpStatusCode.OK)]
    [InlineData("/api/v1/definitions/warehouses", HttpStatusCode.OK)]
    [InlineData("/api/v1/definitions/vendors", HttpStatusCode.OK)]
    [InlineData("/api/v1/definitions/customers", HttpStatusCode.OK)]
    public async Task Definitions_InventoryWithoutPayroll_AllowsAllInventoryAndDepartments(string path, HttpStatusCode expectedStatus)
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "true",
            ["Modules:Payroll"] = "false",
            ["Modules:Inventory"] = "true",
            ["Modules:Purchases"] = "false",
            ["Modules:SalesOrders"] = "false"
        });

        var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(expectedStatus);
    }

    [Fact]
    public async Task Definitions_WhenDefinitionsModuleDisabled_BlocksDepartmentsToo()
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["Modules:Definitions"] = "false",
            ["Modules:Payroll"] = "true",
            ["Modules:Inventory"] = "true"
        });

        var response = await client.GetAsync("/api/v1/definitions/departments");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EnvFlags_EnableInventoryAndDisablePayroll_GatesEndpointsAndSystemModules()
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["ENABLE_PAYROLL"] = "false",
            ["ENABLE_INVENTORY"] = "true"
        });

        var modulesResp = await client.GetAsync("/api/v1/system/modules");
        modulesResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var modulesJson = await modulesResp.Content.ReadAsStringAsync();
        modulesJson.Should().Contain("\"payroll\":false");
        modulesJson.Should().Contain("\"inventory\":true");

        var productsResp = await client.GetAsync("/api/v1/products");
        productsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var employeesResp = await client.GetAsync("/api/v1/employees");
        employeesResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EnvFlags_EnablePayrollAndDisableInventory_GatesEndpointsAndSystemModules()
    {
        using var client = CreateClient(new Dictionary<string, string?>
        {
            ["ENABLE_PAYROLL"] = "true",
            ["ENABLE_INVENTORY"] = "false"
        });

        var modulesResp = await client.GetAsync("/api/v1/system/modules");
        modulesResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var modulesJson = await modulesResp.Content.ReadAsStringAsync();
        modulesJson.Should().Contain("\"payroll\":true");
        modulesJson.Should().Contain("\"inventory\":false");

        var productsResp = await client.GetAsync("/api/v1/products");
        productsResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var employeesResp = await client.GetAsync("/api/v1/employees");
        employeesResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private HttpClient CreateClient(Dictionary<string, string?> moduleSettings)
    {
        var factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.UseSetting("UseInMemoryDatabase", "true");
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(moduleSettings);
            });
        });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", GenerateDefinitionsToken());
        return client;
    }

    private static string GenerateDefinitionsToken()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, "module-test@example.com"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("permission", "Definitions.View"),
            new("permission", "Definitions.Edit"),
            new("permission", "Payroll.View"),
            new("permission", "Products.View"),
            new("permission", "Inventory.View")
        };

        var token = new JwtSecurityToken(
            issuer: "NextGenBytes.ERP",
            audience: "NextGenBytes.ERP",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
