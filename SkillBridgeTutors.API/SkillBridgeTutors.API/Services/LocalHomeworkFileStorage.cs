using SkillBridgeTutors.API.Interfaces;

namespace SkillBridgeTutors.API.Services
{
    public class LocalHomeworkFileStorage : IHomeworkFileStorage
    {
        private readonly string _rootPath;

        public LocalHomeworkFileStorage(IConfiguration configuration)
        {
            _rootPath = configuration["Homework:StoragePath"]
                ?? Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "Homework");
            Directory.CreateDirectory(_rootPath);
        }

        public async Task<string> SaveAsync(IFormFile file, string category, CancellationToken cancellationToken = default)
        {
            var categoryPath = Path.Combine(_rootPath, category);
            Directory.CreateDirectory(categoryPath);

            var storedFileName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
            var fullPath = Path.Combine(categoryPath, storedFileName);

            await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.CopyToAsync(stream, cancellationToken);

            return fullPath;
        }

        public Task<(Stream Stream, string ContentType, string FileName)> OpenAsync(string filePath, CancellationToken cancellationToken = default)
        {
            var fullPath = Path.GetFullPath(filePath);
            if (!fullPath.StartsWith(Path.GetFullPath(_rootPath), StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("The requested file is outside the homework storage directory.");

            Stream stream = File.Open(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Task.FromResult<(Stream, string, string)>((stream, "application/pdf", Path.GetFileName(fullPath)));
        }

        public Task DeleteAsync(string filePath, CancellationToken cancellationToken = default)
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
            return Task.CompletedTask;
        }
    }
}
