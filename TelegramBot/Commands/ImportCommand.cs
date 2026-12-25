using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.DTOs;
using Shared.DTOs.ChatParsing;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/import")]
public class ImportCommand(DefinitionService definitionService, ILogger<ImportCommand> logger): ICommand
{
    private const long MaxFileSizeInBytes = 8 * 1024 * 1024;
    
    public async Task ExecuteAsync(
        ITelegramBotClient client,
        string args,
        Message message, 
        CancellationToken cancellationToken)
    {
        var document = message.Document;
        if (document == null)
        {
            await client.SendMessage(
                message.Chat, 
                "Прикрепите json в формате List<string word, string def, dateTime RecordedAt>",
                cancellationToken: cancellationToken);
            return;
        }
        
        if (document.FileSize > MaxFileSizeInBytes)
        {
            await client.SendMessage(
                message.Chat, 
                "Файл слишком большой", 
                cancellationToken: cancellationToken);
            return;
        }
        
        using var memoryStream = new MemoryStream();
        
        var file = await client.GetFile(document.FileId, cancellationToken);
        if (file.FilePath == null)
        {
            await client.SendMessage(
                message.Chat, 
                "Не удалось получить файл",
                cancellationToken: cancellationToken);
            return;
        }
        
        await client.DownloadFile(file.FilePath, memoryStream, cancellationToken);
        
        memoryStream.Position = 0;
        
        List<MessageDefinition>? msgDefs;
        try
        {
            msgDefs = JsonSerializer
                .Deserialize<List<MessageDefinition>>(memoryStream);
        }
        catch (JsonException ex)
        {
            await client.SendMessage(
                message.Chat, 
                "Неверный формат файла", 
                cancellationToken: cancellationToken);
            logger.LogError(ex, "Произошла ошибка обработки файла");
            return;
        }

        if (msgDefs is null || msgDefs.Count == 0)
        {
            await client.SendMessage(
                message.Chat, 
                "Файл пуст", 
                cancellationToken: cancellationToken);
            return;
        }

        if (message.From is null || message.From.Username is null)
        {
            await client.SendMessage(
                message.Chat, 
                "Невозможно получить айди или юзернейм отправителя", 
                cancellationToken: cancellationToken);
            return;
        }

        try
        {
            await definitionService.ImportDefinitionList(
                message.From.Id,
                message.From.Username,
                msgDefs,
                cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            await client.SendMessage(
                message.Chat, 
                "Произошла ошибка при попытке сохранить данные", 
                cancellationToken: cancellationToken);
            logger.LogError(ex, "Произошла ошибки при попытке сохранить данные");
            return;
        }
        
        await client.SendMessage(
            message.Chat, 
            "Данные успешно сохранены", 
            cancellationToken: cancellationToken);
    }
}