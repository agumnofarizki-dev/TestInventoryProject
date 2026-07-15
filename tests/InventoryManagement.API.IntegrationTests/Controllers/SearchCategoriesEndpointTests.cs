using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Features.Category.Search;
using InventoryManagement.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>Real-pipeline integration tests for <c>GET /api/v1/categories/search</c>.</summary>
public sealed class SearchCategoriesEndpointTests : IAsyncLifetime
{
    private const string BaseEndpoint = "/api/v1/categories";
    private const string Endpoint     = $"{BaseEndpoint}/search";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public SearchCategoriesEndpointTests()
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

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record PagedResultDto<T>(
        List<T> Items, int TotalCount, int Page, int PageSize,
        int TotalPages, bool HasPreviousPage, bool HasNextPage);

    private async Task SeedCatalogueAsync()
    {
        await _factory.SeedAsync(db =>
        {
            db.Categories.AddRange(
                new Category("Electronics",   "Consumer electronics",  TestCurrentUser.FixedUserId, DateTime.UtcNow),
                new Category("Electrical",    "Electrical supplies",   TestCurrentUser.FixedUserId, DateTime.UtcNow),
                new Category("Furniture",     "Home furniture",        TestCurrentUser.FixedUserId, DateTime.UtcNow),
                new Category("Sports",        null,                    TestCurrentUser.FixedUserId, DateTime.UtcNow));
            return Task.CompletedTask;
        });
    }

    // ── Keyword matching ──────────────────────────────────────────────────────

    [Fact]
    public async Task Search_KeywordMatchesName_ReturnsMatchingCategories()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=elect");
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body!.Items.Should().HaveCount(2, "both 'Electronics' and 'Electrical' contain 'elect'");
    }

    [Fact]
    public async Task Search_KeywordMatchesDescription_ReturnsMatchingCategories()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=furniture");
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);

        body!.Items.Should().HaveCount(1);
        body.Items[0].Name.Should().Be("Furniture");
    }

    [Fact]
    public async Task Search_IsCaseInsensitive()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=ELECTRONICS");
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);

        body!.Items.Should().Contain(i => i.Name == "Electronics");
    }

    [Fact]
    public async Task Search_NoMatchingKeyword_Returns200OkWithEmptyPage()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=zzznomatch");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);
        body!.TotalCount.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_EmptyDatabase_Returns200OkWithEmptyPage()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=any");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);
        body!.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Search_CategoryWithNullDescription_MatchedByNameOnly()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=sport");
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);

        body!.Items.Should().HaveCount(1);
        body.Items[0].Name.Should().Be("Sports");
        body.Items[0].Description.Should().BeNull();
    }

    // ── Pagination ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Search_FirstPage_ReturnsCorrectSubset()
    {
        await SeedCatalogueAsync();

        var response = await _client.GetAsync($"{Endpoint}?keyword=e&pageNumber=1&pageSize=2");
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<SearchCategoriesResponse>>(JsonOptions);

        body!.Items.Should().HaveCount(2);
        body.HasNextPage.Should().BeTrue();
    }

    // ── 422 Validation failures ───────────────────────────────────────────────

    [Fact]
    public async Task Search_EmptyKeyword_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_WhitespaceKeyword_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=   ");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=cat&pageNumber=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Search_PageSizeExceedsMax_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?keyword=cat&pageSize=101");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
