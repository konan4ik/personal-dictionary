namespace Shared.DTOs.Definitions;

public record WordDefinitionInput(string Word, string Definition)
{
    public override string ToString()
    {
        return $"{Word} - {Definition}";
    }
}
