using Shared.Data.Enums;

namespace Shared.DTOs;

public record WordInfoDto(
    string Word,
    DateTime RecordedAt,
    QuizResult LastQuizResult,
    DateTime NextQuizAt);