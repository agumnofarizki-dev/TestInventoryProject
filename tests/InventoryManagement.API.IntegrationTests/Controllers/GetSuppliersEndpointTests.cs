using System.Text.Json;
using InventoryManagement.Application.Features.Supplier.GetSuppliers;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/suppliers</c> (paged list).
/// </summary>
public sealed class GetSuppliersEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetSuppliersEndpointTests()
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

    private sealed record PagedResultDto<T>(
        List<T> Items, int TotalCount, int Page, int PageSize,
        int TotalPages, bool HasPreviousPage, bool HasNextPage);

    private async Task SeedSuppliersAsync(IEnumerable<(string name, string email)> suppliers)
    {
        await _factory.SeedAsync(db =>
        {
            foreach (var (name, email) in suppliers)
            {
                db.Suppliers.Add(new Supplier(
                    name:          name,
                    email:         Email.Of(email),
                    phone:         null,
                    address:       null,
                    contactPerson: null,
                    notes:         null,
                    createdBy:     TestCurrentUser.FixedUserId,
                    timestamp:     DateTime.UtcNow));
            }
            return Task.CompletedTask;
        });
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content.ReadFromJsonAsync<PagedResultDto<GetSuppliersResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
        paged.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Get_SeededSuppliers_Returns200WithItems()
    {
        await SeedSuppliersAsync(new[]
        {
            ("Alpha Corp",  "alpha@corp.com"),
            ("Beta Inc",    "beta@inc.com"),
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var paged = await response.Content.ReadFromJsonAsync<PagedResultDto<GetSuppliersResponse>>(JsonOptions);
        paged!.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task Get_Suppliers_SortedByNameAscending()
    {
        await SeedSuppliersAsync(new[]
        {
            ("Zebra Parts",  "zebra@parts.com"),
            ("Alpha Corp",   "alpha@corp.com"),
            ("Mango Traders","mango@traders.com"),
        });

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=20");
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<GetSuppliersResponse>>(JsonOptions);

        paged!.Items.Select(s => s.Name).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_Suppliers_PaginationMetadataIsCorrect()
    {
        await SeedSuppliersAsync(Enumerable.Range(1, 5)
            .Select(i => ($"Supplier {i:D2}", $"s{i}@test.com")));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=3");
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<GetSuppliersResponse>>(JsonOptions);

        paged!.TotalCount.Should().Be(5);
        paged.Page.Should().Be(1);
        paged.PageSize.Should().Be(3);
        paged.TotalPages.Should().Be(2);
        paged.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Get_SecondPage_ReturnsCorrectItems()
    {
        await SeedSuppliersAsync(Enumerable.Range(1, 5)
            .Select(i => ($"Vendor {i:D2}", $"v{i}@test.com")));

        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=2&pageSize=3");
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<GetSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().HaveCount(2);
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Get_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=0&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageSizeExceedsMax_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}?pageNumber=1&pageSize=101");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
