using System.Reflection;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shared.Data;
using Shared.Import;
using Shared.Services;
using StackExchange.Redis;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.Hosting;
using TelegramBot.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient("telegram_bot_client").RemoveAllLoggers()
    .AddTypedClient<ITelegramBotClient>(httpClient =>
    {
        var token = builder.Configuration["BotConfiguration:BotToken"];
        ArgumentNullException.ThrowIfNull(token);
        var options = new TelegramBotClientOptions(token);
        return new TelegramBotClient(options, httpClient);
    });

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("PostgresDB");
    options.UseNpgsql(connectionString);
});

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var connectionString = builder.Configuration.GetConnectionString("Redis");
    return ConnectionMultiplexer.Connect(connectionString 
       ?? throw new InvalidOperationException("Could not connect to Redis DB"));
});

builder.Services.AddScoped<StatisticsService>();
builder.Services.AddScoped<AliasService>();
builder.Services.AddScoped<DictionaryService>();
builder.Services.AddScoped<QuizService>();
builder.Services.AddScoped<YoutubeAudioService>();
builder.Services.AddScoped<FormattingService>();
builder.Services.AddScoped<DefinitionService>();

var channel = Channel.CreateBounded<Update>(1000);
builder.Services.AddSingleton(channel.Reader);
builder.Services.AddSingleton(channel.Writer);

builder.Services.AddScoped<UpdateHandler>();
builder.Services.AddSingleton<BotInfo>();
builder.Services.AddSingleton<UpdateReceiver>();

builder.Services.AddHostedService<PollingService>();
builder.Services.AddHostedService<UpdateConsumer>();

var commandTypes = Assembly.GetExecutingAssembly()
    .GetTypes()
    .Where(t => t.IsAssignableTo(typeof(ICommand))
                && t is { IsAbstract: false, IsClass: true }
                && t.GetCustomAttribute<CommandName>() is not null)
    .ToArray();

foreach (var commandType in commandTypes)
{
    builder.Services.AddScoped(commandType);
}

builder.Services.AddScoped<Commander>();
builder.Services.AddSingleton(new CommandInfo(commandTypes));

using var host = builder.Build();

using var scope = host.Services.CreateScope();
var lifetime = scope.ServiceProvider.GetRequiredService<IHostApplicationLifetime>();
var stoppingToken = lifetime.ApplicationStopping;

var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
await db.Database.MigrateAsync(stoppingToken);

await AliasImport.ImportWordsAsync(
    scope.ServiceProvider.GetRequiredService<AppDbContext>(),
    Path.Combine(AppContext.BaseDirectory, "SeedData", "Alias", "words.txt"), 
    stoppingToken);

await host.RunAsync();