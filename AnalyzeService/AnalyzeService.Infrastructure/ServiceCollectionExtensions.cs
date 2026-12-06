using AnalyzeService.UseCases;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Refit;
namespace AnalyzeService.Infrastructure;
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AnalyzeDbContext>(o=>o.UseNpgsql(config.GetConnectionString("DefaultConnection")));
        services.Configure<StoreApiOptions>(config.GetSection("StoreApi"));
        services.AddRefitClient<IStoreApi>().ConfigureHttpClient((sp,c)=>{var options=sp.GetRequiredService<IOptions<StoreApiOptions>>().Value;c.BaseAddress=new Uri(options.BaseUrl);c.Timeout=TimeSpan.FromSeconds(20);});
        services.AddScoped<IReportService,ReportService>(); services.AddHostedService<DatabaseInitializer>(); return services;
    }
}
