using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.Data.Enums;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Services;

public class AliasService
{
    private readonly List<string> _words;
    private readonly int _wordCount;
    private readonly AppDbContext _context;

    public AliasService(AppDbContext context)
    {
        _context = context;
        _words = context.AliasWords.Select(x => x.Word).ToList();
        _wordCount = _words.Count;
    }

    private string GetRandomWord()
    {
        var num = Random.Shared.Next(0, _wordCount);
        return _words[num];
    }

    public string GetPuzzle()
    {
        var word = GetRandomWord();
        var expandedWord = word.PadRight(20, '.');
        return expandedWord;
    }
    
    public async Task ImportDefinitionList(
        long telegramId, 
        string username,
        List<MessageDefinition> defs,
        CancellationToken cancellationToken)
    {
        if (defs.Count == 0)
            return;
        
        var user = await _context
            .BotUsers
            .FirstOrDefaultAsync(
                x => x.TelegramId == telegramId, 
                cancellationToken: cancellationToken);

        if (user == null)
        {
            user = new BotUser { TelegramId = telegramId, Username = username };
            _context.BotUsers.Add(user);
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
        
        _context.WordDefinitions.AddRange(entities);
        await _context.SaveChangesAsync(cancellationToken);
    }
}