namespace TelegramBot.Exceptions;

public class BotNotInitializedException: Exception
{
    public BotNotInitializedException() { }
    
    public BotNotInitializedException(string message)
        : base(message) { }

    public BotNotInitializedException(string message, Exception inner)
        : base(message, inner) { }
}