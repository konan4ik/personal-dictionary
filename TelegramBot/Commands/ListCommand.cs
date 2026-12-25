using System.Text;
using System.Text.Json;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.DTOs;
using TelegramBot.Extensions;

namespace TelegramBot.Commands;

[CommandName("/list")]
public class ListCommand(
    DefinitionService definitionService, 
    IConnectionMultiplexer connectionMultiplexer): ICommand
{
    private readonly IDatabase _redisDb = connectionMultiplexer.GetDatabase();
    
    private static readonly string JsonString = JsonSerializer.Serialize(new ListState());
        
    private static readonly InlineKeyboardMarkup Markup = new InlineKeyboardMarkup()
        .AddNewRow()    
        .AddButton("10", "list:form:size:10")
        .AddButton("✅ 15", "list:form:size:15")
        .AddButton("20", "list:form:size:20")
        .AddNewRow()
        .AddButton("По алфавиту", "list:form:orderBy:word")
        .AddButton("✅ По дате создания", "list:form:orderBy:recordedAt")
        .AddNewRow()
        .AddButton("✅ По возрастанию", "list:form:toggleDir")
        .AddNewRow()
        .AddButton("Сформировать", "list:send");
    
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

        var userId = message.From.Id;
            
        var sentMessage = await client.SendMessage(
            message.Chat,
            text: """
                  Выберите количество слов на странице, поле и направление сортировки.
                  После окончания выбора нажмите кнопку "Сформировать"
                  """,
            replyMarkup: Markup, 
            cancellationToken: cancellationToken);
        
        var redisKey = $"list:form:{userId}:{sentMessage.Id}:{sentMessage.Chat.Id}";
        
        await _redisDb.StringSetAsync(redisKey, JsonString, TimeSpan.FromHours(12));
    }
}