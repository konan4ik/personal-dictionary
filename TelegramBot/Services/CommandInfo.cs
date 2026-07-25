using System.Reflection;
using TelegramBot.Attributes;

namespace TelegramBot.Services;

public class CommandInfo
{
    public Dictionary<string, Type> Commands { get; } = new();

    public CommandInfo(IEnumerable<Type> commands)
    {
        foreach (var commandType in commands)
        {
            if (commandType.GetCustomAttribute<CommandName>() is { } commandName)
                Commands[commandName.Name] = commandType;
        }
    }
}