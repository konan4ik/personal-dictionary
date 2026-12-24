using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shared.Data;
using Shared.Data.Enums;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Services;

public class DefinitionService(HttpClient httpClient, IConfiguration configuration, AppDbContext context)
{
    private readonly string _dictUrl = configuration["DictionaryUrl"] ?? 
                                       throw new InvalidOperationException("DictionaryUrl is not set");
    
    private static readonly JsonSerializerOptions Options  = new()
    {
        PropertyNameCaseInsensitive = true, 
    };

    private async Task<CambridgeWordDefinition> GetDefinition(string word, CancellationToken cancellationToken)
    {
        await using var stream = await httpClient
            .GetStreamAsync(_dictUrl + word, cancellationToken);
        
        var def = await JsonSerializer
            .DeserializeAsync<CambridgeWordDefinition>(stream, Options, cancellationToken);
        
        return def ?? throw new JsonException("JSON Deserialization returned null");
    }
    
    public async Task<string> GetWordDefinition(string word, CancellationToken cancellationToken)
    {
        var def = await GetDefinition(word, cancellationToken);
        return def.ToString();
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