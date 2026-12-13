using FluentValidation;

namespace HelloGuest.Application.Modules.Auth;

public sealed record LoginRequest(string Email, string Password, Guid? RestaurantId = null);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SwitchRestaurantRequest(Guid RestaurantId);

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string FullName,
    bool IsSuperAdmin,
    Guid? ActiveRestaurantId,
    string? ActiveRestaurantName,
    string? ActiveRestaurantLogoUrl,
    string? Timezone,
    string? RoleName,
    IReadOnlyCollection<string> Permissions,
    IReadOnlyCollection<Guid> AssignedBranchIds,
    IReadOnlyList<UserRestaurantDto> Restaurants,
    IReadOnlyList<BranchOptionDto> Branches);

public sealed record UserRestaurantDto(Guid Id, string Name, string Slug, string RoleName);

public sealed record BranchOptionDto(Guid Id, string Name, string Code, bool IsDefault);

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    AuthUserDto User);

public sealed record AuthSessionResult(
    AuthTokenResponse Response,
    string RefreshTokenRaw,
    DateTime RefreshTokenExpiresAtUtc);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).MaximumLength(128);
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
    }
}
