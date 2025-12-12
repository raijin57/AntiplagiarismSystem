using FileAnalysisService.Data;
using FileAnalysisService.Models;
using FileAnalysisService.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Linq;
using System.Net.Http.Json;

namespace FileAnalysisService.Services
{
    public class FileAnalysisService : IFileAnalysisService
    {
        private readonly AnalysisDbContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FileAnalysisService> _logger;

        public FileAnalysisService(
            AnalysisDbContext context,
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            IServiceScopeFactory scopeFactory,
            ILogger<FileAnalysisService> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task<AnalysisReport> AnalyzeFileAsync(byte[] fileData, int workId, string assignmentId)
        {
            var reportId = Guid.NewGuid().ToString();
            
            var reportEntity = new ReportEntity
            {
                WorkId = workId,
                ReportId = reportId,
                Status = "Pending",
                IsPlagiarismDetected = false,
                CreatedAt = DateTime.UtcNow,
                MatchedFiles = Array.Empty<string>()
            };
            
            _context.Reports.Add(reportEntity);
            await _context.SaveChangesAsync();

            // Анализ запускаем в фоне, чтобы не блокировать отдачу workId
            _ = Task.Run(async () =>
            {
                using var scope = _scopeFactory.CreateScope();
                var scopedContext = scope.ServiceProvider.GetRequiredService<AnalysisDbContext>();

                try
                {
                    var existingReport = await scopedContext.Reports.FirstOrDefaultAsync(r => r.ReportId == reportId);
                    if (existingReport == null)
                        return;

                    var isPlagiarism = await CheckForPlagiarismAsync(fileData, assignmentId, workId);
                    var matchedFiles = isPlagiarism
                        ? await GetMatchedFilesAsync(assignmentId, workId)
                        : Array.Empty<string>();

                    byte[] wordCloudImage = Array.Empty<byte>();
                    try 
                    {
                        var text = System.Text.Encoding.UTF8.GetString(fileData);
                        wordCloudImage = await GenerateWordCloudAsync(text);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Word cloud generation failed");
                    }

                    existingReport.Status = "Completed";
                    existingReport.IsPlagiarismDetected = isPlagiarism;
                    existingReport.MatchedFiles = matchedFiles;
                    existingReport.WordCloudImage = wordCloudImage.Length > 0 ? wordCloudImage : null;

                    await scopedContext.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to finish analysis for work {WorkId}", workId);

                    var existingReport = await scopedContext.Reports.FirstOrDefaultAsync(r => r.ReportId == reportId);
                    if (existingReport != null)
                    {
                        existingReport.Status = "Failed";
                        await scopedContext.SaveChangesAsync();
                    }
                }
            });

            return new AnalysisReport
            {
                ReportId = reportId,
                IsPlagiarismDetected = false,
                Status = "Pending",
                MatchedFiles = Array.Empty<string>()
            };
        }

        private async Task<bool> CheckForPlagiarismAsync(byte[] fileData, string assignmentId, int currentWorkId)
        {
            var httpClient = _httpClientFactory.CreateClient();
            var fileStoringServiceUrl = _configuration["FileStoringService:BaseUrl"] ?? "http://filestoringservice:8080";
            
            try
            {
                var currentWorkResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/{currentWorkId}");
                if (!currentWorkResponse.IsSuccessStatusCode)
                    return false;

                var currentWork = await currentWorkResponse.Content.ReadFromJsonAsync<WorkInfo>();
                if (currentWork == null)
                    return false;

                var allWorksResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/assignment/{assignmentId}");
                if (!allWorksResponse.IsSuccessStatusCode)
                    return false;

                var allWorks = await allWorksResponse.Content.ReadFromJsonAsync<List<WorkInfo>>();
                if (allWorks == null || allWorks.Count <= 1)
                    return false;

                var currentFileText = System.Text.Encoding.UTF8.GetString(fileData).ToLowerInvariant();
                var currentFileHash = ComputeSimpleHash(currentFileText);

                // Смотрим только более ранние сдачи этого задания
                foreach (var work in allWorks)
                {
                    if (work.WorkId == currentWorkId)
                        continue;

                    if (work.SubmittedAt > currentWork.SubmittedAt)
                        continue;

                    var fileResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/{work.WorkId}/download");
                    if (!fileResponse.IsSuccessStatusCode)
                        continue;

                    var fileBytes = await fileResponse.Content.ReadAsByteArrayAsync();
                    var fileText = System.Text.Encoding.UTF8.GetString(fileBytes).ToLowerInvariant();
                    var fileHash = ComputeSimpleHash(fileText);

                    if (fileHash == currentFileHash)
                        return true;

                    var similarity = CalculateSimilarity(currentFileText, fileText);
                    if (similarity > 0.9)
                        return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private async Task<string[]> GetMatchedFilesAsync(string assignmentId, int currentWorkId)
        {
            var httpClient = _httpClientFactory.CreateClient();
            var fileStoringServiceUrl = _configuration["FileStoringService:BaseUrl"] ?? "http://filestoringservice:8080";
            var matchedFiles = new List<string>();
            
            try
            {
                var currentWorkResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/{currentWorkId}");
                if (!currentWorkResponse.IsSuccessStatusCode)
                    return Array.Empty<string>();

                var currentWork = await currentWorkResponse.Content.ReadFromJsonAsync<WorkInfo>();
                if (currentWork == null)
                    return Array.Empty<string>();

                var allWorksResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/assignment/{assignmentId}");
                if (!allWorksResponse.IsSuccessStatusCode)
                    return Array.Empty<string>();

                var allWorks = await allWorksResponse.Content.ReadFromJsonAsync<List<WorkInfo>>();
                if (allWorks == null)
                    return Array.Empty<string>();

                var currentFileResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/{currentWorkId}/download");
                if (!currentFileResponse.IsSuccessStatusCode)
                    return Array.Empty<string>();

                var currentFileBytes = await currentFileResponse.Content.ReadAsByteArrayAsync();
                var currentFileText = System.Text.Encoding.UTF8.GetString(currentFileBytes).ToLowerInvariant();
                var currentFileHash = ComputeSimpleHash(currentFileText);

                // Отбираем только более ранние работы по тому же заданию
                foreach (var work in allWorks)
                {
                    if (work.WorkId == currentWorkId || work.SubmittedAt > currentWork.SubmittedAt)
                        continue;

                    var fileResponse = await httpClient.GetAsync($"{fileStoringServiceUrl}/api/file/{work.WorkId}/download");
                    if (!fileResponse.IsSuccessStatusCode)
                        continue;

                    var fileBytes = await fileResponse.Content.ReadAsByteArrayAsync();
                    var fileText = System.Text.Encoding.UTF8.GetString(fileBytes).ToLowerInvariant();
                    var fileHash = ComputeSimpleHash(fileText);

                    if (fileHash == currentFileHash || CalculateSimilarity(currentFileText, fileText) > 0.9)
                    {
                        matchedFiles.Add($"WorkId: {work.WorkId}, Student: {work.StudentName}, Submitted: {work.SubmittedAt}");
                    }
                }
            }
            catch
            {
            }

            return matchedFiles.ToArray();
        }

        private string ComputeSimpleHash(string text)
        {
            var hash = 0;
            foreach (var c in text)
            {
                hash = ((hash << 5) - hash) + c;
                hash = hash & hash;
            }
            return hash.ToString();
        }

        private double CalculateSimilarity(string text1, string text2)
        {
            if (string.IsNullOrEmpty(text1) || string.IsNullOrEmpty(text2))
                return 0;

            var words1 = text1.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var words2 = text2.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToHashSet();

            var intersection = words1.Intersect(words2).Count();
            var union = words1.Union(words2).Count();

            return union > 0 ? (double)intersection / union : 0;
        }

        public async Task<AnalysisReport?> GetReportAsync(int workId)
        {
            var report = await _context.Reports
                .Where(r => r.WorkId == workId)
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync();

            if (report == null)
                return null;

            return new AnalysisReport
            {
                ReportId = report.ReportId,
                IsPlagiarismDetected = report.IsPlagiarismDetected,
                Status = report.Status,
                MatchedFiles = report.MatchedFiles ?? Array.Empty<string>(),
                WordCloudImageBase64 = report.WordCloudImage != null ? Convert.ToBase64String(report.WordCloudImage) : null
            };
        }

        public async Task<List<AnalysisReport>> GetReportsByWorkIdAsync(int workId)
        {
            var reports = await _context.Reports
                .Where(r => r.WorkId == workId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return reports.Select(r => new AnalysisReport
            {
                ReportId = r.ReportId,
                IsPlagiarismDetected = r.IsPlagiarismDetected,
                Status = r.Status,
                MatchedFiles = r.MatchedFiles ?? Array.Empty<string>(),
                WordCloudImageBase64 = r.WordCloudImage != null ? Convert.ToBase64String(r.WordCloudImage) : null
            }).ToList();
        }

        private async Task<byte[]> GenerateWordCloudAsync(string text)
        {
            try
            {
                var httpClient = _httpClientFactory.CreateClient();
                // Ограничиваем текст, чтобы не сломать API и не превысить лимиты
                var limitedText = text.Length > 10000 ? text.Substring(0, 10000) : text;

                var request = new
                {
                    format = "png",
                    width = 800,
                    height = 600,
                    fontScale = 30,
                    scale = "linear",
                    removeStopwords = true,
                    minWordLength = 4,
                    text = limitedText
                };

                var response = await httpClient.PostAsJsonAsync("https://quickchart.io/wordcloud", request);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsByteArrayAsync();
                }
                else 
                {
                     _logger.LogWarning("QuickChart API returned {StatusCode}", response.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate word cloud");
            }
            return Array.Empty<byte>();
        }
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