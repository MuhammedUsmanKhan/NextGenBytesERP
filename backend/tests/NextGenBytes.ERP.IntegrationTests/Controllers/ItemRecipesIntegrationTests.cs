using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using NextGenBytes.ERP.Application.Common;
using NextGenBytes.ERP.Application.Production.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.IntegrationTests.Controllers;

public sealed class ItemRecipesIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestJwtSecret = "THIS_IS_A_TEST_ONLY_SECRET_KEY_AT_LEAST_32_BYTES_0123456789";
    private readonly WebApplicationFactory<Program> _baseFactory;

    public ItemRecipesIntegrationTests(WebApplicationFactory<Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    private WebApplicationFactory<Program> CreateFactory(bool productionEnabled = true, bool inventoryEnabled = true) =>
        _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.UseSetting("UseInMemoryDatabase", "true");
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
            builder.UseSetting("Modules:Production", productionEnabled ? "true" : "false");
            builder.UseSetting("Modules:Inventory", inventoryEnabled ? "true" : "false");
        });

    [Fact]
    public async Task Endpoints_RequireAuthenticationPermissionsAndProductionModuleGate()
    {
        var factory = CreateFactory(productionEnabled: true);
        var unauthClient = factory.CreateClient();
        var unauthResp = await unauthClient.GetAsync("/api/v1/item-recipes");
        unauthResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var viewOnlyClient = factory.CreateClient();
        viewOnlyClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["Production.View"]));

        var forbiddenCreate = await viewOnlyClient.PostAsJsonAsync(
            "/api/v1/item-recipes",
            new CreateItemRecipeRequest(Guid.NewGuid(), "Draft", []));
        forbiddenCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var disabledFactory = CreateFactory(productionEnabled: false);
        var disabledClient = disabledFactory.CreateClient();
        disabledClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["Production.View", "Production.Manage"]));

        var gateResp = await disabledClient.GetAsync("/api/v1/item-recipes");
        gateResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FullLifecycle_WorksEvenWhenInventoryModuleIsDisabled()
    {
        var factory = CreateFactory(productionEnabled: true, inventoryEnabled: false);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["Production.View", "Production.Manage"]));

        Guid finId;
        Guid rawId;
        Guid packId;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var finType = new ProductType { Id = Guid.NewGuid(), Code = "FIN", Name = "Finished Goods", CodePrefix = 2000000, Status = "Active", CreatedBy = "test" };
            var rawType = new ProductType { Id = Guid.NewGuid(), Code = "RAW", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
            var packType = new ProductType { Id = Guid.NewGuid(), Code = "PACK", Name = "Packing Material", CodePrefix = 4000000, Status = "Active", CreatedBy = "test" };
            var cat = new MainCategory { Id = Guid.NewGuid(), Code = $"CAT-{Guid.NewGuid():N}"[..16], Name = "Apparel", Status = "Active", CreatedBy = "test" };
            var unit = new Unit { Id = Guid.NewGuid(), Code = $"UNIT-{Guid.NewGuid():N}"[..16], Name = "Piece", ShortName = "PCS", Status = "Active", CreatedBy = "test" };

            var fin = new Product { Id = Guid.NewGuid(), ProductCode = $"2{Random.Shared.Next(100000, 999999)}", Name = "Polo Shirt", ProductTypeId = finType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
            var raw = new Product { Id = Guid.NewGuid(), ProductCode = $"1{Random.Shared.Next(100000, 999999)}", Name = "Fabric Roll", ProductTypeId = rawType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
            var pack = new Product { Id = Guid.NewGuid(), ProductCode = $"4{Random.Shared.Next(100000, 999999)}", Name = "Hang Tag", ProductTypeId = packType.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };

            db.ProductTypes.AddRange(finType, rawType, packType);
            db.MainCategories.Add(cat);
            db.Units.Add(unit);
            db.Products.AddRange(fin, raw, pack);
            await db.SaveChangesAsync();

            finId = fin.Id;
            rawId = raw.Id;
            packId = pack.Id;
        }

        // Eligible products endpoint works with Production.View even when Inventory=false
        var productsResp = await client.GetAsync("/api/v1/item-recipes/products");
        productsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Create
        var createResp = await client.PostAsJsonAsync("/api/v1/item-recipes", new CreateItemRecipeRequest(
            finId,
            "Active",
            [new(rawId, "Main fabric", "2.25", "3.5")]));
        createResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var createdBody = await createResp.Content.ReadFromJsonAsync<ApiResponse<ItemRecipeResponse>>();
        createdBody!.Success.Should().BeTrue();
        createdBody.Data!.RecipeCode.Should().StartWith("RCP-");

        var recipeId = createdBody.Data.Id;

        // Second Active recipe for same product should return 400 BadRequest
        var duplicateActiveResp = await client.PostAsJsonAsync("/api/v1/item-recipes", new CreateItemRecipeRequest(
            finId, "Active", [new(packId, null, "1", "0")]));
        duplicateActiveResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Update
        var updateResp = await client.PutAsJsonAsync($"/api/v1/item-recipes/{recipeId}", new UpdateItemRecipeRequest(
            finId, "Active", [new(rawId, "Main fabric", "2", "1"), new(packId, "Tag", "1", "0")]));
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedBody = await updateResp.Content.ReadFromJsonAsync<ApiResponse<ItemRecipeResponse>>();
        updatedBody!.Data!.Items.Should().HaveCount(2);

        // List search
        var listResp = await client.GetAsync($"/api/v1/item-recipes?search={createdBody.Data.RecipeCode}");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var listBody = await listResp.Content.ReadFromJsonAsync<ApiResponse<PagedResponse<ItemRecipeListDto>>>();
        listBody!.Data!.Items.Should().ContainSingle(x => x.Id == recipeId);

        // Soft Delete -> subsequent GET returns 404
        var deleteResp = await client.DeleteAsync($"/api/v1/item-recipes/{recipeId}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var getAfterDelete = await client.GetAsync($"/api/v1/item-recipes/{recipeId}");
        getAfterDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static string GenerateToken(IEnumerable<string> permissions)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, "integration-tester"),
            new(ClaimTypes.Role, "Admin")
        };
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestJwtSecret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "NextGenBytes.ERP",
            audience: "NextGenBytes.ERP",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
