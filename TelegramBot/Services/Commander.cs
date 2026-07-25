using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Abstraction;

namespace TelegramBot.Services;

public class Commander(CommandInfo commandInfo, IServiceProvider serviceProvider)
{
    public async Task Execute(
        ITelegramBotClient botClient, 
        string commandName,
        string args,
        Message message,
        CancellationToken cancellationToken)
    {
        if (!commandInfo.Commands.TryGetValue(commandName, out var commandType))
        {
            await botClient.SendMessage(
                message.Chat, 
                "Неизвестная команда", 
                cancellationToken: cancellationToken);
            return;
        }
        
        var command = (ICommand)serviceProvider.GetRequiredService(commandType);
        await command.ExecuteAsync(botClient, args, message, cancellationToken);
    }
}