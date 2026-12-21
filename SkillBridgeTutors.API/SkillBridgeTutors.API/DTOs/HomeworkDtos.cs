namespace SkillBridgeTutors.API.DTOs
{
    public class AssignHomeworkRequest
    {
        public int StudentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime? DueDate { get; set; }
    }

    public class SubmitHomeworkRequest
    {
        public string? StudentComments { get; set; }
    }

    public class ReviewHomeworkRequest
    {
        public string? Feedback { get; set; }
    }

    public class HomeworkResponseDto
    {
        public long HomeworkId { get; set; }
        public long TeacherId { get; set; }
        public string TeacherName { get; set; } = string.Empty;
        public int StudentId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public DateTime AssignedDate { get; set; }
        public DateTime? DueDate { get; set; }
        public string Status { get; set; } = "Pending";
        public HomeworkSubmissionDto? Submission { get; set; }
    }

    public class HomeworkSubmissionDto
    {
        public long SubmissionId { get; set; }
        public string OriginalFileName { get; set; } = string.Empty;
        public DateTime SubmissionDate { get; set; }
        public string? StudentComments { get; set; }
        public string? TeacherFeedback { get; set; }
        public DateTime? ReviewedDate { get; set; }
    }
}
