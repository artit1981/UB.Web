using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;

namespace UB.Web.Services.UserMenu;

/// <summary>
/// Stores favourite / recent menus per user in the UserMenuPreference table.
/// This is a convenience feature: if the table is missing and cannot be created,
/// the feature switches itself off (empty lists, no-op saves) instead of
/// breaking navigation.
/// </summary>
public sealed class UserMenuPreferenceService : IUserMenuPreferenceService
{
    private const int MaxRecents = 8;

    private static readonly SemaphoreSlim EnsureLock = new(1, 1);
    private static bool _ready;
    private static bool _unavailable;

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ILogger<UserMenuPreferenceService> _logger;

    public UserMenuPreferenceService(IDbContextFactory<UBDbContext> dbFactory, ILogger<UserMenuPreferenceService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<UserMenuPreferences> GetAsync(long userId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || !await EnsureTableAsync(cancellationToken))
            return UserMenuPreferences.Empty;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var rows = await db.Set<UserMenuPreference>().AsNoTracking()
                .Where(x => x.UserId == userId)
                .ToListAsync(cancellationToken);

            var favorites = rows.Where(x => x.Kind == UserMenuPreference.Favorite)
                .OrderBy(x => x.UpdatedTime).Select(x => x.MenuId).ToList();
            var recents = rows.Where(x => x.Kind == UserMenuPreference.Recent)
                .OrderByDescending(x => x.UpdatedTime).Take(MaxRecents).Select(x => x.MenuId).ToList();

            return new UserMenuPreferences(favorites, recents);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not load menu preferences for user {UserId}", userId);
            return UserMenuPreferences.Empty;
        }
    }

    public async Task SetFavoriteAsync(long userId, long menuId, bool isFavorite, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || menuId <= 0 || !await EnsureTableAsync(cancellationToken))
            return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var existing = await db.Set<UserMenuPreference>().FirstOrDefaultAsync(
                x => x.UserId == userId && x.MenuId == menuId && x.Kind == UserMenuPreference.Favorite, cancellationToken);

            if (isFavorite && existing is null)
            {
                db.Set<UserMenuPreference>().Add(new UserMenuPreference
                {
                    UserId = userId, MenuId = menuId, Kind = UserMenuPreference.Favorite, UpdatedTime = DateTime.Now
                });
            }
            else if (!isFavorite && existing is not null)
            {
                db.Set<UserMenuPreference>().Remove(existing);
            }
            else
            {
                return;
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not save favourite menu {MenuId} for user {UserId}", menuId, userId);
        }
    }

    public async Task TouchRecentAsync(long userId, long menuId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || menuId <= 0 || !await EnsureTableAsync(cancellationToken))
            return;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var existing = await db.Set<UserMenuPreference>().FirstOrDefaultAsync(
                x => x.UserId == userId && x.MenuId == menuId && x.Kind == UserMenuPreference.Recent, cancellationToken);

            if (existing is null)
            {
                db.Set<UserMenuPreference>().Add(new UserMenuPreference
                {
                    UserId = userId, MenuId = menuId, Kind = UserMenuPreference.Recent, UpdatedTime = DateTime.Now
                });
            }
            else
            {
                existing.UpdatedTime = DateTime.Now;
            }

            await db.SaveChangesAsync(cancellationToken);

            // keep only the newest MaxRecents rows for this user
            var stale = await db.Set<UserMenuPreference>()
                .Where(x => x.UserId == userId && x.Kind == UserMenuPreference.Recent)
                .OrderByDescending(x => x.UpdatedTime)
                .Skip(MaxRecents)
                .ToListAsync(cancellationToken);

            if (stale.Count > 0)
            {
                db.Set<UserMenuPreference>().RemoveRange(stale);
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not record recent menu {MenuId} for user {UserId}", menuId, userId);
        }
    }

    // Creates the table once per process if it does not exist yet (additive,
    // idempotent, no OPENJSON; works on SQL Server 2012 and MySQL).
    private async Task<bool> EnsureTableAsync(CancellationToken cancellationToken)
    {
        if (_ready) return true;
        if (_unavailable) return false;

        await EnsureLock.WaitAsync(cancellationToken);
        try
        {
            if (_ready) return true;
            if (_unavailable) return false;

            try
            {
                await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
                var isMySql = db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) == true;

                var sql = isMySql
                    ? @"CREATE TABLE IF NOT EXISTS UserMenuPreference (
                            UserID BIGINT NOT NULL, MenuID BIGINT NOT NULL, Kind VARCHAR(1) NOT NULL, UpdatedTime DATETIME NOT NULL,
                            PRIMARY KEY (UserID, MenuID, Kind),
                            INDEX IX_UserMenuPreference_User_Kind (UserID, Kind, UpdatedTime))"
                    : @"IF OBJECT_ID(N'dbo.UserMenuPreference', N'U') IS NULL
                        BEGIN
                            CREATE TABLE dbo.UserMenuPreference (
                                UserID BIGINT NOT NULL, MenuID BIGINT NOT NULL, Kind VARCHAR(1) NOT NULL, UpdatedTime DATETIME NOT NULL,
                                CONSTRAINT PK_UserMenuPreference PRIMARY KEY (UserID, MenuID, Kind));
                            CREATE INDEX IX_UserMenuPreference_User_Kind ON dbo.UserMenuPreference (UserID, Kind, UpdatedTime);
                        END";

                await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
                _ready = true;
                return true;
            }
            catch (Exception ex)
            {
                _unavailable = true;
                _logger.LogWarning(ex,
                    "UserMenuPreference table is missing and could not be created; favourites/recents are disabled. " +
                    "Run Data/Scripts/UserMenuPreference.*.sql and restart the application.");
                return false;
            }
        }
        finally
        {
            EnsureLock.Release();
        }
    }
}
