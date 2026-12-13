using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Entities.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HelloGuest.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.PhoneE164).HasMaxLength(20);
        builder.HasIndex(x => x.NormalizedEmail).IsUnique();
    }
}

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(256);
        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Module).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(256);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.HasKey(x => new { x.RoleId, x.PermissionId });
        builder.HasOne(x => x.Role).WithMany(r => r.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Permission).WithMany(p => p.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
        builder.Property(x => x.RevokedReason).HasMaxLength(128);
        builder.Property(x => x.CreatedByIp).HasMaxLength(64);
        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.FamilyId });
        builder.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256).IsRequired();
        builder.Property(x => x.PhoneE164).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Timezone).HasMaxLength(64).IsRequired();
        builder.Property(x => x.LogoUrl).HasMaxLength(500);
        builder.Property(x => x.AddressLine).HasMaxLength(300);
        builder.Property(x => x.City).HasMaxLength(80);
        builder.Property(x => x.State).HasMaxLength(80);
        builder.Property(x => x.Country).HasMaxLength(80);
        builder.HasIndex(x => x.Slug).IsUnique();
    }
}

public sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PhoneE164).HasMaxLength(20);
        builder.Property(x => x.AddressLine).HasMaxLength(300);
        builder.Property(x => x.City).HasMaxLength(80);
        builder.HasIndex(x => new { x.RestaurantId, x.Code }).IsUnique();
        builder.HasIndex(x => new { x.RestaurantId, x.Id }).IsUnique();
        builder.HasOne(x => x.Restaurant).WithMany(r => r.Branches).HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RestaurantUserConfiguration : IEntityTypeConfiguration<RestaurantUser>
{
    public void Configure(EntityTypeBuilder<RestaurantUser> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AssignedBranchIdsJson).HasMaxLength(2000);
        builder.HasIndex(x => new { x.RestaurantId, x.UserId }).IsUnique();
        builder.HasOne(x => x.Restaurant).WithMany(r => r.Users).HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User).WithMany(u => u.RestaurantMemberships).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class GuestConfiguration : IEntityTypeConfiguration<Guest>
{
    public void Configure(EntityTypeBuilder<Guest> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GuestCode).HasMaxLength(24).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.PhoneE164).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(256);
        builder.Property(x => x.Preferences).HasMaxLength(500);
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.PrivacyNoticeVersion).HasMaxLength(32);

        // Tenant-isolated unique phone (active guests) and unique GuestCode
        builder.HasIndex(x => new { x.RestaurantId, x.PhoneE164 })
            .IsUnique()
            .HasFilter("deleted_at_utc IS NULL");
        builder.HasIndex(x => new { x.RestaurantId, x.GuestCode }).IsUnique();
        builder.HasIndex(x => new { x.RestaurantId, x.Id }).IsUnique();
        builder.HasIndex(x => new { x.RestaurantId, x.BirthMonth, x.BirthDay });
        builder.HasIndex(x => new { x.RestaurantId, x.FullName });

        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.RegisteredBranch).WithMany().HasForeignKey(x => x.RegisteredBranchId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class GuestQrTokenConfiguration : IEntityTypeConfiguration<GuestQrToken>
{
    public void Configure(EntityTypeBuilder<GuestQrToken> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.RestaurantId, x.GuestId, x.Status });
        builder.HasOne(x => x.Guest)
            .WithMany(g => g.QrTokens)
            .HasForeignKey(x => new { x.RestaurantId, x.GuestId })
            .HasPrincipalKey(g => new { g.RestaurantId, g.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class GuestVisitConfiguration : IEntityTypeConfiguration<GuestVisit>
{
    public void Configure(EntityTypeBuilder<GuestVisit> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasIndex(x => new { x.RestaurantId, x.GuestId, x.VisitedAtUtc });
        builder.HasIndex(x => new { x.RestaurantId, x.BranchId, x.VisitedAtUtc });

        builder.HasOne(x => x.Guest)
            .WithMany(g => g.Visits)
            .HasForeignKey(x => new { x.RestaurantId, x.GuestId })
            .HasPrincipalKey(g => new { g.RestaurantId, g.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => new { x.RestaurantId, x.BranchId })
            .HasPrincipalKey(b => new { b.RestaurantId, b.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class BirthdayRewardConfiguration : IEntityTypeConfiguration<BirthdayReward>
{
    public void Configure(EntityTypeBuilder<BirthdayReward> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.DiscountValue).HasPrecision(12, 2);
        builder.Property(x => x.MinBillAmount).HasPrecision(12, 2);
        builder.HasIndex(x => new { x.RestaurantId, x.IsActive });
        builder.HasIndex(x => new { x.RestaurantId, x.Id }).IsUnique();

        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.EligibleBranch).WithMany().HasForeignKey(x => x.EligibleBranchId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class BirthdayRedemptionConfiguration : IEntityTypeConfiguration<BirthdayRedemption>
{
    public void Configure(EntityTypeBuilder<BirthdayRedemption> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BillReference).HasMaxLength(80);
        builder.Property(x => x.BillAmount).HasPrecision(12, 2);
        builder.Property(x => x.DiscountApplied).HasPrecision(12, 2);
        builder.Property(x => x.Notes).HasMaxLength(500);

        // Database-level protection against concurrent single-use annual double-redemption
        builder.HasIndex(x => new { x.RestaurantId, x.GuestId, x.RewardId, x.RedemptionYear })
            .IsUnique()
            .HasFilter("status = 1");

        builder.HasOne(x => x.Guest)
            .WithMany()
            .HasForeignKey(x => new { x.RestaurantId, x.GuestId })
            .HasPrincipalKey(g => new { g.RestaurantId, g.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Reward)
            .WithMany()
            .HasForeignKey(x => new { x.RestaurantId, x.RewardId })
            .HasPrincipalKey(r => new { r.RestaurantId, r.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Branch)
            .WithMany()
            .HasForeignKey(x => new { x.RestaurantId, x.BranchId })
            .HasPrincipalKey(b => new { b.RestaurantId, b.Id })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SubscriptionPlanConfiguration : IEntityTypeConfiguration<SubscriptionPlan>
{
    public void Configure(EntityTypeBuilder<SubscriptionPlan> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.MonthlyPriceInr).HasPrecision(12, 2);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    public void Configure(EntityTypeBuilder<Subscription> builder)
    {
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.RestaurantId, x.Status });
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(64);
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.HasIndex(x => new { x.RestaurantId, x.CreatedAtUtc });
    }
}

public sealed class BirthdayReminderDispatchConfiguration : IEntityTypeConfiguration<BirthdayReminderDispatch>
{
    public void Configure(EntityTypeBuilder<BirthdayReminderDispatch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Channel).HasMaxLength(40).IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.RestaurantId, x.GuestId, x.BirthdayYear });
    }
}

public sealed class StaffFeedbackConfiguration : IEntityTypeConfiguration<StaffFeedback>
{
    public void Configure(EntityTypeBuilder<StaffFeedback> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Comment).HasMaxLength(1000);
        builder.HasIndex(x => new { x.RestaurantId, x.SubmittedAtUtc });
        builder.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class SystemLogConfiguration : IEntityTypeConfiguration<SystemLog>
{
    public void Configure(EntityTypeBuilder<SystemLog> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Level).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.SourceContext).HasMaxLength(256);
        builder.Property(x => x.EventName).HasMaxLength(128);
        builder.Property(x => x.TraceId).HasMaxLength(64);
        builder.Property(x => x.RequestPath).HasMaxLength(512);
        builder.HasIndex(x => x.TimestampUtc);
        builder.HasIndex(x => new { x.Level, x.TimestampUtc });
        builder.HasIndex(x => new { x.RestaurantId, x.TimestampUtc });
    }
}
