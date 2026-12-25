using Shared.Data.Enums;

namespace TelegramBot.Extensions;

public static class QuizResultExtension
{
    public static string ToLabel(this QuizResult result) => result switch
    {
        QuizResult.NotAsked => "—",
        QuizResult.Bad => "Не помню",
        QuizResult.Okay => "50/50",
        QuizResult.Good => "Помню",
        QuizResult.Learned => "Знаю",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
    };
}