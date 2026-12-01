using System.Diagnostics.CodeAnalysis;

namespace ServiceLib.Helper;

public sealed class SQLiteHelper
{
    private static readonly Lazy<SQLiteHelper> _instance = new(() => new());
    public static SQLiteHelper Instance => _instance.Value;
    private readonly string _connstr;
    private SQLiteConnection _db;
    private SQLiteAsyncConnection _dbAsync;
    private readonly string _configDB = "guiNDB.db";
    private static readonly TimeSpan _busyTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan[] _lockedRetryDelays = [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(700)];

    public SQLiteHelper()
    {
        _connstr = Utils.GetConfigPath(_configDB);
        _db = new SQLiteConnection(_connstr, false);
        ConfigureConnection(_db);
        _dbAsync = new SQLiteAsyncConnection(_connstr, false);
        ConfigureConnection(_dbAsync.GetConnection());
    }

    private static void ConfigureConnection(SQLiteConnection connection)
    {
        connection.BusyTimeout = _busyTimeout;
        try
        {
            connection.EnableWriteAheadLogging();
        }
        catch (Exception ex)
        {
            Logging.SaveLog("SQLiteHelper", ex);
        }
    }

    private static bool IsLockedError(Exception exception)
    {
        if (exception is SQLiteException sqliteException)
        {
            var code = (int)sqliteException.Result & 0xFF;
            return code == (int)SQLite3.Result.Busy || code == (int)SQLite3.Result.Locked;
        }
        var message = exception.Message;
        return message.Contains("database is locked", StringComparison.OrdinalIgnoreCase)
            || message.Contains("database is busy", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<T> RunWithRetryAsync<T>(Func<Task<T>> action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt < _lockedRetryDelays.Length && IsLockedError(ex))
            {
                await Task.Delay(_lockedRetryDelays[attempt]).ConfigureAwait(false);
            }
        }
    }

    public CreateTableResult CreateTable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>()
    {
        return _db.CreateTable<T>();
    }

    public Task<int> InsertAllAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> models)
    {
        return RunWithRetryAsync(async () =>
        {
            var count = 0;
            await _dbAsync.RunInTransactionAsync(connection =>
            {
                foreach (var model in models)
                {
                    count += connection.Insert(model, typeof(T));
                }
            }).ConfigureAwait(false);
            return count;
        });
    }

    public Task<int> ReplaceAllAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> models)
    {
        return RunWithRetryAsync(async () =>
        {
            var count = 0;
            await _dbAsync.RunInTransactionAsync(connection =>
            {
                foreach (var model in models)
                {
                    count += connection.InsertOrReplace(model, typeof(T));
                }
            }).ConfigureAwait(false);
            return count;
        });
    }

    public Task<int> InsertAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T model)
    {
        return RunWithRetryAsync(() => _dbAsync.InsertAsync(model, typeof(T)));
    }

    public Task<int> ReplaceAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T model)
    {
        return RunWithRetryAsync(() => _dbAsync.InsertOrReplaceAsync(model, typeof(T)));
    }

    public Task<int> UpdateAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T model)
    {
        return RunWithRetryAsync(() => _dbAsync.UpdateAsync(model, typeof(T)));
    }

    public Task<int> UpdateAllAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<T> models)
    {
        return RunWithRetryAsync(async () =>
        {
            var count = 0;
            await _dbAsync.RunInTransactionAsync(connection =>
            {
                foreach (var model in models)
                {
                    count += connection.Update(model, typeof(T));
                }
            }).ConfigureAwait(false);
            return count;
        });
    }

    public async Task<int> DeleteAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(T model)
    {
        var mapping = await _dbAsync.GetMappingAsync(typeof(T)).ConfigureAwait(false);
        var primaryKey = mapping.PK ?? throw new NotSupportedException($"Cannot delete {mapping.TableName}: it has no PK");
        return await RunWithRetryAsync(() => _dbAsync.DeleteAsync(primaryKey.GetValue(model), mapping)).ConfigureAwait(false);
    }

    public Task<int> DeleteAllAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>()
    {
        return RunWithRetryAsync(() => _dbAsync.DeleteAllAsync<T>());
    }

    public Task<int> ExecuteAsync(string sql)
    {
        return RunWithRetryAsync(() => _dbAsync.ExecuteAsync(sql));
    }

    public async Task<List<T>> QueryAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(string sql) where T : new()
    {
        return await _dbAsync.QueryAsync<T>(sql);
    }

    public AsyncTableQuery<T> TableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>() where T : new()
    {
        return _dbAsync.Table<T>();
    }

    public async Task DisposeDbConnectionAsync()
    {
        await Task.Run(() =>
        {
            try
            {
                _db?.Close();
                _db?.Dispose();
            }
            finally
            {
                _db = null;
            }

            try
            {
                var conn = _dbAsync?.GetConnection();
                conn?.Close();
                conn?.Dispose();
            }
            finally
            {
                _dbAsync = null;
            }
        });
    }
}
