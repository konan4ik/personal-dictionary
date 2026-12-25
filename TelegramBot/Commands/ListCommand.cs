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
        var pageSize = 20;
        
        var defPage = await definitionService.GetDefinitionsAsync(
            message.From.Id,
            message.From.Username,
            pageSize,
            page,
            cancellationToken
        );
        
        if (defPage.Items.Count == 0)
        {
            await client.SendMessage(
                message.Chat, 
                "Ничего не найдено", 
                cancellationToken: cancellationToken);
            return;
        }
        
        var total = defPage.TotalCount;
        var lastPage = (int)Math.Ceiling((double)total / pageSize);

        InlineKeyboardMarkup? markup = null;
        if (lastPage > 1)
        {
            markup = new InlineKeyboardMarkup();
            if (page > 1)
                markup.AddButton("‹", $"list:{message.From.Id}:{page - 1}:{pageSize}");
            if (page < lastPage)
                markup.AddButton("›", $"list:{message.From.Id}:{page + 1}:{pageSize}");
        }

        var sb = new StringBuilder();

        sb.AppendLine($"Всего слов: {total}, стр. {page}/{lastPage}");
        sb.AppendLine();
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
            replyMarkup: markup,
            cancellationToken: cancellationToken);
    }
}