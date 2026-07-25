using System.Net;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/def")]
public class DefCommand(DefinitionService definitionService): ICommand
{
    public async Task ExecuteAsync(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        try
        {
            var definition = await definitionService.GetWordDefinition(args, cancellationToken);
            await client.SendMessage(message.Chat, definition, cancellationToken: cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await client.SendMessage(
                message.Chat,
                "Определение не найдено",
                cancellationToken: cancellationToken);
        }
    }
}