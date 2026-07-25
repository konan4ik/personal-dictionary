using System.Text.RegularExpressions;
using Shared.DTOs;
using Shared.Services;

namespace ChatParser;

public static class MessageDefinitionExtractor
{
    private static readonly FormattingService FormattingService = new FormattingService();
    public static List<MessageDefinition> ExtractEntries(List<ChatHistoryRetriever.ChatMessage> messages)
    {
        return messages
            .SelectMany(ParseMessage)
            .ToList();
    }
    
    private static IEnumerable<MessageDefinition> ParseMessage(ChatHistoryRetriever.ChatMessage message)
    {
        if (message.Text.StartsWith("$$$"))
            yield break;
        
        var content = FormattingService.NumberDefinitions(message.Text);
        foreach (var part in Regex.Split(content, @"^\d+\)\s*", RegexOptions.Multiline))
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;
            
            var index = part.IndexOf(" -", StringComparison.Ordinal);
            if (index == -1)
                continue;
            
            var word = part[..index].Trim();
            var definition = part[(index+2)..].Trim();
            
            if (string.IsNullOrWhiteSpace(word) || string.IsNullOrWhiteSpace(definition))
                continue;
                    
            yield return new MessageDefinition()
            {
                Word = word,
                Definition = definition,
                RecordedAt = message.Date,
                SenderId =  message.SenderId,
                Username =  message.Username
            };
        }
    }
}