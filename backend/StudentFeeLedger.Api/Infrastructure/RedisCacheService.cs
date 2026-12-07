using System.Text.Json;
using StackExchange.Redis;

namespace StudentFeeLedger.Api.Infrastructure;

public interface IReferenceCache
{
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);
    Task<bool> IsHealthyAsync();
}

/// <summary>
/// Non-authoritative Redis cache for read-heavy reference data (branches, programs/courses).
/// Fails open gracefully if Redis is unavailable so financial transactions are never blocked.
/// </summary>
public sealed class RedisCacheService : IReferenceCache
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<RedisCacheService> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public RedisCacheService(IConnectionMultiplexer? redis, ILogger<RedisCacheService> logger)
    {
        _redis = redis;
        _logger = logger;
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        if (_redis is null || !_redis.IsConnected) return default;
        try
        {
            var db = _redis.GetDatabase();
            var value = await db.StringGetAsync(key);
            if (!value.HasValue) return default;
            return JsonSerializer.Deserialize<T>(value!, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis GET failed for key {Key}; falling back to PostgreSQL.", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default)
    {
        if (_redis is null || !_redis.IsConnected) return;
        try
        {
            var db = _redis.GetDatabase();
            var payload = JsonSerializer.Serialize(value, JsonOptions);
            await db.StringSetAsync(key, payload, ttl);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis SET failed for key {Key}; continuing without cache.", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        if (_redis is null || !_redis.IsConnected) return;
        try
        {
            var db = _redis.GetDatabase();
            await db.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis DEL failed for key {Key}.", key);
        }
    }

    public async Task<bool> IsHealthyAsync()
    {
        if (_redis is null || !_redis.IsConnected) return false;
        try
        {
            await _redis.GetDatabase().PingAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
