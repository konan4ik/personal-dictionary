namespace Shared.DTOs;

public class MessageDefinition
{
    public long SenderId { get; init; }
    
    public string Word { get; init; } = null!;
    public string Definition { get; init; } = null!;

    public DateTime RecordedAt { get; init; }
    
    public string Username { get; init; } = null!;
}