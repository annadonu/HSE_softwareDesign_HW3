using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AnalyzeService.Models;
using AnalyzeService.UseCases;
using Microsoft.EntityFrameworkCore;


namespace AnalyzeService.Infrastructure;

public sealed class ReportService(
    AnalyzeDbContext db,
    IStoreApi storeApi,
    IProjectAnalyzer analyzer) : IReportService
{
    private const int MaxEntries = 2_000;
    private const long MaxArchiveBytes = 64L * 1024 * 1024;
    private const long MaxExpandedBytes = 100L * 1024 * 1024;
    private const long MaxEntryBytes = 2L * 1024 * 1024;
    private const int MaxReadPerCandidate = 64 * 1024;
    private const double MaxCompressionRatio = 200;

    public async Task<BuildReportDto> AnalyzeAsync(SubmissionToAnalyze request, CancellationToken ct)
    {
        using var response = await DownloadArtifactAsync(request.ArtifactId, ct);

        string language;
        IReadOnlyList<CheckResult> checks;

        try
        {
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var archiveBuffer = new MemoryStream();
            await CopyWithLimitAsync(source, archiveBuffer, MaxArchiveBytes, ct);

            if (archiveBuffer.Length == 0)
                throw new InvalidDataException("The ZIP archive is empty.");

            archiveBuffer.Position = 0;
            using var archive = new ZipArchive(archiveBuffer, ZipArchiveMode.Read, leaveOpen: true);

            if (archive.Entries.Count == 0)
                throw new InvalidDataException("The ZIP archive contains no entries.");
            if (archive.Entries.Count > MaxEntries)
                throw new InvalidDataException($"The ZIP archive contains more than {MaxEntries} entries.");

            long expandedBytes = 0;
            var files = new List<ProjectFile>();

            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(entry.Name))
                    continue;

                if (entry.Length > MaxEntryBytes)
                    throw new InvalidDataException($"Entry '{entry.FullName}' exceeds the per-file limit of 2 MiB.");

                expandedBytes = checked(expandedBytes + entry.Length);
                if (expandedBytes > MaxExpandedBytes)
                    throw new InvalidDataException("The expanded ZIP size exceeds 100 MiB.");

                if (entry.Length > 0 && entry.CompressedLength == 0)
                    throw new InvalidDataException($"Entry '{entry.FullName}' has an invalid compressed size.");

                if (entry.CompressedLength > 0
                    && (double)entry.Length / entry.CompressedLength > MaxCompressionRatio)
                    throw new InvalidDataException($"Entry '{entry.FullName}' has a suspicious compression ratio.");

                // Entries are never extracted to disk; paths are labels only, so Zip Slip is not applicable.
                var normalizedPath = entry.FullName.Replace('\\', '/');
                if (!IsCandidate(normalizedPath))
                    continue;

                await using var entryStream = entry.Open();
                using var reader = new StreamReader(entryStream, Encoding.UTF8, true);
                var buffer = new char[MaxReadPerCandidate];
                var count = await reader.ReadBlockAsync(buffer.AsMemory(0, buffer.Length), ct);
                files.Add(new ProjectFile(normalizedPath, new string(buffer, 0, count)));
            }

            (language, checks) = analyzer.Analyze(files);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or OverflowException)
        {
            language = "unknown";
            checks = new[] { new CheckResult("archive-integrity", false, ex.Message) };
        }

        return await SaveReportAsync(request, language, checks, ct);
    }

    public async Task<BuildReportDto?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var report = await db.BuildReports.FirstOrDefaultAsync(item => item.Id == id, ct);
        return report is null ? null : Map(report);
    }

    public async Task<BuildReportDto?> GetBySubmissionAsync(Guid submissionId, CancellationToken ct)
    {
        var report = await db.BuildReports.FirstOrDefaultAsync(item => item.SubmissionId == submissionId, ct);
        return report is null ? null : Map(report);
    }

    public async Task<IReadOnlyList<BuildReportDto>> GetByAssignmentAsync(string assignmentId, CancellationToken ct)
    {
        var reports = await db.BuildReports
            .Where(item => item.AssignmentId == assignmentId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(ct);
        return reports.Select(Map).ToArray();
    }

    private async Task<HttpResponseMessage> DownloadArtifactAsync(Guid artifactId, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await storeApi.DownloadArtifactAsync(artifactId, ct);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException("Store timed out while returning the artifact.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException("Store is unavailable while returning the artifact.", ex);
        }

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            response.Dispose();
            throw new KeyNotFoundException("The artifact does not exist in Store.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var statusCode = response.StatusCode;
            response.Dispose();
            throw new HttpRequestException($"Store returned HTTP {(int)statusCode} while downloading the artifact.");
        }

        return response;
    }

    private async Task<BuildReportDto> SaveReportAsync(
        SubmissionToAnalyze request,
        string language,
        IReadOnlyList<CheckResult> checks,
        CancellationToken ct)
    {
        // A transaction-scoped PostgreSQL advisory lock serializes upserts for one submission.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var lockKey = request.SubmissionId.ToString("N");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))", ct);

        var report = await db.BuildReports.FirstOrDefaultAsync(
            item => item.SubmissionId == request.SubmissionId, ct);

        if (report is null)
        {
            report = new BuildReport { SubmissionId = request.SubmissionId };
            db.BuildReports.Add(report);
        }

        report.AssignmentId = request.AssignmentId;
        report.StudentName = request.StudentName;
        report.Language = language;
        report.Success = checks.Count > 0 && checks.All(check => check.Passed);
        report.Status = report.Success ? "success" : "failed";
        report.DetailsJson = JsonSerializer.Serialize(checks);
        report.CreatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Map(report);
    }

    private static async Task CopyWithLimitAsync(Stream source, Stream destination, long limit, CancellationToken ct)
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
                throw new InvalidDataException("The ZIP archive exceeds the 64 MiB compressed-size limit.");

            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    private static bool IsCandidate(string path)
    {
        var extension = Path.GetExtension(path);
        var fileName = Path.GetFileName(path);
        return extension.Equals(".cs", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".py", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".sln", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".slnx", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("pyproject.toml", StringComparison.OrdinalIgnoreCase)
            || fileName.Equals("requirements.txt", StringComparison.OrdinalIgnoreCase);
    }

    private static BuildReportDto Map(BuildReport report)
    {
        var checks = JsonSerializer.Deserialize<List<CheckResult>>(report.DetailsJson) ?? new List<CheckResult>();
        return new BuildReportDto(
            report.Id,
            report.SubmissionId,
            report.AssignmentId,
            report.StudentName,
            report.Language,
            report.Status,
            report.Success,
            checks,
            report.CreatedAt);
    }
}
