using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shared.DTOs.Definitions;
using Shared.Enums;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.InlineQueryResults;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Constants;
using TelegramBot.Exceptions;
using TelegramBot.Extensions;
using TelegramBot.Services;

namespace TelegramBot.Hosting;

public class UpdateHandler(
    ILogger<UpdateHandler> logger,
    ITelegramBotClient client,
    IConnectionMultiplexer connectionMultiplexer,
    Commander commander,
    BotInfo botInfo,
    IHostApplicationLifetime hostApplicationLifetime,
    StatisticsService statisticsService,
    DictionaryService dictionaryService,
    DefinitionService definitionService,
    IConfiguration configuration)
    : IUpdateHandler
{
    private readonly IDatabase _redisDb = connectionMultiplexer.GetDatabase();
    
    private readonly string _adminId = configuration["AdminID"] ?? 
                                       throw new InvalidOperationException("AdminID is not set");
    
    private static readonly InlineKeyboardMarkup QuizResultMarkup = new InlineKeyboardMarkup()
        .AddNewRow()
        .AddButton(QuizResult.Bad.ToLabel(), CallbackData.QuizBad)
        .AddButton(QuizResult.Okay.ToLabel(), CallbackData.QuizOkay)
        .AddNewRow()
        .AddButton(QuizResult.Good.ToLabel(), CallbackData.QuizGood)
        .AddButton(QuizResult.Learned.ToLabel(), CallbackData.QuizLearned);
    
    private static readonly InlineQueryResultArticle QueryDefNotFound = new(
        "1", 
        "Определение", 
        new InputTextMessageContent("Определение не найдено"));
    
    private static readonly InlineQueryResultCachedGif SanyaQueryResult = new("1", FileUrls.Autograph)
    {
        ReplyMarkup = new InlineKeyboardMarkup().AddButton("СИМПЛ Я ЛЮБЛЮ ТЕБЯ", CallbackData.SimpleLove)
    };
    
    public async Task HandleUpdateAsync(ITelegramBotClient _, Update update, CancellationToken cancellationToken)
    { 
        await (update switch
        {
            { Message: { } message } => OnMessage(message, cancellationToken),
            { CallbackQuery: { } callbackQuery } => OnCallbackQuery(callbackQuery, cancellationToken),
            { InlineQuery: { } inlineQuery } => OnInlineQuery(inlineQuery, cancellationToken),
            _ => UnknownHandlerAsync(update),
        });
    }
    
    private async Task OnMessage(Message message, CancellationToken cancellationToken)
    {
        await (message switch
        {
            { Text: { } textMsg } => OnTextMessage(message, textMsg, cancellationToken),
            { Document: not null } => OnDocument(message, cancellationToken),
            _ => UnknownMessageType(message)
        });
    }

    private async Task OnTextMessage(Message message, string text, CancellationToken cancellationToken)
    {
        if (text.StartsWith('/'))
            await OnCommand(message, text, cancellationToken);
        else
            await OnKeyWord(message, text, cancellationToken);
    }
    
    private async Task OnDocument(Message message, CancellationToken cancellationToken)
    {
        var caption = message.Caption;
        if (caption is null)
            return;
        
        if (caption.StartsWith('/'))
            await OnCommand(message, caption, cancellationToken);
    }
    
    private async Task OnKeyWord(Message message, string text, CancellationToken cancellationToken)
    {
        string emoji;

        if (text.StartsWith("бог авп", StringComparison.OrdinalIgnoreCase))
            emoji = "👍";
        else if (text.StartsWith("я тут один играю", StringComparison.OrdinalIgnoreCase))
            emoji = "🤔";
        else
            return;

        var reaction = new ReactionType[]
        {
            new ReactionTypeEmoji { Emoji = emoji }
        };

        await client.SetMessageReaction(message.Chat.Id, message.MessageId, reaction, cancellationToken: cancellationToken);
    }
    
    private async Task OnCommand(Message message, string text, CancellationToken cancellationToken)
    {
        var space = text.IndexOf(' ');
        if (space < 0) space = text.Length;
        var command = text[..space].ToLower();
        if (command.LastIndexOf('@') is > 0 and var at)
        {
            if (command[(at + 1)..].Equals(botInfo.Username, StringComparison.OrdinalIgnoreCase))
                command = command[..at];
            else
                return;
        }

        var args = text[space..].TrimStart();
        await InvokeCommand(command, args, message, cancellationToken);
    }

    private async Task InvokeCommand(string commandName, string args, Message message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Processing command {Command} with args {Arguments} from {UserId}", commandName, args, message.From!.Id);
        
        await DeleteMessageSafe(message.Chat, message.MessageId, cancellationToken);

        await commander.Execute(client, commandName, args, message, cancellationToken);
    }
    
    private Task UnknownHandlerAsync(Update update)
    {
        logger.LogInformation("Unknown update type: {UpdateType}", update.Type);
        return Task.CompletedTask;
    }
    
    private Task UnknownMessageType(Message message)
    {
        logger.LogInformation("Unknown message type: {MessageType}", message.Type);
        return Task.CompletedTask;
    }
    
    private async Task OnInlineQuery(InlineQuery inlineQuery, CancellationToken cancellationToken)
    {
        logger.LogInformation("Received inline query from: {InlineQueryFromId}", inlineQuery.From.Id);

        var query = inlineQuery.Query.Trim();
        if (query.EndsWith("/def"))
        {
            try
            {
                var definition = await dictionaryService.GetWordDefinition(query[..^4], cancellationToken);
                var queryResult = new InlineQueryResultArticle(
                    "1", 
                    "Определение", 
                    new InputTextMessageContent(definition.ToString()));
                await client.AnswerInlineQuery(inlineQuery.Id, [queryResult], cacheTime: 0, isPersonal: true, cancellationToken: cancellationToken);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                await client.AnswerInlineQuery(inlineQuery.Id, [QueryDefNotFound], cacheTime: 0, isPersonal: true, cancellationToken: cancellationToken);
            }
        }
        else
        {
            await client.AnswerInlineQuery(inlineQuery.Id, [SanyaQueryResult], cacheTime: 0, isPersonal: true, cancellationToken: cancellationToken);
        }
    }
    
    private async Task OnCallbackQuery(CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        await (callbackQuery switch
        {
            { Message: { } message } => OnMessageCallbackQuery(callbackQuery, message, cancellationToken),
            { InlineMessageId: { } _ } => OnInlineMessageCallbackQuery(callbackQuery, cancellationToken),
            _ => Task.CompletedTask
        });
    }

    private async Task OnMessageCallbackQuery(CallbackQuery callbackQuery, Message message, CancellationToken cancellationToken)
    {
        if (callbackQuery.Data is not { } data)
        {
            logger.LogInformation("Received empty callback query");
            return;
        }

        await (data switch
        {
            CallbackData.Quiz => EditQuizMessage(message, callbackQuery, cancellationToken),
            CallbackData.QuizBad => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Bad, cancellationToken),    
            CallbackData.QuizOkay => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Okay, cancellationToken),
            CallbackData.QuizGood => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Good, cancellationToken),
            CallbackData.QuizLearned => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Learned, cancellationToken),
            CallbackData.DefNewWord => AnswerDefQuery(message, callbackQuery, cancellationToken),
            _ when TryParseListQuery(data, out var userId, out var page, out var pageSize) 
                => AnswerListQuery(message, callbackQuery, userId, page, pageSize, cancellationToken),
            _ => Task.CompletedTask 
        });
    }
    
    private static bool TryParseListQuery(string? data, out long userId, out int page, out int pageSize)
    {
        page = 0;
        pageSize = 0;
        userId = 0;
        if (string.IsNullOrEmpty(data) || !data.StartsWith("list:"))
            return false;
        
        var parts = data.Split(':');
        return parts.Length == 4
               && long.TryParse(parts[1], out userId)
               && int.TryParse(parts[2], out page)
               && int.TryParse(parts[3], out pageSize)
               && userId > 0
               && page > 0
               && pageSize > 0;
    }
    
    private async Task AnswerDefQuery(
        Message message, 
        CallbackQuery callbackQuery,
        CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From.Id; 
        var redisKey = $"def:{userId}:{message.Id}:{message.Chat.Id}";
        
        var entry = await _redisDb.StringGetAsync(redisKey);
        
        if (entry.IsNullOrEmpty)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Время истекло!", 
                showAlert: true,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        var wordDefInput = JsonSerializer.Deserialize<WordDefinitionInput>(entry.ToString());
        
        if (wordDefInput is null)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Произошла ошибка", 
                showAlert: true,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await definitionService.AddDefinitionAsync(userId, wordDefInput, cancellationToken);
        
        await _redisDb.KeyDeleteAsync(redisKey);
            
        await client.EditMessageReplyMarkup(
            message.Chat, 
            message.Id, 
            replyMarkup: null, 
            cancellationToken: cancellationToken);
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            text: "Слово сохранено", 
            showAlert: false,             
            cancellationToken: cancellationToken
        );
    }
    
    private async Task AnswerListQuery(
        Message message, 
        CallbackQuery callbackQuery,
        long userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (callbackQuery.From.Id != userId)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                showAlert: true,      
                text: "Не ваш словарь!",
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            showAlert: false,             
            cancellationToken: cancellationToken
        );
        
        pageSize = Math.Max(1, pageSize);
        
        var defPage = await definitionService.GetDefinitionsAsync(
            userId, 
            callbackQuery.From.Username,
            size: pageSize,
            page: page,
            cancellationToken: cancellationToken);
        
        if (defPage.Items.Count == 0)
        {
            await client.EditMessageText(
                message.Chat, 
                message.Id, 
                text: "Ничего не найдено", 
                replyMarkup: null, 
                cancellationToken: cancellationToken);
            return;
        }

        InlineKeyboardMarkup? markup = null;
        
        var total = defPage.TotalCount;
        var lastPage = (int)Math.Ceiling((double)total / pageSize);

        if (lastPage > 1)
        {
            markup = new InlineKeyboardMarkup();
            if (page > 1)
                markup.AddButton("‹", $"list:{userId}:{page - 1}:{pageSize}");
            if (page < lastPage)
                markup.AddButton("›", $"list:{userId}:{page + 1}:{pageSize}");
        }

        var sb = new StringBuilder();
        
        sb.AppendLine($"Всего слов: {total}, стр. {page}/{lastPage}");
        sb.AppendLine();
        sb.AppendLine("| Слово | Записано | Последний результат | Следующий квиз |");
        sb.AppendLine("| :---: | :---: | :---: | :---: |");

        foreach (var item in defPage.Items)
        {
            sb.AppendLine($"| {item.Word} | {item.RecordedAt.ToShortDateString()} | {item.LastQuizResult.ToLabel()} | {item.NextQuizAt} |");
        }

        var input = new InputRichMessage
        {
            Markdown = sb.ToString()
        };
        
        await client.EditMessageText(
            chatId: message.Chat, 
            messageId: message.Id, 
            text: null,
            richMessage: input,
            replyMarkup: markup, 
            cancellationToken: cancellationToken);
    }
    
    private async Task AnswerQuizResultQuery(
        Message message, 
        CallbackQuery callbackQuery,
        QuizResult quizResult,
        CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From.Id;
        var redisKey = $"quiz:{userId}:{message.Id}:{message.Chat.Id}";
        var entry = await _redisDb.StringGetAsync(redisKey);
        
        if (entry.IsNullOrEmpty)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Время истекло!", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }

        var wordDef = JsonSerializer.Deserialize<WordDefinitionRecord>(entry.ToString());

        if (wordDef is null)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Произошла ошибка", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await statisticsService.SaveQuizResult(
            wordDef,
            quizResult,
            cancellationToken);
        
        await _redisDb.KeyDeleteAsync(redisKey);
            
        await client.EditMessageReplyMarkup(
            message.Chat, 
            message.Id, 
            replyMarkup: null, 
            cancellationToken: cancellationToken);
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            text: "Ответ записан", 
            showAlert: false,             
            cancellationToken: cancellationToken
        );
    }
    
    private async Task OnInlineMessageCallbackQuery(CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        if (callbackQuery.Data is not { } data)
        {
            logger.LogInformation("Received empty callback query");
            return;
        }
        
        await (data switch
        {
            CallbackData.SimpleLove => AnswerSimpleInlineQuery(callbackQuery.Id, cancellationToken),
            _ => Task.CompletedTask
        });
    }
    
    private async Task EditQuizMessage(
        Message message, 
        CallbackQuery callbackQuery, 
        CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From.Id;
        var redisKey = $"quiz:{userId}:{message.Id}:{message.Chat.Id}";
        var entry = await _redisDb.StringGetAsync(redisKey);
        
        if (entry.IsNullOrEmpty)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Время истекло!", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        var wordDef = JsonSerializer.Deserialize<WordDefinitionRecord>(entry.ToString());

        if (wordDef is null)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                text: "Произошла ошибка", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await client.EditMessageText(
            message.Chat, 
            message.Id, 
            text: wordDef.ToString(), 
            replyMarkup: QuizResultMarkup, 
            cancellationToken: cancellationToken);
    }
    
    private async Task AnswerSimpleInlineQuery(string queryId, CancellationToken cancellationToken)
    {
        await client.AnswerCallbackQuery(
            callbackQueryId: queryId,
            text: "НАХУЙ ПОШЁЛ!", 
            showAlert: true,             
            cancellationToken: cancellationToken
        );
    }
    
    private async Task DeleteMessageSafe(ChatId chatId, int messageId, CancellationToken cancellationToken)
    {
        try
        {
            await client.DeleteMessage(chatId, messageId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while deleting {MessageId}", messageId);
        }
    }

    public async Task HandleErrorAsync(
        ITelegramBotClient _, 
        Exception exception, 
        HandleErrorSource source,
        CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case BotNotInitializedException:
            {
                logger.LogCritical(exception, "Source: {Source}", source);
                hostApplicationLifetime.StopApplication();
                break;
            }
            default:
            {
                logger.LogError(exception, "Unhandled exception. Source: {Source}", source);
                try
                {
                    await client.SendMessage(
                        _adminId,
                        "Unhandled exception: \n" + exception.Message,
                        cancellationToken:
                        cancellationToken);
                }
                catch (Exception exc)
                {
                    logger.LogError(exc, "Alerting exception:");
                }
                break;
            }
        }
    }
}