using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Models;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Guests;

public sealed record RegisterGuestRequest(
    string FullName,
    string Phone,
    DateOnly? DateOfBirth,
    short? BirthMonth,
    short? BirthDay,
    string? Email,
    Guid? BranchId,
    string? Preferences,
    string? Notes,
    bool WhatsAppOptIn,
    bool MarketingOptIn,
    bool RecordInitialVisit = true);

public sealed record UpdateGuestRequest(
    string FullName,
    string Phone,
    DateOnly? DateOfBirth,
    short? BirthMonth,
    short? BirthDay,
    string? Email,
    string? Preferences,
    string? Notes,
    bool WhatsAppOptIn,
    bool MarketingOptIn,
    GuestStatus Status);

public sealed record GuestSearchQuery(
    string? Search,
    GuestStatus? Status,
    Guid? BranchId,
    string SortBy = "createdAt",
    bool SortDesc = true,
    int Page = 1,
    int PageSize = 20);

public sealed record GuestSummaryDto(
    Guid Id,
    string GuestCode,
    string FullName,
    string PhoneE164,
    string? Email,
    DateOnly? DateOfBirth,
    short? BirthMonth,
    short? BirthDay,
    bool DobYearKnown,
    bool WhatsAppOptIn,
    bool MarketingOptIn,
    string Status,
    int TotalVisits,
    DateTime? LastVisitAtUtc,
    DateTime CreatedAtUtc);

public sealed record GuestVisitDto(
    Guid Id,
    Guid BranchId,
    string BranchName,
    string VisitSource,
    DateTime VisitedAtUtc,
    string? Notes);

public sealed record GuestRedemptionHistoryDto(
    Guid Id,
    Guid RewardId,
    string RewardTitle,
    string BranchName,
    int RedemptionYear,
    string? BillReference,
    decimal? BillAmount,
    decimal DiscountApplied,
    string Status,
    DateTime RedeemedAtUtc);

public sealed record GuestDetailDto(
    GuestSummaryDto Guest,
    string? ActiveQrPayload,
    string? Preferences,
    string? Notes,
    Guid? RegisteredBranchId,
    string? RegisteredBranchName,
    IReadOnlyList<GuestVisitDto> RecentVisits,
    IReadOnlyList<GuestRedemptionHistoryDto> Redemptions);

public sealed class RegisterGuestValidator : AbstractValidator<RegisterGuestRequest>
{
    public RegisterGuestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).MaximumLength(256);
        RuleFor(x => x.BirthMonth).InclusiveBetween((short)1, (short)12).When(x => x.BirthMonth.HasValue);
        RuleFor(x => x.BirthDay).InclusiveBetween((short)1, (short)31).When(x => x.BirthDay.HasValue);
        RuleFor(x => x.Preferences).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class UpdateGuestValidator : AbstractValidator<UpdateGuestRequest>
{
    public UpdateGuestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email)).MaximumLength(256);
        RuleFor(x => x.BirthMonth).InclusiveBetween((short)1, (short)12).When(x => x.BirthMonth.HasValue);
        RuleFor(x => x.BirthDay).InclusiveBetween((short)1, (short)31).When(x => x.BirthDay.HasValue);
        RuleFor(x => x.Preferences).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed record GuestImportRowError(int RowNumber, string RawPhone, string Reason);

public sealed record GuestImportResultDto(
    int TotalRows,
    int ImportedCount,
    int SkippedDuplicateCount,
    int ErrorCount,
    IReadOnlyList<GuestImportRowError> Errors);

public interface IGuestService
{
    Task<GuestDetailDto> RegisterAsync(RegisterGuestRequest request, CancellationToken ct);
    Task<GuestDetailDto> UpdateAsync(Guid guestId, UpdateGuestRequest request, CancellationToken ct);
    Task<PagedResult<GuestSummaryDto>> SearchAsync(GuestSearchQuery query, CancellationToken ct);
    Task<GuestDetailDto> GetByIdAsync(Guid guestId, CancellationToken ct);
    Task<GuestSummaryDto?> LookupAsync(string term, CancellationToken ct);
    Task<byte[]> ExportCsvAsync(CancellationToken ct);
    Task<GuestImportResultDto> ImportCsvAsync(Stream csvStream, Guid? branchId, CancellationToken ct);
}

