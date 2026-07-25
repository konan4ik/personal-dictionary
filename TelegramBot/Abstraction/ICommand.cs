using Telegram.Bot;
using Telegram.Bot.Types;

namespace TelegramBot.Abstraction;

public interface ICommand
{
    public Task ExecuteAsync(
        ITelegramBotClient client,
        string args, 
        Message message, 
        CancellationToken cancellationToken);
}