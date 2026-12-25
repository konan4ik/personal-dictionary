using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Shared.Data.Models;

[Index(nameof(TelegramId), IsUnique = true)]
public class BotUser
{
    [Key] 
    public int Id { get; init; }  
    
    [MaxLength(80)]
    public string? Username { get; init; } = null!;
    
    public long TelegramId { get; init; }

    public ICollection<WordDefinition> WordDefinitions { get; init; } = [];
}