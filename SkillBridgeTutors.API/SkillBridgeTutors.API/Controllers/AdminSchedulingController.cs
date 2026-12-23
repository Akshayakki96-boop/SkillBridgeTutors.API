using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkillBridgeTutors.API.Data;
using SkillBridgeTutors.API.DTOs;
using SkillBridgeTutors.API.Helpers;
using SkillBridgeTutors.API.Interfaces;
using SkillBridgeTutors.API.Models;
using System.IO;

namespace SkillBridgeTutors.API.Controllers
{
    [ApiController]
    [Route("api/admin/scheduling")]
    [Authorize(Roles = "Admin")]
    public class AdminSchedulingController : ControllerBase
    {
        private readonly IClassSchedulingService _schedulingService;
        private readonly ApplicationDbContext _context;
        private readonly IHomeworkFileStorage _homeworkFileStorage;
        private readonly ILogger<AdminSchedulingController> _logger;

        public AdminSchedulingController(
            IClassSchedulingService schedulingService,
            ApplicationDbContext context,
            IHomeworkFileStorage homeworkFileStorage,
            ILogger<AdminSchedulingController> logger)
        {
            _schedulingService = schedulingService;
            _context = context;
            _homeworkFileStorage = homeworkFileStorage;
            _logger = logger;
        }

        [HttpGet("students")]
        [HttpGet("/api/admin/students")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetStudents([FromQuery] bool? isActive)
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";

            var query = _context.Students
                .AsNoTracking();

            if (isActive.HasValue)
            {
                query = query.Where(student => student.IsActive == isActive.Value);
            }

            var students = await query
                .OrderBy(student => student.FullName)
                .Select(student => new StudentListItemDto
                {
                    Id = student.Id,
                    FullName = student.FullName,
                    Email = student.Email,
                    Phone = student.Phone,
                    ParentFirstName = student.ParentFirstName,
                    ParentLastName = student.ParentLastName,
                    ClassYear = student.ClassYear,
                    Subject = student.Subject,
                    Address = student.Address,
                    IsActive = student.IsActive
                })
                .ToListAsync();

            return Ok(students);
        }

        [HttpPut("students/{id:int}")]
        [HttpPut("/api/admin/students/{id:int}")]
        public async Task<IActionResult> UpdateStudent(int id, [FromBody] UpdateAdminStudentDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.FullName) ||
                string.IsNullOrWhiteSpace(dto.Email) ||
                string.IsNullOrWhiteSpace(dto.Phone))
                return BadRequest(new { message = "Full name, email, and phone are required." });

            var email = dto.Email.Trim();
            if (await _context.Students.AnyAsync(student => student.Id != id && student.Email == email))
                return Conflict(new { message = "A student with this email already exists." });

            var student = await _context.Students
                .AsTracking()
                .FirstOrDefaultAsync(student => student.Id == id);
            if (student == null)
                return NotFound(new { message = "Student not found." });

            student.FullName = dto.FullName.Trim();
            student.Email = email;
            student.Phone = dto.Phone.Trim();
            student.ParentFirstName = PlaceholderText.Clean(dto.ParentFirstName);
            student.ParentLastName = PlaceholderText.Clean(dto.ParentLastName);
            student.ClassYear = PlaceholderText.Clean(dto.ClassYear);
            student.Address = PlaceholderText.Clean(dto.Address);

            await _context.SaveChangesAsync();

