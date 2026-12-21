using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SkillBridgeTutors.API.Models
{
    public class HomeworkSubmission
    {
        [Key]
        [Column("SubmissionId")]
        public long SubmissionId { get; set; }

        [Column("HomeworkId")]
        public long HomeworkId { get; set; }
        [ForeignKey("HomeworkId")]
        public HomeworkAssignment? Homework { get; set; }

        [Column("StudentId")]
        public int StudentId { get; set; }
        [ForeignKey("StudentId")]
        public Student? Student { get; set; }

        [Required]
        [Column("OriginalFileName")]
        public string OriginalFileName { get; set; } = string.Empty;

        [Required]
        [Column("StoredFileName")]
        public string StoredFileName { get; set; } = string.Empty;

        [Required]
        [Column("FilePath")]
        public string FilePath { get; set; } = string.Empty;

        [Column("SubmissionDate")]
        public DateTime SubmissionDate { get; set; } = DateTime.UtcNow;

        [Column("StudentComments")]
        public string? StudentComments { get; set; }

        [Column("TeacherFeedback")]
        public string? TeacherFeedback { get; set; }

        [Column("ReviewedDate")]
        public DateTime? ReviewedDate { get; set; }

        [Column("CreatedDate")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Column("UpdatedDate")]
        public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
