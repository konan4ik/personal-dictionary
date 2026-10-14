using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TelegramBot.Services;

namespace TelegramBot.Hosting;

public class PollingService(
    ILogger<PollingService> logger,
    UpdateReceiver updateReceiver,
    BotInfo botInfo)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting polling service");
        await StartPolling(cancellationToken);
    }
    
    private async Task StartPolling(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await botInfo.InitializeAsync(cancellationToken);
                logger.LogInformation($"I am {botInfo.Username}");
                await updateReceiver.ReceiveAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError("Polling failed with exception: {Exception}", ex);
                await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            }
        }
    }
}