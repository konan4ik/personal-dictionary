using Telegram.Bot;
using Telegram.Bot.Types;
using TelegramBot.Exceptions;

namespace TelegramBot.Services;

public class BotInfo(ITelegramBotClient telegramBotClient)
{
    public User? Me
    {
        get => field ?? throw new BotNotInitializedException("TelegramBot info has not been initialized.");
        private set;
    }

    public string Username => Me!.Username!;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        Me = await telegramBotClient.GetMe(cancellationToken);
    }
}