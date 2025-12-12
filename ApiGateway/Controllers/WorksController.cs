using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;
using System.Net;

namespace ApiGateway.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class WorksController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WorksController> _logger;

        public WorksController(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<WorksController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadWork([FromForm] UploadWorkRequest request)
        {
            try
            {
                if (request.File == null || request.File.Length == 0)
                    return BadRequest(new { error = "File is required" });

                if (string.IsNullOrEmpty(request.StudentName))
                    return BadRequest(new { error = "Student name is required" });

                if (string.IsNullOrEmpty(request.AssignmentId))
                    return BadRequest(new { error = "Assignment ID is required" });

                var fileStoringClient = _httpClientFactory.CreateClient();
                var fileStoringUrl = _configuration["FileStoringService:BaseUrl"] ?? "http://localhost:8080";

                using var content = new MultipartFormDataContent();
                content.Add(new StreamContent(request.File.OpenReadStream()), "file", request.File.FileName);
                content.Add(new StringContent(request.StudentName), "studentName");
                content.Add(new StringContent(request.AssignmentId), "assignmentId");

                var uploadResponse = await fileStoringClient.PostAsync($"{fileStoringUrl}/api/file/upload", content);
                
                if (!uploadResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to upload file to FileStoringService: {StatusCode}", uploadResponse.StatusCode);
                    return StatusCode(503, new { error = "File service unavailable" });
                }

                var uploadResult = await uploadResponse.Content.ReadFromJsonAsync<UploadResponse>();
                if (uploadResult == null || uploadResult.WorkId <= 0)
                {
                    return StatusCode(500, new { error = "Invalid response from FileStoringService" });
                }

                var fileResponse = await fileStoringClient.GetAsync($"{fileStoringUrl}/api/file/{uploadResult.WorkId}/download");
                if (!fileResponse.IsSuccessStatusCode)
                {
                    _logger.LogWarning("File uploaded but could not be retrieved for analysis");
                    return StatusCode(503, new { WorkId = uploadResult.WorkId, error = "File retrieval failed for analysis" });
                }

                var fileData = await fileResponse.Content.ReadAsByteArrayAsync();

                var analysisClient = _httpClientFactory.CreateClient();
                var analysisUrl = _configuration["FileAnalysisService:BaseUrl"] ?? "http://localhost:8081";

                var analyzeRequest = new
                {
                    FileData = fileData,
                    WorkId = uploadResult.WorkId,
                    AssignmentId = request.AssignmentId
                };

                var analyzeContent = new StringContent(
                    JsonSerializer.Serialize(analyzeRequest),
                    Encoding.UTF8,
                    "application/json");

                _ = analysisClient.PostAsync($"{analysisUrl}/api/analysis/analyze", analyzeContent)
                    .ContinueWith(task =>
                    {
                        if (task.IsFaulted)
                        {
                            _logger.LogError(task.Exception, "Failed to start analysis");
                        }
                    });

                return Ok(new
                {
                    WorkId = uploadResult.WorkId,
                    StudentName = request.StudentName,
                    AssignmentId = request.AssignmentId,
                    Message = "File uploaded successfully. Analysis started."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading work");
                return StatusCode(503, new { error = "Dependent service unavailable" });
            }
        }

        [HttpGet("{workId}/reports")]
        public async Task<IActionResult> GetReports(int workId)
        {
            try
            {
                var analysisClient = _httpClientFactory.CreateClient();
                var analysisUrl = _configuration["FileAnalysisService:BaseUrl"] ?? "http://localhost:8081";

                var response = await analysisClient.GetAsync($"{analysisUrl}/api/analysis/works/{workId}/reports");
                
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return NotFound(new { error = "Reports not found for this work" });

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to get reports: {StatusCode}", response.StatusCode);
                    return StatusCode(503, new { error = "Analysis service unavailable" });
                }

                var reports = await response.Content.ReadFromJsonAsync<List<AnalysisReport>>();
                return Ok(reports ?? new List<AnalysisReport>());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting reports");
                return StatusCode(503, new { error = "Dependent service unavailable" });
            }
        }

        [HttpGet("{workId}")]
        public async Task<IActionResult> GetWork(int workId)
        {
            try
            {
                var fileStoringClient = _httpClientFactory.CreateClient();
                var fileStoringUrl = _configuration["FileStoringService:BaseUrl"] ?? "http://localhost:8080";

                var response = await fileStoringClient.GetAsync($"{fileStoringUrl}/api/file/{workId}");
                
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return NotFound(new { error = "Work not found" });

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to get work: {StatusCode}", response.StatusCode);
                    return StatusCode(503, new { error = "File service unavailable" });
                }

                var work = await response.Content.ReadFromJsonAsync<WorkInfo>();
                return Ok(work);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting work");
                return StatusCode(503, new { error = "Dependent service unavailable" });
            }
        }

        [HttpGet("{workId}/wordcloud")]
        public async Task<IActionResult> GetWordCloud(int workId)
        {
            try
            {
                var analysisClient = _httpClientFactory.CreateClient();
                var analysisUrl = _configuration["FileAnalysisService:BaseUrl"] ?? "http://localhost:8081";

                var response = await analysisClient.GetAsync($"{analysisUrl}/api/analysis/works/{workId}/wordcloud");

                if (response.StatusCode == HttpStatusCode.NotFound)
                    return NotFound(new { error = "Word cloud not found" });

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to get word cloud: {StatusCode}", response.StatusCode);
                    return StatusCode(503, new { error = "Analysis service unavailable" });
                }

                var bytes = await response.Content.ReadAsByteArrayAsync();
                return File(bytes, "image/png", "wordcloud.png");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting word cloud");
                return StatusCode(503, new { error = "Dependent service unavailable" });
            }
        }
    }

    public class UploadResponse
    {
        public int WorkId { get; set; }
    }

    public class UploadWorkRequest
    {
        public required IFormFile File { get; set; }
        public required string StudentName { get; set; }
        public required string AssignmentId { get; set; }
    }

    public class AnalysisReport
    {
        public required string ReportId { get; set; }
        public bool IsPlagiarismDetected { get; set; }
        public required string Status { get; set; }
        public required string[] MatchedFiles { get; set; }
        public string? WordCloudImageBase64 { get; set; }
    }

    public class WorkInfo
    {
        public int WorkId { get; set; }
        public required string FileName { get; set; }
        public required string StudentName { get; set; }
        public required string AssignmentId { get; set; }
        public DateTime SubmittedAt { get; set; }
    }
}

