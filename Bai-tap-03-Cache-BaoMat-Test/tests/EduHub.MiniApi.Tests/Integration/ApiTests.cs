using System.Net;
using System.Net.Http.Json;
using EduHub.MiniApi.Tests.Support;

namespace EduHub.MiniApi.Tests.Integration;

/// <summary>3.2: integration tests through HTTP with ApiFactory (no real PostgreSQL or Redis).</summary>
public class ApiTests
{
    [Fact]
    public async Task GetCourses_GoiHaiLan_LanDauMissLanSauHitVaChiQueryDbMotLan()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var first = await client.GetAsync("/api/v1/courses");
        var second = await client.GetAsync("/api/v1/courses");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("MISS", Assert.Single(first.Headers.GetValues("X-Cache")));

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("HIT", Assert.Single(second.Headers.GetValues("X-Cache")));

        var courses = await second.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.NotNull(courses);
        Assert.Equal(4, courses.Count);
        Assert.Equal(1, factory.Repository.CoursesQueryCount);
    }

    [Fact]
    public async Task PostRegistration_ThanhCong_XoaCacheVaLanGetSauLaMiss()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var warmUp = await client.GetAsync("/api/v1/courses");
        Assert.Equal("MISS", Assert.Single(warmUp.Headers.GetValues("X-Cache")));

        var cached = await client.GetAsync("/api/v1/courses");
        Assert.Equal("HIT", Assert.Single(cached.Headers.GetValues("X-Cache")));

        var post = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new { memberId = 5 });
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);

        var afterPost = await client.GetAsync("/api/v1/courses");
        Assert.Equal(HttpStatusCode.OK, afterPost.StatusCode);
        Assert.Equal("MISS", Assert.Single(afterPost.Headers.GetValues("X-Cache")));
        Assert.Equal(2, factory.Repository.CoursesQueryCount);

        var courses = await afterPost.Content.ReadFromJsonAsync<List<CourseDto>>();
        Assert.NotNull(courses);
        Assert.Equal(1, courses.Single(c => c.Id == 4).Registered);
    }

    [Fact]
    public async Task PatchRegistration_ThanhCong_XoaCacheVaLanGetSauLaMiss()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var warmUp = await client.GetAsync("/api/v1/courses");
        Assert.Equal("MISS", Assert.Single(warmUp.Headers.GetValues("X-Cache")));

        var patch = await client.PatchAsJsonAsync("/api/v1/registrations/2", new { status = "cancelled" });
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        var afterPatch = await client.GetAsync("/api/v1/courses");
        Assert.Equal(HttpStatusCode.OK, afterPatch.StatusCode);
        Assert.Equal("MISS", Assert.Single(afterPatch.Headers.GetValues("X-Cache")));
        Assert.Equal(2, factory.Repository.CoursesQueryCount);
    }

    [Fact]
    public async Task CorsPreflight_OriginDuocPhep_TraAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/courses");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal("http://localhost:5173", Assert.Single(values));
    }

    [Fact]
    public async Task CorsPreflight_OriginLa_KhongTraAccessControlAllowOrigin()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/courses");
        request.Headers.Add("Origin", "http://evil.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task PostRegistration_VuotGioiHanRateLimit_Tra429VoiProblemJson()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new { memberId = 0 });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, resp.StatusCode);
        }

        var limited = await client.PostAsJsonAsync("/api/v1/courses/4/registrations", new { memberId = 0 });

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("application/problem+json", limited.Content.Headers.ContentType?.MediaType);
    }
}
