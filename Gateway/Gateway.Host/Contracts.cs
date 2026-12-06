using Microsoft.AspNetCore.Http;
using Refit;
namespace Gateway.Host;
public sealed record SubmissionDto(Guid Id,string StudentName,string AssignmentId,int AttemptNumber,DateTimeOffset SubmittedAt,Guid ArtifactId,string FileName,long FileSize);
public sealed record SubmissionToAnalyze(Guid SubmissionId,Guid ArtifactId,string AssignmentId,string StudentName);
public sealed record CheckResult(string Name,bool Passed,string Message);
public sealed record BuildReportDto(Guid Id,Guid SubmissionId,string AssignmentId,string StudentName,string Language,string Status,bool Success,IReadOnlyList<CheckResult> Checks,DateTimeOffset CreatedAt);
public sealed record SubmissionView(SubmissionDto Submission,string Status,BuildReportDto? Report,string? Warning);
public sealed record AssignmentReportItem(SubmissionDto Submission,string Status,BuildReportDto? Report);
public sealed record AssignmentReportsView(string AssignmentId,IReadOnlyList<AssignmentReportItem> Submissions,string? Warning);
public sealed class CreateSubmissionForm { public string StudentName {get;set;}=string.Empty; public string AssignmentId {get;set;}=string.Empty; public IFormFile File {get;set;}=default!; }
public interface IStoreApi
{
 [Multipart] [Post("/internal/submissions")] Task<SubmissionDto> CreateSubmissionAsync([AliasAs("StudentName")] string studentName,[AliasAs("AssignmentId")] string assignmentId,[AliasAs("File")] StreamPart file,CancellationToken ct=default);
 [Get("/internal/submissions/{id}")] Task<SubmissionDto> GetSubmissionAsync(Guid id,CancellationToken ct=default);
 [Get("/internal/assignments/{assignmentId}/submissions")] Task<IReadOnlyList<SubmissionDto>> GetSubmissionsAsync(string assignmentId,bool latestOnly=false,CancellationToken ct=default);
 [Get("/internal/artifacts/{id}/download")] Task<HttpResponseMessage> DownloadArtifactAsync(Guid id,CancellationToken ct=default);
}
public interface IAnalyzeApi
{
 [Post("/internal/reports/analyze")] Task<BuildReportDto> AnalyzeAsync([Body] SubmissionToAnalyze request,CancellationToken ct=default);
 [Get("/internal/reports/{id}")] Task<BuildReportDto> GetReportAsync(Guid id,CancellationToken ct=default);
 [Get("/internal/reports/by-submission/{submissionId}")] Task<BuildReportDto> GetBySubmissionAsync(Guid submissionId,CancellationToken ct=default);
 [Get("/internal/reports/by-assignment/{assignmentId}")] Task<IReadOnlyList<BuildReportDto>> GetByAssignmentAsync(string assignmentId,CancellationToken ct=default);
}
