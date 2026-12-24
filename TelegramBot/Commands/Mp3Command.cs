using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;

namespace TelegramBot.Commands;

[CommandName("/mp3")]
public class Mp3Command(YoutubeAudioService youtubeAudioService): ICommand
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
    
    private async Task ExtractYoutubeAudioTrack(ITelegramBotClient client, string args, Message message, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString();
        var outputPath = Path.Combine("/tmp", "tracks", id);
        try
        {
            var audioFiles = youtubeAudioService.ExtractAudio(
                args,
                outputPath,
                cancellationToken);
            await foreach (var audioInfo in audioFiles)
            {
                var fileInfo = new FileInfo(audioInfo.FilePath);
                
                if (fileInfo.Length > MaxSizeInBytes)
                {
                    await client.SendMessage(
                        message.Chat,
                        $"Размер файла {fileInfo.Name} слишком большой",
                        cancellationToken: cancellationToken
                    );
                    
                    continue;
                }
                
                await using var file = File.OpenRead(audioInfo.FilePath);
                await using var thumbnail = File.OpenRead(audioInfo.ThumbnailPath);
                
                await client.SendAudio(
                    message.Chat, 
                    audio: file, 
                    thumbnail: thumbnail, 
                    cancellationToken: cancellationToken); 
            }
        }
        finally     
        {
            if (Directory.Exists(outputPath))
            {
                Directory.Delete(outputPath, true);
            }
        }
    }
}