namespace AnalyzeService.Models;
public sealed class BuildReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SubmissionId { get; set; }
    public string AssignmentId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string Language { get; set; } = "unknown";
    public string Status { get; set; } = "failed";
    public bool Success { get; set; }
    public string DetailsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt { get; set; }
}
