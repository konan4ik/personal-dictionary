using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Shared.Data.Enums;

namespace Shared.Data.Models;

[Index(nameof(UserId))]
public class WordDefinition
{
    [Key] 
    public int Id { get; init; }
    public int UserId { get; init; }
    public BotUser User { get; init; } = null!;

    [MaxLength(150)]
    public string Word { get; init; } = null!;

    [MaxLength(2000)]
    public string Definition { get; init; } = null!;

    public DateTime RecordedAt { get; init; }
    
    public QuizResult LastQuizResult { get; set; }
    
    public DateTime NextQuizAt { get; set; }
    
    public override string ToString()
    {
        return $"{Word} - {Definition}";
    }
}