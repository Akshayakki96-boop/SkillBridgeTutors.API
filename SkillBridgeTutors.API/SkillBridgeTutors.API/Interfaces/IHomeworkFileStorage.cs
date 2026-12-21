namespace SkillBridgeTutors.API.Interfaces
{
    public interface IHomeworkFileStorage
    {
        Task<string> SaveAsync(IFormFile file, string category, CancellationToken cancellationToken = default);
        Task<(Stream Stream, string ContentType, string FileName)> OpenAsync(string filePath, CancellationToken cancellationToken = default);
        Task DeleteAsync(string filePath, CancellationToken cancellationToken = default);
    }
}
