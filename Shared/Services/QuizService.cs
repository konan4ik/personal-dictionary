using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Services;

public class QuizService(AppDbContext appDbContext)
{
    public async Task<WordDefinitionDto?> GetRandomEntry(long telegramId, string username)
    {
        var user = await appDbContext.BotUsers.FirstOrDefaultAsync(x => x.TelegramId == telegramId);
        if (user == null)
        {
            user = new BotUser()
            {
                TelegramId = telegramId,
                Username = username
            };
            appDbContext.BotUsers.Add(user);
            await appDbContext.SaveChangesAsync();
        }

        var query = appDbContext.WordDefinitions
            .Where(x => x.UserId == user.Id &&
                        x.NextQuizAt <= DateTime.UtcNow);
        var count = await query.CountAsync();
        
        if (count == 0)
            return null;
        
        var random = Random.Shared.Next(0, count);
        var randomDef = await query.Skip(random).FirstAsync();
        
        return new WordDefinitionDto()
        {
            Id = randomDef.Id,
            Definition = randomDef.Definition,
            Word = randomDef.Word,
        };
    }
}