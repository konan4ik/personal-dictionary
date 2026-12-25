namespace Shared.DTOs.Definitions;

public record WordInfoPage
(
    IReadOnlyList<WordDefinitionInfo> Items,
    int TotalCount,
    int PageNumber,
    int PageSize
);