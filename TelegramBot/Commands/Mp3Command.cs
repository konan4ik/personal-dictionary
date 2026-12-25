using Microsoft.Extensions.Logging;
using Shared.DTOs;
using Shared.DTOs.Youtube;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/mp3")]
public class Mp3Command(YoutubeAudioService youtubeAudioService, ILogger<Mp3Command> logger): ICommand
{
    private static readonly SemaphoreSlim AudioSemaphore = new(5);
    
    private const long MaxSizeInBytes = 1024 * 1024 * 45;
    
    public async Task ExecuteAsync(
        ITelegramBotClient client, 
        string args, 
        Message message, 
        CancellationToken cancellationToken)
    {
        if (!await AudioSemaphore.WaitAsync(0, cancellationToken))
        {
            await client.SendMessage(message.Chat, "Ваш запрос поставлен в очередь", cancellationToken: cancellationToken);
            await AudioSemaphore.WaitAsync(cancellationToken);
        }
        
        try
        {
            await ExtractYoutubeAudioTrack(client, args, message, cancellationToken);
        }
        finally
        {
            AudioSemaphore.Release();
        }
    }
    
    private async Task ExtractYoutubeAudioTrack(
        ITelegramBotClient client, 
        string url, 
        Message message, 
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString();
        var outputDirectory = Path.Combine("/tmp", "tracks", id);
        
        try
        {
            var audioFiles = youtubeAudioService.ExtractAudio(
                url,
                outputDirectory,
                cancellationToken);
            await foreach (var audioInfo in audioFiles)
            {
                await ProcessTrackAsync(client, message.Chat, audioInfo, cancellationToken);
            }
        }
        finally     
        {
            if (Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
        }
    }
    
    private async Task ProcessTrackAsync(
        ITelegramBotClient client,
        ChatId chatId,
        AudioData audioInfo,
        CancellationToken cancellationToken)
    {
        try
        {
            var fileInfo = new FileInfo(audioInfo.FilePath);
                
            if (fileInfo.Length > MaxSizeInBytes)
            {
                await client.SendMessage(
                    chatId,
                    $"Размер файла {fileInfo.Name} слишком большой",
                    cancellationToken: cancellationToken
                );
                return;
            }

            await SendAudioAsync(client, chatId, audioInfo, cancellationToken);
        }
        finally
        {
            DeleteIfExists(audioInfo.FilePath);
            DeleteIfExists(audioInfo.ThumbnailPath);
        }
    }
    
    private static async Task SendAudioAsync(
        ITelegramBotClient client,
        ChatId chatId,
        AudioData audioInfo,
        CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(audioInfo.FilePath);
        await using var thumbnail = File.OpenRead(audioInfo.ThumbnailPath);

        await client.SendAudio(
            chatId,
            audio: file,
            thumbnail: thumbnail,
            cancellationToken: cancellationToken);
    }
    
    private void DeleteIfExists(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при попытке удалить файл: {path}", path);
        }
    }
}