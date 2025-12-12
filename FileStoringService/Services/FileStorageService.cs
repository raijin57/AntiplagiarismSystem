using FileStoringService.Models;
using FileStoringService.Services.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace FileStoringService.Services
{
    public class FileStorageService : IFileStorageService
    {
        private readonly ApplicationDbContext _context;

        public FileStorageService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<int> StoreFileAsync(byte[] fileData, string fileName, string studentName, string assignmentId)
        {
            var fileEntity = new FileEntity 
            { 
                FileName = fileName, 
                FileData = fileData,
                StudentName = studentName,
                AssignmentId = assignmentId,
                SubmittedAt = DateTime.UtcNow
            };
            _context.Files.Add(fileEntity);
            await _context.SaveChangesAsync();
            return fileEntity.Id;
        }

        public async Task<byte[]?> GetFileAsync(int fileId)
        {
            var file = await _context.Files.FindAsync(fileId);
            return file?.FileData;
        }

        public async Task<FileEntity?> GetFileEntityAsync(int fileId)
        {
            return await _context.Files.FindAsync(fileId);
        }

        public async Task<List<FileEntity>> GetFilesByAssignmentAsync(string assignmentId)
        {
            return await _context.Files
                .Where(f => f.AssignmentId == assignmentId)
                .OrderBy(f => f.SubmittedAt)
                .ToListAsync();
        }
    }
}