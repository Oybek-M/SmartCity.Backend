// backend/SmartCity.Api/Features/Wialon/WialonBackgroundService.cs
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace SmartCity.Api.Features.Wialon;

public sealed class WialonBackgroundService(
    WialonService                    wialonService,
    IHubContext<WialonHub>           hubContext,
    IOptions<WialonConfig>           opts,
    ILogger<WialonBackgroundService> logger) : BackgroundService
{
    private readonly int _intervalMs = opts.Value.PollIntervalSeconds * 1_000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "WialonBackgroundService ishga tushdi ({Interval}s interval)",
            opts.Value.PollIntervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var vehicles = await wialonService.GetVehiclesAsync(stoppingToken);

                await hubContext.Clients.All.SendAsync(
                    "ReceiveVehicles", vehicles, stoppingToken);

                logger.LogDebug(
                    "Wialon: {Count} mashina SignalR orqali yuborildi", vehicles.Count);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "WialonBackgroundService loop xatosi");
            }

            await Task.Delay(_intervalMs, stoppingToken);
        }

        logger.LogInformation("WialonBackgroundService to'xtatildi");
    }
}
