using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Category.GetCategories;
using InventoryManagement.Domain.Entities;

namespace InventoryManagement.API.IntegrationTests.Controllers;

/// <summary>Real-pipeline integration tests for <c>GET /api/v1/categories</c>.</summary>
public sealed class GetCategoriesEndpointTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/categories";

    private readonly RealPipelineWebApplicationFactory _factory;
    private readonly HttpClient                        _client;

    public GetCategoriesEndpointTests()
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

    private async Task SeedCategoriesAsync(params string[] names)
    {
        await _factory.SeedAsync(db =>
        {
            foreach (var name in names)
                db.Categories.Add(new Category(name, null, TestCurrentUser.FixedUserId, DateTime.UtcNow));
            return Task.CompletedTask;
        });
    }

    // ── 200 OK ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_EmptyDatabase_Returns200OkWithEmptyPage()
    {
        var response = await _client.GetAsync(Endpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCategoriesResponse>>(JsonOptions);
        body!.TotalCount.Should().Be(0);
        body.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_WithSeededCategories_Returns200OkWithItems()
    {
        await SeedCategoriesAsync("Alpha", "Beta", "Gamma");

        var response = await _client.GetAsync(Endpoint);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCategoriesResponse>>(JsonOptions);
        body!.TotalCount.Should().Be(3);
        body.Items.Should().HaveCount(3);
    }

    [Fact]
    public async Task Get_ItemsAreSortedByNameAscending()
    {
        await SeedCategoriesAsync("Zinc", "Aluminum", "Magnesium");

        var response = await _client.GetAsync(Endpoint);
        var body     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCategoriesResponse>>(JsonOptions);

        body!.Items.Select(i => i.Name)
            .Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Get_PaginationMetadataIsCorrect()
    {
        await SeedCategoriesAsync("A", "B", "C", "D", "E");

        var response = await _client.GetAsync($"{Endpoint}?pageNumber=1&pageSize=3");
        var body     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCategoriesResponse>>(JsonOptions);

        body!.TotalCount.Should().Be(5);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(3);
        body.TotalPages.Should().Be(2);
        body.HasNextPage.Should().BeTrue();
        body.HasPreviousPage.Should().BeFalse();
    }

    [Fact]
    public async Task Get_SecondPage_ReturnsRemainingItems()
    {
        await SeedCategoriesAsync("A", "B", "C", "D", "E");

        var response = await _client.GetAsync($"{Endpoint}?pageNumber=2&pageSize=3");
        var body     = await response.Content
            .ReadFromJsonAsync<PagedResultDto<GetCategoriesResponse>>(JsonOptions);

        body!.Items.Should().HaveCount(2);
        body.HasNextPage.Should().BeFalse();
        body.HasPreviousPage.Should().BeTrue();
    }

    // ── 422 Validation ────────────────────────────────────────────────────────

    [Fact]
    public async Task Get_ZeroPageNumber_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?pageNumber=0");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Get_PageSizeExceedsMax_Returns422UnprocessableEntity()
    {
        var response = await _client.GetAsync($"{Endpoint}?pageSize=101");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
