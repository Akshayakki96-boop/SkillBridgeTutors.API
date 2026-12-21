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
    [Route("api/admin/scheduling")]
    [Authorize(Roles = "Admin")]
    public class AdminSchedulingController : ControllerBase
    {
        private readonly IClassSchedulingService _schedulingService;
        private readonly ApplicationDbContext _context;

        public AdminSchedulingController(IClassSchedulingService schedulingService, ApplicationDbContext context)
        {
            _schedulingService = schedulingService;
            _context = context;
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
                    ClassYear = student.ClassYear,
                    Subject = student.Subject,
                    IsActive = student.IsActive
                })
                .ToListAsync();

            return Ok(students);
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
