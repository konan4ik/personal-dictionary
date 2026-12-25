using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shared.Data.Enums;
using Shared.DTOs;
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
                    new InputTextMessageContent(definition));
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
            CallbackData.Quiz => EditQuizMessage(message.Chat.Id, message.Id, callbackQuery.Id, cancellationToken),
            CallbackData.QuizBad => AnswerQuizResultQuery(
                message.Chat.Id, 
                message, 
                callbackQuery.Id, 
                QuizResult.Bad,
                cancellationToken),    
            CallbackData.QuizOkay => AnswerQuizResultQuery(message.Chat.Id, message, callbackQuery.Id, QuizResult.Okay, cancellationToken),
            CallbackData.QuizGood => AnswerQuizResultQuery(message.Chat.Id, message, callbackQuery.Id, QuizResult.Good, cancellationToken),
            CallbackData.QuizLearned => AnswerQuizResultQuery(message.Chat.Id, message, callbackQuery.Id, QuizResult.Learned, cancellationToken),
            _ => Task.CompletedTask 
        });
    }

    private async Task AnswerQuizResultQuery(ChatId chatId, 
        Message message, 
        string queryId,
        QuizResult quizResult,
        CancellationToken cancellationToken)
    {
        var entry = await _redisDb.StringGetAsync($"message:{message.Id}");
        if (entry.IsNullOrEmpty)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: queryId,
                text: "Время истекло!", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        await statisticsService.SaveQuizResult(
            JsonSerializer.Deserialize<WordDefinitionDto>(entry.ToString())!,
            quizResult,
            cancellationToken);
        
        await client.EditMessageReplyMarkup(
            chatId, 
            message.Id, 
            replyMarkup: null, 
            cancellationToken: cancellationToken);
        
        await client.AnswerCallbackQuery(
            callbackQueryId: queryId,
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
    
    private async Task EditQuizMessage(ChatId chatId, int messageId, string queryId, CancellationToken cancellationToken)
    {
        var entry = await _redisDb.StringGetAsync($"message:{messageId}");
        
        if (entry.IsNullOrEmpty)
        {
            await client.AnswerCallbackQuery(
                callbackQueryId: queryId,
                text: "Время истекло!", 
                showAlert: false,             
                cancellationToken: cancellationToken
            );
            return;
        }
        
        var wordDef = JsonSerializer.Deserialize<WordDefinitionDto>(entry.ToString());
        
        await client.EditMessageText(
            chatId, 
            messageId, 
            text: wordDef!.ToString(), 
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