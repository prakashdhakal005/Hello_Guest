namespace HelloGuest.Application.Common.Abstractions;

public interface ILogoStorageService
{
    Task<string> SaveRestaurantLogoAsync(
        Guid restaurantId,
        Stream fileStream,
        string originalFileName,
        CancellationToken ct);

    Task<(Stream Stream, string ContentType)?> OpenLogoAsync(
        Guid restaurantId,
        string fileName,
        CancellationToken ct);
}
