using Microsoft.AspNetCore.Mvc;
using FileStoringService.Services;
using FileStoringService.Services.Abstractions;
using Microsoft.AspNetCore.Http;

namespace FileStoringService.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FileController : ControllerBase
    {
        private readonly IFileStorageService _fileStorageService;

        public FileController(IFileStorageService fileStorageService)
        {
            _fileStorageService = fileStorageService;
        }

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(object), 200)]
        public async Task<IActionResult> UploadFile([FromForm] UploadFileRequest request)
        {
            if (request.File == null || request.File.Length == 0)
                return BadRequest("File is required");

            if (string.IsNullOrEmpty(request.StudentName))
                return BadRequest("Student name is required");

            if (string.IsNullOrEmpty(request.AssignmentId))
                return BadRequest("Assignment ID is required");

            using (var stream = new MemoryStream())
            {
                await request.File.CopyToAsync(stream);
                var workId = await _fileStorageService.StoreFileAsync(
                    stream.ToArray(), 
                    request.File.FileName,
                    request.StudentName,
                    request.AssignmentId);
                
                return Ok(new { WorkId = workId });
            }
        }

        [HttpGet("{workId}")]
        public async Task<IActionResult> GetWork(int workId)
        {
            var fileEntity = await _fileStorageService.GetFileEntityAsync(workId);
            if (fileEntity == null)
                return NotFound();

            return Ok(new
            {
                WorkId = fileEntity.Id,
                FileName = fileEntity.FileName,
                StudentName = fileEntity.StudentName,
                AssignmentId = fileEntity.AssignmentId,
                SubmittedAt = fileEntity.SubmittedAt
            });
        }

        [HttpGet("{workId}/download")]
        public async Task<IActionResult> DownloadFile(int workId)
        {
            var fileData = await _fileStorageService.GetFileAsync(workId);
            if (fileData == null)
                return NotFound();

            var fileEntity = await _fileStorageService.GetFileEntityAsync(workId);
            return File(fileData, "application/octet-stream", fileEntity?.FileName ?? "file");
        }

        [HttpGet("assignment/{assignmentId}")]
        public async Task<IActionResult> GetFilesByAssignment(string assignmentId)
        {
            var files = await _fileStorageService.GetFilesByAssignmentAsync(assignmentId);
            var result = files.Select(f => new
            {
                WorkId = f.Id,
                FileName = f.FileName,
                StudentName = f.StudentName,
                AssignmentId = f.AssignmentId,
                SubmittedAt = f.SubmittedAt
            }).ToList();
            
            return Ok(result);
        }

        public class UploadFileRequest
        {
            public required IFormFile File { get; set; }
            public required string StudentName { get; set; }
            public required string AssignmentId { get; set; }
        }
    }
}