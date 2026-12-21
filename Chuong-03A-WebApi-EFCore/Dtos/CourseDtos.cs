using System.ComponentModel.DataAnnotations;

namespace EduHub.Api.Dtos;

public record CourseDto(int Id, string Title, int Capacity, decimal Fee);

public record CourseDetailDto(int Id, string Title, int Capacity, decimal Fee, int RegisteredCount);

public class CreateCourseRequest
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [Range(1, 500)]
    public int Capacity { get; set; }

    [Range(0, 100_000_000)]
    public decimal Fee { get; set; }
}

public class UpdateCourseRequest
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [Range(1, 500)]
    public int Capacity { get; set; }

    [Range(0, 100_000_000)]
    public decimal Fee { get; set; }
}
