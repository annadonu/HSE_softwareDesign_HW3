using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace AnalyzeService.Infrastructure;
internal sealed class DatabaseInitializer(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken ct) { Exception? last = null; for (var i=0;i<20;i++) { try { using var scope=scopeFactory.CreateScope(); var db=scope.ServiceProvider.GetRequiredService<AnalyzeDbContext>(); await db.Database.EnsureCreatedAsync(ct); return; } catch(Exception ex) { last=ex; await Task.Delay(TimeSpan.FromSeconds(2),ct); } } throw new InvalidOperationException("Analyze database could not be initialized.",last); }
    public Task StopAsync(CancellationToken ct)=>Task.CompletedTask;
}
