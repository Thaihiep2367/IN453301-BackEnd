using System.Text;
using System.Text.Json;
using EduHub.MiniApi.Caching;
using EduHub.MiniApi.Data;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EduHub.MiniApi.Tests.Unit;

/// <summary>Unit tests for CourseService cache-aside and graceful degradation using Moq.</summary>
public class CourseServiceTests
{
    private static readonly IReadOnlyList<CourseDto> SampleCourses =
    [
        new CourseDto(1, "Lập trình Web", 40, 3),
        new CourseDto(2, "Cơ sở dữ liệu", 35, 2),
    ];

    [Fact]
    public async Task GetCoursesAsync_CacheHit_KhongGoiRepoVaTraFromCacheTrue()
    {
        var repo = new Mock<IEduHubRepository>(MockBehavior.Strict);
        var cache = new Mock<IDistributedCache>();
        var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(SampleCourses));
        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payload);

        var sut = new CourseService(repo.Object, cache.Object, NullLogger<CourseService>.Instance);

        var result = await sut.GetCoursesAsync();

        Assert.True(result.FromCache);
        Assert.Equal(2, result.Courses.Count);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetCoursesAsync_CacheMiss_GoiRepoVaGhiCache()
    {
        var repo = new Mock<IEduHubRepository>();
        repo.Setup(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleCourses);

        var cache = new Mock<IDistributedCache>();
        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((byte[]?)null);

        var sut = new CourseService(repo.Object, cache.Object, NullLogger<CourseService>.Instance);

        var result = await sut.GetCoursesAsync();

        Assert.False(result.FromCache);
        Assert.Equal(2, result.Courses.Count);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
        cache.Verify(c => c.SetAsync(
            CourseService.ListKey,
            It.IsAny<byte[]>(),
            It.Is<DistributedCacheEntryOptions>(o => o.AbsoluteExpirationRelativeToNow == CourseService.CacheTtl),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetCoursesAsync_RedisLoi_FallbackVeDatabase()
    {
        var repo = new Mock<IEduHubRepository>();
        repo.Setup(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(SampleCourses);

        var cache = new Mock<IDistributedCache>();
        cache.Setup(c => c.GetAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis down"));
        cache.Setup(c => c.SetAsync(
                CourseService.ListKey,
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis down"));

        var sut = new CourseService(repo.Object, cache.Object, NullLogger<CourseService>.Instance);

        var result = await sut.GetCoursesAsync();

        Assert.False(result.FromCache);
        Assert.Equal(2, result.Courses.Count);
        repo.Verify(r => r.GetCoursesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InvalidateAsync_RedisLoi_KhongNemNgoaiLe()
    {
        var repo = new Mock<IEduHubRepository>();
        var cache = new Mock<IDistributedCache>();
        cache.Setup(c => c.RemoveAsync(CourseService.ListKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Redis down"));

        var sut = new CourseService(repo.Object, cache.Object, NullLogger<CourseService>.Instance);

        var exception = await Record.ExceptionAsync(() => sut.InvalidateAsync());

        Assert.Null(exception);
    }
}
