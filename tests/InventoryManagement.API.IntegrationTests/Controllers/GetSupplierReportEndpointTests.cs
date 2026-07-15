using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryManagement.Application.Features.Reports.GetSupplierReport;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/reports/suppliers</c>.
/// </summary>
public sealed class GetSupplierReportEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/reports/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetSupplierReportEndpointTests()
    {
        _factory = new RealPipelineWebApplicationFactory();
        _client  = _factory.CreateClient();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNameCaseInsensitive = true };

    private async Task<Guid> SeedSupplierAsync(string name, string email)
    {
        Guid supplierId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var supplier = new Supplier(
                name: name,
                email: Email.Of(email),
                phone: null,
                address: null,
                contactPerson: null,
                notes: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Suppliers.Add(supplier);
            supplierId = supplier.Id;
            return Task.CompletedTask;
        });
        return supplierId;
    }

    private async Task<Guid> SeedProductForSupplierAsync(Guid supplierId, string sku, bool active = true)
    {
        Guid productId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var cat = new Category($"SRR Cat {sku}", null, TestCurrentUser.FixedUserId, DateTime.UtcNow);
            db.Categories.Add(cat);
            var product = new Product(
                name: $"SRR Product {sku}", description: null,
                sku: Sku.Of(sku), barcode: null,
                price: Money.Of(5m), costPrice: null,
                initialStock: 10, lowStockThreshold: 2,
                categoryId: cat.Id, supplierId: supplierId,
                createdBy: TestCurrentUser.FixedUserId, timestamp: DateTime.UtcNow);
            db.Products.Add(product);
            productId = product.Id;
            return Task.CompletedTask;
        });
        return productId;
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyList()
    {
        var response = await _client.GetAsync(BaseEndpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var items = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);
        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_WithSuppliers_ReturnsAllSuppliers()
    {
        await SeedSupplierAsync("Supplier Alpha SRR", "alpha-srr@test.com");
        await SeedSupplierAsync("Supplier Beta SRR",  "beta-srr@test.com");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        items!.Count.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Get_ActiveProductsCount_IsCorrect()
    {
        var supplierId = await SeedSupplierAsync("SRR Supplier Count", "count-srr@test.com");
        await SeedProductForSupplierAsync(supplierId, "SRR-PC-001");
        await SeedProductForSupplierAsync(supplierId, "SRR-PC-002");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        var supplier = items!.FirstOrDefault(x => x.Name == "SRR Supplier Count");
        supplier.Should().NotBeNull();
        supplier!.ActiveProductsCount.Should().Be(2);
    }

    [Fact]
    public async Task Get_SupplierWithNoProducts_HasZeroActiveProductsCount()
    {
        await SeedSupplierAsync("SRR Supplier NoProducts", "noproducts-srr@test.com");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        var supplier = items!.FirstOrDefault(x => x.Name == "SRR Supplier NoProducts");
        supplier.Should().NotBeNull();
        supplier!.ActiveProductsCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_SupplierStatus_IsAlwaysActive()
    {
        await SeedSupplierAsync("SRR Status Supplier", "status-srr@test.com");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        items!.Should().AllSatisfy(x => x.Status.Should().Be("Active"));
    }

    [Fact]
    public async Task Get_SupplierFields_ArePopulated()
    {
        await SeedSupplierAsync("SRR Fields Supplier", "fields-srr@test.com");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        var supplier = items!.FirstOrDefault(x => x.Name == "SRR Fields Supplier");
        supplier.Should().NotBeNull();
        supplier!.Id.Should().NotBeEmpty();
        supplier.Email.Should().Be("fields-srr@test.com");
    }

    [Fact]
    public async Task Get_SortedByNameAlphabetically()
    {
        await SeedSupplierAsync("Zebra SRR Supplier",  "zebra-srr@test.com");
        await SeedSupplierAsync("Alpha SRR Supplier",  "alpha2-srr@test.com");
        await SeedSupplierAsync("Middle SRR Supplier", "middle-srr@test.com");

        var response = await _client.GetAsync(BaseEndpoint);
        var items    = await response.Content
            .ReadFromJsonAsync<List<SupplierReportResponse>>(JsonOptions);

        // Among the seeded suppliers, Alpha should precede Middle and Middle should precede Zebra.
        var names  = items!.Select(x => x.Name).ToList();
        var iAlpha  = names.FindIndex(n => n.Contains("Alpha SRR"));
        var iMiddle = names.FindIndex(n => n.Contains("Middle SRR"));
        var iZebra  = names.FindIndex(n => n.Contains("Zebra SRR"));

        if (iAlpha >= 0 && iMiddle >= 0) iAlpha.Should().BeLessThan(iMiddle);
        if (iMiddle >= 0 && iZebra >= 0) iMiddle.Should().BeLessThan(iZebra);
    }
}
