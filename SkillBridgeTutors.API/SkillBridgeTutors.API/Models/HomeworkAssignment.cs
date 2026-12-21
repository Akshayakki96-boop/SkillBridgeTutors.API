using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SkillBridgeTutors.API.Models
{
    public class HomeworkAssignment
    {
        [Key]
        [Column("HomeworkId")]
        public long HomeworkId { get; set; }

        [Column("TeacherId")]
        public long TeacherId { get; set; }
        [ForeignKey("TeacherId")]
        public Teacher? Teacher { get; set; }

        [Column("StudentId")]
        public int StudentId { get; set; }
        [ForeignKey("StudentId")]
        public Student? Student { get; set; }

        [Required]
        [Column("Title")]
        public string Title { get; set; } = string.Empty;

        [Column("Description")]
        public string? Description { get; set; }

        [Required]
        [Column("OriginalFileName")]
        public string OriginalFileName { get; set; } = string.Empty;

        [Required]
        [Column("StoredFileName")]
        public string StoredFileName { get; set; } = string.Empty;

        [Required]
        [Column("FilePath")]
        public string FilePath { get; set; } = string.Empty;

        [Column("AssignedDate")]
        public DateTime AssignedDate { get; set; } = DateTime.UtcNow;

        [Column("DueDate")]
        public DateTime? DueDate { get; set; }

        [Column("Status")]
        public string Status { get; set; } = "Pending";

        [Column("CreatedDate")]
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        [Column("UpdatedDate")]
        public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

        public ICollection<HomeworkSubmission> Submissions { get; set; } = new List<HomeworkSubmission>();
    }
}
