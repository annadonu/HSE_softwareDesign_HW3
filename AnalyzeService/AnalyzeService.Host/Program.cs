using AnalyzeService.Infrastructure;
using AnalyzeService.Presentation;
using AnalyzeService.UseCases;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi("api");
builder.Services.AddUseCases();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/api.json", "Analyze API v1"));
app.MapAnalyzeEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "analyze" }));

app.Run();
