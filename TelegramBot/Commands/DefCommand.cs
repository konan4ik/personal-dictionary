using System.Net;
using System.Text;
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

        if (definition.Length > TelegramCharLimit)
        {
            await SendInChunks(client, message, cancellationToken, definition);
            return;
        }
        
        await client.SendMessage(message.Chat, definition, cancellationToken: cancellationToken);
    }
    
    private async Task SendInChunks(
        ITelegramBotClient client, 
        Message message, 
        CancellationToken cancellationToken, 
        string definition)
    {
        var splitted = definition.Split(' ');
        var builder = new StringBuilder();
        
        foreach (var word in splitted)
        {
            if (builder.Length + word.Length + 1 > TelegramCharLimit)
            {
                await client.SendMessage(message.Chat, builder.ToString(), cancellationToken: cancellationToken);
                builder.Clear();
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }
            
            builder.Append(word);
        }
        
        if (builder.Length > 0)
        {
            await client.SendMessage(message.Chat, builder.ToString(), cancellationToken: cancellationToken);
        } 
    }
}