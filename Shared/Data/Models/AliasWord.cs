using System.ComponentModel.DataAnnotations;

namespace Shared.Data.Models;

public class AliasWord
{
    [Key]
    public int Id { get; init; }
    
    [MaxLength(50)]
    public string Word { get; init; } = null!;
}