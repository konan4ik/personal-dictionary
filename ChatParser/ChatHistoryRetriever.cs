using System.Text.Json;
using TL;
using WTelegram;

namespace ChatParser;

public static class ChatHistoryRetriever
{
    public record struct ChatMessage
    {
        public string Text { get; init; }    
        public DateTime Date { get; init; }
        public long SenderId { get; init; }
        public string Username { get; init; }
    }

    public static async Task ExportAsync(string outputPath)
    {
        var completeHistory = GetHistoryAsync();
        var data = JsonSerializer.Serialize(completeHistory);
        await File.WriteAllTextAsync(outputPath, data);
    }
    
    public static async Task<List<ChatMessage>> GetHistoryAsync()
    {
        await using var client = new Client();
        var myself = await client.LoginUserIfNeeded();
        Console.WriteLine($"We are logged-in as {myself} (id {myself.id})");
        
        /*
        After enabling the "Chat history for new members" option, Telegram creates 
        a new group for all future messages, so we need to retrieve the history from both of them
        
        Temporarily enable the code below and run the program to get their IDs.
        */
        
#if false
        var chats = (await client.Messages_GetAllChats()).chats;
        foreach (var chat in chats)
        {
            Console.WriteLine($"{chat.Value} - {chat.Key}");
            if (chat.Value is Channel channel)
                Console.WriteLine(channel.access_hash);
        }
#endif

        var groupId = long.Parse(Environment.GetEnvironmentVariable("GROUP_ID")!);
        var groupAccessHash = long.Parse(Environment.GetEnvironmentVariable("GROUP_ACCESS_HASH")!);

        var chatId = long.Parse(Environment.GetEnvironmentVariable("CHAT_ID")!);
        var userId = long.Parse(Environment.GetEnvironmentVariable("USER_ID")!);
        
        var groupMessageHistory = await GetMessageHistory(
            client, new InputPeerChannel(groupId, groupAccessHash));
        var chatMessageHistory = await GetMessageHistory(
            client, new InputPeerChat(chatId));
        
        var completeHistory = groupMessageHistory
            .Concat(chatMessageHistory)
            .Where(m => m.SenderId == userId)
            .Where(m => m.Date >= new DateTime(2025, 1,1))
            .Where(m => m.Text.Contains(" - "))
            .ToList();
        
        return completeHistory;
    }
    
    private static async Task<List<ChatMessage>> GetMessageHistory(Client client, InputPeer input)
    {
        var history = new List<ChatMessage>();

        var idToUsername = new Dictionary<long, string>();
        var offset = 0;
        while (true)
        {
            var result = (await client.Messages_GetHistory(
                input,
                offset_id: offset,
                limit: 100));

            var messages = result.Messages;
            if (messages is null or [])
                break;
            
            await Task.Delay(200);
            
            offset = messages.Last().ID;
            Console.WriteLine($"{messages.Length}: {messages.First().ID} -> {messages.Last().ID}");
            
            foreach (var baseMessage in messages)
            {
                if (baseMessage is not Message m)
                    continue;

                if (!idToUsername.TryGetValue(m.From.ID, out var userName))
                {
                    userName = result.UserOrChat(m.From).MainUsername;
                    idToUsername[m.From.ID] = userName;
                }
                
                var msg = new ChatMessage
                {
                    Text = m.message,
                    Date = m.date,
                    SenderId = m.From.ID,
                    Username = userName
                };
                history.Add(msg);
            }
        }

        return history;
    }
}