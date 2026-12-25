using System.Text.Json;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.Constants;

namespace TelegramBot.Commands;

[CommandName("/quiz")]
public class QuizCommand(QuizService quizService, IConnectionMultiplexer connectionMultiplexer): ICommand
{
    private readonly IDatabase _redisDb = connectionMultiplexer.GetDatabase();
    
    private static readonly InlineKeyboardMarkup QuizMarkup = new InlineKeyboardMarkup()
        .AddButton("Показать ответ", CallbackData.QuizEdit);
    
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
        
        var wordDefinition = await quizService
            .GetRandomEntry(message.From.Id, cancellationToken);
        
        if (wordDefinition == null)
        {
            await client.SendMessage(
                message.Chat.Id,
                "У вас нет добавленных слов",
                cancellationToken: cancellationToken);
            return;
        }
    
        var sentMessage = await client.SendMessage(
            message.Chat, 
            wordDefinition.Word, 
            replyMarkup: QuizMarkup, 
            cancellationToken: cancellationToken);
    
        var jsonString = JsonSerializer.Serialize(wordDefinition);
        
        var redisKey = $"quiz:{message.From.Id}:{sentMessage.Id}:{sentMessage.Chat.Id}";
        
        await _redisDb.StringSetAsync(
            redisKey,
            jsonString, 
            TimeSpan.FromHours(12));
    }
}