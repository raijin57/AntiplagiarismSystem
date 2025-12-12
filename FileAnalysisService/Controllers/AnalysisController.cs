using FileAnalysisService.Services.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace FileAnalysisService.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AnalysisController : ControllerBase
    {
        private readonly IFileAnalysisService _analysisService;

        public AnalysisController(IFileAnalysisService analysisService)
        {
            _analysisService = analysisService;
        }

        [HttpPost("analyze")]
        public async Task<IActionResult> AnalyzeFile([FromBody] AnalyzeRequest request)
        {
            if (request == null || request.FileData == null || request.FileData.Length == 0)
                return BadRequest("File data is required");

            if (request.WorkId <= 0)
                return BadRequest("Work ID is required");

            if (string.IsNullOrEmpty(request.AssignmentId))
                return BadRequest("Assignment ID is required");

            var report = await _analysisService.AnalyzeFileAsync(
                request.FileData,
                request.WorkId,
                request.AssignmentId);

            return Ok(report);
        }

        [HttpGet("works/{workId}/reports")]
        public async Task<IActionResult> GetReports(int workId)
        {
            var reports = await _analysisService.GetReportsByWorkIdAsync(workId);
            return Ok(reports);
        }

        [HttpGet("works/{workId}/report")]
        public async Task<IActionResult> GetLatestReport(int workId)
        {
            var report = await _analysisService.GetReportAsync(workId);
            if (report == null)
                return NotFound();

            return Ok(report);
        }

        [HttpGet("works/{workId}/wordcloud")]
        public async Task<IActionResult> GetWordCloud(int workId)
        {
            var report = await _analysisService.GetReportAsync(workId);
            if (report == null || string.IsNullOrEmpty(report.WordCloudImageBase64))
                return NotFound();

            try
            {
                var bytes = Convert.FromBase64String(report.WordCloudImageBase64);
                if (bytes.Length == 0)
                    return NotFound();

                return File(bytes, "image/png", "wordcloud.png");
            }
            catch (FormatException)
            {
                return NotFound();
            }
        }
    }

    public class AnalyzeRequest
    {
        public required byte[] FileData { get; set; }
        public int WorkId { get; set; }
        public required string AssignmentId { get; set; }
    }
}

