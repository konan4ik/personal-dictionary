using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;

namespace TelegramBot.Hosting;

public class UpdateReceiver(
    ITelegramBotClient botClient,
    ILogger<UpdateReceiver> logger,
    ChannelWriter<Update> channelWriter)
{   
    public async Task ReceiveAsync(CancellationToken cancellationToken)
    { 
        var receiverOptions = new ReceiverOptions() { DropPendingUpdates = true, AllowedUpdates = [] };

        var me = await botClient.GetMe(cancellationToken);
        logger.LogInformation("Start receiving updates for {BotName}", me.Username);

        await ReceiveAsync(receiverOptions, cancellationToken);
    }

    private async Task ReceiveAsync(ReceiverOptions? receiverOptions = null, CancellationToken cancellationToken = default)
    {
        var allowedUpdates = receiverOptions?.AllowedUpdates;
        var limit = receiverOptions?.Limit ?? 100;
        var messageOffset = receiverOptions?.Offset ?? 0;
        var emptyUpdates = Array.Empty<Update>();

        if (receiverOptions?.DropPendingUpdates is true)
        {
            try
            {
                var updates = await botClient.GetUpdates(-1, 1, 0, [], cancellationToken).ConfigureAwait(false);
                messageOffset = updates.Length == 0 ? 0 : updates[^1].Id + 1;
            }
            catch (OperationCanceledException)
            {
                // ignored
            }
        }
        var request = new GetUpdatesRequest
        {
            Limit = limit,
            Offset = messageOffset,
            AllowedUpdates = allowedUpdates,
        };
        
        while (!cancellationToken.IsCancellationRequested)
        {
            request.Timeout = (int)botClient.Timeout.TotalSeconds;

            var updates = emptyUpdates;
            try
            {
                updates = await botClient.SendRequest(request, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, exception.Message);
            }

            foreach (var update in updates)
            {
                request.Offset = update.Id + 1;
                channelWriter.TryWrite(update);
            }
        }
    }
}

