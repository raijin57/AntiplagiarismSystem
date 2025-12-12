namespace FileStoringService.Models
{
    public class FileEntity
    {
        public int Id { get; set; }
        public required string FileName { get; set; }
        public required byte[] FileData { get; set; }
        public required string StudentName { get; set; }
        public required string AssignmentId { get; set; }
        public DateTime SubmittedAt { get; set; }
    }
}