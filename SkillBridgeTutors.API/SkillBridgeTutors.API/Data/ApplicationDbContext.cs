using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SkillBridgeTutors.API.Models;

namespace SkillBridgeTutors.API.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Lead> Leads => Set<Lead>();
        public DbSet<DemoSlot> DemoSlots => Set<DemoSlot>();
        public DbSet<DemoBooking> DemoBookings => Set<DemoBooking>();
        public DbSet<CallRecord> CallRecords => Set<CallRecord>();
        public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
        public DbSet<Teacher> Teachers => Set<Teacher>();
        public DbSet<EmailLog> EmailLogs => Set<EmailLog>();
        public DbSet<Student> Students => Set<Student>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<RegularClass> RegularClasses => Set<RegularClass>();
        public DbSet<ClassAttendance> ClassAttendances => Set<ClassAttendance>();
        public DbSet<TeacherAvailability> TeacherAvailabilities => Set<TeacherAvailability>();
        public DbSet<HomeworkAssignment> HomeworkAssignments => Set<HomeworkAssignment>();
        public DbSet<HomeworkSubmission> HomeworkSubmissions => Set<HomeworkSubmission>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure Student entity with all properties
            modelBuilder.Entity<Student>(entity =>
            {
                entity.HasKey(e => e.Id);

                entity.Property(e => e.FullName).IsRequired();
                entity.Property(e => e.Email).IsRequired();
                entity.Property(e => e.PasswordHash).IsRequired();
                entity.Property(e => e.Phone).IsRequired();
                entity.Property(e => e.ParentFirstName).IsRequired(false);
                entity.Property(e => e.ParentLastName).IsRequired(false);
                entity.Property(e => e.ClassYear).IsRequired(false);
                entity.Property(e => e.Subject).IsRequired(false);
                entity.Property(e => e.Address).IsRequired(false);

                // Google OAuth columns
                entity.Property(e => e.GoogleId)
                    .IsRequired(false)
                    .HasColumnType("nvarchar(max)");

                entity.Property(e => e.AuthProvider)
                    .IsRequired(false)
                    .HasColumnType("nvarchar(max)");

                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

                entity.HasIndex(s => s.Email).IsUnique();
            });

            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Student)
                .WithMany(s => s.Payments)
                .HasForeignKey(p => p.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasColumnType("decimal(10,2)");

            modelBuilder.Entity<DemoBooking>()
                .HasOne(b => b.Lead)
                .WithMany(l => l.DemoBookings)
                .HasForeignKey(b => b.LeadId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DemoBooking>()
                .HasOne(b => b.DemoSlot)
                .WithMany()
                .HasForeignKey(b => b.SlotId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DemoBooking>()
                .HasOne(b => b.Teacher)
                .WithMany(t => t.DemoBookings)
                .HasForeignKey(b => b.TeacherId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<CallRecord>()
                .HasOne(c => c.Lead)
                .WithMany(l => l.CallRecords)
                .HasForeignKey(c => c.LeadId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ClassAttendance>()
                .HasOne(a => a.Student)
                .WithMany()
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<TeacherAvailability>()
                .HasOne(a => a.Teacher)
                .WithMany()
                .HasForeignKey(a => a.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HomeworkAssignment>()
                .HasOne(a => a.Teacher)
                .WithMany()
                .HasForeignKey(a => a.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HomeworkAssignment>()
                .HasOne(a => a.Student)
                .WithMany()
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HomeworkSubmission>()
                .HasOne(s => s.Homework)
                .WithMany(a => a.Submissions)
                .HasForeignKey(s => s.HomeworkId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HomeworkSubmission>()
                .HasOne(s => s.Student)
                .WithMany()
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HomeworkAssignment>().HasIndex(a => a.TeacherId);
            modelBuilder.Entity<HomeworkAssignment>().HasIndex(a => a.StudentId);
            modelBuilder.Entity<HomeworkSubmission>().HasIndex(s => s.HomeworkId);
            modelBuilder.Entity<HomeworkSubmission>().HasIndex(s => s.StudentId);
        }
    }
}
