using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using AnalyzeService.UseCases;

namespace AnalyzeService.Presentation;

public static class AnalyzeEndpoints
{
    public static WebApplication MapAnalyzeEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/internal/reports").WithTags("Analyze Service");

        group.MapPost("/analyze", async (
            SubmissionToAnalyze request,
            IReportService service,
            CancellationToken ct) =>
        {
            try
            {
                var report = await service.AnalyzeAsync(request, ct);
                return Results.Ok(report);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(new { message = ex.Message });
            }
            catch (TimeoutException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status504GatewayTimeout);
            }
            catch (HttpRequestException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (InvalidDataException ex)
            {
                return Results.UnprocessableEntity(new { message = ex.Message });
            }
        })
        .WithName("AnalyzeSubmission")
        .WithSummary("Analyze a stored artifact and create or update its build report")
        .Produces<BuildReportDto>()
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .ProducesProblem(StatusCodes.Status504GatewayTimeout)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}", async (Guid id, IReportService service, CancellationToken ct) =>
        {
            var report = await service.GetByIdAsync(id, ct);
            return report is null ? Results.NotFound() : Results.Ok(report);
        }).WithName("GetBuildReport");

        group.MapGet("/by-submission/{submissionId:guid}", async (
            Guid submissionId,
            IReportService service,
            CancellationToken ct) =>
        {
            var report = await service.GetBySubmissionAsync(submissionId, ct);
            return report is null ? Results.NotFound() : Results.Ok(report);
        }).WithName("GetReportBySubmission");

        group.MapGet("/by-assignment/{assignmentId}", async (
            string assignmentId,
            IReportService service,
            CancellationToken ct) =>
            Results.Ok(await service.GetByAssignmentAsync(assignmentId, ct)))
            .WithName("GetReportsByAssignment");

        return app;
    }
}
