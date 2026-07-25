using Shared.Data;

namespace Shared.Services;

public class AliasService
{
    private readonly List<string> _words;
    private readonly int _wordCount;

    public AliasService(AppDbContext context)
    {
        _words = context.AliasWords.Select(x => x.Word).ToList();
        _wordCount = _words.Count;
    }

    private string GetRandomWord()
    {
        var num = Random.Shared.Next(0, _wordCount);
        return _words[num];
    }

    public string GetPuzzle()
    {
        var word = GetRandomWord();
        var expandedWord = word.PadRight(20, '.');
        return expandedWord;
    }
}