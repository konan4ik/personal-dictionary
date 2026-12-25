using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Shared.DTOs.Dictionary;

public class CambridgeWordDefinition
{
    public string Word { get; init; } = null!;

    [JsonPropertyName("pos")]
    public string[] PartsOfSpeech { get; init; } = null!;

    public Pronunciation[] Pronunciation { get; init; } = null!;
    public Definition[] Definition { get; init; } = null!;

    private static readonly Dictionary<string, string> ShortPartsOfSpeech = new()
    {
        ["noun"] = "n",
        ["verb"] = "v",
        ["adjective"] = "adj",
        ["suffix"] = "suff",
        ["preposition"] = "prep"
    };

    public override string ToString()
    {
        StringBuilder builder = new();
        
        var str = Pronunciation
            .GroupBy(x => x.PartOfSpeech)
            .Select(group =>
            {
                var part = ShortPartsOfSpeech.GetValueOrDefault(group.Key) ?? group.Key;
                var prons = group
                    .Select(p => p.Transcription.Replace('.', '·'))
                    .Distinct();
                
                return $"({part}) - {string.Join(" ", prons)}";
            });
        
        builder.AppendLine($"{Word} - {string.Join(", ", str)}");

        var i = 1;
        foreach (var def in Definition)
        {
            if (def.Source != "cald4-us")
                continue;

            var text = Regex.Replace(def.Text, @"\s+", " ").Trim();
            builder.AppendLine($" {i++}. {text}");
            foreach (var example in def.Example)
                builder.AppendLine($"  {example.Text}");
        }
        
        return builder.ToString();
    }
}

public class Pronunciation
{
    [JsonPropertyName("pos")]
    public string PartOfSpeech { get; init; } = null!;

    [JsonPropertyName("lang")]
    public string Language { get; init; } = null!;

    public string Url { get; init; } = null!;

    [JsonPropertyName("pron")]
    public string Transcription { get; init; } = null!;

    public override string ToString()
    {
        return Transcription;
    }
}

public class Definition
{
    public int Id { get; init; }
    [JsonPropertyName("pos")]
    public string PartOfSpeech { get; init; } = null!;

    public string Source { get; init; } = null!;
    public string Text { get; init; } = null!;
    public string Translation { get; init; } = null!;
    public Example[] Example { get; init; } = null!;
}

public class Example
{
    public int Id { get; init; }
    public string Text { get; init; } = null!;
    public string Translation { get; init; } = null!;
}

