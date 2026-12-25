using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Shared.DTOs.Definitions;
using Shared.DTOs.Dictionary;

namespace Shared.Services;

public class DictionaryService(HttpClient httpClient, IConfiguration configuration)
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
    
    public async Task<WordDefinitionInput> GetWordDefinition(string word, CancellationToken cancellationToken)
    {
        var def = await GetDefinition(word, cancellationToken);
        var parts = def.ToString().Split(" - ", 2);
        
        return new WordDefinitionInput(parts[0], parts[1]);
    }
}