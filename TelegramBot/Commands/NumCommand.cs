using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/num")]
public class NumCommand(FormattingService formattingService): ICommand
{
    public async Task ExecuteAsync(
        ITelegramBotClient client, 
        string args, 
        Message message, 
        CancellationToken cancellationToken)
    {
        await client.SendMessage(
            message.Chat, 
            formattingService.FormatDefinitions(args), 
            cancellationToken: cancellationToken);
    }
}