using System.Net;
using Refit;

namespace Gateway.Host;

public sealed class GatewayService(StoreClient store, AnalyzeClient analyze)
{
    public async Task<SubmissionView> CreateAsync(CreateSubmissionForm form, CancellationToken ct)
    {
        await using var input = form.File.OpenReadStream();
        var file = new StreamPart(
            input,
            Path.GetFileName(form.File.FileName),
            string.IsNullOrWhiteSpace(form.File.ContentType) ? "application/zip" : form.File.ContentType);

        var submission = await store.CreateAsync(form.StudentName, form.AssignmentId, file, ct);

        try
        {
            var report = await analyze.AnalyzeAsync(
                new SubmissionToAnalyze(submission.Id, submission.ArtifactId, submission.AssignmentId, submission.StudentName),
                ct);
            return new SubmissionView(submission, report.Status, report, null);
        }
        catch (UpstreamUnavailableException ex)
        {
            return Pending(submission, $"Submission was saved, but Analyze is unavailable: {ex.Message}");
        }
        catch (UpstreamTimeoutException ex)
        {
            return Pending(submission, $"Submission was saved, but Analyze timed out: {ex.Message}");
        }
    }

    public async Task<SubmissionView> GetSubmissionAsync(Guid id, CancellationToken ct)
    {
        var submission = await store.GetAsync(id, ct);

        try
        {
            var report = await analyze.GetBySubmissionAsync(id, ct);
            return new SubmissionView(submission, report.Status, report, null);
        }
        catch (UpstreamNotFoundException)
        {
            return Pending(submission, "The build report has not been created yet.");
        }
        catch (UpstreamUnavailableException ex)
        {
            return Pending(submission, $"Analyze is unavailable; submission data is shown without a report. {ex.Message}");
        }
        catch (UpstreamTimeoutException ex)
        {
            return Pending(submission, $"Analyze timed out; submission data is shown without a report. {ex.Message}");
        }
    }

    public async Task<SubmissionView> RetryAsync(Guid id, CancellationToken ct)
    {
        var submission = await store.GetAsync(id, ct);
        var report = await analyze.AnalyzeAsync(
            new SubmissionToAnalyze(submission.Id, submission.ArtifactId, submission.AssignmentId, submission.StudentName),
            ct);
        return new SubmissionView(submission, report.Status, report, null);
    }

    public Task<BuildReportDto> GetReportAsync(Guid id, CancellationToken ct) => analyze.GetAsync(id, ct);

    public async Task<AssignmentReportsView> GetAssignmentReportsAsync(string assignment, bool latestOnly, CancellationToken ct)
    {
        // Store owns submissions. If Store is unavailable, the summary cannot be produced.
        var submissions = await store.ListAsync(assignment, latestOnly, ct);

        try
        {
            var reports = await analyze.ListAsync(assignment, ct);
            var reportsBySubmission = reports.ToDictionary(report => report.SubmissionId);
            var items = submissions.Select(submission =>
                reportsBySubmission.TryGetValue(submission.Id, out var report)
                    ? new AssignmentReportItem(submission, report.Status, report)
                    : new AssignmentReportItem(submission, "pending", null))
                .ToArray();

            return new AssignmentReportsView(assignment, items, null);
        }
        catch (UpstreamUnavailableException ex)
        {
            return WithoutReports(assignment, submissions, $"Analyze is unavailable; submission data is shown without reports. {ex.Message}");
        }
        catch (UpstreamTimeoutException ex)
        {
            return WithoutReports(assignment, submissions, $"Analyze timed out; submission data is shown without reports. {ex.Message}");
        }
    }

    public async Task<(Stream Content, string FileName, string ContentType)> DownloadAsync(Guid artifactId, CancellationToken ct)
    {
        var response = await store.DownloadAsync(artifactId, ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            response.Dispose();
            throw new UpstreamNotFoundException("Store", "The requested artifact was not found.");
        }

        if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
        {
            response.Dispose();
            throw new UpstreamTimeoutException("Store", "Store timed out while returning the artifact.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var statusCode = response.StatusCode;
            response.Dispose();
            throw new UpstreamUnavailableException("Store", $"Store returned HTTP {(int)statusCode}.");
        }

        try
        {
            var stream = await response.Content.ReadAsStreamAsync(ct);
            var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName
                ?? "artifact.zip";
            return (new ResponseOwnedStream(stream, response), fileName.Trim('"'),
                response.Content.Headers.ContentType?.MediaType ?? "application/zip");
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private static SubmissionView Pending(SubmissionDto submission, string warning) =>
        new(submission, "pending", null, warning);

    private static AssignmentReportsView WithoutReports(
        string assignment,
        IReadOnlyList<SubmissionDto> submissions,
        string warning) =>
        new(assignment,
            submissions.Select(submission => new AssignmentReportItem(submission, "pending", null)).ToArray(),
            warning);
}

internal sealed class ResponseOwnedStream(Stream inner, HttpResponseMessage owner) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }
    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken);
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
            owner.Dispose();
        }
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync();
        owner.Dispose();
        GC.SuppressFinalize(this);
    }
}
