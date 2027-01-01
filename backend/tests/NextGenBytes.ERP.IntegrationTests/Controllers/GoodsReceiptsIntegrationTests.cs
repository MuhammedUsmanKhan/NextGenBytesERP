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
using NextGenBytes.ERP.Application.Purchases.DTOs;
using NextGenBytes.ERP.Domain.Definitions;
using NextGenBytes.ERP.Domain.Products;
using NextGenBytes.ERP.Domain.Purchases;
using NextGenBytes.ERP.Infrastructure.Persistence;

namespace NextGenBytes.ERP.IntegrationTests.Controllers;

public sealed class GoodsReceiptsIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TestJwtSecret = "THIS_IS_A_TEST_ONLY_SECRET_KEY_AT_LEAST_32_BYTES_0123456789";
    private readonly WebApplicationFactory<Program> _baseFactory;

    public GoodsReceiptsIntegrationTests(WebApplicationFactory<Program> baseFactory)
    {
        _baseFactory = baseFactory;
    }

    private WebApplicationFactory<Program> CreateFactory(bool purchasesEnabled = true) =>
        _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("environment", "Testing");
            builder.UseSetting("UseInMemoryDatabase", "true");
            builder.UseSetting("Jwt:Secret", TestJwtSecret);
            builder.UseSetting("Modules:Purchases", purchasesEnabled ? "true" : "false");
        });

    [Fact]
    public async Task GRN19_PermissionsAndModuleGate_AreEnforcedAcrossEndpoints()
    {
        var factory = CreateFactory(purchasesEnabled: true);

        // Unauthenticated -> 401
        var unauth = factory.CreateClient();
        (await unauth.GetAsync("/api/v1/goods-receipts")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // View-only cannot Create, Edit, Delete, or Print
        var viewOnly = factory.CreateClient();
        viewOnly.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GenerateToken(["GoodsReceipts.View"]));

        (await viewOnly.GetAsync("/api/v1/goods-receipts")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await viewOnly.GetAsync($"/api/v1/goods-receipts/{Guid.NewGuid()}/print")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewOnly.PostAsJsonAsync("/api/v1/goods-receipts", new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, Guid.NewGuid(), Guid.NewGuid(), null, "DC-1", null, null, null, null, null, null, [])))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewOnly.PutAsJsonAsync($"/api/v1/goods-receipts/{Guid.NewGuid()}", new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, Guid.NewGuid(), Guid.NewGuid(), null, "DC-1", null, null, null, null, null, null, [])))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await viewOnly.DeleteAsync($"/api/v1/goods-receipts/{Guid.NewGuid()}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Disabled Purchases module -> 404
        var disabledFactory = CreateFactory(purchasesEnabled: false);
        var disabledClient = disabledFactory.CreateClient();
        disabledClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            GenerateToken([
                "GoodsReceipts.View", "GoodsReceipts.Create", "GoodsReceipts.Edit", "GoodsReceipts.Delete", "GoodsReceipts.Print"
            ]));
        (await disabledClient.GetAsync("/api/v1/goods-receipts")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GRN13_GRN15_HttpLifecycle_OmitsAllPricesAndWritesPrintAndMutationAuditLogs()
    {
        var factory = CreateFactory(purchasesEnabled: true);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            GenerateToken([
                "Purchases.View", "GoodsReceipts.View", "GoodsReceipts.Create",
                "GoodsReceipts.Edit", "GoodsReceipts.Delete", "GoodsReceipts.Print"
            ]));

        Guid poId;
        Guid poLineId;
        Guid vendorId;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var vendor = new Vendor { Id = Guid.NewGuid(), VendorCode = $"V-{Random.Shared.Next(100, 999)}", CompanyName = "Test Vendor", Address = "Site A", Status = "Active", CreatedBy = "test" };
            var wh = new Warehouse { Id = Guid.NewGuid(), Code = $"W-{Random.Shared.Next(100, 999)}", Name = "Factory", Status = "Active", CreatedBy = "test" };
            var unit = new Unit { Id = Guid.NewGuid(), Code = $"U-{Random.Shared.Next(100, 999)}", Name = "Kilogram", ShortName = "KG", DecimalPlaces = 3, Status = "Active", CreatedBy = "test" };
            var cat = new MainCategory { Id = Guid.NewGuid(), Code = $"C-{Random.Shared.Next(100, 999)}", Name = "Raw", Status = "Active", CreatedBy = "test" };
            var pt = new ProductType { Id = Guid.NewGuid(), Code = $"PT-{Random.Shared.Next(100, 999)}", Name = "Raw Material", CodePrefix = 1000000, Status = "Active", CreatedBy = "test" };
            var prod = new Product { Id = Guid.NewGuid(), ProductCode = $"1{Random.Shared.Next(100000, 999999)}", Name = "Resin", ProductTypeId = pt.Id, CategoryId = cat.Id, UnitId = unit.Id, Status = "Active", CreatedBy = "test" };
            var po = new PurchaseOrder
            {
                Id = Guid.NewGuid(),
                PurchaseOrderNumber = $"PO-{Random.Shared.Next(100000, 999999)}",
                VendorId = vendor.Id,
                VendorAddress = vendor.Address,
                WarehouseId = wh.Id,
                OrderDate = DateTime.UtcNow.Date.AddDays(-1),
                Status = "Approved",
                TotalAmount = 45678m,
                CreatedBy = "test",
                Items = [new PurchaseOrderItem
                {
                    Id = Guid.NewGuid(),
                    ProductId = prod.Id,
                    Description = "Resin",
                    OrderedQuantity = 100m,
                    UnitPrice = 456.78m,
                    LineAmount = 45678m,
                    SortOrder = 0
                }]
            };

            db.Vendors.Add(vendor);
            db.Warehouses.Add(wh);
            db.Units.Add(unit);
            db.MainCategories.Add(cat);
            db.ProductTypes.Add(pt);
            db.Products.Add(prod);
            db.PurchaseOrders.Add(po);
            await db.SaveChangesAsync();

            poId = po.Id;
            poLineId = po.Items.Single().Id;
            vendorId = vendor.Id;
        }

        // Create GRN via HTTP
        var createResp = await client.PostAsJsonAsync("/api/v1/goods-receipts", new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, poId, vendorId, null, "DC-HTTP-01", "TRK-1", null, null, "Check",
            null, null, [new(poLineId, "Resin", "LOT-A", 60m)]));
        createResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var createRaw = await createResp.Content.ReadAsStringAsync();
        createRaw.ToLowerInvariant().Should().NotContain("unitprice");
        createRaw.Should().NotContain("456.78");
        createRaw.Should().NotContain("45678");

        var created = (await createResp.Content.ReadFromJsonAsync<ApiResponse<GoodsReceiptResponse>>())!.Data!;

        // Print GRN via HTTP
        var printResp = await client.GetAsync($"/api/v1/goods-receipts/{created.Id}/print");
        printResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var printRaw = await printResp.Content.ReadAsStringAsync();
        printRaw.ToLowerInvariant().Should().NotContain("unitprice");
        printRaw.Should().NotContain("456.78");

        // Edit GRN via HTTP
        var editResp = await client.PutAsJsonAsync($"/api/v1/goods-receipts/{created.Id}", new SaveGoodsReceiptRequest(
            DateTime.UtcNow.Date, poId, vendorId, null, "DC-HTTP-02", "TRK-2", null, null, "Updated",
            null, created.RowVersion, [new(poLineId, "Resin", "LOT-B", 80m)]));
        editResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Delete GRN via HTTP
        var deleteResp = await client.DeleteAsync($"/api/v1/goods-receipts/{created.Id}");
        deleteResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var actions = db.AuditLogs
                .Where(a => a.Entity == "GoodsReceipt" && a.EntityId == created.Id)
                .OrderBy(a => a.CreatedAt)
                .Select(a => a.Action)
                .ToList();
            actions.Should().ContainInOrder("Created", "Printed", "Updated", "Deleted");
        }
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
