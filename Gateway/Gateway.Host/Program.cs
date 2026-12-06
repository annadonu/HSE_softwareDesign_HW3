using Gateway.Host;
using Refit;

var builder = WebApplication.CreateBuilder(args);

const long maxRequestBodySize = 66L * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxRequestBodySize);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    options.MultipartBodyLengthLimit = maxRequestBodySize);
builder.Services.AddAntiforgery();
builder.Services.AddOpenApi("api");

var storeUrl = builder.Configuration["Services:Store"] ?? "http://localhost:5101";
var analyzeUrl = builder.Configuration["Services:Analyze"] ?? "http://localhost:5102";

builder.Services.AddRefitClient<IStoreApi>()
    .ConfigureHttpClient(client =>
    {
        client.BaseAddress = new Uri(storeUrl);
        client.Timeout = TimeSpan.FromSeconds(15);
    });

builder.Services.AddRefitClient<IAnalyzeApi>()
    .ConfigureHttpClient(client =>
    {
        client.BaseAddress = new Uri(analyzeUrl);
        client.Timeout = TimeSpan.FromSeconds(25);
    });

builder.Services.AddScoped<StoreClient>();
builder.Services.AddScoped<AnalyzeClient>();
builder.Services.AddScoped<GatewayService>();

var app = builder.Build();

app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/api.json", "VyshBuild Gateway API v1"));
app.UseAntiforgery();

app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    var (statusCode, title, detail) = exception switch
    {
        UpstreamTimeoutException ex => (StatusCodes.Status504GatewayTimeout, "Upstream timeout", ex.Message),
        UpstreamUnavailableException ex => (StatusCodes.Status503ServiceUnavailable, "Upstream unavailable", ex.Message),
        UpstreamNotFoundException ex => (StatusCodes.Status404NotFound, "Resource not found", ex.Message),
        UpstreamRejectedException ex => (StatusCodes.Status502BadGateway, "Upstream rejected the request", ex.Message),
        KeyNotFoundException ex => (StatusCodes.Status404NotFound, "Resource not found", ex.Message),
        ArgumentException ex => (StatusCodes.Status400BadRequest, "Invalid request", ex.Message),
        InvalidDataException ex => (StatusCodes.Status400BadRequest, "Invalid data", ex.Message),
        _ => (StatusCodes.Status500InternalServerError, "Internal server error", "An unexpected server error occurred.")
    };

    context.Response.StatusCode = statusCode;
    await context.Response.WriteAsJsonAsync(new
    {
        status = statusCode,
        title,
        detail,
        traceId = context.TraceIdentifier
    });
}));

app.MapGatewayEndpoints();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "gateway" }));

app.Run();
