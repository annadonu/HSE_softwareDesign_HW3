using System.Net;
using Refit;

namespace Gateway.Host;

public sealed class UpstreamUnavailableException(string service, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Service { get; } = service;
}

public sealed class UpstreamTimeoutException(string service, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Service { get; } = service;
}

public sealed class UpstreamNotFoundException(string service, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Service { get; } = service;
}

public sealed class UpstreamRejectedException(string service, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Service { get; } = service;
}

public sealed class StoreClient(IStoreApi api)
{
    public Task<SubmissionDto> CreateAsync(string student, string assignment, StreamPart file, CancellationToken ct) =>
        Invoke("Store", () => api.CreateSubmissionAsync(student, assignment, file, ct), ct);

    public Task<SubmissionDto> GetAsync(Guid id, CancellationToken ct) =>
        Invoke("Store", () => api.GetSubmissionAsync(id, ct), ct);

    public Task<IReadOnlyList<SubmissionDto>> ListAsync(string assignment, bool latest, CancellationToken ct) =>
        Invoke("Store", () => api.GetSubmissionsAsync(assignment, latest, ct), ct);

    public Task<HttpResponseMessage> DownloadAsync(Guid id, CancellationToken ct) =>
        Invoke("Store", () => api.DownloadArtifactAsync(id, ct), ct);

    internal static async Task<T> Invoke<T>(string service, Func<Task<T>> action, CancellationToken ct)
    {
        try
        {
            return await action();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new UpstreamNotFoundException(service, $"{service} did not find the requested resource.", ex);
        }
        catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
        {
            throw new UpstreamTimeoutException(service, $"{service} request timed out.", ex);
        }
        catch (ApiException ex) when ((int)ex.StatusCode >= 500)
        {
            throw new UpstreamUnavailableException(service, $"{service} returned HTTP {(int)ex.StatusCode}.", ex);
        }
        catch (ApiException ex)
        {
            throw new UpstreamRejectedException(service, $"{service} rejected the request with HTTP {(int)ex.StatusCode}.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new UpstreamTimeoutException(service, $"{service} request timed out.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new UpstreamUnavailableException(service, $"{service} is unavailable.", ex);
        }
    }
}

public sealed class AnalyzeClient(IAnalyzeApi api)
{
    public Task<BuildReportDto> AnalyzeAsync(SubmissionToAnalyze request, CancellationToken ct) =>
        StoreClient.Invoke("Analyze", () => api.AnalyzeAsync(request, ct), ct);

    public Task<BuildReportDto> GetAsync(Guid id, CancellationToken ct) =>
        StoreClient.Invoke("Analyze", () => api.GetReportAsync(id, ct), ct);

    public Task<BuildReportDto> GetBySubmissionAsync(Guid id, CancellationToken ct) =>
        StoreClient.Invoke("Analyze", () => api.GetBySubmissionAsync(id, ct), ct);

    public Task<IReadOnlyList<BuildReportDto>> ListAsync(string assignment, CancellationToken ct) =>
        StoreClient.Invoke("Analyze", () => api.GetByAssignmentAsync(assignment, ct), ct);
}
