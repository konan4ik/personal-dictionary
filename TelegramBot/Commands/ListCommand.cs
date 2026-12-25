using System.Text;
using Shared.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramBot.Abstraction;
using TelegramBot.Attributes;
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
        var replyMarkup = new InlineKeyboardMarkup()
            .AddNewRow()    
            .AddButton("10", "list:form:size:10")
            .AddButton("✅ 15", "list:form:size:15")
            .AddButton("20", "list:form:size:20")
            .AddNewRow()
            .AddButton("По алфавиту", "list:form:orderBy:word")
            .AddButton("✅ По дате создания", "list:form:orderBy:recordedAt")
            .AddNewRow()
            .AddButton("✅ По возрастанию", "list:form:toggleDir")
            .AddNewRow()
            .AddButton("Сформировать", "list:send");

        await client.SendMessage(
            message.Chat,
            text: """
                  Выберите количество слов на странице, поле и направление сортировки.
                  После окончания выбора нажмите кнопку "Сформировать"
                  """,
            replyMarkup: replyMarkup, 
            cancellationToken: cancellationToken);
    }
}