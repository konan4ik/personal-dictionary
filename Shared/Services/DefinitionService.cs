using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.DTOs.ChatParsing;
using Shared.DTOs.Definitions;
using Shared.Entities;
using Shared.Enums;

namespace Shared.Services;

public class DefinitionService(AppDbContext context)
{
    public async Task<WordDefinitionInfoPage> GetDefinitionsAsync(
        long telegramId, 
        int size = 20,
        int page = 1,
        string orderBy = "id",
        bool desc = false,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        size = Math.Clamp(size, 1, 40);
        
        var user = await context.BotUsers.FirstOrDefaultAsync(
            x => x.TelegramId == telegramId, 
            cancellationToken: cancellationToken);

        if (user == null)
        {
            user = new BotUser { TelegramId = telegramId };    
            context.BotUsers.Add(user);
            await context.SaveChangesAsync(cancellationToken);
        }   

        var query = context.WordDefinitions
            .AsNoTracking()
            .Where(w => w.UserId == user.Id);
        
        var total = await query.CountAsync(cancellationToken);
        
        var orderedQuery = OrderBy(query, orderBy, desc);
        
        var wordDefs = await orderedQuery
            .Skip((page - 1) * size)
            .Take(size)
            .Select(w => new WordDefinitionInfo(
                w.Word,
                w.RecordedAt,
                w.LastQuizResult,
                w.NextQuizAt)
            )
            .ToListAsync(cancellationToken);
        
        return new WordDefinitionInfoPage(wordDefs, total, page, size);
    }

    private static IQueryable<WordDefinition> OrderBy(
        IQueryable<WordDefinition> query,
        string orderBy,
        bool desc)
    {
        return orderBy switch
        {
            "recordedAt" => desc
                ? query.OrderByDescending(w => w.RecordedAt).ThenByDescending(w => w.Id)
                : query.OrderBy(w => w.RecordedAt).ThenBy(w => w.Id),

            "word" => desc
                ? query.OrderByDescending(w => w.Word).ThenByDescending(w => w.Id)
                : query.OrderBy(w => w.Word).ThenBy(w => w.Id),

            _ => desc
                ? query.OrderByDescending(w => w.Id)
                : query.OrderBy(w => w.Id)
        };
    }
    
    public async Task AddDefinitionAsync(
        long telegramId, 
        WordDefinitionInput wordDefinitionInput, 
        CancellationToken cancellationToken)
    {
        var user = await context.BotUsers
            .FirstOrDefaultAsync(x => x.TelegramId == telegramId, cancellationToken);

        if (user == null)
        {
            user = new BotUser()
            {
                TelegramId = telegramId
            };
            
            context.BotUsers.Add(user);
        }

        var now = DateTime.UtcNow;
        context.WordDefinitions.Add(new WordDefinition
            {
                Word = wordDefinitionInput.Word,
                Definition = wordDefinitionInput.Definition,
                LastQuizResult = QuizResult.NotAsked,
                NextQuizAt = now,
                RecordedAt = now,
                User = user
            }
        );
        
        await context.SaveChangesAsync(cancellationToken);
    }
    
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
            user = new BotUser { TelegramId = telegramId };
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