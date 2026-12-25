using System.Net;
using System.Text;
using System.Text.Json;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/def")]
public class DefCommand(
    DictionaryService dictionaryService, 
    IConnectionMultiplexer connectionMultiplexer): ICommand
{
    private const int TelegramCharLimit = 4000;

    private readonly IDatabase _redisDb = connectionMultiplexer.GetDatabase();
    
    public async Task ExecuteAsync(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        string definition;
        
        try
        {
            definition = await dictionaryService.GetWordDefinition(args, cancellationToken);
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
            await SendInChunks(client, message, definition,  cancellationToken);
            return;
        }
        
        var sentMessage = await client.SendMessage(message.Chat, definition, cancellationToken: cancellationToken);
        
        var parts = definition.Split(" - ", 2);
        var word = parts[0];
        var def = parts[1];
        
        var jsonString = JsonSerializer.Serialize(definition);
        
        await _redisDb.StringSetAsync(
            $"def:{sentMessage.Id}:{sentMessage.Chat}", 
            jsonString, 
            TimeSpan.FromHours(12));
    }
    
    private static async Task SendInChunks(
        ITelegramBotClient client, 
        Message message, 
        string definition,
        CancellationToken cancellationToken)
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