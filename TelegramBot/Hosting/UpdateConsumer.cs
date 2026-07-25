using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace TelegramBot.Hosting;

public class UpdateConsumer(IServiceScopeFactory scopeFactory,
    ITelegramBotClient botClient,
    ChannelReader<Update> reader): BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var worker1 = CreateWorker(cancellationToken);
        var worker2 = CreateWorker(cancellationToken);
        var worker3 = CreateWorker(cancellationToken);

        await Task.WhenAll(worker1, worker2, worker3);
    }
    
    private async Task CreateWorker(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var update = await reader.ReadAsync(cancellationToken);
            await ProcessUpdate(update, cancellationToken);
        }
    }
    
    private async Task ProcessUpdate(Update update, CancellationToken cancellationToken)
    {
        var scope = scopeFactory.CreateScope();
        var updateHandler = scope.ServiceProvider.GetRequiredService<UpdateHandler>();
        
        try
        {
            await updateHandler.HandleUpdateAsync(botClient, update, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            
        }
        catch (Exception ex)
        {
            try
            {
                await updateHandler.HandleErrorAsync(botClient, ex, HandleErrorSource.HandleUpdateError, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // ignored
            }
        }
    }
}