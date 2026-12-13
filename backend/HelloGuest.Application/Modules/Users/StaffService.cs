using System.Text.Json;
using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Users;

public sealed record StaffMemberDto(
    Guid RestaurantUserId,
    Guid UserId,
    string FullName,
    string Email,
    string? PhoneE164,
    string RoleName,
    IReadOnlyCollection<Guid> AssignedBranchIds,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateStaffRequest(
    string FullName,
    string Email,
    string? Phone,
    string Password,
    string RoleName,
    IReadOnlyCollection<Guid>? AssignedBranchIds);

public sealed record UpdateStaffRequest(
    string RoleName,
    IReadOnlyCollection<Guid>? AssignedBranchIds,
    bool IsActive);

public sealed class CreateStaffValidator : AbstractValidator<CreateStaffRequest>
{
    public CreateStaffValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(x => x.RoleName).NotEmpty();
    }
}

public interface IStaffService
{
    Task<IReadOnlyList<StaffMemberDto>> ListAsync(CancellationToken ct);
    Task<StaffMemberDto> CreateAsync(CreateStaffRequest request, CancellationToken ct);
    Task<StaffMemberDto> UpdateAsync(Guid restaurantUserId, UpdateStaffRequest request, CancellationToken ct);
}

public sealed class StaffService : IStaffService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly IPhoneNumberService _phoneService;
    private readonly IAuditService _audit;

    public StaffService(
        IAppDbContext db,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IPasswordHasherService passwordHasher,
        IPhoneNumberService phoneService,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _phoneService = phoneService;
        _audit = audit;
    }

    public async Task<IReadOnlyList<StaffMemberDto>> ListAsync(CancellationToken ct)
    {
        var items = await _db.RestaurantUsers.AsNoTracking()
            .Include(ru => ru.User)
            .Include(ru => ru.Role)
            .OrderBy(ru => ru.User.FullName)
            .ToListAsync(ct);

        return items.Select(Map).ToList();
    }

    public async Task<StaffMemberDto> CreateAsync(CreateStaffRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var role = await ResolveAssignableRoleAsync(request.RoleName, ct);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

        if (user is null)
        {
            user = new User
            {
                Email = request.Email.Trim(),
                NormalizedEmail = normalizedEmail,
                FullName = request.FullName.Trim(),
                PhoneE164 = string.IsNullOrWhiteSpace(request.Phone) ? null : _phoneService.NormalizeToE164(request.Phone),
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                IsActive = true
            };
            _db.Users.Add(user);
        }
        else if (await _db.RestaurantUsers.AnyAsync(ru => ru.UserId == user.Id, ct))
        {
            throw new ConflictException("STAFF_ALREADY_EXISTS", "This user is already a member of this restaurant.");
        }

        await ValidateBranchesBelongToTenantAsync(request.AssignedBranchIds, ct);

        var membership = new RestaurantUser
        {
            RestaurantId = restaurantId,
            User = user,
            Role = role,
            AssignedBranchIdsJson = SerializeBranches(request.AssignedBranchIds),
            IsActive = true
        };
        _db.RestaurantUsers.Add(membership);

        _audit.Record("Staff.Added", nameof(RestaurantUser), membership.Id.ToString(), new { user.Email, Role = role.Name });
        await _db.SaveChangesAsync(ct);

        return Map(membership);
    }

    public async Task<StaffMemberDto> UpdateAsync(Guid restaurantUserId, UpdateStaffRequest request, CancellationToken ct)
    {
        var membership = await _db.RestaurantUsers
            .Include(ru => ru.User)
            .Include(ru => ru.Role)
            .FirstOrDefaultAsync(ru => ru.Id == restaurantUserId, ct)
            ?? throw new NotFoundException("STAFF_NOT_FOUND", "Staff member not found.");

        if (membership.UserId == _currentUser.UserId && !request.IsActive)
        {
            throw new DomainException("CANNOT_DISABLE_SELF", "You cannot deactivate your own account.", 400);
        }

        if (membership.Role.Name == RoleNames.RestaurantOwner && _currentUser.RoleName != RoleNames.RestaurantOwner)
        {
            throw new ForbiddenException("OWNER_PROTECTED", "Only a Restaurant Owner can modify an Owner account.");
        }

        var role = await ResolveAssignableRoleAsync(request.RoleName, ct);
        await ValidateBranchesBelongToTenantAsync(request.AssignedBranchIds, ct);

        membership.Role = role;
        membership.RoleId = role.Id;
        membership.AssignedBranchIdsJson = SerializeBranches(request.AssignedBranchIds);
        membership.IsActive = request.IsActive;

        _audit.Record("Staff.Updated", nameof(RestaurantUser), membership.Id.ToString(), new { Role = role.Name, membership.IsActive });
        await _db.SaveChangesAsync(ct);

        return Map(membership);
    }

    private async Task<Role> ResolveAssignableRoleAsync(string roleName, CancellationToken ct)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == roleName && r.Scope == RoleScope.Restaurant, ct)
            ?? throw new DomainException("INVALID_ROLE", $"Role '{roleName}' is invalid for restaurant staff.", 400);

        if (role.Name == RoleNames.RestaurantOwner && _currentUser.RoleName != RoleNames.RestaurantOwner && !_currentUser.IsSuperAdmin)
        {
            throw new ForbiddenException("ROLE_ESCALATION_DENIED", "Only a Restaurant Owner can assign the RestaurantOwner role.");
        }

        return role;
    }

    private async Task ValidateBranchesBelongToTenantAsync(IReadOnlyCollection<Guid>? branchIds, CancellationToken ct)
    {
        if (branchIds is null || branchIds.Count == 0) return;
        var count = await _db.Branches.CountAsync(b => branchIds.Contains(b.Id) && b.IsActive, ct);
        if (count != branchIds.Distinct().Count())
        {
            throw new DomainException("INVALID_BRANCH", "One or more selected branches are invalid or inactive.", 400);
        }
    }

    private static string? SerializeBranches(IReadOnlyCollection<Guid>? branchIds) =>
        branchIds is null || branchIds.Count == 0 ? null : JsonSerializer.Serialize(branchIds.Distinct().ToArray());

    private static StaffMemberDto Map(RestaurantUser ru)
    {
        var branchIds = string.IsNullOrWhiteSpace(ru.AssignedBranchIdsJson)
            ? []
            : JsonSerializer.Deserialize<Guid[]>(ru.AssignedBranchIdsJson) ?? [];

        return new StaffMemberDto(
            ru.Id,
            ru.UserId,
            ru.User.FullName,
            ru.User.Email,
            ru.User.PhoneE164,
            ru.Role.Name,
            branchIds,
            ru.IsActive,
            ru.CreatedAtUtc);
    }
}
