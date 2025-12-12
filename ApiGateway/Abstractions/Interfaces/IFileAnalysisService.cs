namespace ApiGateway.Abstractions.Interfaces
{
    public interface IFileAnalysisService
    {
        Task<AnalysisReport> GetReportAsync(string workId);
    }

    public class AnalysisReport
    {
        public required string ReportId { get; set; }
        public bool IsPlagiarismDetected { get; set; }
    }
}

