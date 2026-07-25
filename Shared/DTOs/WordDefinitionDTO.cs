namespace Shared.DTOs;

public class WordDefinitionDto
{
    public int Id { get; init; }
    public string Word { get; init; } = null!;
    
    public string Definition { get; init; } = null!;
    
    public override string ToString()
    {
        return $"{Word} - {Definition}";
    }
}