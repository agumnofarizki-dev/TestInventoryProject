using System.Text.Json;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>DELETE /api/v1/suppliers/{id}</c>.
/// </summary>
public sealed class DeleteSupplierEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public DeleteSupplierEndpointTests()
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

    private static string EndpointFor(Guid id) => $"{BaseEndpoint}/{id}";

    private static async Task AssertProblemDetailsAsync(HttpResponseMessage response, int expectedStatus)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.TryGetProperty("status", out var s).Should().BeTrue();
        s.GetInt32().Should().Be(expectedStatus);
    }

    private async Task<Guid> SeedSupplierAsync(string name = "Delete Test Supplier", string email = "delete@test.com")
    {
        Guid id = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var supplier = new Supplier(
                name:          name,
                email:         Email.Of(email),
                phone:         null,
                address:       null,
                contactPerson: null,
                notes:         null,
                createdBy:     TestCurrentUser.FixedUserId,
                timestamp:     DateTime.UtcNow);
            db.Suppliers.Add(supplier);
            id = supplier.Id;
            return Task.CompletedTask;
        });
        return id;
    }

    private async Task<Guid> SeedSoftDeletedSupplierAsync(string name, string email)
    {
        var id       = await SeedSupplierAsync(name, email);
        var response = await _client.DeleteAsync(EndpointFor(id));
        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "first delete must succeed");
        return id;
    }

    private async Task<Guid> SeedSupplierWithProductAsync(string supplierName, string supplierEmail, string sku)
    {
        Guid supplierId = Guid.Empty;
        await _factory.SeedAsync(db =>
        {
            var supplier = new Supplier(
                name:          supplierName,
                email:         Email.Of(supplierEmail),
                phone:         null,
                address:       null,
                contactPerson: null,
                notes:         null,
                createdBy:     TestCurrentUser.FixedUserId,
                timestamp:     DateTime.UtcNow);
            db.Suppliers.Add(supplier);
            supplierId = supplier.Id;

            // Category is not required for Supplier deletion test,
            // but Product requires a non-null CategoryId per domain rules.
            // We seed a category inline.
            var category = new Category(
                name:      "Test Category For Supplier Delete",
                description: null,
                createdBy: TestCurrentUser.FixedUserId,
                timestamp: DateTime.UtcNow);
            db.Categories.Add(category);

            var product = new Product(
                name:              "Product With Supplier",
                description:       null,
                sku:               Sku.Of(sku),
                barcode:           null,
                price:             Money.Of(100m),
                costPrice:         Money.Of(50m),
                initialStock:      0,
                lowStockThreshold: 5,
                categoryId:        category.Id,
                supplierId:        supplierId,
                createdBy:         TestCurrentUser.FixedUserId,
                timestamp:         DateTime.UtcNow);
            db.Products.Add(product);
            return Task.CompletedTask;
        });
        return supplierId;
    }

    // ── 204 No Content — happy path ───────────────────────────────────────────

    [Fact]
    public async Task Delete_ExistingSupplier_Returns204NoContent()
    {
        var id = await SeedSupplierAsync("To Delete", "todelete@test.com");

        var response = await _client.DeleteAsync(EndpointFor(id));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_ExistingSupplier_SetsIsDeletedFlagInDatabase()
    {
        var id = await SeedSupplierAsync("SoftDelete Test", "softdelete@test.com");

        await _client.DeleteAsync(EndpointFor(id));

        await _factory.SeedAsync(async db =>
        {
            var saved = await db.Suppliers
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == id);

            saved.Should().NotBeNull();
            saved!.IsDeleted.Should().BeTrue();
            saved.DeletedAt.Should().NotBeNull();
            saved.DeletedBy.Should().Be(TestCurrentUser.FixedUserId);
        });
    }

    [Fact]
    public async Task Delete_ExistingSupplier_IsHiddenByQueryFilterAfterDeletion()
    {
        var id = await SeedSupplierAsync("Filter Test", "filter@test.com");

        await _client.DeleteAsync(EndpointFor(id));

        await _factory.SeedAsync(async db =>
        {
            var visible = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id);
            visible.Should().BeNull("soft-deleted supplier must be hidden by the global query filter");

            var raw = await db.Suppliers.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id);
            raw.Should().NotBeNull();
            raw!.IsDeleted.Should().BeTrue();
        });
    }

    [Fact]
    public async Task Delete_ExistingSupplier_GetEndpointReturns404AfterDeletion()
    {
        var id = await SeedSupplierAsync("Get After Delete", "getafter@delete.com");

        await _client.DeleteAsync(EndpointFor(id));

        var getResponse = await _client.GetAsync($"{BaseEndpoint}/{id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── 404 Not Found ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Delete_NonExistentSupplier_Returns404NotFound()
    {
        var response = await _client.DeleteAsync(EndpointFor(Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await AssertProblemDetailsAsync(response, StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Delete_NonExistentSupplier_ProblemDetails_ContainsSupplierNotFoundCode()
    {
        var response = await _client.DeleteAsync(EndpointFor(Guid.NewGuid()));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.NotFound");
    }

    // ── 409 Conflict — already deleted ────────────────────────────────────────

    [Fact]
    public async Task Delete_AlreadyDeletedSupplier_Returns409Conflict()
    {
        var id = await SeedSoftDeletedSupplierAsync("Already Deleted", "already@deleted.com");

        var response = await _client.DeleteAsync(EndpointFor(id));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_AlreadyDeletedSupplier_ProblemDetails_ContainsAlreadyDeletedCode()
    {
        var id = await SeedSoftDeletedSupplierAsync("Already Deleted Code", "already2@deleted.com");

        var response = await _client.DeleteAsync(EndpointFor(id));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.AlreadyDeleted");
    }

    // ── 409 Conflict — has active products ────────────────────────────────────

    [Fact]
    public async Task Delete_SupplierWithActiveProducts_Returns409Conflict()
    {
        var supplierId = await SeedSupplierWithProductAsync("Protected Supplier", "protected@supplier.com", "DEL-SUP-PRD-001");

        var response = await _client.DeleteAsync(EndpointFor(supplierId));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await AssertProblemDetailsAsync(response, StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_SupplierWithActiveProducts_ProblemDetails_ContainsHasActiveProductsCode()
    {
        var supplierId = await SeedSupplierWithProductAsync("Protected Supplier Code", "protected2@supplier.com", "DEL-SUP-PRD-002");

        var response = await _client.DeleteAsync(EndpointFor(supplierId));

        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Supplier.HasActiveProducts");
    }

    [Fact]
    public async Task Delete_SupplierWithActiveProducts_DoesNotModifyDatabase()
    {
        var supplierId = await SeedSupplierWithProductAsync("Guarded Supplier", "guarded@supplier.com", "DEL-SUP-PRD-003");

        var response = await _client.DeleteAsync(EndpointFor(supplierId));
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await _factory.SeedAsync(async db =>
        {
            var supplier = await db.Suppliers.FindAsync(supplierId);
            supplier.Should().NotBeNull("supplier must not be deleted when it has active products");
            supplier!.IsDeleted.Should().BeFalse();
        });
    }
}