public sealed class GuestService : IGuestService
{
    private const string CrockfordAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IPhoneNumberService _phoneService;
    private readonly IQrTokenService _qrTokenService;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public GuestService(
        IAppDbContext db,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IPhoneNumberService phoneService,
        IQrTokenService qrTokenService,
        IDateTimeProvider clock,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _phoneService = phoneService;
        _qrTokenService = qrTokenService;
        _clock = clock;
        _audit = audit;
    }

    public async Task<GuestDetailDto> RegisterAsync(RegisterGuestRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var utcNow = _clock.UtcNow;
        var phoneE164 = _phoneService.NormalizeToE164(request.Phone);

        var restaurant = await _db.Restaurants.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        if (restaurant.RequireDobOnRegistration && !request.DateOfBirth.HasValue && (!request.BirthMonth.HasValue || !request.BirthDay.HasValue))
        {
            throw new DomainException("DOB_REQUIRED", "Date of birth is required by restaurant settings.", 400);
        }

        ValidateBirthdayParts(request.DateOfBirth, request.BirthMonth, request.BirthDay);

        var duplicate = await _db.Guests.AsNoTracking()
            .FirstOrDefaultAsync(g => g.PhoneE164 == phoneE164, ct);
        if (duplicate is not null)
        {
            throw new ConflictException(
                "GUEST_ALREADY_EXISTS",
                $"A guest with mobile number {phoneE164} is already registered ({duplicate.GuestCode}).",
                new { duplicate.Id, duplicate.GuestCode, duplicate.FullName });
        }

        var branchId = await ResolveBranchIdAsync(request.BranchId, ct);
        var guestCode = await GenerateUniqueGuestCodeAsync(ct);

        var guest = new Guest
        {
            RestaurantId = restaurantId,
            RegisteredBranchId = branchId,
            GuestCode = guestCode,
            FullName = request.FullName.Trim(),
            PhoneE164 = phoneE164,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            Preferences = request.Preferences?.Trim(),
            Notes = request.Notes?.Trim(),
            WhatsAppOptIn = request.WhatsAppOptIn,
            MarketingOptIn = request.MarketingOptIn,
            ConsentCapturedAtUtc = (request.WhatsAppOptIn || request.MarketingOptIn) ? utcNow : null,
            ConsentSource = ConsentSource.StaffAssisted,
            PrivacyNoticeVersion = "v1.0",
            Status = GuestStatus.Active
        };
        guest.SetBirthday(request.DateOfBirth, request.BirthMonth, request.BirthDay);

        var qrToken = new GuestQrToken
        {
            RestaurantId = restaurantId,
            Guest = guest,
            TokenVersion = 1,
            Status = QrTokenStatus.Active,
            IssuedAtUtc = utcNow
        };

        _db.Guests.Add(guest);
        _db.GuestQrTokens.Add(qrToken);

        if (request.RecordInitialVisit && branchId.HasValue)
        {
            _db.GuestVisits.Add(new GuestVisit
            {
                RestaurantId = restaurantId,
                BranchId = branchId.Value,
                Guest = guest,
                RecordedByUserId = _currentUser.UserId ?? Guid.Empty,
                VisitSource = VisitSource.Manual,
                VisitedAtUtc = utcNow,
                Notes = "Initial registration check-in"
            });
            guest.TotalVisits = 1;
            guest.LastVisitAtUtc = utcNow;
        }

        _audit.Record("Guest.Registered", nameof(Guest), guest.Id.ToString(), new { guest.GuestCode, BranchId = branchId });
        await _db.SaveChangesAsync(ct);

        return await GetByIdAsync(guest.Id, ct);
    }

