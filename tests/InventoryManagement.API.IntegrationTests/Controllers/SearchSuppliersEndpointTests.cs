using System.Text.Json;
using InventoryManagement.Application.Features.Supplier.Search;
using InventoryManagement.Domain.Entities;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>
/// Real-pipeline integration tests for <c>GET /api/v1/suppliers/search</c>.
/// </summary>
public sealed class SearchSuppliersEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/suppliers";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public SearchSuppliersEndpointTests()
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

    private string SearchUrl(string keyword, int pageNumber = 1, int pageSize = 20) =>
        $"{BaseEndpoint}/search?keyword={Uri.EscapeDataString(keyword)}&pageNumber={pageNumber}&pageSize={pageSize}";

    private async Task SeedSupplierAsync(
        string name,
        string email,
        string? contactPerson = null,
        string? phone = null)
    {
        await _factory.SeedAsync(db =>
        {
            db.Suppliers.Add(new Supplier(
                name:          name,
                email:         Email.Of(email),
                phone:         phone is not null ? PhoneNumber.Of(phone) : null,
                address:       null,
                contactPerson: contactPerson,
                notes:         null,
                createdBy:     TestCurrentUser.FixedUserId,
                timestamp:     DateTime.UtcNow));
            return Task.CompletedTask;
        });
    }

    // ── Matches by field ──────────────────────────────────────────────────────

    [Fact]
    public async Task Search_KeywordMatchesName_ReturnsResult()
    {
        await SeedSupplierAsync("Acme Manufacturing", "acme@mfg.com");

        var response = await _client.GetAsync(SearchUrl("acme"));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(s => s.Name == "Acme Manufacturing");
    }

    [Fact]
    public async Task Search_KeywordMatchesEmail_ReturnsResult()
    {
        await SeedSupplierAsync("Beta Electronics", "beta.electronics@example.com");

        var response = await _client.GetAsync(SearchUrl("beta.electronics"));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(s => s.Name == "Beta Electronics");
    }

    [Fact]
    public async Task Search_KeywordMatchesContactPerson_ReturnsResult()
    {
        await SeedSupplierAsync("Gamma Goods", "gamma@goods.com", contactPerson: "John Smith");

        var response = await _client.GetAsync(SearchUrl("john smith"));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(s => s.Name == "Gamma Goods");
    }

    [Fact]
    public async Task Search_KeywordMatchesPhone_ReturnsResult()
    {
        await SeedSupplierAsync("Delta Dist", "delta@dist.com", phone: "+628123456789");

        var response = await _client.GetAsync(SearchUrl("628123"));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(s => s.Name == "Delta Dist");
    }

    [Fact]
    public async Task Search_IsCaseInsensitive()
    {
        await SeedSupplierAsync("UPPERCASE CORP", "upper@corp.com");

        var response = await _client.GetAsync(SearchUrl("uppercase"));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.Items.Should().ContainSingle(s => s.Name == "UPPERCASE CORP");
    }

    [Fact]
    public async Task Search_NoMatch_Returns200WithEmptyPage()
    {
        await SeedSupplierAsync("Known Supplier", "known@supplier.com");

        var response = await _client.GetAsync(SearchUrl("xyzunknownxyz"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_EmptyDatabase_Returns200WithEmptyPage()
    {
        var response = await _client.GetAsync(SearchUrl("anything"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);
        paged!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_ReturnsPagedResult_WithCorrectPagination()
    {
        for (int i = 1; i <= 5; i++)
            await SeedSupplierAsync($"Supplier {i:D2}", $"supplier{i}@test.com");

        var response = await _client.GetAsync(SearchUrl("supplier", pageNumber: 1, pageSize: 3));
        var paged    = await response.Content.ReadFromJsonAsync<PagedResultDto<SearchSuppliersResponse>>(JsonOptions);

        paged!.TotalCount.Should().Be(5);
        paged.Items.Should().HaveCount(3);
    }

    // ── 422 Unprocessable Entity — validation ─────────────────────────────────

    [Fact]
    public async Task Search_EmptyKeyword_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}/search?keyword=&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_WhitespaceKeyword_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{BaseEndpoint}/search?keyword={Uri.EscapeDataString("   ")}&pageNumber=1&pageSize=20");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync(SearchUrl("acme", pageNumber: 0));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_PageSizeExceedsMax_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync(SearchUrl("acme", pageSize: 101));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
