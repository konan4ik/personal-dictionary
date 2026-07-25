using System.Text.Json;

namespace ChatParser;

internal static class Program
{
    private static async Task Main()
    {
        var history = await ChatHistoryRetriever.GetHistoryAsync();
        var entries = MessageDefinitionExtractor.ExtractEntries(history);
        await File.WriteAllTextAsync("result.json", JsonSerializer.Serialize(entries));
    }
}