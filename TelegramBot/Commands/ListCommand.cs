using System.Text;
using Shared.Data.Enums;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
using TelegramBot.Constants;
using TelegramBot.Extensions;

namespace TelegramBot.Commands;

[CommandName("/list")]
public class ListCommand(DefinitionService definitionService): ICommand
{
    private static readonly InlineKeyboardMarkup FirstPageMarkup = new InlineKeyboardMarkup()
        .AddButton("›", CallbackData.ListRight);
    
    private static readonly InlineKeyboardMarkup PageMarkup = new InlineKeyboardMarkup()
        .AddButton("‹", CallbackData.ListLeft)
        .AddButton("›", CallbackData.ListRight);
    
    private static readonly InlineKeyboardMarkup LastPageMarkup = new InlineKeyboardMarkup()
        .AddButton("‹", CallbackData.ListLeft);
    
    public async Task ExecuteAsync(
        ITelegramBotClient client, 
        string args, 
        Message message, CancellationToken cancellationToken)
    {
        if (message.From?.Username is null)
        {
            await client.SendMessage(
                message.Chat, 
                "Невозможно получить юзернейм либо айди пользователя",
                cancellationToken: cancellationToken);
            return;
        }

        var page = 1;
        var defPage = await definitionService.GetDefinitionsAsync(
            message.From.Id,
            message.From.Username,
            20,
            page,
            cancellationToken
        );

        var total = defPage.TotalCount;
        var pageSize = defPage.PageSize;
        var lastPage = Math.Ceiling((double)total / pageSize);
        
        InlineKeyboardMarkup markup;
        if (page == 1)
        {
            markup = FirstPageMarkup;
        } else if (page >= lastPage)
        {
            markup = LastPageMarkup;
        } else if (page > 1 && page < lastPage)
        {
            markup = PageMarkup;
        }

        var sb = new StringBuilder();
        sb.AppendLine("| Слово | Записано | Последний результат | Следующий квиз |");
        sb.AppendLine("| :---: | :---: | :---: | :---: |");

        foreach (var item in defPage.Items)
        {
            sb.AppendLine($"| {item.Word} | {item.RecordedAt.ToShortDateString()} | {item.LastQuizResult.ToLabel()} | {item.NextQuizAt} |");
        }

        var input = new InputRichMessage
        {
            Markdown = sb.ToString()
        };
        
        await client.SendRichMessage(
            message.Chat,
            input,
            cancellationToken: cancellationToken);
    }
}