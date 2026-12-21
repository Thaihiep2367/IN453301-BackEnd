using System.Net;
using System.Net.Http.Json;
using EduHub.Api.Dtos;
using EduHub.Api.Tests.Support;

namespace EduHub.Api.Tests.Integration;

public class RegistrationsApiTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public RegistrationsApiTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<int> NewCourseAsync(int capacity)
    {
        var response = await _client.PostJsonAsync("/api/courses",
            new { title = $"Course {Guid.NewGuid():N}", capacity, fee = 0 });
        return (await response.ReadAsync<CourseDto>()).Id;
    }

    private async Task<int> NewMemberAsync()
    {
        var response = await _client.PostJsonAsync("/api/members",
            new { fullName = "Member", email = $"m.{Guid.NewGuid():N}@dthu.edu.vn" });
        return (await response.ReadAsync<MemberDto>()).Id;
    }

    [Fact]
    public async Task Register_Returns201_WithPendingStatus()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();

        var response = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dto = await response.ReadAsync<RegistrationDto>();
        Assert.Equal(EduHub.Api.Domain.RegistrationStatus.Pending, dto.Status);
    }

    [Fact]
    public async Task Register_Twice_Returns409()
    {
        var course = await NewCourseAsync(5);
        var member = await NewMemberAsync();
        await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        var second = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = member });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Register_WhenCourseIsFull_Returns409()
    {
        var course = await NewCourseAsync(capacity: 1);
        await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = await NewMemberAsync() });

        var response = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = await NewMemberAsync() });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_MissingCourseOrMember_Returns404()
    {
        var course = await NewCourseAsync(5);

        var noCourse = await _client.PostJsonAsync("/api/courses/999999/registrations", new { memberId = await NewMemberAsync() });
        var noMember = await _client.PostJsonAsync($"/api/courses/{course}/registrations", new { memberId = 999999 });

        Assert.Equal(HttpStatusCode.NotFound, noCourse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noMember.StatusCode);
    }

    [Fact]
    public async Task Register_MemberIdZero_Returns400()
    {
        var response = await _client.PostJsonAsync("/api/courses/1/registrations", new { memberId = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Patch_ConfirmThenCancel_Returns200_ThenConfirmAgainReturns409()
    {
        var course = await NewCourseAsync(5);
        var created = await (await _client.PostJsonAsync($"/api/courses/{course}/registrations",
            new { memberId = await NewMemberAsync() })).ReadAsync<RegistrationDto>();

        var confirm = await _client.PatchAsJsonAsync($"/api/registrations/{created.Id}", new { status = "confirmed" });
        var cancel = await _client.PatchAsJsonAsync($"/api/registrations/{created.Id}", new { status = "cancelled" });
        var again = await _client.PatchAsJsonAsync($"/api/registrations/{created.Id}", new { status = "confirmed" });

        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Patch_MissingRegistration_Returns404_AndEmptyBodyReturns400()
    {
        var missing = await _client.PatchAsJsonAsync("/api/registrations/999999", new { status = "confirmed" });
        var empty = await _client.PatchAsJsonAsync("/api/registrations/1", new { });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task ListByCourse_FiltersByStatus()
    {
        var course = await NewCourseAsync(5);
        var r = await (await _client.PostJsonAsync($"/api/courses/{course}/registrations",
            new { memberId = await NewMemberAsync() })).ReadAsync<RegistrationDto>();
        await _client.PatchAsJsonAsync($"/api/registrations/{r.Id}", new { status = "confirmed" });

        var confirmed = await (await _client.GetAsync($"/api/courses/{course}/registrations?status=confirmed"))
            .ReadAsync<List<RegistrationDto>>();
        var pending = await (await _client.GetAsync($"/api/courses/{course}/registrations?status=pending"))
            .ReadAsync<List<RegistrationDto>>();

        Assert.Single(confirmed);
        Assert.Empty(pending);
    }
}