    public async Task<GuestDetailDto> UpdateAsync(Guid guestId, UpdateGuestRequest request, CancellationToken ct)
    {
        var guest = await _db.Guests.FirstOrDefaultAsync(g => g.Id == guestId, ct)
            ?? throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");

        var phoneE164 = _phoneService.NormalizeToE164(request.Phone);
        if (!string.Equals(guest.PhoneE164, phoneE164, StringComparison.Ordinal))
        {
            var conflict = await _db.Guests.AnyAsync(g => g.Id != guestId && g.PhoneE164 == phoneE164, ct);
            if (conflict)
            {
                throw new ConflictException("PHONE_IN_USE", $"Another guest already uses {phoneE164}.");
            }
        }

        ValidateBirthdayParts(request.DateOfBirth, request.BirthMonth, request.BirthDay);

        guest.FullName = request.FullName.Trim();
        guest.PhoneE164 = phoneE164;
        guest.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        guest.Preferences = request.Preferences?.Trim();
        guest.Notes = request.Notes?.Trim();
        guest.Status = request.Status;

        if ((request.WhatsAppOptIn && !guest.WhatsAppOptIn) || (request.MarketingOptIn && !guest.MarketingOptIn))
        {
            guest.ConsentCapturedAtUtc = _clock.UtcNow;
        }
        guest.WhatsAppOptIn = request.WhatsAppOptIn;
        guest.MarketingOptIn = request.MarketingOptIn;
        guest.SetBirthday(request.DateOfBirth, request.BirthMonth, request.BirthDay);

        _audit.Record("Guest.Updated", nameof(Guest), guest.Id.ToString());
        await _db.SaveChangesAsync(ct);

        return await GetByIdAsync(guest.Id, ct);
    }

