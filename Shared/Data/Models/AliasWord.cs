using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Shared.Data.Models;

[Index(nameof(Word), IsUnique = true)]
public class AliasWord
{
    [Key]
    public int Id { get; init; }
    
    [MaxLength(50)]
    public string Word { get; init; } = null!;
}