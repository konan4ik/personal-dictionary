using Telegram.Bot.Types.ReplyMarkups;

namespace TelegramBot.DTOs;

public record ListState(
    int Size = 15, 
    string OrderBy = "recordedAt",
    bool Desc = false)
{
    public InlineKeyboardMarkup GetListFormReplyMarkup()
    {
        return new InlineKeyboardMarkup()
            .AddNewRow()    
            .AddButton((Size == 10 ? "✅ " : "" ) + "10", "list:form:size:10")
            .AddButton((Size == 15 ? "✅ " : "" ) + "15", "list:form:size:15")
            .AddButton((Size == 20 ? "✅ " : "" ) + "20", "list:form:size:20")
            .AddNewRow()
            .AddButton((OrderBy == "word" ? "✅" : "" ) + "По алфавиту", "list:form:orderBy:word")
            .AddButton((OrderBy == "recordedAt" ? "✅" : "" ) + "По дате создания", "list:form:orderBy:recordedAt")
            .AddNewRow()
            .AddButton((Desc ? "✅ " : "" ) + "По убыванию", "list:form:desc:true")
            .AddButton((!Desc ? "✅ " : "" ) + "По возрастанию", "list:form:desc:false")
            .AddNewRow()
            .AddButton("Сформировать", "list:send");
    }
}