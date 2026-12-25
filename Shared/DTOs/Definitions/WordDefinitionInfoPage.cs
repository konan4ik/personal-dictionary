namespace Shared.DTOs.Definitions;

public record WordDefinitionInfoPage
(
    IReadOnlyList<WordDefinitionInfo> Items,
    int TotalCount,
    int PageNumber,
    int PageSize
);