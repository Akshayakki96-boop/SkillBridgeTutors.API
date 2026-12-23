using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using SkillBridgeTutors.API.Data;
using SkillBridgeTutors.API.DTOs;
using SkillBridgeTutors.API.Helpers;
using SkillBridgeTutors.API.Models;

namespace SkillBridgeTutors.API.Controllers
{
    [ApiController]
    [Route("api/students")]
    [Authorize]
    public class StudentsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public StudentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get student dashboard information including classes and stats
        /// </summary>
        [HttpGet("dashboard")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetDashboard()
        {
            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";

            try
            {
                var studentIdClaim = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                    ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(studentIdClaim, out int studentId))
                {
                    return Unauthorized(new { message = "Invalid or missing student ID" });
                }

                var student = await _context.Students
                    .FirstOrDefaultAsync(s => s.Id == studentId);

                if (student == null)
                {
                    return NotFound(new { message = "Student not found" });
                }

                var now = DateTime.UtcNow;
                var todayStart = now.Date;
                var todayEnd = todayStart.AddDays(1);

                // Get today's classes
                var todaysClasses = await _context.RegularClasses
                    .Where(c => c.StudentId == studentId &&
                        c.Status != "Cancelled" &&
                        c.StartTime >= todayStart && c.StartTime < todayEnd)
                    .Include(c => c.Teacher)
                    .OrderBy(c => c.StartTime)
                    .Select(c => new StudentClassDto
                    {
                        ClassId = c.ClassId,
                        TeacherName = c.Teacher.FullName ?? "Unknown Teacher",
                        Subject = c.Subject ?? string.Empty,
                        StartTime = c.StartTime,
                        EndTime = c.EndTime,
                        MeetingLink = c.MeetingLink,
                        Status = now < c.StartTime ? "Scheduled" : (now >= c.StartTime && now < c.EndTime ? "In Progress" : "Completed"),
                        RecurrencePattern = c.RecurrencePattern
                    })
                    .ToListAsync();

                // Get upcoming classes
                var upcomingClasses = await _context.RegularClasses
                    .Where(c => c.StudentId == studentId &&
                        c.Status != "Cancelled" &&
                        c.StartTime >= todayEnd)
                    .Include(c => c.Teacher)
                    .OrderBy(c => c.StartTime)
                    .Select(c => new StudentClassDto
                    {
                        ClassId = c.ClassId,
                        TeacherName = c.Teacher.FullName ?? "Unknown Teacher",
                        Subject = c.Subject ?? string.Empty,
                        StartTime = c.StartTime,
                        EndTime = c.EndTime,
                        MeetingLink = c.MeetingLink,
                        Status = "Scheduled",
                        RecurrencePattern = c.RecurrencePattern
                    })
                    .ToListAsync();

                // Get past classes
                var pastClasses = await _context.RegularClasses
                    .Where(c => c.StudentId == studentId &&
                        c.Status != "Cancelled" &&
                        c.EndTime < now)
                    .Include(c => c.Teacher)
                    .OrderByDescending(c => c.StartTime)
                    .Select(c => new StudentClassDto
                    {
                        ClassId = c.ClassId,
                        TeacherName = c.Teacher.FullName ?? "Unknown Teacher",
                        Subject = c.Subject ?? string.Empty,
                        StartTime = c.StartTime,
                        EndTime = c.EndTime,
                        MeetingLink = c.MeetingLink,
                        Status = "Completed",
                        RecurrencePattern = c.RecurrencePattern
                    })
                    .ToListAsync();

                var completedPayments = await _context.Payments
                    .Where(p => p.StudentId == studentId && p.Status == PaymentStatus.Completed)
                    .ToListAsync();
                var paidSessions = PaymentSessionCredits.ForCompletedPayments(completedPayments);

                var completedSessions = await _context.ClassAttendances
                    .Where(a => a.StudentId == studentId &&
                        (a.AttendanceStatus == "Present" || a.AttendanceStatus == "Late"))
                    .CountAsync();
                var remainingSessions = Math.Max(0, paidSessions - completedSessions);

                var totalClasses = await _context.RegularClasses
                    .Where(c => c.StudentId == studentId)
                    .CountAsync();

                var dashboard = new StudentDashboardDto
                {
                    StudentId = student.Id,
                    StudentName = student.FullName ?? string.Empty,
                    Email = student.Email ?? string.Empty,
                    Phone = PlaceholderText.Clean(student.Phone) ?? string.Empty,
                    ClassYear = PlaceholderText.Clean(student.ClassYear),
                    Subject = "Maths",
                    TotalClasses = totalClasses,
                    CompletedClasses = completedSessions,
                    UpcomingClasses = upcomingClasses.Count,
                    PaidSessions = paidSessions,
                    CompletedSessions = completedSessions,
                    RemainingSessions = remainingSessions,
                    IsPaymentDue = paidSessions == 0 || remainingSessions <= 4,
                    TodaysClasses = todaysClasses,
                    UpcomingClassesList = upcomingClasses,
                    PastClasses = pastClasses
                };

                return Ok(dashboard);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while fetching dashboard", error = ex.Message });
            }
        }

        private string GetClassStatus(DateTime startTime, DateTime endTime, DateTime now)
        {
            if (now < startTime)
                return "Scheduled";
            if (now >= startTime && now < endTime)
                return "In Progress";
            return "Completed";
        }
    }
}
