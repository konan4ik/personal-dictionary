namespace Shared.DTOs.Definitions;

public record WordDefinitionRecord(int Id, string Word, string Definition)
{
    public override string ToString()
    {
        return $"{Word} - {Definition}";
    }
}