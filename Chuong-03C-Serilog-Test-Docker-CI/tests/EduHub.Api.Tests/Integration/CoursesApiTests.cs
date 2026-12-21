using System.Net;
using System.Net.Http.Json;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

public class CoursesApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public CoursesApiTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.SeedAsync().GetAwaiter().GetResult();
        _client = factory.CreateClient();
    }

    private static string UniqueTitle(string prefix) => $"{prefix} {Guid.NewGuid():N}";

    [Fact]
    public async Task GetCourses_Returns200_WithPagedList()
    {
        var response = await _client.GetAsync("/api/courses?size=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.ReadAsync<List<CourseDetailDto>>();
        Assert.Equal(2, list.Count);
    }

    [Fact]
    public async Task GetCourse_Existing_Returns200_WithRegisteredCount()
    {
        var response = await _client.GetAsync("/api/courses/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var course = await response.ReadAsync<CourseDetailDto>();
        Assert.Equal("Lập trình Web", course.Title);
        Assert.Equal(3, course.RegisteredCount);
    }

    [Fact]
    public async Task CreateCourse_Valid_Returns201_WithLocationHeader()
    {
        var title = UniqueTitle("New course");

        var response = await _client.PostJsonAsync("/api/courses", new { title, capacity = 20, fee = 100000 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.ReadAsync<CourseDto>();
        Assert.Equal(title, created.Title);
        Assert.EndsWith($"/api/courses/{created.Id}", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task DeleteCourse_WithoutRegistrations_Returns204_ThenGetReturns404()
    {
        var created = await (await _client.PostJsonAsync("/api/courses",
            new { title = UniqueTitle("Temp"), capacity = 5, fee = 0 })).ReadAsync<CourseDto>();

        var delete = await _client.DeleteAsync($"/api/courses/{created.Id}");
        var get = await _client.GetAsync($"/api/courses/{created.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Theory]
    [InlineData("", 10, 0)]
    [InlineData("ab", 10, 0)]
    [InlineData("Valid title", 0, 0)]
    [InlineData("Valid title", 10, -1)]
    public async Task CreateCourse_InvalidBody_Returns400_ProblemJson(string title, int capacity, int fee)
    {
        var response = await _client.PostJsonAsync("/api/courses", new { title, capacity, fee });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("\"errors\"", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/courses?page=0")]
    [InlineData("/api/courses?size=101")]
    public async Task GetCourses_PageOutOfRange_Returns400(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetCourse_Missing_Returns404_ProblemJson()
    {
        var response = await _client.GetAsync("/api/courses/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task UpdateCourse_Missing_Returns404()
    {
        var response = await _client.PutAsJsonAsync("/api/courses/999999", new { title = "Whatever", capacity = 5, fee = 0 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateCourse_DuplicateTitle_Returns409()
    {
        var response = await _client.PostJsonAsync("/api/courses", new { title = "Lập trình Web", capacity = 10, fee = 0 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task DeleteCourse_WithRegistrations_Returns409()
    {
        var response = await _client.DeleteAsync("/api/courses/1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