    public async Task<PagedResult<GuestSummaryDto>> SearchAsync(GuestSearchQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = _db.Guests.AsNoTracking();

        if (query.Status.HasValue)
        {
            q = q.Where(g => g.Status == query.Status.Value);
        }

        if (query.BranchId.HasValue)
        {
            q = q.Where(g => g.RegisteredBranchId == query.BranchId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var normalizedPhone = _phoneService.TryNormalizeToE164(term, out var e164) ? e164 : null;
            var upperTerm = term.ToUpperInvariant();
            var lowerTerm = term.ToLowerInvariant();

            q = q.Where(g =>
                g.GuestCode.ToUpper().Contains(upperTerm) ||
                g.PhoneE164.Contains(term) ||
                (normalizedPhone != null && g.PhoneE164 == normalizedPhone) ||
                g.FullName.ToLower().Contains(lowerTerm));
        }

        q = (query.SortBy.ToLowerInvariant(), query.SortDesc) switch
        {
            ("fullname", false) => q.OrderBy(g => g.FullName),
            ("fullname", true) => q.OrderByDescending(g => g.FullName),
            ("totalvisits", false) => q.OrderBy(g => g.TotalVisits),
            ("totalvisits", true) => q.OrderByDescending(g => g.TotalVisits),
            ("lastvisitat", false) => q.OrderBy(g => g.LastVisitAtUtc),
            ("lastvisitat", true) => q.OrderByDescending(g => g.LastVisitAtUtc),
            ("createdat", false) => q.OrderBy(g => g.CreatedAtUtc),
            _ => q.OrderByDescending(g => g.CreatedAtUtc)
        };

        var total = await q.CountAsync(ct);
        var items = await q
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(g => MapSummary(g))
            .ToListAsync(ct);

        return new PagedResult<GuestSummaryDto>(items, total, page, pageSize);
    }

    public async Task<GuestDetailDto> GetByIdAsync(Guid guestId, CancellationToken ct)
    {
        var guest = await _db.Guests.AsNoTracking()
            .Include(g => g.RegisteredBranch)
            .FirstOrDefaultAsync(g => g.Id == guestId, ct)
            ?? throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");

        var activeToken = await _db.GuestQrTokens.AsNoTracking()
            .Where(t => t.GuestId == guestId && t.Status == QrTokenStatus.Active && t.RevokedAtUtc == null)
            .OrderByDescending(t => t.TokenVersion)
            .FirstOrDefaultAsync(ct);

        var visits = await _db.GuestVisits.AsNoTracking()
            .Include(v => v.Branch)
            .Where(v => v.GuestId == guestId)
            .OrderByDescending(v => v.VisitedAtUtc)
            .Take(20)
            .Select(v => new GuestVisitDto(v.Id, v.BranchId, v.Branch.Name, v.VisitSource.ToString(), v.VisitedAtUtc, v.Notes))
            .ToListAsync(ct);

        var redemptions = await _db.BirthdayRedemptions.AsNoTracking()
            .Include(r => r.Reward)
            .Include(r => r.Branch)
            .Where(r => r.GuestId == guestId)
            .OrderByDescending(r => r.RedeemedAtUtc)
            .Take(20)
            .Select(r => new GuestRedemptionHistoryDto(
                r.Id, r.RewardId, r.Reward.Title, r.Branch.Name,
                r.RedemptionYear, r.BillReference, r.BillAmount, r.DiscountApplied,
                r.Status.ToString(), r.RedeemedAtUtc))
            .ToListAsync(ct);

        var qrPayload = activeToken is not null && activeToken.IsUsable(_clock.UtcNow)
            ? _qrTokenService.CreateSignedPayload(activeToken.Id)
            : null;

        return new GuestDetailDto(
            MapSummary(guest),
            qrPayload,
            guest.Preferences,
            guest.Notes,
            guest.RegisteredBranchId,
            guest.RegisteredBranch?.Name,
            visits,
            redemptions);
    }

    public async Task<GuestSummaryDto?> LookupAsync(string term, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;
        var clean = term.Trim();
        var upper = clean.ToUpperInvariant();

        if (_phoneService.TryNormalizeToE164(clean, out var e164))
        {
            var byPhone = await _db.Guests.AsNoTracking().FirstOrDefaultAsync(g => g.PhoneE164 == e164, ct);
            if (byPhone is not null) return MapSummary(byPhone);
        }

        var byCode = await _db.Guests.AsNoTracking().FirstOrDefaultAsync(g => g.GuestCode == upper, ct);
        return byCode is null ? null : MapSummary(byCode);
    }

    public async Task<byte[]> ExportCsvAsync(CancellationToken ct)
    {
        var guests = await _db.Guests.AsNoTracking()
            .OrderBy(g => g.FullName)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("GuestCode,FullName,PhoneE164,Email,BirthMonth,BirthDay,DateOfBirth,WhatsAppOptIn,MarketingOptIn,TotalVisits,LastVisitAtUtc,Status");

        foreach (var g in guests)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(g.GuestCode),
                EscapeCsv(SanitizeFormula(g.FullName)),
                EscapeCsv(g.PhoneE164),
                EscapeCsv(SanitizeFormula(g.Email ?? "")),
                g.BirthMonth?.ToString() ?? "",
                g.BirthDay?.ToString() ?? "",
                g.DateOfBirth?.ToString("yyyy-MM-dd") ?? "",
                g.WhatsAppOptIn ? "true" : "false",
                g.MarketingOptIn ? "true" : "false",
                g.TotalVisits,
                g.LastVisitAtUtc?.ToString("O") ?? "",
                g.Status.ToString()));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task<GuestImportResultDto> ImportCsvAsync(Stream csvStream, Guid? branchId, CancellationToken ct)
    {
        const int maxRows = 1000;
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var resolvedBranchId = await ResolveBranchIdAsync(branchId, ct);
        var utcNow = _clock.UtcNow;

        using var reader = new StreamReader(csvStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var headerLine = await reader.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            throw new DomainException("EMPTY_CSV", "Uploaded CSV file is empty.", 400);
        }

        var existingPhones = (await _db.Guests.IgnoreQueryFilters().AsNoTracking()
            .Where(g => g.RestaurantId == restaurantId && g.DeletedAtUtc == null)
            .Select(g => g.PhoneE164)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var existingCodes = (await _db.Guests.IgnoreQueryFilters().AsNoTracking()
            .Where(g => g.RestaurantId == restaurantId)
            .Select(g => g.GuestCode)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var errors = new List<GuestImportRowError>();
        var imported = 0;
        var skippedDuplicates = 0;
        var totalRows = 0;

        string? line;
        var rowNumber = 1;
        while ((line = await reader.ReadLineAsync(ct)) is not null)
        {
            rowNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            totalRows++;
            if (totalRows > maxRows)
            {
                throw new DomainException("CSV_ROW_LIMIT_EXCEEDED", $"CSV import is limited to {maxRows} rows per upload.", 400);
            }

            var cols = ParseCsvRow(line);
            if (cols.Count < 2)
            {
                errors.Add(new GuestImportRowError(rowNumber, "", "Row must include at least FullName and Phone."));
                continue;
            }

            var fullName = cols[0].Trim();
            var rawPhone = cols[1].Trim();
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 150)
            {
                errors.Add(new GuestImportRowError(rowNumber, rawPhone, "FullName is required (max 150 chars)."));
                continue;
            }

            if (!_phoneService.TryNormalizeToE164(rawPhone, out var phoneE164))
            {
                errors.Add(new GuestImportRowError(rowNumber, rawPhone, "Invalid mobile / WhatsApp number."));
                continue;
            }

            if (!existingPhones.Add(phoneE164))
            {
                skippedDuplicates++;
                continue;
            }

            DateOnly? dob = null;
            if (cols.Count > 2 && !string.IsNullOrWhiteSpace(cols[2]))
            {
                if (!DateOnly.TryParse(cols[2].Trim(), out var parsedDob) || parsedDob > DateOnly.FromDateTime(utcNow.AddDays(1)))
                {
                    existingPhones.Remove(phoneE164);
                    errors.Add(new GuestImportRowError(rowNumber, rawPhone, "Invalid DateOfBirth (expected yyyy-MM-dd)."));
                    continue;
                }
                dob = parsedDob;
            }

            var email = cols.Count > 3 && !string.IsNullOrWhiteSpace(cols[3]) ? cols[3].Trim() : null;
            var preferences = cols.Count > 4 && !string.IsNullOrWhiteSpace(cols[4]) ? cols[4].Trim() : null;
            var whatsAppOptIn = cols.Count > 5 && bool.TryParse(cols[5].Trim(), out var wa) && wa;
            var marketingOptIn = cols.Count > 6 && bool.TryParse(cols[6].Trim(), out var mk) && mk;

            string code;
            do
            {
                code = GenerateGuestCode();
            } while (!existingCodes.Add(code));

            var guest = new Guest
            {
                RestaurantId = restaurantId,
                RegisteredBranchId = resolvedBranchId,
                GuestCode = code,
                FullName = fullName,
                PhoneE164 = phoneE164,
                Email = email,
                Preferences = preferences,
                WhatsAppOptIn = whatsAppOptIn,
                MarketingOptIn = marketingOptIn,
                ConsentCapturedAtUtc = (whatsAppOptIn || marketingOptIn) ? utcNow : null,
                ConsentSource = ConsentSource.Import,
                PrivacyNoticeVersion = "v1.0",
                Status = GuestStatus.Active
            };
            guest.SetBirthday(dob);

            _db.Guests.Add(guest);
            _db.GuestQrTokens.Add(new GuestQrToken
            {
                RestaurantId = restaurantId,
                Guest = guest,
                TokenVersion = 1,
                Status = QrTokenStatus.Active,
                IssuedAtUtc = utcNow
            });

            imported++;
        }

        if (imported > 0)
        {
            _audit.Record("Guest.CsvImported", nameof(Guest), null, new { imported, skippedDuplicates, errors = errors.Count });
            await _db.SaveChangesAsync(ct);
        }

        return new GuestImportResultDto(totalRows, imported, skippedDuplicates, errors.Count, errors);
    }

    private static List<string> ParseCsvRow(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }

        result.Add(current.ToString());
        return result;
    }

