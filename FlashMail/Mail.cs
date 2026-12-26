using System.Text.Json;

namespace FlashMail;

public sealed class Message
{
    public Guid From { get; set; }                   // the other person, also when the player sent it
    public bool Sent { get; set; }
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime Time { get; set; }               // UTC
    public bool Read { get; set; }
}

/// <summary>All the mail from and to one person, newest first.</summary>
internal sealed record Sender(Guid Id, string Name, List<Message> Mail)
{
    public int Unread => Mail.Count(m => !m.Read);
}

/// <summary>The tells that one character received and sent. Kept in a file on this PC, and written at once with each one.</summary>
internal sealed class Mail
{
    private const int Most = 1000;                   // the oldest go first
    private readonly string _path;
    private readonly List<Message> _all = new();     // oldest first

    public Mail(string folder, Guid player)
    {
        Player = player;
        _path = Path.Combine(folder, $"mail-{player:N}.json");
        if (!File.Exists(_path)) return;
        try
        {
            _all = JsonSerializer.Deserialize<List<Message>>(File.ReadAllText(_path)) ?? new();
        }
        catch (JsonException)
        {
            File.Move(_path, _path + ".damaged", true);              // kept, so nothing is lost for good
        }
    }

    public Guid Player { get; }
    public int Unread => _all.Count(m => !m.Read);
    public int Count => _all.Count;

    /// <summary>Why the last change could not be written to the file, or null.</summary>
    public string? Problem { get; private set; }

    public void Add(Message m)
    {
        _all.Add(m);
        if (_all.Count > Most) _all.RemoveRange(0, _all.Count - Most);
        Save();
    }

    /// <summary>Everyone who sent or got something, the latest first, under the last name known.</summary>
    public List<Sender> Senders() => _all.AsEnumerable().Reverse().GroupBy(m => m.From)
        .Select(g => new Sender(g.Key, g.FirstOrDefault(m => m.Name != "")?.Name ?? "Unknown", g.ToList())).ToList();

    public void MarkRead(Guid from)
    {
        var changed = false;
        foreach (var m in _all.Where(m => m.From == from && !m.Read)) changed = m.Read = true;
        if (changed) Save();
    }

    public void Clear()
    {
        _all.Clear();
        Save();
    }

    private void Save()
    {
        try
        {
            var next = _path + ".new";
            File.WriteAllText(next, JsonSerializer.Serialize(_all));
            File.Move(next, _path, true);
            Problem = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Problem = e.Message;                     // still in memory, and tried again with the next change
        }
    }
}
