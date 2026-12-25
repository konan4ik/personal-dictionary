using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Shared.DTOs.Definitions;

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

    public WordDefinitionInput ToWordDefinitionInput()
    {
        var builder = new StringBuilder();
        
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
        
        builder.AppendLine(string.Join(", ", str));
        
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
        
        return new WordDefinitionInput(Word, builder.ToString().TrimEnd());
    }
    
    public override string ToString()
    {
        return ToWordDefinitionInput().ToString();
    }
}