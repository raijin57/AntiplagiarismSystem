namespace FileStoringService.Services.Abstractions
{
    public interface IFileStorageService
    {
        Task<int> StoreFileAsync(byte[] fileData, string fileName, string studentName, string assignmentId);
        Task<byte[]?> GetFileAsync(int fileId);
        Task<Models.FileEntity?> GetFileEntityAsync(int fileId);
        Task<List<Models.FileEntity>> GetFilesByAssignmentAsync(string assignmentId);
    }
}
