using System.Text.Json.Serialization;

namespace Shared.DTOs.Dictionary;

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