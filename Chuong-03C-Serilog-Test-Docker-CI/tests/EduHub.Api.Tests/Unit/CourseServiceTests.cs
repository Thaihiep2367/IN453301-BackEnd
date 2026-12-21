using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EduHub.Api.Tests.Unit;

public class CourseServiceTests
{
    private readonly Mock<ICourseRepository> _repo = new();
    private readonly CourseService _service;

    public CourseServiceTests() => _service = new CourseService(_repo.Object, NullLogger<CourseService>.Instance);

    private static CreateCourseRequest NewCourse(string title) => new() { Title = title, Capacity = 10, Fee = 500_000 };

    [Fact]
    public async Task Create_NewTitle_AddsAndSavesOnce()
    {
        _repo.Setup(r => r.TitleExistsAsync("Docker 101", It.IsAny<int?>())).ReturnsAsync(false);
        _repo.Setup(r => r.SaveChangesAsync()).ReturnsAsync(1);

        var result = await _service.CreateAsync(NewCourse("Docker 101"));

        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal("Docker 101", result.Value!.Title);
        _repo.Verify(r => r.Add(It.Is<Course>(c => c.Title == "Docker 101" && c.Capacity == 10)), Times.Once);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Once);
    }

    [Fact]
    public async Task Create_DuplicateTitle_ReturnsConflict_AndSavesNothing()
    {
        _repo.Setup(r => r.TitleExistsAsync("Docker 101", It.IsAny<int?>())).ReturnsAsync(true);

        var result = await _service.CreateAsync(NewCourse("Docker 101"));

        Assert.Equal(ErrorKind.Conflict, result.Error);
        _repo.Verify(r => r.Add(It.IsAny<Course>()), Times.Never);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Theory]
    [InlineData("  Web  ", "Web")]
    [InlineData("\tAPI\n", "API")]
    [InlineData("Back End", "Back End")]
    public async Task Create_TrimsTheTitle(string typed, string stored)
    {
        _repo.Setup(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(false);

        var result = await _service.CreateAsync(NewCourse(typed));

        Assert.Equal(stored, result.Value!.Title);
        _repo.Verify(r => r.TitleExistsAsync(stored, It.IsAny<int?>()), Times.Once);
    }

    [Fact]
    public async Task Update_MissingCourse_ReturnsNotFound_WithoutCheckingTheTitle()
    {
        _repo.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((Course?)null);

        var result = await _service.UpdateAsync(99, new UpdateCourseRequest { Title = "Whatever", Capacity = 5, Fee = 0 });

        Assert.Equal(ErrorKind.NotFound, result.Error);
        _repo.Verify(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>()), Times.Never);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Update_TitleOfAnotherCourse_ReturnsConflict()
    {
        _repo.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(new Course { Id = 5, Title = "Old", Capacity = 5 });
        _repo.Setup(r => r.TitleExistsAsync("Taken", 5)).ReturnsAsync(true);

        var result = await _service.UpdateAsync(5, new UpdateCourseRequest { Title = "Taken", Capacity = 5, Fee = 0 });

        Assert.Equal(ErrorKind.Conflict, result.Error);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
    }

    [Fact]
    public async Task Delete_CourseWithRegistrations_ReturnsConflict_AndRemovesNothing()
    {
        var course = new Course { Id = 1, Title = "Web", Capacity = 5 };
        _repo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(course);
        _repo.Setup(r => r.HasRegistrationsAsync(1)).ReturnsAsync(true);

        var result = await _service.DeleteAsync(1);

        Assert.Equal(ErrorKind.Conflict, result.Error);
        _repo.Verify(r => r.Remove(It.IsAny<Course>()), Times.Never);
    }

    [Fact]
    public async Task Delete_CourseWithoutRegistrations_RemovesAndSaves()
    {
        var course = new Course { Id = 2, Title = "Empty", Capacity = 5 };
        _repo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(course);
        _repo.Setup(r => r.HasRegistrationsAsync(2)).ReturnsAsync(false);

        var result = await _service.DeleteAsync(2);

        Assert.Equal(ErrorKind.None, result.Error);
        _repo.Verify(r => r.Remove(course), Times.Once);
        _repo.Verify(r => r.SaveChangesAsync(), Times.Once);
    }
}
