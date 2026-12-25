using System.Text.Json.Serialization;

namespace Shared.DTOs.Dictionary;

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