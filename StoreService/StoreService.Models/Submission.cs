namespace StoreService.Models;

public sealed class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string StudentName { get; set; } = string.Empty;
    public string AssignmentId { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public Guid ArtifactId { get; set; }
    public Artifact? Artifact { get; set; }
}
