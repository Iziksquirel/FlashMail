using System.Text;

namespace FlashMail;

/// <summary>
/// Stars instead of names while another plugin (Streamer Mode) hides them. It shares
/// "ChaosGate.HiddenNames" = string[][] { names to hide, names that may show }, or null. The saved mail keeps the names.
/// </summary>
internal static class HiddenNames
{
    /// <summary>The lists now; null when nothing is hidden.</summary>
    public static string[][]? Now => AppDomain.CurrentDomain.GetData("ChaosGate.HiddenNames") is string[][] { Length: >= 2 } l && l[0] != null && l[1] != null ? l : null;

    /// <summary>What puts stars in place of names in a text. The senders of the mailbox are hidden too, also when they are not on the list.</summary>
    public static Func<string, string> Cover(string[][] lists, IEnumerable<string> senders)
    {
        var names = lists[0].Concat(senders).Where(n => !string.IsNullOrEmpty(n)).Distinct().Where(n => !lists[1].Contains(n)).Select(n => (Name: n, Show: false))
            .Concat(lists[1].Where(n => !string.IsNullOrEmpty(n)).Distinct().Select(n => (Name: n, Show: true)))
            .OrderByDescending(n => n.Name.Length).ToLookup(n => n.Name[0]);
        return text => Cover(text, names);
    }

    private static string Cover(string text, ILookup<char, (string Name, bool Show)> names)
    {
        StringBuilder? r = null;
        for (var i = 0; i < text.Length;)
        {
            var found = i > 0 && Letter(text[i]) && Letter(text[i - 1]) ? default : names[text[i]].FirstOrDefault(n => At(text, i, n.Name));
            if (found.Name == null)
            {
                r?.Append(text[i]);
                i++;
                continue;
            }
            r ??= new StringBuilder(text, 0, i, text.Length * 2);
            foreach (var c in found.Name)
            {
                if (found.Show) r.Append(c);
                else if (!char.IsLowSurrogate(c)) r.Append(c < 0x250 ? "*" : "**");      // as wide as a Japanese letter
            }
            i += found.Name.Length;
        }
        return r?.ToString() ?? text;
    }

    // Not when it is only the start of a longer word. A name of one letter is also a word, so it counts only alone.
    private static bool At(string text, int i, string name)
    {
        var end = i + name.Length;
        return string.CompareOrdinal(text, i, name, 0, name.Length) == 0 && end <= text.Length
            && (end == text.Length || !Letter(text[end]) || !Letter(text[end - 1])) && (name.Length > 1 || text.Length == 1);
    }

    private static bool Letter(char c) => char.IsAsciiLetterOrDigit(c);
}
