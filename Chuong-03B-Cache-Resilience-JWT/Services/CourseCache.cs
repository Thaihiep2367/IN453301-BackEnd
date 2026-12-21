using System.Text.Json;
using EduHub.Api.Dtos;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

namespace EduHub.Api.Services;

public sealed class CourseCache : ICourseCache
{
    private static readonly MemoryCacheEntryOptions DetailOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
        SlidingExpiration = TimeSpan.FromMinutes(1),
    };

    private static readonly DistributedCacheEntryOptions ListOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
    };

    private const string VersionKey = "courses:list:version";
    private const int MaxSearchKeyLength = 100;

    private readonly IMemoryCache _memory;
    private readonly IDistributedCache _distributed;
    private readonly ILogger<CourseCache> _logger;

    public CourseCache(IMemoryCache memory, IDistributedCache distributed, ILogger<CourseCache> logger)
    {
        _memory = memory;
        _distributed = distributed;
        _logger = logger;
    }

    private static string DetailKey(int id) => $"course:{id}";

    public async Task<CourseDetailDto?> GetOrLoadDetailAsync(int id, Func<Task<CourseDetailDto?>> load)
    {
        var key = DetailKey(id);
        if (_memory.TryGetValue(key, out CourseDetailDto? cached))
            return cached;

        var dto = await load();
        if (dto is not null)
            _memory.Set(key, dto, DetailOptions);
        return dto;
    }

    public void RemoveDetail(int id) => _memory.Remove(DetailKey(id));

    public async Task<IReadOnlyList<CourseDetailDto>> GetOrLoadListAsync(
        string? search, int page, int size, Func<Task<IReadOnlyList<CourseDetailDto>>> load)
    {
        var term = Uri.EscapeDataString((search ?? "").Trim().ToLowerInvariant());
        if (term.Length > MaxSearchKeyLength)
            return await load();

        string? key = null;
        try
        {
            var version = await _distributed.GetStringAsync(VersionKey) ?? "0";
            key = $"courses:list:v{version}:{term}:{page}:{size}";
            var json = await _distributed.GetStringAsync(key);
            if (json is not null)
            {
                var hit = JsonSerializer.Deserialize<List<CourseDetailDto>>(json);
                if (hit is not null) return hit;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Distributed cache unavailable, reading from the database instead.");
            return await load();
        }

        var list = await load();
        try
        {
            await _distributed.SetStringAsync(key!, JsonSerializer.Serialize(list), ListOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not store the course list in the distributed cache.");
        }
        return list;
    }

    public async Task InvalidateListsAsync()
    {
        try
        {
            await _distributed.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1) });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not invalidate the cached course lists; they expire by TTL.");
        }
    }
}
