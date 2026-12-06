using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace StoreService.Infrastructure;
internal sealed class DatabaseInitializer(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        Exception? last = null;
        for (var attempt = 1; attempt <= 20; attempt++)
        {
            try { using var scope = scopeFactory.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<StoreDbContext>(); await db.Database.EnsureCreatedAsync(cancellationToken); return; }
            catch (Exception ex) { last = ex; await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken); }
        }
        throw new InvalidOperationException("Store database could not be initialized.", last);
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
