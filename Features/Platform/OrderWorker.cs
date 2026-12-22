using Microsoft.Data.SqlClient;

namespace Marketplace;

// Runs in the background: gives waiting order parts to free riders and cancels parts that no store
// accepted in time (refunding the customer). The database procedures already dispatch on every rider
// event; this is the safety net that keeps orders moving if anything is missed.
public sealed class OrderWorker(Database db, IConfiguration settings, ILogger<OrderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!db.IsConfigured || !settings.GetValue("Orders:BackgroundWork", true)) return;
        var interval = TimeSpan.FromSeconds(Math.Max(5, settings.GetValue("Orders:DispatchSeconds", 15)));
        int cancelAfter = settings.GetValue("Orders:AutoCancelMinutes", 20);
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await db.ExecuteAsync("dbo.Dispatch_Waiting", stoppingToken);
                if (cancelAfter > 0)
                    await db.ExecuteAsync("dbo.Auto_Cancel_Stale", stoppingToken, Database.Int("@minutes", cancelAfter));
            }
            // Any failure only skips this round. An exception that escaped here would stop the whole website.
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Order worker skipped a round: {Error} {Number}", error.GetType().Name, (error as SqlException)?.Number);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
