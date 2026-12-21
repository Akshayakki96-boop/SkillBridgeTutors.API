using System.Text;
using System.Text;
using System.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SkillBridgeTutors.API.Data;
using SkillBridgeTutors.API.Interfaces;
using SkillBridgeTutors.API.Repository;
using SkillBridgeTutors.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions =>
        {
            // Retry up to 10 times for transient Azure SQL errors (e.g. auto-pause wake-up)
            // This helps with the initial connection after auto-pause hibernation
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 10,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null);

            // Increase command timeout to 60s to handle auto-pause wake-up and complex queries
            sqlOptions.CommandTimeout(60);

            // Optimize for Azure SQL performance
            sqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
        });

    // Use AsNoTracking by default for read-only queries (must be overridden when needed)
    options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
});

// Repositories
builder.Services.AddScoped<ILeadRepository, LeadRepository>();
builder.Services.AddScoped<IDemoRepository, DemoRepository>();
builder.Services.AddScoped<ICallRecordRepository, CallRecordRepository>();
builder.Services.AddScoped<IRegularClassRepository, RegularClassRepository>();
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<ITeacherRepository, TeacherRepository>();
builder.Services.AddScoped<ITeacherAvailabilityRepository, TeacherAvailabilityRepository>();

// Services
builder.Services.AddHttpClient<IRetellService, RetellService>();
builder.Services.AddHttpClient<IRazorpayService, RazorpayService>();

// Email provider - using Resend only
builder.Services.AddHttpClient<IEmailProvider, ResendEmailProvider>();

builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();
builder.Services.AddScoped<IGoogleCalendarService, GoogleCalendarService>();
builder.Services.AddScoped<IClassSchedulingService, ClassSchedulingService>();
builder.Services.AddScoped<IHomeworkFileStorage, LocalHomeworkFileStorage>();

// JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = builder.Configuration["Jwt:Issuer"],
            ValidAudience            = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

// Controllers
builder.Services.AddControllers();

// Swagger with JWT support
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "SkillBridge Tutors API", Version = "v1" });

    // Add JWT Bearer input to Swagger UI
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "Bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Enter your JWT token. Example: Bearer eyJhbGci..."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
            "https://skillbridgetutors.com",
            "https://www.skillbridgetutors.com",
            "http://localhost:3000",
            "https://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// Apply pending migrations automatically and ensure schema is up-to-date
try
{
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

        logger.LogInformation("==== DATABASE INITIALIZATION STARTED ====");
        logger.LogInformation("Database: {Database}", dbContext.Database.GetDbConnection().Database);

        try
        {
            logger.LogInformation("Ensuring database schema is up-to-date...");

            // Use the helper to ensure schema is correct
            await SchemaMigrationHelper.EnsureStudentsTableSchemaAsync(dbContext, logger);

            // Then apply any pending migrations
            logger.LogInformation("Applying pending Entity Framework migrations...");
            try
            {
                dbContext.Database.Migrate();
                logger.LogInformation("✓ EF Core migrations applied successfully");
            }
            catch (Exception migrEx)
            {
                logger.LogWarning(migrEx, "⚠ Warning during migration application - schema may have been updated manually");
            }

            logger.LogInformation("==== DATABASE INITIALIZATION COMPLETED SUCCESSFULLY ====");
        }
        catch (Exception schemaEx)
        {
            logger.LogError(schemaEx, "❌ Error during schema initialization");
            throw;
        }
    }
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "❌ An error occurred during database initialization");
    // Continue - the application should still start
}

// Swagger
app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();