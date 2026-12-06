using Microsoft.Extensions.DependencyInjection;
namespace AnalyzeService.UseCases;
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddUseCases(this IServiceCollection services)
    {
        services.AddSingleton<IProjectTemplate, CSharpProjectTemplate>(); services.AddSingleton<IProjectTemplate, PythonProjectTemplate>();
        services.AddScoped<IProjectAnalyzer, ProjectAnalyzer>(); return services;
    }
}
