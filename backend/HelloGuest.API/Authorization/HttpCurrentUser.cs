using HelloGuest.Application.Common.Abstractions;

namespace HelloGuest.API.Authorization;

public sealed class HttpCurrentUser : ICurrentUser
{
    public Guid? UserId { get; private set; }
    public string? Email { get; private set; }
    public bool IsSuperAdmin { get; private set; }
    public Guid? RestaurantId { get; private set; }
    public string? RoleName { get; private set; }
    public IReadOnlyCollection<string> Permissions { get; private set; } = [];
    public IReadOnlyCollection<Guid> AssignedBranchIds { get; private set; } = [];
    public string? IpAddress { get; private set; }

    public void Initialize(
        Guid userId,
        string email,
        bool isSuperAdmin,
        Guid? restaurantId,
        string? roleName,
        IReadOnlyCollection<string> permissions,
        IReadOnlyCollection<Guid> assignedBranchIds,
        string? ipAddress)
    {
        UserId = userId;
        Email = email;
        IsSuperAdmin = isSuperAdmin;
        RestaurantId = restaurantId;
        RoleName = roleName;
        Permissions = permissions;
        AssignedBranchIds = assignedBranchIds;
        IpAddress = ipAddress;
    }

    public void SetIpOnly(string? ipAddress) => IpAddress = ipAddress;
}
