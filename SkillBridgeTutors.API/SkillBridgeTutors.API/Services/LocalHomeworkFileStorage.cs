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
            var fullPath = GetPathWithinRoot(filePath);

            Stream stream = File.Open(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Task.FromResult<(Stream, string, string)>((stream, "application/pdf", Path.GetFileName(fullPath)));
        }

        public Task DeleteAsync(string filePath, CancellationToken cancellationToken = default)
        {
            var fullPath = GetPathWithinRoot(filePath);
            if (File.Exists(fullPath))
                File.Delete(fullPath);
            return Task.CompletedTask;
        }

        private string GetPathWithinRoot(string filePath)
        {
            var fullRootPath = Path.GetFullPath(_rootPath);
            var fullPath = Path.GetFullPath(filePath);
            var relativePath = Path.GetRelativePath(fullRootPath, fullPath);
            if (relativePath == "." ||
                relativePath == ".." ||
                relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                Path.IsPathRooted(relativePath))
                throw new UnauthorizedAccessException("The requested file is outside the homework storage directory.");

            return fullPath;
        }
    }
}
