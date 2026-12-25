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
using TelegramBot.DTOs;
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

        var prefix = data.Split(':', 2)[0];

        var task = prefix switch
        {
            "quiz" => HandleQuizCallback(message, callbackQuery, data, cancellationToken),
            "def"  => HandleDefCallback(message, callbackQuery, data, cancellationToken),
            "list" => HandleListCallback(message, callbackQuery, data, cancellationToken),
            _      => Task.CompletedTask
        };
 
        await task;
    }

    private async Task HandleListCallback(
        Message message, 
        CallbackQuery callbackQuery, 
        string data, 
        CancellationToken cancellationToken)
    {
        var task = data switch
        {
            _ when TryParseListEditQuery(
                    data, 
                    out var userId, 
                    out var page, 
                    out var pageSize, 
                    out var orderBy,
                    out var desc)
                => AnswerListEditQuery(message, callbackQuery, userId, page, pageSize, orderBy, desc, cancellationToken),
            _ when data.StartsWith("list:form:")
                => AnswerListFormQuery(message, callbackQuery, data, cancellationToken),
            _ when data.StartsWith("list:send:")
                => AnswerListSendQuery(message, callbackQuery, cancellationToken),
            _ => Task.CompletedTask
        };

        await task;
    }

    private async Task AnswerListSendQuery(
        Message message, 
        CallbackQuery callbackQuery, 
        CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From.Id;
        var redisKey = $"list:form:{userId}:{message.Id}:{message.Chat.Id}";
        
        var jsonStringOld = await _redisDb.StringGetAsync(redisKey);
        await _redisDb.KeyDeleteAsync(redisKey);
        
        var state = JsonSerializer.Deserialize<ListState>(jsonStringOld.ToString()) ?? new ListState();

        var (input, markup) = await GetTableRichMessageAndMarkup(
            userId, 
            1, 
            state.Size, 
            state.OrderBy,
            state.Desc,
            cancellationToken);

        if (input is null)
        {
            await client.SendMessage(
                message.Chat,
                "У вас нет записанных слов",
                cancellationToken: cancellationToken);
            return;
        }
        
        await client.SendRichMessage(
            message.Chat, 
            richMessage: input,
            replyMarkup: markup, 
            cancellationToken: cancellationToken);
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            showAlert: false,             
            cancellationToken: cancellationToken
        );

        await DeleteMessageSafe(message.Chat, message.Id, cancellationToken);
    }

    private async Task AnswerListFormQuery(
        Message message, 
        CallbackQuery callbackQuery, 
        string data,
        CancellationToken cancellationToken)
    {
        var userId = callbackQuery.From.Id;
        var redisKey = $"list:form:{userId}:{message.Id}:{message.Chat.Id}";
        
        var parts = data.Split(':', 4);
        
        var param = parts[2];
        
        var jsonStringOld = await _redisDb.StringGetAsync(redisKey);
        
        var oldState = JsonSerializer.Deserialize<ListState>(jsonStringOld.ToString());
        if (oldState is null)
            return;
        
        ListState? newState = null;
        switch (param)
        {
            case "size": 
                if (!int.TryParse(parts[3], out var size))
                {
                    break;
                }
                newState = oldState with { Size = size };
                
                break;
            case "orderBy": 
                if (parts[3] is not "word" and not "recordedAt")
                {
                    break;
                }
                newState = oldState with { OrderBy = parts[3] };
                
                break;
            case "toggleDir":
                newState = oldState with { Desc = !oldState.Desc };
                
                break;
        }

        if (newState is null)
        {
            await client.AnswerCallbackQuery(
                callbackQuery.Id,
                showAlert: true,
                text: "Неверный параметр",
                cancellationToken: cancellationToken);
            return;
        }
        
        var jsonSizeString = JsonSerializer.Serialize(newState);
        await _redisDb.StringSetAsync(redisKey, jsonSizeString, TimeSpan.FromHours(12));
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            showAlert: false,             
            cancellationToken: cancellationToken
        );

        var markup = GetListFormReplyMarkup(newState);
        
        await client.EditMessageReplyMarkup(
            message.Chat, 
            message.Id, 
            replyMarkup: markup, 
            cancellationToken: cancellationToken);
    }

    private static InlineKeyboardMarkup GetListFormReplyMarkup(ListState listState)
    {
        return new InlineKeyboardMarkup()
            .AddNewRow()    
            .AddButton((listState.Size == 10 ? "✅ " : "" ) + "10", "list:form:size:10")
            .AddButton((listState.Size == 15 ? "✅ " : "" ) + "15", "list:form:size:15")
            .AddButton((listState.Size == 20 ? "✅ " : "" ) + "20", "list:form:size:20")
            .AddNewRow()
            .AddButton((listState.OrderBy == "word" ? "✅" : "" ) + "По алфавиту", "list:form:orderBy:word")
            .AddButton((listState.OrderBy == "recordedAt" ? "✅" : "" ) + "По дате создания", "list:form:orderBy:recordedAt")
            .AddNewRow()
            .AddButton((listState.Desc ? "✅ По убыванию" : "✅ По возрастанию" ), "list:form:toggleDir")
            .AddNewRow()
            .AddButton("Сформировать", "list:form:get");
    }
    
    private async Task HandleDefCallback(Message message, CallbackQuery callbackQuery, string data, CancellationToken cancellationToken)
    {
        if (data == CallbackData.DefNewWord)
        {
            await AnswerDefQuery(message, callbackQuery, cancellationToken);
        }
    }

    private async Task HandleQuizCallback(Message message, CallbackQuery callbackQuery, string data, CancellationToken cancellationToken)
    {
        var task = data switch
        {
            CallbackData.Quiz => EditQuizMessage(message, callbackQuery, cancellationToken),
            CallbackData.QuizBad => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Bad, cancellationToken),
            CallbackData.QuizOkay => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Okay, cancellationToken),
            CallbackData.QuizGood => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Good, cancellationToken),
            CallbackData.QuizLearned => AnswerQuizResultQuery(message, callbackQuery, QuizResult.Learned, cancellationToken),
            _ => Task.CompletedTask
        };

        await task;
    }

    private static bool TryParseListEditQuery(
        string? data, 
        out long userId,
        out int page, 
        out int pageSize,
        out string orderBy,
        out bool desc)
    {
        page = 0;
        pageSize = 0;
        userId = 0;
        desc = false;
        orderBy = "id";
        
        if (string.IsNullOrEmpty(data) || !data.StartsWith("list:edit:"))
            return false;
        
        var parts = data.Split(':');
        if (parts.Length != 7)
            return false;
        
        orderBy = parts[5];
        
        return long.TryParse(parts[2], out userId)
               && int.TryParse(parts[3], out page)
               && int.TryParse(parts[4], out pageSize)
               && bool.TryParse(parts[6], out desc)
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

    private async Task<(InputRichMessage?, InlineKeyboardMarkup?)> GetTableRichMessageAndMarkup(
        long userId,
        int page,
        int pageSize,
        string orderBy,
        bool desc,
        CancellationToken cancellationToken)
    {
        pageSize = Math.Max(1, pageSize);
        
        var defPage = await definitionService.GetDefinitionsAsync(
            userId, 
            size: pageSize,
            page: page,
            orderBy: orderBy,
            desc: desc,
            cancellationToken: cancellationToken);
        
        if (defPage.Items.Count == 0)
        {
            return (null, null);
        }

        var total = defPage.TotalCount;
        var lastPage = (int)Math.Ceiling((double)total / pageSize);

        var markup = new InlineKeyboardMarkup();
        if (lastPage > 1)
        {
            if (page > 1)
                markup.AddButton("‹", $"list:edit:{userId}:{page - 1}:{pageSize}:{orderBy}:{desc}");
            if (page < lastPage)
                markup.AddButton("›", $"list:edit:{userId}:{page + 1}:{pageSize}:{orderBy}:{desc}");
        }

        var sb = new StringBuilder();
        
        sb.AppendLine($"Всего слов: {total}, стр. {page}/{lastPage}");
        sb.AppendLine();
        sb.AppendLine("| Слово | Записано | Последний результат | Следующий квиз |");
        sb.AppendLine("| :---: | :---: | :---: | :---: |");

        foreach (var item in defPage.Items)
        {
            var nextQuizAt = item.NextQuizAt < DateTime.UtcNow ? "Доступен" : item.NextQuizAt.ToString("dd-MM-yyyy");
            var recordedAt = item.RecordedAt.ToString("dd-MM-yyyy");
            sb.AppendLine($"| {item.Word} | {recordedAt} | {item.LastQuizResult.ToLabel()} | {nextQuizAt} |");
        }

        var input = new InputRichMessage
        {
            Markdown = sb.ToString()
        };
        
        return (input, markup);
    }
    
    private async Task AnswerListEditQuery(
        Message message, 
        CallbackQuery callbackQuery,
        long userId,
        int page,
        int pageSize,
        string orderBy,
        bool desc,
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
        
        var (input, markup) = await GetTableRichMessageAndMarkup(
            userId, 
            page, 
            pageSize, 
            orderBy,
            desc,
            cancellationToken);

        if (input == null)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: callbackQuery.Id,
                showAlert: true,        
                text: "Список пуст",
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await client.EditMessageText(
            chatId: message.Chat, 
            messageId: message.Id, 
            text: null,
            richMessage: input,
            replyMarkup: markup, 
            cancellationToken: cancellationToken);
        
        await client.AnswerCallbackQuery(
            callbackQueryId: callbackQuery.Id,
            showAlert: false,             
            cancellationToken: cancellationToken
        );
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