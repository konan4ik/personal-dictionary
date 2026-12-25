namespace TelegramBot.DTOs;

public record ListState(
    int Size = 15, 
    string OrderBy = "recordedAt",
    bool Desc = false);