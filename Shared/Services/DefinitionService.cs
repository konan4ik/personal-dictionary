using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.Data.Enums;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Services;

public class DefinitionService(AppDbContext context)
{
    public async Task ImportDefinitionList(
        long telegramId, 
        string username,
        List<MessageDefinition> defs,
        CancellationToken cancellationToken)
    {
        if (defs.Count == 0)
            return;
        
        var user = await context
            .BotUsers
            .FirstOrDefaultAsync(
                x => x.TelegramId == telegramId, 
                cancellationToken: cancellationToken);

        if (user == null)
        {
            user = new BotUser { TelegramId = telegramId, Username = username };
            context.BotUsers.Add(user);
        }
        
        var now = DateTime.UtcNow;

        var entities = defs.Select(msgDef => new WordDefinition
        {
            Word = msgDef.Word,
            Definition = msgDef.Definition,
            User = user,
            LastQuizResult = QuizResult.NotAsked,
            RecordedAt = msgDef.RecordedAt,
            NextQuizAt = now
        });
        
        context.WordDefinitions.AddRange(entities);
        await context.SaveChangesAsync(cancellationToken);
    }
}