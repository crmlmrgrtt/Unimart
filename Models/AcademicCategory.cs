using System.ComponentModel.DataAnnotations;

namespace Unimart.Models;

public class AcademicCategory
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Department { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string SubjectCode { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string SubjectTitle { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}