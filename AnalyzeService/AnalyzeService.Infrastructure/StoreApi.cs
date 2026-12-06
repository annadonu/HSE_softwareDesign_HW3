using Refit;
namespace AnalyzeService.Infrastructure;
public interface IStoreApi
{
    [Get("/internal/artifacts/{artifactId}/download")]
    Task<HttpResponseMessage> DownloadArtifactAsync(Guid artifactId, CancellationToken cancellationToken = default);
}
public sealed class StoreApiOptions { public string BaseUrl { get; set; } = "http://store-service:8080"; }
