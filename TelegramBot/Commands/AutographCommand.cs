using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.Constants;

namespace TelegramBot.Commands;

[CommandName("/autograph")]
public class AutographCommand : ICommand
{
    public async Task ExecuteAsync(
        ITelegramBotClient client, 
        string args, 
        Message message,
        CancellationToken cancellationToken)
    {
        await client.SendAnimation(message.Chat, FileUrls.Autograph, cancellationToken: cancellationToken);
    }
}