using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkillBridgeTutors.API.Data;
using SkillBridgeTutors.API.DTOs;
using SkillBridgeTutors.API.Interfaces;
using SkillBridgeTutors.API.Models;

namespace SkillBridgeTutors.API.Controllers
{
    [ApiController]
    [Route("api/homework")]
    [Authorize]
    public class HomeworkController : ControllerBase
    {
        private const long MaximumPdfSize = 10 * 1024 * 1024;
        private readonly ApplicationDbContext _context;
        private readonly IHomeworkFileStorage _fileStorage;

        public HomeworkController(ApplicationDbContext context, IHomeworkFileStorage fileStorage)
        {
            _context = context;
            _fileStorage = fileStorage;
        }

        [HttpGet("teacher/students")]
        [Authorize(Roles = "Teacher")]
        public async Task<IActionResult> GetTeacherStudents()
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var students = await _context.RegularClasses
                .AsNoTracking()
                .Where(c => c.TeacherId == teacherId.Value && c.Status != "Cancelled")
                .Select(c => c.Student!)
                .Distinct()
                .Where(s => s.IsActive)
                .OrderBy(s => s.FullName)
                .Select(s => new { s.Id, s.FullName, s.Email, s.ClassYear })
                .ToListAsync();

            return Ok(students);
        }

