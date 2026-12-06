namespace AnalyzeService.UseCases;

public sealed record SubmissionToAnalyze(
    Guid SubmissionId,
    Guid ArtifactId,
    string AssignmentId,
    string StudentName);

public sealed record CheckResult(string Name, bool Passed, string Message);

public sealed record BuildReportDto(
    Guid Id,
    Guid SubmissionId,
    string AssignmentId,
    string StudentName,
    string Language,
    string Status,
    bool Success,
    IReadOnlyList<CheckResult> Checks,
    DateTimeOffset CreatedAt);

public sealed record ProjectFile(string Path, string Content);

public interface ICheck
{
    string Name { get; }
    CheckResult Run(IReadOnlyList<ProjectFile> files);
}

public interface IProjectTemplate
{
    string Language { get; }
    bool CanHandle(IReadOnlyList<string> files);
    IReadOnlyList<ICheck> Checks { get; }
}

public interface IProjectAnalyzer
{
    (string Language, IReadOnlyList<CheckResult> Checks) Analyze(IReadOnlyList<ProjectFile> files);
}

public interface IReportService
{
    Task<BuildReportDto> AnalyzeAsync(SubmissionToAnalyze request, CancellationToken ct);
    Task<BuildReportDto?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<BuildReportDto?> GetBySubmissionAsync(Guid submissionId, CancellationToken ct);
    Task<IReadOnlyList<BuildReportDto>> GetByAssignmentAsync(string assignmentId, CancellationToken ct);
}
