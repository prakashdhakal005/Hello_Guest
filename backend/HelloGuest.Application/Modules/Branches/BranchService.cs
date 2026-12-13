using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Branches;

public sealed record BranchDto(
    Guid Id,
    string Name,
    string Code,
    string? PhoneE164,
    string? AddressLine,
    string? City,
    bool IsDefault,
    bool IsActive);

public sealed record SaveBranchRequest(
    string Name,
    string Code,
    string? Phone,
    string? AddressLine,
    string? City,
    bool IsDefault,
    bool IsActive = true);

public sealed class SaveBranchValidator : AbstractValidator<SaveBranchRequest>
{
    public SaveBranchValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32).Matches("^[A-Za-z0-9_-]+$");
    }
}

public interface IBranchService
{
    Task<IReadOnlyList<BranchDto>> ListAsync(CancellationToken ct);
    Task<BranchDto> CreateAsync(SaveBranchRequest request, CancellationToken ct);
    Task<BranchDto> UpdateAsync(Guid branchId, SaveBranchRequest request, CancellationToken ct);
}

public sealed class BranchService : IBranchService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IPhoneNumberService _phoneService;
    private readonly IAuditService _audit;

    public BranchService(
        IAppDbContext db,
        ITenantContext tenantContext,
        IPhoneNumberService phoneService,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _phoneService = phoneService;
        _audit = audit;
    }

    public async Task<IReadOnlyList<BranchDto>> ListAsync(CancellationToken ct) =>
        await _db.Branches.AsNoTracking()
            .OrderByDescending(b => b.IsDefault)
            .ThenBy(b => b.Name)
            .Select(b => new BranchDto(b.Id, b.Name, b.Code, b.PhoneE164, b.AddressLine, b.City, b.IsDefault, b.IsActive))
            .ToListAsync(ct);

    public async Task<BranchDto> CreateAsync(SaveBranchRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var code = request.Code.Trim().ToUpperInvariant();

        if (await _db.Branches.AnyAsync(b => b.Code == code, ct))
        {
            throw new ConflictException("BRANCH_CODE_EXISTS", $"Branch code '{code}' already exists.");
        }

        if (request.IsDefault)
        {
            var existingDefaults = await _db.Branches.Where(b => b.IsDefault).ToListAsync(ct);
            foreach (var b in existingDefaults) b.IsDefault = false;
        }

        var branch = new Branch
        {
            RestaurantId = restaurantId,
            Name = request.Name.Trim(),
            Code = code,
            PhoneE164 = string.IsNullOrWhiteSpace(request.Phone) ? null : _phoneService.NormalizeToE164(request.Phone),
            AddressLine = request.AddressLine?.Trim(),
            City = request.City?.Trim(),
            IsDefault = request.IsDefault,
            IsActive = request.IsActive
        };

        _db.Branches.Add(branch);
        _audit.Record("Branch.Created", nameof(Branch), branch.Id.ToString(), new { branch.Code, branch.Name });
        await _db.SaveChangesAsync(ct);

        return new BranchDto(branch.Id, branch.Name, branch.Code, branch.PhoneE164, branch.AddressLine, branch.City, branch.IsDefault, branch.IsActive);
    }

    public async Task<BranchDto> UpdateAsync(Guid branchId, SaveBranchRequest request, CancellationToken ct)
    {
        var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == branchId, ct)
            ?? throw new NotFoundException("BRANCH_NOT_FOUND", "Branch not found.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Branches.AnyAsync(b => b.Id != branchId && b.Code == code, ct))
        {
            throw new ConflictException("BRANCH_CODE_EXISTS", $"Branch code '{code}' already exists.");
        }

        if (branch.IsDefault && !request.IsActive)
        {
            throw new DomainException("DEFAULT_BRANCH_DEACTIVATE", "Cannot deactivate the default branch.", 400);
        }

        if (request.IsDefault && !branch.IsDefault)
        {
            var existingDefaults = await _db.Branches.Where(b => b.IsDefault && b.Id != branchId).ToListAsync(ct);
            foreach (var b in existingDefaults) b.IsDefault = false;
        }

        branch.Name = request.Name.Trim();
        branch.Code = code;
        branch.PhoneE164 = string.IsNullOrWhiteSpace(request.Phone) ? null : _phoneService.NormalizeToE164(request.Phone);
        branch.AddressLine = request.AddressLine?.Trim();
        branch.City = request.City?.Trim();
        branch.IsDefault = request.IsDefault;
        branch.IsActive = request.IsActive;

        _audit.Record("Branch.Updated", nameof(Branch), branch.Id.ToString());
        await _db.SaveChangesAsync(ct);

        return new BranchDto(branch.Id, branch.Name, branch.Code, branch.PhoneE164, branch.AddressLine, branch.City, branch.IsDefault, branch.IsActive);
    }
}
