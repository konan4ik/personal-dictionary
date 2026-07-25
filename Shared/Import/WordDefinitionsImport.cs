using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.Data.Enums;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Import;

public class WordDefinitionsImport(AppDbContext appDbContext)
{
    public async Task Import(List<MessageDefinition> msgDefs)
    {
        var telegramIdToUser = await appDbContext.BotUsers
            .ToDictionaryAsync(x => x.TelegramId);
        
        var timeNow = DateTime.UtcNow;
        foreach (var msgDef in msgDefs)
        {
            if (!telegramIdToUser.TryGetValue(msgDef.SenderId, out var botUser))
            {
                botUser = new BotUser
                {
                    TelegramId = msgDef.SenderId,
                    Username = msgDef.Username
                };
                
                telegramIdToUser[msgDef.SenderId] = botUser;
            }

            var word = new WordDefinition()
            {
                User = botUser,
                Word = msgDef.Word,
                Definition = msgDef.Definition,
                RecordedAt = msgDef.RecordedAt, 
                LastQuizResult = QuizResult.NotAsked,
                NextQuizAt = timeNow
            };
            
            appDbContext.BotUsers.Add(botUser);
            appDbContext.WordDefinitions.Add(word);
        }
        
        await appDbContext.SaveChangesAsync();
    }
}