using System.Net;
using System.Text;
using System.Text.Json;
using Shared.DTOs.Definitions;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.Constants;

namespace TelegramBot.Commands;

[CommandName("/def")]
public class DefCommand(
    DictionaryService dictionaryService, 
    IConnectionMultiplexer connectionMultiplexer): ICommand
{
    private const int TelegramCharLimit = 4000;

    private readonly IDatabase _redisDb = connectionMultiplexer.GetDatabase();
    
    public async Task ExecuteAsync(
        ITelegramBotClient client, 
        string args, 
        Message message, 
        CancellationToken cancellationToken)
    {
        if (message.From is null)
        {
            await client.SendMessage(
                message.Chat,
                "Не удалось получить ваш айди",
                cancellationToken: cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(args))
        {
            await client.SendMessage(
                message.Chat,
                "Введите слово",
                cancellationToken: cancellationToken);
            return;
        }
        
        WordDefinitionInput wordDefinitionInput;
        
        try
        {
            wordDefinitionInput = await dictionaryService.GetWordDefinition(args, cancellationToken);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await client.SendMessage(
                message.Chat,
                "Определение не найдено",
                cancellationToken: cancellationToken);
            return;
        }

        var text = wordDefinitionInput.ToString();
        
        var markup = new InlineKeyboardMarkup()
            .AddButton("Сохранить в словарь", CallbackData.DefNewWord);

        Message? sentMessage;
        if (text.Length > TelegramCharLimit)
        {
            sentMessage = await SendInChunks(client, message, text, markup, cancellationToken);
        }
        else
        {
            sentMessage = await client.SendMessage(
                message.Chat, 
                text, 
                replyMarkup: markup, 
                cancellationToken: cancellationToken);
        }
        
        if (sentMessage == null)
            return;
        
        var jsonString = JsonSerializer.Serialize(wordDefinitionInput);
        
        await _redisDb.StringSetAsync(
            $"def:{message.From.Id}:{sentMessage.Id}:{message.Chat.Id}", 
            jsonString, 
            TimeSpan.FromHours(12));
    }
    
    private static async Task<Message?> SendInChunks(
        ITelegramBotClient client, 
        Message message, 
        string text,
        InlineKeyboardMarkup markup,
        CancellationToken cancellationToken)
    {
        var parts = text.Split(' ');
        var builder = new StringBuilder();

        var messageCounter = 0;
        Message? firstMessage = null;
        foreach (var word in parts)
        {
            if (builder.Length + word.Length + 1 > TelegramCharLimit)
            {
                if (messageCounter == 0)
                {
                    firstMessage = await client.SendMessage(
                        message.Chat, 
                        builder.ToString(), 
                        replyMarkup: markup,
                        cancellationToken: cancellationToken);
                }
                else
                {
                    await client.SendMessage(
                        message.Chat, 
                        builder.ToString(), 
                        cancellationToken: cancellationToken);
                }
                
                builder.Clear();
                messageCounter++;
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
        
        return firstMessage;
    }
}