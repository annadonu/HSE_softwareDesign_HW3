using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Gateway.Host;

public static class Endpoints
{
    public static WebApplication MapGatewayEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api").WithTags("VyshBuild Gateway");

        api.MapPost("/submissions", async (
            [FromForm] CreateSubmissionForm form,
            GatewayService service,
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
                return Results.BadRequest(new { message = "Only .zip files are accepted." });

            var result = await service.CreateAsync(form, ct);
            return Results.Created($"/api/submissions/{result.Submission.Id}", result);
        })
        .DisableAntiforgery()
        .WithName("CreateSubmission")
        .WithSummary("Upload a homework ZIP and synchronously run analysis")
        .Accepts<CreateSubmissionForm>("multipart/form-data")
        .Produces<SubmissionView>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        api.MapGet("/submissions/{id:guid}", async (
            Guid id,
            GatewayService service,
            CancellationToken ct) => Results.Ok(await service.GetSubmissionAsync(id, ct)))
            .WithName("GetSubmission")
            .WithSummary("Get a submission and its build report, if available")
            .Produces<SubmissionView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        api.MapPost("/submissions/{id:guid}/analyze", async (
            Guid id,
            GatewayService service,
            CancellationToken ct) => Results.Ok(await service.RetryAsync(id, ct)))
            .WithName("RetryAnalysis")
            .WithSummary("Run analysis again for an existing submission")
            .Produces<SubmissionView>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        api.MapGet("/reports/{id:guid}", async (
            Guid id,
            GatewayService service,
            CancellationToken ct) => Results.Ok(await service.GetReportAsync(id, ct)))
            .WithName("GetReport")
            .WithSummary("Get a build report by its identifier")
            .Produces<BuildReportDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        api.MapGet("/assignments/{assignmentId}/reports", async (
            string assignmentId,
            bool? latestOnly,
            GatewayService service,
            CancellationToken ct) => Results.Ok(await service.GetAssignmentReportsAsync(assignmentId, latestOnly ?? false, ct)))
            .WithName("GetAssignmentReports")
            .WithSummary("Get submissions and their build reports for an assignment")
            .Produces<AssignmentReportsView>()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        api.MapGet("/reports/{id:guid}/view", async (
            Guid id,
            GatewayService service,
            CancellationToken ct) =>
        {
            var report = await service.GetReportAsync(id, ct);
            var rows = string.Join("", report.Checks.Select(check =>
                $"<tr><td>{System.Net.WebUtility.HtmlEncode(check.Name)}</td><td class='{(check.Passed ? "ok" : "bad")}'>{(check.Passed ? "PASS" : "FAIL")}</td><td>{System.Net.WebUtility.HtmlEncode(check.Message)}</td></tr>"));
            var color = report.Success ? "#15803d" : "#b91c1c";
            var result = report.Success ? "SUCCESS" : "FAILED";
            var student = System.Net.WebUtility.HtmlEncode(report.StudentName);
            var assignment = System.Net.WebUtility.HtmlEncode(report.AssignmentId);
            var language = System.Net.WebUtility.HtmlEncode(report.Language);

            var html = $@"<!doctype html>
<html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'>
<title>VyshBuild report</title><style>
body{{font:16px system-ui;background:#f3f4f6;margin:0;padding:40px;color:#111827}} .card{{max-width:900px;margin:auto;background:white;border-radius:16px;padding:32px;box-shadow:0 8px 30px #0001}} h1{{margin-top:0}} .status{{color:{color};font-weight:800;font-size:22px}} .meta{{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:12px;margin:24px 0}} .meta div{{background:#f9fafb;padding:14px;border-radius:10px}} table{{width:100%;border-collapse:collapse}} td,th{{text-align:left;padding:12px;border-bottom:1px solid #e5e7eb}} .ok{{color:#15803d;font-weight:700}} .bad{{color:#b91c1c;font-weight:700}}
</style></head><body><main class='card'><h1>VyshBuild · Build report</h1><div class='status'>{result}</div>
<section class='meta'><div><b>Student</b><br>{student}</div><div><b>Assignment</b><br>{assignment}</div><div><b>Language</b><br>{language}</div><div><b>Created</b><br>{report.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC</div></section>
<h2>Checks</h2><table><thead><tr><th>Check</th><th>Result</th><th>Details</th></tr></thead><tbody>{rows}</tbody></table></main></body></html>";

            return Results.Content(html, "text/html; charset=utf-8");
        })
        .WithName("ViewReport")
        .WithSummary("Open a human-readable HTML build report")
        .Produces(StatusCodes.Status200OK, contentType: "text/html")
        .ProducesProblem(StatusCodes.Status404NotFound);

        api.MapGet("/artifacts/{id:guid}/download", async (
            Guid id,
            GatewayService service,
            CancellationToken ct) =>
        {
            var artifact = await service.DownloadAsync(id, ct);
            return Results.File(artifact.Content, artifact.ContentType, artifact.FileName);
        })
        .WithName("DownloadArtifact")
        .WithSummary("Download the original ZIP artifact")
        .Produces(StatusCodes.Status200OK, contentType: "application/zip")
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }
}
