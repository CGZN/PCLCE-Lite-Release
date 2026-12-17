using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using PCL.Core.IO.Storage.Cache.Model;

namespace PCL.Core.IO.Storage.Cache;

public class SqliteCacheStorage(string dbPath) : IDisposable
{
    private readonly string _connectionString = $"Data Source={dbPath};Pooling=True";
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private bool _disposed;

    private async Task<SqliteConnection> _CreateConnectionAsync()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(SqliteCacheStorage));
        }

        var conn = new SqliteConnection(_connectionString);

        // NOTE: WAL mode is managed in SchemaManager, so we don't set it here.
        // but new connection may need re-enable some session-level pragmas
        // but we don't have any for now, so we just return the connection.
        await conn.OpenAsync().ConfigureAwait(false);

        return conn;
    }

    public async Task CleanupStartupAsync()
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();

        cmd.CommandText = "DELETE FROM cache_entries WHERE expires_at IS NOT NULL AND expires_at < datetime('now')";
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);

        await using var walCmd = conn.CreateCommand();
        walCmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        await walCmd.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    #region cache_entries

    public async Task UpsertAsync(CacheEntry entry, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT OR REPLACE INTO cache_entries (
                    cache_key, entry_type, content_type, data, data_size, file_hash, file_path,
                    content_hash, content_version, created_at, last_access_at, expires_at,
                    hit_count, tags, group_name, priority
                ) VALUES (
                    @cache_key, @entry_type, @content_type, @data, @data_size, @file_hash, @file_path,
                    @content_hash, @content_version, COALESCE((SELECT created_at FROM cache_entries WHERE cache_key = @cache_key), datetime('now')),
                    datetime('now'), @expires_at, 0, @tags, @group_name, @priority
                )
                """;
            _BindEntryParams(cmd, entry);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<CacheEntry?> LookupAsync(string cacheKey, CancellationToken ct)
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM cache_entries WHERE cache_key = @cache_key";
        cmd.Parameters.AddWithValue("@cache_key", cacheKey);
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false) ? _ReadEntry(reader) : null;
    }

    public async Task TouchAsync(string key, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();

            cmd.CommandText = """
                              UPDATE cache_entries SET last_access_at = datetime('now'), hit_count = hit_count + 1 WHERE cache_key = @cache_key
                              """;
            cmd.Parameters.AddWithValue("@cache_key", key);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<bool> DeleteAsync(string cacheKey, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM cache_entries WHERE cache_key = @cache_key";
            cmd.Parameters.AddWithValue("@cache_key", cacheKey);
            var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            return affected > 0;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<int> DeleteExpiredAsync(DateTime now, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "DELETE FROM cache_entries WHERE expires_at IS NOT NULL AND expires_at < @now";
            cmd.Parameters.AddWithValue("@now", now.ToUniversalTime().ToString("O"));
            var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            return affected;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<int> DeleteByGroupAsync(string groupName, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM cache_entries WHERE group_name = @group_name";
            cmd.Parameters.AddWithValue("@group_name", groupName);
            var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            return affected;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<List<string?>> GetFileHashesByGroupAsync(string groupName, CancellationToken ct)
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT file_hash FROM cache_entries WHERE group_name = @group_name AND file_hash IS NOT NULL";
        cmd.Parameters.AddWithValue("@group_name", groupName);

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var hashes = new List<string?>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            hashes.Add(reader.GetString(0));
        }
        return hashes;
    }

    public async Task<List<string?>> GetAllFileHashesAsync(CancellationToken ct)
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT file_hash FROM cache_entries WHERE file_hash IS NOT NULL";

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var hashes = new List<string?>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            hashes.Add(reader.GetString(0));
        }
        return hashes;
    }

    public async Task<int> DeleteByTagAsync(string tag, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM cache_entries WHERE tags = @t OR tags LIKE @p1 OR tags LIKE @p2 OR tags LIKE @p3";
            cmd.Parameters.AddWithValue("@t", tag);
            cmd.Parameters.AddWithValue("@p1", $"{tag},%");
            cmd.Parameters.AddWithValue("@p2", $"%,{tag},%");
            cmd.Parameters.AddWithValue("@p3", $"%,{tag}");
            var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            return affected;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<CacheStatsRow> GetStatsAsync(CancellationToken ct)
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) AS total, COALESCE(SUM(data_size), 0) AS total_size, COALESCE(SUM(CASE WHEN expires_at < datetime('now') THEN 1 ELSE 0 END), 0) AS expired, COALESCE(SUM(CASE WHEN entry_type = 0 THEN 1 ELSE 0 END), 0) AS inline, COALESCE(SUM(CASE WHEN entry_type = 1 THEN 1 ELSE 0 END), 0) AS file_ref FROM cache_entries";
        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return new CacheStatsRow(
                TotalEntries: reader.GetInt64(0),
                TotalSizeBytes: reader.GetInt64(1),
                ExpiredEntries: reader.GetInt64(2),
                InlineEntries: reader.GetInt64(3),
                FileEntries: reader.GetInt64(4)
            );
        }

        // none
        return new CacheStatsRow(0, 0, 0, 0, 0);
    }

    public async Task<List<EvictionCandidate>> GetEvictionCandidatesAsync(int limit, CancellationToken ct)
    {
        await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
        await using var cmd = conn.CreateCommand();

        cmd.CommandText = """
                          SELECT cache_key, entry_type, file_hash, data_size, priority, hit_count
                          FROM cache_entries
                          WHERE priority < 3        -- 不淘汰 NeverEvict
                          ORDER BY priority ASC, hit_count ASC, last_access_at ASC
                          LIMIT @limit
                          """;
        cmd.Parameters.AddWithValue("@limit", limit);

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var list = new List<EvictionCandidate>();
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new EvictionCandidate(
                CacheKey: reader.GetString(0),
                EntryType: (EntryType)reader.GetInt32(1),
                FileHash: reader.IsDBNull(2) ? null : reader.GetString(2),
                DataSize: reader.GetInt64(3),
                Priority: reader.GetInt32(4),
                HitCount: reader.GetInt64(5)
            ));
        }
        return list;
    }

    public async Task CompactAsync(CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await _CreateConnectionAsync().ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "VACUUM";
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    #endregion

    #region Arg Binding

    private static void _BindEntryParams(SqliteCommand cmd, CacheEntry e)
    {
        cmd.Parameters.AddWithValue("@cache_key", e.CacheKey);
        cmd.Parameters.AddWithValue("@entry_type", e.EntryType);
        cmd.Parameters.AddWithValue("@content_type", e.ContentType);
        cmd.Parameters.AddWithValue("@data", (object?)e.Data ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@data_size", e.DataSize);
        cmd.Parameters.AddWithValue("@file_hash", (object?)e.FileHash ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@file_path", (object?)e.FilePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@content_hash", (object?)e.ContentHash ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@content_version", e.ContentVersion);
        cmd.Parameters.AddWithValue("@expires_at", e.ExpiresAt is not null ? ((DateTime)e.ExpiresAt).ToString("O") : DBNull.Value);
        cmd.Parameters.AddWithValue("@tags", e.Tags);
        cmd.Parameters.AddWithValue("@group_name", e.GroupName);
        cmd.Parameters.AddWithValue("@priority", e.Priority);
    }

    // 数据库中的时间以 ISO-8601 往返格式（"O"，UTC 带 Z）写入；读取必须用 RoundtripKind 解析，
    // 否则 DateTime.Parse 会把 UTC 转成本地时间并丢失 Kind，使其与 DateTime.UtcNow 的比较偏移一个
    // 时区（例如 UTC+8 用户的缓存过期判断会差 8 小时，导致缓存过久失效/供应陈旧数据）。
    // 用 TryParse 以容忍损坏/遗留数据：单行时间戳解析失败时回退到 MinValue（对过期判断即视为已过期、
    // 对时间排序即视为最旧，均为 fail-safe），避免一行坏数据抛异常中断整个读取路径。
    private static DateTime _ParseDateTime(string value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var result)
            ? result
            : DateTime.MinValue;

    private static CacheEntry _ReadEntry(SqliteDataReader r) =>
        new()
        {
            CacheKey = r.GetString(0),
            EntryType = (EntryType)r.GetInt32(1),
            ContentType = r.GetString(2),
            Data = r.IsDBNull(3) ? null : (byte[])r.GetValue(3),
            DataSize = r.GetInt64(4),
            FileHash = r.IsDBNull(5) ? null : r.GetString(5),
            FilePath = r.IsDBNull(6) ? null : r.GetString(6),
            ContentHash = r.IsDBNull(7) ? null : r.GetString(7),
            ContentVersion = r.GetInt32(8),
            CachedAt = _ParseDateTime(r.GetString(9)),
            LastAccessAt = _ParseDateTime(r.GetString(10)),
            ExpiresAt = r.IsDBNull(11) ? null : _ParseDateTime(r.GetString(11)),
            HitCount = r.GetInt64(12),
            Tags = r.GetString(13),
            GroupName = r.GetString(14),
            Priority = r.GetInt32(15),
        };

    #endregion

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _writeLock.Dispose();
    }
}

public record CacheStatsRow(long TotalEntries, long TotalSizeBytes, long ExpiredEntries, long InlineEntries, long FileEntries);

public record EvictionCandidate(string? CacheKey, EntryType EntryType, string? FileHash, long DataSize, int Priority, long HitCount);