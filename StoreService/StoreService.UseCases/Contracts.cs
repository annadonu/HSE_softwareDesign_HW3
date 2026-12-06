using StoreService.Models;

namespace StoreService.UseCases;

public sealed record CreateSubmissionCommand(string StudentName, string AssignmentId, string FileName, string ContentType, Stream Content, long SizeBytes);
public sealed record SubmissionDto(Guid Id, string StudentName, string AssignmentId, int AttemptNumber, DateTimeOffset SubmittedAt, Guid ArtifactId, string FileName, long FileSize);
public sealed record ArtifactDownload(Stream Content, string FileName, string ContentType, long SizeBytes);

public interface IStoreService
{
    Task<SubmissionDto> CreateSubmissionAsync(CreateSubmissionCommand command, CancellationToken cancellationToken);
    Task<SubmissionDto?> GetSubmissionAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<SubmissionDto>> GetSubmissionsByAssignmentAsync(string assignmentId, bool latestOnly, CancellationToken cancellationToken);
    Task<ArtifactDownload?> GetArtifactAsync(Guid artifactId, CancellationToken cancellationToken);
}
