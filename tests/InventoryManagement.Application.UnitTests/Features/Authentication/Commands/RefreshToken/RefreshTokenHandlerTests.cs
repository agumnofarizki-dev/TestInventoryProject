using InventoryManagement.Application.Common.Authentication;
using InventoryManagement.Application.Features.Authentication.RefreshToken;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.RefreshToken;

/// <summary>
/// Unit tests for <see cref="RefreshTokenHandler"/>.
///
/// Paths that require EF Core Include (revoked / expired / valid token) are
/// covered by <c>RefreshTokenEndpointTests</c> integration tests which use the
/// real InMemory EF Core pipeline. This class tests the early-exit paths that
/// never reach the Include query.
/// </summary>
public sealed class RefreshTokenHandlerTests
{
    private readonly IApplicationDbContext       _context      = Substitute.For<IApplicationDbContext>();
    private readonly ITokenService               _tokenService = Substitute.For<ITokenService>();
    private readonly IIdentityService            _identity     = Substitute.For<IIdentityService>();
    private readonly IDateTime                   _dateTime     = Substitute.For<IDateTime>();
    private readonly ILogger<RefreshTokenHandler> _logger = Substitute.For<ILogger<RefreshTokenHandler>>();

    private RefreshTokenHandler CreateHandler() =>
        new(_context, _tokenService, _identity, _dateTime, _logger);

    private static RefreshTokenCommand ValidCommand() =>
        new("some-refresh-token", "127.0.0.1", "TestAgent");

    [Fact]
    public async Task Handle_TokenNotFound_ReturnsInvalidRefreshToken()
    {
        // Arrange — empty RefreshTokens DbSet so the token lookup returns null.
        var emptyTokens = DbSetMockHelper.Create(new List<Domain.Entities.RefreshToken>());
        _context.RefreshTokens.Returns(emptyTokens);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Auth.InvalidRefreshToken");
    }

    [Fact]
    public async Task Handle_TokenNotFound_DoesNotSaveChanges()
    {
        // Arrange
        var emptyTokens = DbSetMockHelper.Create(new List<Domain.Entities.RefreshToken>());
        _context.RefreshTokens.Returns(emptyTokens);

        // Act
        await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert — no DB write should occur for an unknown token.
        await _context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
