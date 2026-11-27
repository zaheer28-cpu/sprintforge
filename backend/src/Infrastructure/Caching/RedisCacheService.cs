using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SprintForge.Application.Common.Interfaces;
using StackExchange.Redis;

namespace SprintForge.Infrastructure.Caching;

public class RedisCacheService : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IConnectionMultiplexer? _redis;
    private readonly IMemoryCache _memoryFallback;
    private readonly ILogger<RedisCacheService> _logger;

    public RedisCacheService(
        IMemoryCache memoryFallback,
        ILogger<RedisCacheService> logger,
        IConnectionMultiplexer? redis = null)
    {
        _memoryFallback = memoryFallback;
        _logger = logger;
        _redis = redis;
    }

    private IDatabase? TryGetDatabase()
    {
        if (_redis is null || !_redis.IsConnected)
        {
            return null;
        }
        return _redis.GetDatabase();
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var db = TryGetDatabase();
        if (db is not null)
        {
            try
            {
                var value = await db.StringGetAsync(key);
                if (value.HasValue)
                {
                    return JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
                }
                return default;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GET failed for key {Key}; falling back to memory cache.", key);
            }
        }

        return _memoryFallback.TryGetValue(key, out T? fallbackValue) ? fallbackValue : default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        var expiry = ttl ?? TimeSpan.FromMinutes(5);
        var db = TryGetDatabase();
        if (db is not null)
        {
            try
            {
                var json = JsonSerializer.Serialize(value, JsonOptions);
                await db.StringSetAsync(key, json, expiry);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SET failed for key {Key}; falling back to memory cache.", key);
            }
        }

        _memoryFallback.Set(key, value, expiry);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var db = TryGetDatabase();
        if (db is not null)
        {
            try
            {
                await db.KeyDeleteAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis DEL failed for key {Key}.", key);
            }
        }

        _memoryFallback.Remove(key);
    }

    public async Task<long> GetVersionAsync(string scopeKey, CancellationToken cancellationToken = default)
    {
        var db = TryGetDatabase();
        if (db is not null)
        {
            try
            {
                var val = await db.StringGetAsync(scopeKey);
                if (val.HasValue && long.TryParse(val.ToString(), out var parsed))
                {
                    return parsed;
                }
                await db.StringSetAsync(scopeKey, 1);
                return 1;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis version GET failed for {ScopeKey}.", scopeKey);
            }
        }

        return _memoryFallback.GetOrCreate(scopeKey, _ => 1L);
    }

    public async Task<long> IncrementVersionAsync(string scopeKey, CancellationToken cancellationToken = default)
    {
        var db = TryGetDatabase();
        if (db is not null)
        {
            try
            {
                return await db.StringIncrementAsync(scopeKey);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis version INCR failed for {ScopeKey}.", scopeKey);
            }
        }

        var current = _memoryFallback.GetOrCreate(scopeKey, _ => 1L);
        var next = current + 1;
        _memoryFallback.Set(scopeKey, next);
        return next;
    }
}
