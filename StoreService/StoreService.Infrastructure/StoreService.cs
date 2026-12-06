using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StoreService.Models;
using StoreService.UseCases;

namespace StoreService.Infrastructure;

public sealed class StoreService(StoreDbContext db, IConfiguration configuration) : IStoreService
{
    private const long MaxFileSize = 64L * 1024 * 1024;
    private readonly string _root = Path.GetFullPath(configuration["Storage:Root"] ?? "/data/artifacts");

    public async Task<SubmissionDto> CreateSubmissionAsync(CreateSubmissionCommand command, CancellationToken ct)
    {
        if (command.SizeBytes <= 0 || command.SizeBytes > MaxFileSize)
            throw new InvalidDataException("The uploaded file must be between 1 byte and 64 MiB.");

        var studentName = command.StudentName.Trim();
        var assignmentId = command.AssignmentId.Trim();
        if (studentName.Length == 0 || assignmentId.Length == 0)
            throw new ArgumentException("StudentName and AssignmentId are required.");

        Directory.CreateDirectory(_root);
        var safeName = Path.GetFileName(command.FileName);
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "submission.zip";

        var artifact = new Artifact
        {
            FileName = safeName,
            ContentType = string.IsNullOrWhiteSpace(command.ContentType) ? "application/zip" : command.ContentType,
            SizeBytes = command.SizeBytes,
            UploadedAt = DateTimeOffset.UtcNow,
            StoragePath = Path.Combine(_root, $"{Guid.NewGuid():N}.zip")
        };

        var submission = new Submission
        {
            StudentName = studentName,
            AssignmentId = assignmentId,
            SubmittedAt = DateTimeOffset.UtcNow,
            ArtifactId = artifact.Id
        };

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);

            // Serialize attempt-number allocation for the same student and assignment.
            var lockKey = $"{studentName.ToUpperInvariant()}|{assignmentId.ToUpperInvariant()}";
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))", ct);

            var normalizedStudentName = studentName.ToUpperInvariant();
            var currentAttempt = await db.Submissions
                .Where(item => item.StudentName.ToUpper() == normalizedStudentName && item.AssignmentId == assignmentId)
                .Select(item => (int?)item.AttemptNumber)
                .MaxAsync(ct);

            submission.AttemptNumber = (currentAttempt ?? 0) + 1;

            await using (var output = new FileStream(
                artifact.StoragePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var copiedBytes = await CopyWithLimitAsync(command.Content, output, MaxFileSize, ct);
                if (copiedBytes != command.SizeBytes)
                    throw new InvalidDataException("The uploaded file size did not match the multipart metadata.");
                await output.FlushAsync(ct);
            }

            db.Artifacts.Add(artifact);
            db.Submissions.Add(submission);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Map(submission, artifact);
        }
        catch
        {
            if (File.Exists(artifact.StoragePath))
                File.Delete(artifact.StoragePath);
            throw;
        }
    }

    public async Task<SubmissionDto?> GetSubmissionAsync(Guid id, CancellationToken ct)
    {
        var item = await db.Submissions
            .Include(submission => submission.Artifact)
            .FirstOrDefaultAsync(submission => submission.Id == id, ct);

        return item?.Artifact is null ? null : Map(item, item.Artifact);
    }

    public async Task<IReadOnlyList<SubmissionDto>> GetSubmissionsByAssignmentAsync(
        string assignmentId,
        bool latestOnly,
        CancellationToken ct)
    {
        var items = await db.Submissions
            .Include(submission => submission.Artifact)
            .Where(submission => submission.AssignmentId == assignmentId)
            .OrderByDescending(submission => submission.SubmittedAt)
            .ToListAsync(ct);

        if (latestOnly)
        {
            items = items
                .GroupBy(submission => submission.StudentName, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(submission => submission.AttemptNumber).First())
                .ToList();
        }

        return items
            .Where(submission => submission.Artifact is not null)
            .Select(submission => Map(submission, submission.Artifact!))
            .ToArray();
    }

    public async Task<ArtifactDownload?> GetArtifactAsync(Guid artifactId, CancellationToken ct)
    {
        var artifact = await db.Artifacts.FirstOrDefaultAsync(item => item.Id == artifactId, ct);
        if (artifact is null || !File.Exists(artifact.StoragePath))
            return null;

        var stream = new FileStream(
            artifact.StoragePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        return new ArtifactDownload(stream, artifact.FileName, artifact.ContentType, artifact.SizeBytes);
    }

    private static async Task<long> CopyWithLimitAsync(Stream source, Stream destination, long limit, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;

        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read == 0)
                break;

            total += read;
            if (total > limit)
                throw new InvalidDataException("The uploaded file exceeds the 64 MiB limit.");

            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        if (total == 0)
            throw new InvalidDataException("The uploaded file is empty.");

        return total;
    }

    private static SubmissionDto Map(Submission submission, Artifact artifact) => new(
        submission.Id,
        submission.StudentName,
        submission.AssignmentId,
        submission.AttemptNumber,
        submission.SubmittedAt,
        artifact.Id,
        artifact.FileName,
        artifact.SizeBytes);
}
