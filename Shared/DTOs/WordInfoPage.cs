using Shared.Data.Models;

namespace Shared.DTOs;

public record WordInfoPage
(
    IReadOnlyList<WordInfoDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize
);