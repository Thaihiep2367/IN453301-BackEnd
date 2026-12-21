using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Services;
using EduHub.Api.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduHub.Api.Tests.Unit;

public class RegistrationServiceTests : IDisposable
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeClock _clock = new();
    private readonly RegistrationService _service;

    public RegistrationServiceTests()
        => _service = new RegistrationService(_db, _clock, NullLogger<RegistrationService>.Instance);

    public void Dispose() => _db.Dispose();

    private async Task<(Course course, Member member)> ArrangeAsync(int capacity = 5)
    {
        var course = new Course { Title = "Course " + Guid.NewGuid(), Capacity = capacity };
        var member = new Member { FullName = "Member", Email = Guid.NewGuid() + "@dthu.edu.vn" };
        _db.AddRange(course, member);
        await _db.SaveChangesAsync();
        return (course, member);
    }

    [Fact]
    public async Task Register_UsesTheClockForRegisteredAt()
    {
        var (course, member) = await ArrangeAsync();

        var result = await _service.RegisterAsync(course.Id, member.Id);

        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal(RegistrationStatus.Pending, result.Value!.Status);
        Assert.Equal(_clock.UtcNow, result.Value.RegisteredAt);
    }

    [Fact]
    public async Task Register_SameMemberTwice_ReturnsConflict()
    {
        var (course, member) = await ArrangeAsync();
        await _service.RegisterAsync(course.Id, member.Id);

        var second = await _service.RegisterAsync(course.Id, member.Id);

        Assert.Equal(ErrorKind.Conflict, second.Error);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, ErrorKind.Conflict)]
    [InlineData(RegistrationStatus.Confirmed, ErrorKind.Conflict)]
    [InlineData(RegistrationStatus.Cancelled, ErrorKind.None)]
    public async Task Register_FullnessIgnoresCancelledRegistrations(RegistrationStatus existing, ErrorKind expected)
    {
        var (course, first) = await ArrangeAsync(capacity: 1);
        var second = new Member { FullName = "Second", Email = "second@dthu.edu.vn" };
        _db.Members.Add(second);
        _db.Registrations.Add(new Registration { Course = course, Member = first, Status = existing, RegisteredAt = _clock.UtcNow });
        await _db.SaveChangesAsync();

        var result = await _service.RegisterAsync(course.Id, second.Id);

        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public async Task Register_UnknownCourseOrMember_ReturnsNotFound()
    {
        var (course, member) = await ArrangeAsync();

        Assert.Equal(ErrorKind.NotFound, (await _service.RegisterAsync(999, member.Id)).Error);
        Assert.Equal(ErrorKind.NotFound, (await _service.RegisterAsync(course.Id, 999)).Error);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Confirmed, true)]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Cancelled, true)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Cancelled, true)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Pending, false)]
    [InlineData(RegistrationStatus.Cancelled, RegistrationStatus.Confirmed, false)]
    [InlineData(RegistrationStatus.Cancelled, RegistrationStatus.Pending, false)]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Pending, false)]
    public async Task ChangeStatus_OnlyAllowedTransitionsSucceed(RegistrationStatus from, RegistrationStatus to, bool allowed)
    {
        var (course, member) = await ArrangeAsync();
        var registration = new Registration { Course = course, Member = member, Status = from, RegisteredAt = _clock.UtcNow };
        _db.Registrations.Add(registration);
        await _db.SaveChangesAsync();

        var result = await _service.ChangeStatusAsync(registration.Id, to);

        Assert.Equal(allowed ? ErrorKind.None : ErrorKind.Conflict, result.Error);
        Assert.Equal(allowed ? to : from, (await _db.Registrations.FindAsync(registration.Id))!.Status);
    }

    [Fact]
    public async Task ChangeStatus_UnknownRegistration_ReturnsNotFound()
    {
        var result = await _service.ChangeStatusAsync(999, RegistrationStatus.Confirmed);

        Assert.Equal(ErrorKind.NotFound, result.Error);
    }
}
