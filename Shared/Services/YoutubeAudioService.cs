using System.Diagnostics;
using System.Runtime.CompilerServices;
using Shared.DTOs;

namespace Shared.Services;

public class YoutubeAudioService
{
    public async IAsyncEnumerable<AudioData> ExtractAudio(
        string url, 
        string outputDirectory, 
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var process = CreateYtDlpProcess(url, outputDirectory);
            
        process.Start();
        
        var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
        
        while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
        {
            var thumbnailPath = Path.ChangeExtension(line.Trim(), "jpg");
            var audioData = new AudioData(line.Trim(), thumbnailPath);
            yield return audioData;
        }
        
        var error = await standardError;
        
        await process.WaitForExitAsync(cancellationToken);
        
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Yt-dlp exited with code {process.ExitCode}: {error}");
    }

    private Process CreateYtDlpProcess(string url, string outputDirectory)
    {
        var processInfo = new ProcessStartInfo
        {
            FileName = "yt-dlp",
            ArgumentList =
            {
                "-x", 
                "--js-runtimes", "node",
                "--audio-format", "mp3",
                url, 
                "-o", $"{outputDirectory}/%(title)s.%(ext)s",
                "--print", "after_move:filepath",
                "--write-thumbnail",
                "--embed-metadata",
                "--embed-thumbnail",
                "--convert-thumbnails", "jpg"
            },  
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        var process = new Process();
        process.StartInfo = processInfo;
        
        return process;
    }
}