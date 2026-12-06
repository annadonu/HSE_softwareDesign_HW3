using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using StoreService.UseCases;

namespace StoreService.Presentation;

public sealed class CreateSubmissionForm
{
    public string StudentName { get; set; } = string.Empty;
    public string AssignmentId { get; set; } = string.Empty;
    public IFormFile File { get; set; } = default!;
}

public static class StoreEndpoints
{
    public static WebApplication MapStoreEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/internal").WithTags("Store Service");

        group.MapPost("/submissions", async (
            [FromForm] CreateSubmissionForm form,
            IStoreService service,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(form.StudentName)
                || string.IsNullOrWhiteSpace(form.AssignmentId)
                || form.File is null
                || form.File.Length == 0)
            {
                return Results.BadRequest(new
                {
                    message = "StudentName, AssignmentId and a non-empty ZIP file are required."
                });
            }

            if (form.File.Length > 64L * 1024 * 1024)
                return Results.BadRequest(new { message = "ZIP file must not exceed 64 MiB." });

            if (!string.Equals(Path.GetExtension(form.File.FileName), ".zip", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { message = "Only ZIP archives are accepted." });

            try
            {
                await using var stream = form.File.OpenReadStream();
                var submission = await service.CreateSubmissionAsync(
                    new CreateSubmissionCommand(
                        form.StudentName,
                        form.AssignmentId,
                        form.File.FileName,
                        form.File.ContentType,
                        stream,
                        form.File.Length),
                    ct);

                return Results.Created($"/internal/submissions/{submission.Id}", submission);
            }
            catch (InvalidDataException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
        })
        .DisableAntiforgery()
        .WithName("StoreCreateSubmission")
        .WithSummary("Save the ZIP artifact and create a submission")
        .Accepts<CreateSubmissionForm>("multipart/form-data")
        .Produces<SubmissionDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/submissions/{id:guid}", async (
            Guid id,
            IStoreService service,
            CancellationToken ct) =>
        {
            var submission = await service.GetSubmissionAsync(id, ct);
            return submission is null ? Results.NotFound() : Results.Ok(submission);
        }).WithName("StoreGetSubmission");

        group.MapGet("/assignments/{assignmentId}/submissions", async (
            string assignmentId,
            bool? latestOnly,
            IStoreService service,
            CancellationToken ct) =>
            Results.Ok(await service.GetSubmissionsByAssignmentAsync(assignmentId, latestOnly ?? false, ct)))
            .WithName("StoreListSubmissions");

        group.MapGet("/artifacts/{id:guid}/download", async (
            Guid id,
            IStoreService service,
            CancellationToken ct) =>
        {
            var artifact = await service.GetArtifactAsync(id, ct);
            return artifact is null
                ? Results.NotFound()
                : Results.File(artifact.Content, artifact.ContentType, artifact.FileName, enableRangeProcessing: true);
        }).WithName("StoreDownloadArtifact");

        return app;
    }
}
