using InventoryManagement.Application.Features.Authentication.Logout;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.UnitTests.Features.Authentication.Commands.Logout;

/// <summary>
/// Unit tests for <see cref="LogoutHandler"/>.
/// The "token not found" path is tested here because it does not require EF
/// Include. The full logout path (revocation, idempotent re-logout) is covered
/// by <c>LogoutEndpointTests</c> integration tests.
/// </summary>
public sealed class LogoutHandlerTests
{
    private readonly IApplicationDbContext     _context  = Substitute.For<IApplicationDbContext>();
    private readonly IDateTime                 _dateTime = Substitute.For<IDateTime>();
    private readonly ILogger<LogoutHandler>    _logger   = Substitute.For<ILogger<LogoutHandler>>();

    private LogoutHandler CreateHandler() =>
        new(_context, _dateTime, _logger);

    private static LogoutCommand ValidCommand() =>
        new("some-refresh-token", "127.0.0.1");

    [Fact]
    public async Task Handle_TokenNotFound_ReturnsSuccess()
    {
        // Arrange — token not in DB; logout should still succeed silently.
        var emptyTokens = DbSetMockHelper.Create(new List<Domain.Entities.RefreshToken>());
        _context.RefreshTokens.Returns(emptyTokens);

        // Act
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert — success (idempotent: desired end-state is already met).
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_TokenNotFound_DoesNotSaveChanges()
    {
        // Arrange
        var emptyTokens = DbSetMockHelper.Create(new List<Domain.Entities.RefreshToken>());
        _context.RefreshTokens.Returns(emptyTokens);

        // Act
        await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        // Assert — no DB write when there is nothing to revoke.
        await _context.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
