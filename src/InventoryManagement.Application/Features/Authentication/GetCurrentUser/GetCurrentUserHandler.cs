using InventoryManagement.Application.Common;
using InventoryManagement.Application.Features.Authentication.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Authentication.GetCurrentUser;

public sealed class GetCurrentUserHandler
    : IQueryHandler<GetCurrentUserQuery, GetCurrentUserResponse>
{
    private readonly ICurrentUser          _currentUser;
    private readonly IApplicationDbContext _context;

    public GetCurrentUserHandler(
        ICurrentUser          currentUser,
        IApplicationDbContext context)
    {
        _currentUser = currentUser;
        _context     = context;
    }

    public async Task<Result<GetCurrentUserResponse>> Handle(
        GetCurrentUserQuery query,
        CancellationToken   cancellationToken)
    {
        // UserId is non-null here: IAuthorizedRequest + AuthorizationBehavior guarantee
        // that IsAuthenticated is true before the handler is reached.
        var userId = _currentUser.UserId!.Value;

        var user = await _context.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
            return AuthErrors.InvalidCredentials;

        return new GetCurrentUserResponse(
            UserId:   user.Id,
            UserName: user.UserName  ?? string.Empty,
            FullName: user.FullName,
            Email:    user.Email     ?? string.Empty,
            Roles:    _currentUser.Roles);
    }
}
