namespace Shared.DTOs.ChatParsing;

public class MessageDefinition
{
    public string Word { get; init; } = null!;
    public string Definition { get; init; } = null!;
    public DateTime RecordedAt { get; init; }
}