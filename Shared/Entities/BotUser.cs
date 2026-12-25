using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Shared.Entities;

[Index(nameof(TelegramId), IsUnique = true)]
public class BotUser
{
    [Key] 
    public int Id { get; init; }  
    
    public long TelegramId { get; init; }

    public ICollection<WordDefinition> WordDefinitions { get; init; } = [];
}