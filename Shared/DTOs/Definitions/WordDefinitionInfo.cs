using Shared.Enums;

namespace Shared.DTOs.Definitions;

public record WordDefinitionInfo(
    string Word,
    DateTime RecordedAt,
    QuizResult LastQuizResult,
    DateTime NextQuizAt);