using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.DTOs;
using Shared.DTOs.Definitions;
using Shared.Entities;

namespace Shared.Services;

public class QuizService(AppDbContext appDbContext)
{
    public async Task<WordDefinitionRecord?> GetRandomEntry(long telegramId, string username, CancellationToken cancellationToken)
    {
        var user = await appDbContext.BotUsers
            .FirstOrDefaultAsync(x => x.TelegramId == telegramId, cancellationToken);
        
        if (user == null)
        {
            user = new BotUser()
            {
                TelegramId = telegramId,
                Username = username
            };
            appDbContext.BotUsers.Add(user);
            await appDbContext.SaveChangesAsync(cancellationToken);
        }

        var now = DateTime.UtcNow;
        
        var query = appDbContext.WordDefinitions
            .AsNoTracking()
            .Where(x => x.UserId == user.Id && x.NextQuizAt <= now);
        
        var count = await query.CountAsync(cancellationToken);
        if (count == 0)
            return null;
        
        var random = Random.Shared.Next(0, count);
        return await query
            .OrderBy(x => x.Id)
            .Skip(random)
            .Select(x => new WordDefinitionRecord(
                x.Id, 
                x.Definition, 
                x.Word)
            )
            .FirstOrDefaultAsync(cancellationToken);
    }
}