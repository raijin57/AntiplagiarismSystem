using FileAnalysisService.Models;

namespace FileAnalysisService.Services.Abstractions
{
    public interface IFileAnalysisService
    {
        Task<AnalysisReport> AnalyzeFileAsync(byte[] fileData, int workId, string assignmentId);
        Task<AnalysisReport?> GetReportAsync(int workId);
        Task<List<AnalysisReport>> GetReportsByWorkIdAsync(int workId);
    }
}
