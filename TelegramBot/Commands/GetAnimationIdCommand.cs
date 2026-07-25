using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/getanimationid")]
public class GetAnimationIdCommand: ICommand
{
    public async Task ExecuteAsync(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        var file = File.OpenRead(Path.Combine("Data", "Media", "output3.gif"));
        var msg = await client.SendAnimation(message.Chat, InputFile.FromStream(file), cancellationToken: cancellationToken);
        await client.SendMessage(message.Chat, msg.Animation!.FileId, cancellationToken: cancellationToken);
    }
}