            return Ok(new StudentListItemDto
            {
                Id = student.Id,
                FullName = student.FullName,
                Email = student.Email,
                Phone = student.Phone,
                ParentFirstName = student.ParentFirstName,
                ParentLastName = student.ParentLastName,
                ClassYear = student.ClassYear,
                Subject = student.Subject,
                Address = student.Address,
                IsActive = student.IsActive
            });
        }

        [HttpDelete("/api/admin/students/{id:int}")]
        public async Task<IActionResult> DeleteStudent(int id)
        {
            var student = await _context.Students
                .AsTracking()
                .FirstOrDefaultAsync(student => student.Id == id);
            if (student == null)
                return NotFound(new { message = "Student not found." });

            var homeworkIds = await _context.HomeworkAssignments
                .Where(assignment => assignment.StudentId == id)
                .Select(assignment => assignment.HomeworkId)
                .ToListAsync();
            var submissions = await _context.HomeworkSubmissions
                .Where(submission => submission.StudentId == id || homeworkIds.Contains(submission.HomeworkId))
                .ToListAsync();
            var assignmentFiles = await _context.HomeworkAssignments
                .Where(assignment => assignment.StudentId == id)
                .Select(assignment => assignment.FilePath)
                .ToListAsync();
            var filePaths = submissions
                .Select(submission => submission.FilePath)
                .Concat(assignmentFiles)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            _context.HomeworkSubmissions.RemoveRange(submissions);
            _context.HomeworkAssignments.RemoveRange(
                await _context.HomeworkAssignments.Where(assignment => assignment.StudentId == id).ToListAsync());
            _context.ClassAttendances.RemoveRange(
                await _context.ClassAttendances.Where(attendance => attendance.StudentId == id).ToListAsync());
            _context.RegularClasses.RemoveRange(
                await _context.RegularClasses.Where(regularClass => regularClass.StudentId == id).ToListAsync());
            _context.Payments.RemoveRange(
                await _context.Payments.Where(payment => payment.StudentId == id).ToListAsync());
            _context.Students.Remove(student);
            await _context.SaveChangesAsync();

            var failedFileDeletes = 0;
            foreach (var filePath in filePaths)
            {
                try
                {
                    await _homeworkFileStorage.DeleteAsync(filePath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    failedFileDeletes++;
                    _logger.LogError(ex, "Failed to remove a homework file while permanently deleting student {StudentId}.", id);
                }
            }

            if (failedFileDeletes > 0)
                return StatusCode(500, new
                {
                    message = "Student records were deleted, but one or more homework files could not be removed. Contact support to complete file cleanup.",
                    studentDeleted = true
                });

            return NoContent();
        }

        [HttpGet("regular-classes")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetRegularClasses()
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";

            var classes = await _context.RegularClasses
                .AsNoTracking()
                .Include(c => c.Student)
                .Include(c => c.Teacher)
                .OrderByDescending(c => c.StartTime)
                .Select(c => new RegularClassResponseDto
                {
                    ClassId = c.ClassId,
                    StudentId = c.StudentId,
                    StudentName = c.Student == null ? string.Empty : c.Student.FullName,
                    StudentEmail = c.Student == null ? string.Empty : c.Student.Email,
                    TeacherId = c.TeacherId,
                    TeacherName = c.Teacher == null ? string.Empty : c.Teacher.FullName,
                    Subject = c.Subject,
                    StartTime = c.StartTime,
                    EndTime = c.EndTime,
                    RecurrencePattern = c.RecurrencePattern,
                    Status = c.Status,
                    CompletedSessions = _context.ClassAttendances.Count(a =>
                        a.ClassId == c.ClassId &&
                        (a.AttendanceStatus == "Present" || a.AttendanceStatus == "Late")),
                    LastCompletedAt = _context.ClassAttendances
                        .Where(a => a.ClassId == c.ClassId &&
                            (a.AttendanceStatus == "Present" || a.AttendanceStatus == "Late"))
                        .Max(a => (DateTime?)a.AttendedAt),
                    ClassType = c.ClassType,
                    MeetingLink = c.MeetingLink,
                    CreatedAt = c.CreatedAt
                })
                .ToListAsync();

            return Ok(classes);
        }

        /// <summary>
        /// Suggests teachers whose weekly availability covers the requested slot and who have no clashing class.
        /// </summary>
        [HttpGet("suggestions")]
        public async Task<IActionResult> GetSuggestions([FromQuery] ScheduleSuggestionRequestDto request)
        {
            var suggestions = await _schedulingService.GetSuggestionsAsync(request);
            return Ok(suggestions);
        }

        /// <summary>
        /// Admin assigns a teacher to a student as a weekly regular class. A meeting link is generated if none is supplied.
        /// </summary>
        [HttpPost("regular-classes")]
        public async Task<IActionResult> CreateRegularClass([FromBody] CreateRegularClassDto dto)
        {
            var result = await _schedulingService.CreateRegularClassAsync(dto);
            if (result.Class == null)
                return BadRequest(new { message = result.Error });

            var created = result.Class;
            return Ok(new
            {
                created.ClassId,
                created.StudentId,
                created.TeacherId,
                created.Subject,
                created.StartTime,
                created.EndTime,
                created.RecurrencePattern,
                created.Status,
                created.MeetingLink
            });
        }

        [HttpPut("regular-classes/{classId:long}/cancel")]
        public async Task<IActionResult> CancelRegularClass(long classId)
        {
            var regularClass = await _context.RegularClasses
                .AsTracking()
                .FirstOrDefaultAsync(c => c.ClassId == classId);
            if (regularClass == null)
                return NotFound(new { message = "Class not found." });

            if (string.Equals(regularClass.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                return Conflict(new { message = "This class is already cancelled." });

            if (string.Equals(regularClass.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
                regularClass.StartTime <= DateTime.UtcNow)
                return Conflict(new { message = "Only scheduled future classes can be cancelled." });

            regularClass.Status = "Cancelled";
            regularClass.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(new { regularClass.ClassId, regularClass.Status });
        }

        [HttpPost("regular-classes/{classId:long}/complete-session")]
        public async Task<IActionResult> MarkRegularClassSessionCompleted(long classId)
        {
            var regularClass = await _context.RegularClasses
                .FirstOrDefaultAsync(c => c.ClassId == classId);
            if (regularClass == null)
                return NotFound(new { message = "Class not found." });

            if (string.Equals(regularClass.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                return Conflict(new { message = "A cancelled class cannot be marked completed." });

            if (regularClass.EndTime > DateTime.UtcNow)
                return Conflict(new { message = "A class can only be marked completed after it has ended." });

            var now = DateTime.UtcNow;
            var sessionStart = now.Date;
            var sessionEnd = sessionStart.AddDays(1);
            var existingAttendance = await _context.ClassAttendances
                .FirstOrDefaultAsync(a =>
                    a.ClassId == classId &&
                    (a.AttendedAt ?? a.CreatedAt) >= sessionStart &&
                    (a.AttendedAt ?? a.CreatedAt) < sessionEnd);

            if (existingAttendance != null)
            {
                if (existingAttendance.AttendanceStatus == "Present" || existingAttendance.AttendanceStatus == "Late")
                    return Conflict(new { message = "A session has already been recorded for this class today." });

                existingAttendance.AttendanceStatus = "Present";
                existingAttendance.AttendedAt = now;
            }
            else
            {
                _context.ClassAttendances.Add(new ClassAttendance
                {
                    ClassId = regularClass.ClassId,
                    StudentId = regularClass.StudentId,
                    AttendanceStatus = "Present",
                    AttendedAt = now,
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                regularClass.ClassId,
                attendanceStatus = "Present",
                attendedAt = now
            });
        }
    }
}
