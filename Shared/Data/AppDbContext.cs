using Microsoft.EntityFrameworkCore;
using Shared.Data.Models;

namespace Shared.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<WordDefinition> WordDefinitions { get; set; } = null!;
    public DbSet<BotUser> BotUsers { get; set; } = null!;
    public DbSet<AliasWord> AliasWords { get; set; } = null!;
}