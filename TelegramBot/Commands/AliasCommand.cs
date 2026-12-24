using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/alias")]
public class AliasCommand(AliasService aliasService): ICommand
{
    public async Task ExecuteAsync(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        var expandedWord = await aliasService.GetPuzzle(cancellationToken);
        var puzzle = $"""<span class="tg-spoiler">{expandedWord}</span>""";
        
        await client.SendMessage(
            message.Chat, 
            puzzle, 
            ParseMode.Html, 
            cancellationToken: cancellationToken);
    }
}