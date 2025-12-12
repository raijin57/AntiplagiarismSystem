namespace FileAnalysisService.Models
{
    public class ReportEntity
    {
        public int Id { get; set; }
        public int WorkId { get; set; }
        public required string ReportId { get; set; }
        public bool IsPlagiarismDetected { get; set; }
        public required string Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public required string[] MatchedFiles { get; set; }
        public byte[]? WordCloudImage { get; set; }
    }
}

