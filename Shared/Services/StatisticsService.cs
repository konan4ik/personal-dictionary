using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.DTOs;
using Shared.DTOs.Definitions;
using Shared.Enums;

namespace Shared.Services;

public class StatisticsService(AppDbContext appDbContext)
{
    public async Task SaveQuizResult(
        WordDefinitionRecord wordDef, 
        QuizResult quizResult,
        CancellationToken cancellationToken)
    {
        var wordDefinition = await appDbContext.WordDefinitions
            .FirstOrDefaultAsync(x => x.Id == wordDef.Id, cancellationToken: cancellationToken);
        
        if (wordDefinition == null)
            throw new InvalidOperationException($"Не найдено слово {wordDef.Word} с айди {wordDef.Id}");
        
        wordDefinition.LastQuizResult = quizResult;
        
        var timeNow = DateTime.UtcNow;
        wordDefinition.NextQuizAt = quizResult switch
        {
            QuizResult.Bad => timeNow.AddDays(14),
            QuizResult.Okay => timeNow.AddMonths(1),
            QuizResult.Good => timeNow.AddMonths(6),
            QuizResult.Learned => timeNow.AddMonths(18),
            _ => throw new InvalidOperationException("Передан неверный параметр"),
        };

        await appDbContext.SaveChangesAsync(cancellationToken);
    }
}