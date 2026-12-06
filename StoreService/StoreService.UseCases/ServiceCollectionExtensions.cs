using Microsoft.Extensions.DependencyInjection;
namespace StoreService.UseCases;
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddUseCases(this IServiceCollection services) => services;
}
