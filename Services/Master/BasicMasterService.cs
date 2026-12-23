using UB.Web.Services.Tenancy;
using System.Collections.Concurrent;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Master;

namespace UB.Web.Services.Master;

/// <summary>
/// Web equivalent of the legacy MasterDAO.
/// Table names are resolved only from BasicMasterCatalog; values remain parameterized.
/// </summary>
public sealed class BasicMasterService : IBasicMasterService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    public BasicMasterService(IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<BasicMasterItem>> GetListAsync(
        string masterKey,
        bool onlyActive = false,
        CancellationToken cancellationToken = default)
    {
        var definition = GetDefinition(masterKey);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT MasterID AS ID, CodeThai, CodeEng, Remark, IsInActive, ModifiedTime FROM {await QuotedTableAsync(db, definition, cancellationToken)} WHERE IsDelete = 0" +
                              (onlyActive ? " AND IsInActive = 0" : "") +
                              " ORDER BY CodeThai";
        command.TenantScope(db);

        var result = new List<BasicMasterItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new BasicMasterItem
            {
                Id = GetInt64(reader, "ID"),
                CodeThai = GetString(reader, "CodeThai"),
                CodeEng = GetString(reader, "CodeEng"),
                Remark = GetString(reader, "Remark"),
                IsInactive = GetBoolean(reader, "IsInActive"),
                ModifiedTime = GetNullableDateTime(reader, "ModifiedTime")
            });
        }

        return result;
    }

    public async Task<(IReadOnlyList<BasicMasterItem> Items, int TotalCount)> GetPageAsync(
        string masterKey,
        string? searchText,
        int page,
        int pageSize,
        bool onlyActive = false,
        CancellationToken cancellationToken = default)
    {
        var definition = GetDefinition(masterKey);
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        var keyword = searchText?.Trim() ?? string.Empty;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        var table = await QuotedTableAsync(db, definition, cancellationToken);
        var where = " WHERE IsDelete = 0" + (onlyActive ? " AND IsInActive = 0" : "");
        if (!string.IsNullOrWhiteSpace(keyword))
            where += " AND (CodeThai LIKE @search OR CodeEng LIKE @search OR Remark LIKE @search)";

        int totalCount;
        await using (var countCommand = connection.CreateCommand())
        {
            countCommand.CommandText = $"SELECT COUNT(1) FROM {table}{where}";
            countCommand.TenantScope(db);
            if (!string.IsNullOrWhiteSpace(keyword)) AddParameter(countCommand, "@search", $"%{keyword}%");
            totalCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken) ?? 0);
        }

        var offset = (page - 1) * pageSize;
        await using var command = connection.CreateCommand();
        if (db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) == true)
        {
            command.CommandText = $"SELECT MasterID AS ID, CodeThai, CodeEng, Remark, IsInActive, ModifiedTime FROM {table}{where} ORDER BY CodeThai, MasterID LIMIT @pageSize OFFSET @offset";
            command.TenantScope(db);
        }
        else
        {
            command.CommandText = $"SELECT MasterID AS ID, CodeThai, CodeEng, Remark, IsInActive, ModifiedTime FROM {table}{where} ORDER BY CodeThai, MasterID OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY";
            command.TenantScope(db);
        }
        if (!string.IsNullOrWhiteSpace(keyword)) AddParameter(command, "@search", $"%{keyword}%");
        AddParameter(command, "@offset", offset);
        AddParameter(command, "@pageSize", pageSize);

        var result = new List<BasicMasterItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new BasicMasterItem
            {
                Id = GetInt64(reader, "ID"),
                CodeThai = GetString(reader, "CodeThai"),
                CodeEng = GetString(reader, "CodeEng"),
                Remark = GetString(reader, "Remark"),
                IsInactive = GetBoolean(reader, "IsInActive"),
                ModifiedTime = GetNullableDateTime(reader, "ModifiedTime")
            });
        }

        return (result, totalCount);
    }

    public async Task<BasicMasterItem?> GetByIdAsync(
        string masterKey,
        long id,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            return null;

        var definition = GetDefinition(masterKey);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT MasterID AS ID, CodeThai, CodeEng, Remark, IsInActive, CreateBy, CreateTime, ModifiedBy, ModifiedTime FROM {await QuotedTableAsync(db, definition, cancellationToken)} WHERE MasterID = @id AND IsDelete = 0";
        command.TenantScope(db);
        AddParameter(command, "@id", id);

        BasicMasterItem item;

        // The DbDataReader must be fully disposed before using EF Core on the
        // same connection. SQL Server does not allow another command while
        // the reader is still open unless MARS is enabled. The legacy DAO
        // does not require MARS, so keep the read and user lookup sequential.
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
                return null;

            item = new BasicMasterItem
            {
                Id = GetInt64(reader, "ID"),
                CodeThai = GetString(reader, "CodeThai"),
                CodeEng = GetString(reader, "CodeEng"),
                Remark = GetString(reader, "Remark"),
                IsInactive = GetBoolean(reader, "IsInActive"),
                CreateBy = GetNullableInt64(reader, "CreateBy"),
                CreateTime = GetNullableDateTime(reader, "CreateTime"),
                ModifiedBy = GetNullableInt64(reader, "ModifiedBy"),
                ModifiedTime = GetNullableDateTime(reader, "ModifiedTime")
            };
        }

        // Match legacy MasterDAO.InitailData: resolve CreateBy/ModifiedBy
        // to Admin_User.UserName. If both IDs are the same, use the creator
        // name for ModifiedBy as well.
        var userIds = new[] { item.CreateBy, item.ModifiedBy }
            .Where(x => x.HasValue && x.Value > 0)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        if (userIds.Count > 0)
        {
            // Match the legacy UserDAO.GetDataTable() lookup: use Admin_User
            // directly and resolve each audit user by UserID. This avoids EF
            // translation issues on SQL Server 2012 and guarantees that the
            // displayed value comes from Admin_User.UserName.
            foreach (var userId in userIds)
            {
                await using var userCommand = connection.CreateCommand();
                userCommand.CommandText =
                    "SELECT Admin_User.UserID AS ID, Admin_User.UserName " +
                    "FROM Admin_User " +
                    "WHERE Admin_User.IsDelete = 0 AND Admin_User.UserID = @userId";
                userCommand.TenantScope(db);
                AddParameter(userCommand, "@userId", userId);

                await using var userReader = await userCommand.ExecuteReaderAsync(cancellationToken);
                if (await userReader.ReadAsync(cancellationToken))
                {
                    var userName = userReader["UserName"] == DBNull.Value
                        ? string.Empty
                        : Convert.ToString(userReader["UserName"]) ?? string.Empty;

                    if (item.CreateBy.HasValue && item.CreateBy.Value == userId)
                    {
                        item.CreateByUserName = userName;
                    }

                    if (item.ModifiedBy.HasValue && item.ModifiedBy.Value == userId)
                    {
                        item.ModifiedByUserName = userName;
                    }
                }
            }

            // Preserve the audit ID only as a diagnostic fallback when the
            // legacy Admin_User record no longer exists. A valid UserName is
            // always preferred.
            if (item.CreateBy.HasValue && string.IsNullOrWhiteSpace(item.CreateByUserName))
            {
                item.CreateByUserName = item.CreateBy.Value.ToString();
            }

            if (item.ModifiedBy.HasValue && string.IsNullOrWhiteSpace(item.ModifiedByUserName))
            {
                item.ModifiedByUserName = item.ModifiedBy.Value.ToString();
            }
        }

        return item;
    }

    public async Task<bool> ExistsCodeThaiAsync(
        string masterKey,
        string codeThai,
        long excludeId = 0,
        CancellationToken cancellationToken = default)
    {
        var definition = GetDefinition(masterKey);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(1) FROM {await QuotedTableAsync(db, definition, cancellationToken)} WHERE CodeThai = @codeThai AND IsDelete = 0" +
                              (excludeId > 0 ? " AND MasterID <> @excludeId" : "");
        command.TenantScope(db);
        AddParameter(command, "@codeThai", codeThai.Trim());
        if (excludeId > 0)
            AddParameter(command, "@excludeId", excludeId);

        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(value ?? 0) > 0;
    }

    public async Task<long> SaveAsync(
        string masterKey,
        BasicMasterItem item,
        bool isNew,
        long userId,
        CancellationToken cancellationToken = default)
    {
        var definition = GetDefinition(masterKey);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        var table = await QuotedTableAsync(db, definition, cancellationToken);
        var now = DateTime.Now;

        if (isNew)
        {
            // Same strategy used by the existing Company/legacy GenNewID conversion:
            // SELECT MAX(MasterID) + 1.
            command.CommandText = $"SELECT COALESCE(MAX(MasterID), 0) + 1 FROM {table}";
            command.TenantScope(db);
            item.Id = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
            await command.DisposeAsync();

            await using var insert = connection.CreateCommand();
            insert.CommandText = $"INSERT INTO {table} (MasterID, CodeThai, CodeEng, Remark, CreateBy, CreateTime, IsInActive, IsDelete) VALUES (@id, @codeThai, @codeEng, @remark, @createBy, @createTime, @isInactive, 0)";
            insert.TenantScope(db);
            AddParameter(insert, "@id", item.Id);
            AddParameter(insert, "@codeThai", item.CodeThai.Trim());
            AddParameter(insert, "@codeEng", item.CodeEng.Trim());
            // Legacy MasterControl truncates Remark to 100 characters
            // before MasterDAO.SaveData for the standard master screens.
            AddParameter(insert, "@remark", TrimLegacyRemark(item.Remark));
            AddParameter(insert, "@createBy", userId);
            AddParameter(insert, "@createTime", now);
            AddParameter(insert, "@isInactive", false);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            if (item.Id <= 0)
                throw new ArgumentException("Master ID is required for edit.", nameof(item));

            command.CommandText = $"UPDATE {table} SET CodeThai = @codeThai, CodeEng = @codeEng, Remark = @remark, ModifiedBy = @modifiedBy, ModifiedTime = @modifiedTime, IsInActive = @isInactive WHERE MasterID = @id AND IsDelete = 0";
            command.TenantScope(db);
            AddParameter(command, "@codeThai", item.CodeThai.Trim());
            AddParameter(command, "@codeEng", item.CodeEng.Trim());
            // Keep the same effective limit as the legacy generic Master form.
            AddParameter(command, "@remark", TrimLegacyRemark(item.Remark));
            AddParameter(command, "@modifiedBy", userId);
            AddParameter(command, "@modifiedTime", now);
            AddParameter(command, "@isInactive", item.IsInactive);
            AddParameter(command, "@id", item.Id);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return item.Id;
    }

    public async Task DeleteAsync(
        string masterKey,
        long id,
        long userId,
        CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            return;

        var definition = GetDefinition(masterKey);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE {await QuotedTableAsync(db, definition, cancellationToken)} SET IsDelete = 1, ModifiedBy = @modifiedBy, ModifiedTime = @modifiedTime WHERE MasterID = @id AND IsDelete = 0";
        command.TenantScope(db);
        AddParameter(command, "@modifiedBy", userId);
        AddParameter(command, "@modifiedTime", DateTime.Now);
        AddParameter(command, "@id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string TrimLegacyRemark(string? value)
    {
        var remark = value?.Trim() ?? string.Empty;
        return remark.Length <= 100 ? remark : remark[..100];
    }

    private static readonly ConcurrentDictionary<long, string> ResolvedTables = new();
    private static readonly Regex SafeTableName = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

    // Catalog entries with a MenuId take their table name from Menu.TableName
    // (exactly like the legacy GetMasterTableName); the rest use the fixed name.
    private static async Task<string> QuotedTableAsync(UBDbContext db, BasicMasterDefinition definition, CancellationToken cancellationToken)
    {
        var table = definition.TableName;

        if (definition.MenuId is long menuId)
        {
            if (!ResolvedTables.TryGetValue(menuId, out var resolved))
            {
                resolved = (await db.Set<Menu>().AsNoTracking()
                    .Where(x => x.MenuId == menuId)
                    .Select(x => x.TableName)
                    .FirstOrDefaultAsync(cancellationToken))?.Trim();

                if (string.IsNullOrEmpty(resolved) || !SafeTableName.IsMatch(resolved))
                    throw new InvalidOperationException($"ไม่พบชื่อตารางของเมนู MenuID {menuId} ในตาราง Menu (คอลัมน์ TableName)");

                ResolvedTables[menuId] = resolved;
            }

            table = resolved;
        }

        return QuoteIdentifier(db, table);
    }

    private static BasicMasterDefinition GetDefinition(string key)
    {
        if (!BasicMasterCatalog.TryGet(key, out var definition))
            throw new ArgumentException($"Unsupported basic master: {key}", nameof(key));

        return definition;
    }

    private static string QuoteIdentifier(UBDbContext db, string identifier)
    {
        if (db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) == true)
            return $"`{identifier.Replace("`", "``")}`";

        return $"[{identifier.Replace("]", "]]" )}]";
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static string GetString(IDataRecord record, string name) =>
        record[name] == DBNull.Value ? string.Empty : Convert.ToString(record[name]) ?? string.Empty;

    private static long GetInt64(IDataRecord record, string name) =>
        record[name] == DBNull.Value ? 0 : Convert.ToInt64(record[name]);

    private static long? GetNullableInt64(IDataRecord record, string name) =>
        record[name] == DBNull.Value ? null : Convert.ToInt64(record[name]);

    private static bool GetBoolean(IDataRecord record, string name)
    {
        if (record[name] == DBNull.Value)
            return false;

        var value = record[name];
        if (value is bool boolean)
            return boolean;

        return Convert.ToInt32(value) != 0;
    }

    private static DateTime? GetNullableDateTime(IDataRecord record, string name) =>
        record[name] == DBNull.Value ? null : Convert.ToDateTime(record[name]);
}
