namespace UB.Web.Services.UserMenu;

public sealed record UserMenuPreferences(IReadOnlyList<long> Favorites, IReadOnlyList<long> Recents)
{
    public static UserMenuPreferences Empty { get; } = new(Array.Empty<long>(), Array.Empty<long>());
}

public interface IUserMenuPreferenceService
{
    /// <summary>Favourites (oldest first, as added) and recents (newest first).</summary>
    Task<UserMenuPreferences> GetAsync(long userId, CancellationToken cancellationToken = default);

    Task SetFavoriteAsync(long userId, long menuId, bool isFavorite, CancellationToken cancellationToken = default);

    /// <summary>Records that the menu was just opened and keeps only the newest few.</summary>
    Task TouchRecentAsync(long userId, long menuId, CancellationToken cancellationToken = default);
}
