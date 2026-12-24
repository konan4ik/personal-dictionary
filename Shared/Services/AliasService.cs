using Microsoft.EntityFrameworkCore;
using Shared.Data;
using Shared.Data.Enums;
using Shared.Data.Models;
using Shared.DTOs;

namespace Shared.Services;

public class AliasService(AppDbContext context)
{
    private static int _wordCount = -1;
    private static readonly SemaphoreSlim Semaphore = new(1, 1);

    private async Task<int> GetWordCounter(CancellationToken cancellationToken)
    {
        if (_wordCount >= 0)
            return _wordCount;
        
        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            if (_wordCount < 0)
                _wordCount = await context.AliasWords.CountAsync(cancellationToken);
            
            return _wordCount;
        }
        finally
        {
            Semaphore.Release();
        }
    }

    private async Task<string?> GetRandomWord(CancellationToken cancellationToken)
    {
        var count = await GetWordCounter(cancellationToken);
        if (count <= 0)
            return null;

        var num = Random.Shared.Next(0, count);
        return await context
            .AliasWords
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .Skip(num)
            .Select(x => x.Word)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string?> GetPuzzle(CancellationToken cancellationToken)
    {
        var word = await GetRandomWord(cancellationToken);
        var expandedWord = word?.PadRight(20, '.');
        return expandedWord;
    }
}