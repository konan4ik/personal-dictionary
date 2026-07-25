using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/start")]
public class StartCommand: ICommand
{
    public async Task ExecuteAsync(
        ITelegramBotClient client,
        string args,
        Message message,
        CancellationToken cancellationToken)
    {
        await client.SendMessage(message.Chat, "Бог авп!", cancellationToken: cancellationToken);
    }
}