    private async Task<Guid?> ResolveBranchIdAsync(Guid? requestedBranchId, CancellationToken ct)
    {
        if (requestedBranchId.HasValue)
        {
            if (!_currentUser.CanAccessBranch(requestedBranchId.Value))
            {
                throw new ForbiddenException("BRANCH_ACCESS_DENIED", "You are not assigned to this branch.");
            }

            var exists = await _db.Branches.AnyAsync(b => b.Id == requestedBranchId.Value && b.IsActive, ct);
            if (!exists)
            {
                throw new NotFoundException("BRANCH_NOT_FOUND", "Selected branch not found.");
            }
            return requestedBranchId.Value;
        }

        if (_currentUser.AssignedBranchIds.Count > 0)
        {
            return _currentUser.AssignedBranchIds.First();
        }

        var defaultBranch = await _db.Branches.AsNoTracking()
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.IsDefault)
            .Select(b => (Guid?)b.Id)
            .FirstOrDefaultAsync(ct);

        return defaultBranch;
    }

    private async Task<string> GenerateUniqueGuestCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = GenerateGuestCode();
            if (!await _db.Guests.IgnoreQueryFilters().AnyAsync(g => g.RestaurantId == _tenantContext.RestaurantId && g.GuestCode == code, ct))
            {
                return code;
            }
        }

        throw new DomainException("GUEST_CODE_GENERATION_FAILED", "Could not generate a unique Guest ID. Please retry.", 500);
    }

    private static string GenerateGuestCode()
    {
        Span<byte> randomBytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(randomBytes);
        Span<char> chars = stackalloc char[8];
        for (var i = 0; i < 8; i++)
        {
            chars[i] = CrockfordAlphabet[randomBytes[i] % CrockfordAlphabet.Length];
        }
        return $"HG-{new string(chars[..4])}-{new string(chars[4..])}";
    }

    private static void ValidateBirthdayParts(DateOnly? dob, short? month, short? day)
    {
        if (dob.HasValue)
        {
            if (dob.Value > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
            {
                throw new DomainException("INVALID_DOB", "Date of birth cannot be in the future.", 400);
            }
            return;
        }

        if (month.HasValue != day.HasValue)
        {
            throw new DomainException("INVALID_BIRTHDAY", "Both birth month and birth day are required.", 400);
        }

        if (month.HasValue && day.HasValue)
        {
            try
            {
                _ = new DateOnly(2024, month.Value, day.Value); // 2024 is leap year so Feb 29 is valid
            }
            catch (ArgumentOutOfRangeException)
            {
                throw new DomainException("INVALID_BIRTHDAY", "Invalid birth month/day combination.", 400);
            }
        }
    }

    private static GuestSummaryDto MapSummary(Guest g) => new(
        g.Id, g.GuestCode, g.FullName, g.PhoneE164, g.Email,
        g.DateOfBirth, g.BirthMonth, g.BirthDay, g.DobYearKnown,
        g.WhatsAppOptIn, g.MarketingOptIn, g.Status.ToString(),
        g.TotalVisits, g.LastVisitAtUtc, g.CreatedAtUtc);

    private static string SanitizeFormula(string value) =>
        value.Length > 0 && (value[0] is '=' or '+' or '-' or '@') ? $"'{value}" : value;

    private static string EscapeCsv(string value) =>
        $"\"{value.Replace("\"", "\"\"")}\"";
}
