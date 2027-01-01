using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Content.Goobstation.Server.ChatFilter;
public sealed class ChatFilterMatcher
{
    private readonly HashSet<string> _words = new();
    private readonly HashSet<string> _phrases = new();

    public int Count => _words.Count + _phrases.Count;

    public ChatFilterMatcher(IEnumerable<string> entries)
    {
        foreach (var entry in entries)
        {
            Add(entry);
        }
    }

    public bool TryMatch(string message, [NotNullWhen(true)] out string? match)
    {
        var normalized = Normalize(message);

        foreach (var word in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (_words.Contains(word) || word.EndsWith('s') && _words.Contains(word[..^1]))
            {
                match = word;
                return true;
            }
        }

        var padded = $" {normalized} ";
        foreach (var phrase in _phrases)
        {
            if (padded.Contains($" {phrase} ", StringComparison.Ordinal))
            {
                match = phrase;
                return true;
            }
        }

        match = null;
        return false;
    }

    private void Add(string entry)
    {
        var normalized = Normalize(entry);
        if (normalized.Length == 0)
            return;

        if (normalized.Contains(' '))
            _phrases.Add(normalized);
        else
            _words.Add(normalized);
    }

    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (char.IsLetterOrDigit(character))
            {
                var lower = char.ToLowerInvariant(character);
                builder.Append(lower == 'ё' ? 'е' : lower);
                continue;
            }

            if (character is '\'' or '’' or '`'
                || char.GetUnicodeCategory(character) is UnicodeCategory.Format or UnicodeCategory.NonSpacingMark)
                continue;

            if (builder.Length > 0 && builder[^1] != ' ')
                builder.Append(' ');
        }

        return builder.ToString().TrimEnd();
    }
}
