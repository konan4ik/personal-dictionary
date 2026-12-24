using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Data;
using Shared.Data.Models;

namespace Shared.Import;

public class AliasImport
{
    public static async Task ImportWordsAsync(
        AppDbContext appDbContext, 
        string filePath, 
        CancellationToken cancellationToken)
    {
        var lines = await File.ReadAllLinesAsync(filePath, cancellationToken);
        
        var words = lines
            .Select(l => l.Trim().ToLower())
            .Where(w => w.Length is > 0 and <= 50)
            .ToArray();
        
        const int batchSize = 500;
        foreach (var batch in words.Chunk(batchSize))
        {
            var parameters = new List<NpgsqlParameter>();
            var values = new StringBuilder();
            
            if (words.Length == 0)
                return;
            
            for (var i = 0; i < batch.Length; i++)
            {
                if (i > 0)
                    values.Append(", ");
                
                var key = $"p{i}";
                values.Append($"(@{key})");
                parameters.Add(new NpgsqlParameter(key, batch[i]));
            }
            
            var rawSql = $"""
                         INSERT INTO "AliasWords" ("Word") 
                         VALUES {values}
                         ON CONFLICT ("Word") DO NOTHING;
                         """;
            
            await appDbContext.Database.ExecuteSqlRawAsync(rawSql, parameters, cancellationToken);
        }
    }
}