namespace TelegramBot.Attributes;

[AttributeUsage(AttributeTargets.Class)]
public class CommandName: Attribute
{
    public CommandName(string name)
    {
        Name = name;
    }

    public string Name { get; }
}