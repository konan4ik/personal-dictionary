using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Shared.Enums;

namespace Shared.Entities;

[Index(nameof(UserId))]
public class WordDefinition
{
    [Key] 
    public int Id { get; init; }
    public int UserId { get; init; }
    public BotUser User { get; init; } = null!;

    [MaxLength(150)]
    public string Word { get; init; } = null!;

    [MaxLength(6000)]
    public string Definition { get; init; } = null!;

    public DateTime RecordedAt { get; init; }
    
    public QuizResult LastQuizResult { get; set; }
    
    public DateTime NextQuizAt { get; set; }
    
    public override string ToString()
    {
        return $"{Word} - {Definition}";
    }
}