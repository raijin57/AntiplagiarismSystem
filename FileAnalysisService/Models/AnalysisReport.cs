namespace FileAnalysisService.Models
{
    public class AnalysisReport
    {
        public required string ReportId { get; set; }
        public bool IsPlagiarismDetected { get; set; }
        public required string Status { get; set; }
        public required string[] MatchedFiles { get; set; }
        public string? WordCloudImageBase64 { get; set; }
    }
}
