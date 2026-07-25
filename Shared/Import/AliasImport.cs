using Shared.Data;
using Shared.Data.Models;

namespace Shared.Import;

public class AliasImport(AppDbContext appDbContext)
{
    public async Task Import(string filePath)
    {
        var file = await File.ReadAllLinesAsync(filePath);

        foreach (var line in file)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            appDbContext.AliasWords.Add(new AliasWord{Word = line});
        }
        
        await appDbContext.SaveChangesAsync();
    }
}