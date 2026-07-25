using System.Text;
using System.Text.RegularExpressions;

namespace Shared.Services;

public class FormattingService
{
    private string WrapInCodeBlock(string text)
    {
        return $"""
                ```
                {text}```
                """;
    }
    
    public static string NormalizeDashes(string text)
    {
        return text
            .Replace('–', '-')
            .Replace('—', '-')
            .Replace('−', '-');
    }
        
    public string NumberDefinitions(string content)
    {
        var i = 1;
        content = Regex.Replace(content, @"^\d+\)\s*", "", RegexOptions.Multiline);
        content = NormalizeDashes(content);
        var reader = new StringReader(content);
        
        var builder = new StringBuilder();
        
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (char.IsWhiteSpace(line[0]))
            {
                builder.AppendLine(line);
                continue;
            }

            if (line.Split(' ', 2)[0].All(char.IsUpper))
            {
                i = 1;
                continue;
            }
            
            if (line.Contains(" -"))
            {
                builder.AppendLine($"{i}) {line}");
                i++;
                continue;
            }
        }
        
        return builder.ToString();
    }

    public string FormatDefinitions(string args)
    {
        var updated = NumberDefinitions(args);
        return WrapInCodeBlock(updated);
    }
}