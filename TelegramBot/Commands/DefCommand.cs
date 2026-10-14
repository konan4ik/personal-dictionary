using System.Net;
using Shared.Data.Models;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/def")]
public class DefCommand(DefinitionService definitionService): ICommand
{
    private const int TelegramCharLimit = 4000;

    public async Task ExecuteAsync(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        string definition;
        
        try
        {
            definition = await definitionService.GetWordDefinition(args, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await client.SendMessage(
                message.Chat,
                "Определение не найдено",
                cancellationToken: cancellationToken);
            return;
        }

        var chunks = definition.Chunk(TelegramCharLimit)
            .Select(c => new string(c));

        foreach (var chunk in chunks)
        {
            await client.SendMessage(message.Chat, chunk, cancellationToken: cancellationToken);
        }
    }
}