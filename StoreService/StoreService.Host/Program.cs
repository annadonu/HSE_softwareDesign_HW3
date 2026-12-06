using StoreService.Infrastructure;
using StoreService.Presentation;
using StoreService.UseCases;
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 66 * 1024 * 1024);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 66 * 1024 * 1024);
builder.Services.AddAntiforgery(); builder.Services.AddOpenApi("api"); builder.Services.AddUseCases(); builder.Services.AddInfrastructure(builder.Configuration);
var app = builder.Build(); app.MapOpenApi(); app.UseAntiforgery(); app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/api.json", "Store API v1")); app.MapStoreEndpoints(); app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "store" })); app.Run();