        [HttpPost("assign")]
        [Authorize(Roles = "Teacher")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaximumPdfSize)]
        public async Task<IActionResult> AssignHomework(
            [FromForm] int studentId,
            [FromForm] string title,
            [FromForm] string? description,
            [FromForm] DateTime? dueDate,
            IFormFile file)
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var validationError = await ValidatePdfAsync(file);
            if (validationError != null) return BadValidation(validationError);

            if (string.IsNullOrWhiteSpace(title))
                return BadRequest(new { message = "Homework title is required." });

            var isAssigned = await _context.RegularClasses
                .AsNoTracking()
                .AnyAsync(c => c.TeacherId == teacherId.Value &&
                               c.StudentId == studentId &&
                               c.Status != "Cancelled");
            if (!isAssigned)
                return StatusCode(403, new { message = "This student is not assigned to you." });

            var storedPath = await _fileStorage.SaveAsync(file, "original");
            var now = DateTime.UtcNow;

            var assignment = new HomeworkAssignment
            {
                TeacherId = teacherId.Value,
                StudentId = studentId,
                Title = title.Trim(),
                Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = Path.GetFileName(storedPath),
                FilePath = storedPath,
                AssignedDate = now,
                DueDate = dueDate,
                Status = "Pending",
                CreatedDate = now,
                UpdatedDate = now
            };

            _context.HomeworkAssignments.Add(assignment);
            await _context.SaveChangesAsync();

            return Ok(await BuildResponseAsync(assignment.HomeworkId));
        }

        [HttpGet("teacher")]
        [Authorize(Roles = "Teacher")]
        public async Task<IActionResult> GetTeacherHomework()
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var assignments = await _context.HomeworkAssignments
                .AsNoTracking()
                .Include(a => a.Student)
                .Include(a => a.Submissions)
                .Include(a => a.Teacher)
                .Where(a => a.TeacherId == teacherId.Value)
                .OrderByDescending(a => a.AssignedDate)
                .ToListAsync();

            return Ok(assignments.Select(BuildResponse).ToList());
        }

        [HttpGet("teacher/submissions")]
        [Authorize(Roles = "Teacher")]
        public async Task<IActionResult> GetTeacherSubmissions()
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var assignments = await _context.HomeworkAssignments
                .AsNoTracking()
                .Include(a => a.Student)
                .Include(a => a.Submissions)
                .Include(a => a.Teacher)
                .Where(a => a.TeacherId == teacherId.Value)
                .Where(a => a.Submissions.Any())
                .OrderByDescending(a => a.UpdatedDate)
                .ToListAsync();

            return Ok(assignments.Select(BuildResponse).ToList());
        }

        [HttpGet("student")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> GetStudentHomework()
        {
            try
            {
                var studentId = GetStudentId();
                if (studentId == null) return Unauthorized(new { message = "Unable to identify student from token." });

                var assignments = await _context.HomeworkAssignments
                    .AsNoTracking()
                    .Include(a => a.Student)
                    .Include(a => a.Submissions)
                    .Include(a => a.Teacher)
                    .Where(a => a.StudentId == studentId.Value)
                    .OrderByDescending(a => a.AssignedDate)
                    .ToListAsync();

                return Ok(assignments.Select(BuildResponse).ToList());
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = "An error occurred while retrieving homework assignments.",
                    error = ex.Message,
                    details = ex.InnerException?.Message
                });
            }
        }

        [HttpGet("{id:long}/download")]
        [Authorize(Roles = "Student,Teacher")]
        public async Task<IActionResult> DownloadOriginal(long id)
        {
            try
            {
                var assignment = await _context.HomeworkAssignments
                    .AsNoTracking()
                    .Include(a => a.Teacher)
                    .FirstOrDefaultAsync(a => a.HomeworkId == id);
                if (assignment == null) return NotFound();

                if (!await CanAccessAssignmentAsync(assignment))
                    return Forbid();

                var file = await _fileStorage.OpenAsync(assignment.FilePath);
                return File(file.Stream, file.ContentType, assignment.OriginalFileName);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = "An error occurred while downloading the homework file.",
                    error = ex.Message,
                    details = ex.InnerException?.Message
                });
            }
        }

        [HttpPost("{id:long}/submit")]
        [Authorize(Roles = "Student")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaximumPdfSize)]
        public async Task<IActionResult> SubmitHomework(long id, [FromForm] string? studentComments, IFormFile file)
        {
            var studentId = GetStudentId();
            if (studentId == null) return Unauthorized();

            var assignment = await _context.HomeworkAssignments
                .AsTracking()
                .Include(a => a.Submissions)
                .FirstOrDefaultAsync(a => a.HomeworkId == id);
            if (assignment == null) return NotFound();
            if (assignment.StudentId != studentId.Value) return Forbid();

            var now = DateTime.UtcNow;
            if (assignment.DueDate.HasValue && now > assignment.DueDate.Value &&
                !assignment.Submissions.Any())
                return BadRequest(new { message = "The submission deadline has passed." });

            var validationError = await ValidatePdfAsync(file);
            if (validationError != null) return BadValidation(validationError);

            var latest = assignment.Submissions.OrderByDescending(s => s.SubmissionDate).FirstOrDefault();
            if (latest != null &&
                latest.ReviewedDate == null &&
                assignment.DueDate.HasValue &&
                now > assignment.DueDate.Value)
                return BadRequest(new { message = "The submission deadline has passed." });

            var storedPath = await _fileStorage.SaveAsync(file, "submissions");
            var submission = new HomeworkSubmission
            {
                HomeworkId = assignment.HomeworkId,
                StudentId = studentId.Value,
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = Path.GetFileName(storedPath),
                FilePath = storedPath,
                SubmissionDate = now,
                StudentComments = string.IsNullOrWhiteSpace(studentComments) ? null : studentComments.Trim(),
                CreatedDate = now,
                UpdatedDate = now
            };

            _context.HomeworkSubmissions.Add(submission);
            assignment.Status = "Submitted";
            assignment.UpdatedDate = now;
            await _context.SaveChangesAsync();

            return Ok(await BuildResponseAsync(assignment.HomeworkId));
        }

        [HttpGet("{id:long}/submission")]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> GetStudentSubmission(long id)
        {
            try
            {
                var studentId = GetStudentId();
                if (studentId == null) return Unauthorized(new { message = "Unable to identify student from token." });

                var assignment = await _context.HomeworkAssignments
                    .AsNoTracking()
                    .Include(a => a.Submissions)
                    .FirstOrDefaultAsync(a => a.HomeworkId == id);
                if (assignment == null) return NotFound();
                if (assignment.StudentId != studentId.Value) return Forbid();

                var latest = assignment.Submissions.OrderByDescending(s => s.SubmissionDate).FirstOrDefault();
                return Ok(latest == null ? null : BuildSubmission(latest));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = "An error occurred while retrieving the submission.",
                    error = ex.Message,
                    details = ex.InnerException?.Message
                });
            }
        }

        [HttpGet("{id:long}/submission/download")]
        [Authorize(Roles = "Teacher")]
        public async Task<IActionResult> DownloadSubmission(long id)
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var assignment = await _context.HomeworkAssignments
                .AsNoTracking()
                .Include(a => a.Submissions)
                .FirstOrDefaultAsync(a => a.HomeworkId == id);
            if (assignment == null) return NotFound();
            if (assignment.TeacherId != teacherId.Value) return Forbid();

            var submission = assignment.Submissions.OrderByDescending(s => s.SubmissionDate).FirstOrDefault();
            if (submission == null) return NotFound(new { message = "No submission has been uploaded." });

            var file = await _fileStorage.OpenAsync(submission.FilePath);
            return File(file.Stream, file.ContentType, submission.OriginalFileName);
        }

        [HttpPost("{id:long}/review")]
        [Authorize(Roles = "Teacher")]
        public async Task<IActionResult> ReviewHomework(long id, [FromBody] ReviewHomeworkRequest request)
        {
            var teacherId = GetTeacherId();
            if (teacherId == null) return Unauthorized();

            var assignment = await _context.HomeworkAssignments
                .AsTracking()
                .Include(a => a.Submissions)
                .FirstOrDefaultAsync(a => a.HomeworkId == id);
            if (assignment == null) return NotFound();
            if (assignment.TeacherId != teacherId.Value) return Forbid();

            var submission = assignment.Submissions.OrderByDescending(s => s.SubmissionDate).FirstOrDefault();
            if (submission == null)
                return BadRequest(new { message = "The student has not submitted this homework." });

            var now = DateTime.UtcNow;
            submission.TeacherFeedback = string.IsNullOrWhiteSpace(request.Feedback) ? null : request.Feedback.Trim();
            submission.ReviewedDate = now;
            submission.UpdatedDate = now;
            assignment.Status = "Reviewed";
            assignment.UpdatedDate = now;
            await _context.SaveChangesAsync();

            return Ok(await BuildResponseAsync(assignment.HomeworkId));
        }

        private async Task<bool> CanAccessAssignmentAsync(HomeworkAssignment assignment)
        {
            var role = User.FindFirst(ClaimTypes.Role)?.Value;
            if (role == "Teacher")
            {
                var teacherId = GetTeacherId();
                return teacherId.HasValue && assignment.TeacherId == teacherId.Value;
            }
            if (role == "Student")
            {
                var studentId = GetStudentId();
                return studentId.HasValue && assignment.StudentId == studentId.Value;
            }
            return false;
        }

        private long? GetTeacherId()
        {
            var value = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return long.TryParse(value, out var id) ? id : null;
        }

        private int? GetStudentId()
        {
            var value = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }

        private async Task<string?> ValidatePdfAsync(IFormFile file)
        {
            if (file == null || file.Length == 0) return "A PDF file is required.";
            if (file.Length > MaximumPdfSize) return "PDF file must be 10 MB or smaller.";
            if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                return "Only PDF files are accepted.";
            if (!string.Equals(file.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
                return "The uploaded file must be a PDF.";

            await using var stream = file.OpenReadStream();
            var header = new byte[5];
            var bytesRead = await stream.ReadAsync(header.AsMemory(0, 5));
            if (bytesRead < 5 ||
                header[0] != 0x25 || header[1] != 0x50 || header[2] != 0x44 ||
                header[3] != 0x46 || header[4] != 0x2D)
                return "The uploaded file content is not a valid PDF.";

            return null;
        }

        private IActionResult BadValidation(string message) => BadRequest(new { message });

        private async Task<HomeworkResponseDto?> BuildResponseAsync(long homeworkId)
        {
            var assignment = await _context.HomeworkAssignments
                .AsNoTracking()
                .Include(a => a.Teacher)
                .Include(a => a.Student)
                .Include(a => a.Submissions)
                .FirstOrDefaultAsync(a => a.HomeworkId == homeworkId);
            return assignment == null ? null : BuildResponse(assignment);
        }

        private HomeworkResponseDto BuildResponse(HomeworkAssignment assignment)
        {
            var latestSubmission = assignment.Submissions
                .OrderByDescending(s => s.SubmissionDate)
                .FirstOrDefault();
            var status = latestSubmission == null
                ? (assignment.DueDate.HasValue && assignment.DueDate.Value < DateTime.UtcNow ? "Overdue" : "Pending")
                : (latestSubmission.ReviewedDate.HasValue ? "Reviewed" : "Submitted");

            return new HomeworkResponseDto
            {
                HomeworkId = assignment.HomeworkId,
                TeacherId = assignment.TeacherId,
                TeacherName = assignment.Teacher?.FullName ?? string.Empty,
                StudentId = assignment.StudentId,
                StudentName = assignment.Student?.FullName ?? string.Empty,
                Title = assignment.Title,
                Description = assignment.Description,
                OriginalFileName = assignment.OriginalFileName,
                AssignedDate = assignment.AssignedDate,
                DueDate = assignment.DueDate,
                Status = status,
                Submission = latestSubmission == null ? null : BuildSubmission(latestSubmission)
            };
        }

        private static HomeworkSubmissionDto BuildSubmission(HomeworkSubmission submission)
        {
            return new HomeworkSubmissionDto
            {
                SubmissionId = submission.SubmissionId,
                OriginalFileName = submission.OriginalFileName,
                SubmissionDate = submission.SubmissionDate,
                StudentComments = submission.StudentComments,
                TeacherFeedback = submission.TeacherFeedback,
                ReviewedDate = submission.ReviewedDate
            };
        }
    }
}
