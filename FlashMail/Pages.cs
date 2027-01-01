using System.Globalization;

namespace FlashMail;

/// <summary>What the mailbox shows: first everyone with mail, then the mail from and to the one that was chosen.</summary>
internal sealed class Pages
{
    private const int Up = 0x1000, Right = 0x2000, Down = 0x4000, Left = 0x8000, Triangle = 0x10, Circle = 0x20, Cross = 0x40, Square = 0x80;
    private const int Rows = 13, RowsFace = 8;       // lines of text on a page, and on one with a portrait above it
    private const float Top = 80, TopFace = 172, Step = 20, Foot = 348;
    private const int Width = 55;                    // in letters of 7 pixels
    private const string ReplyText = "Square: Reply";
    private const float ReplyX = 455 - 7 * 13;       // it ends where the longest line does
    private const uint White = 0x808080, Yellow = 0x20A0A0, Blue = 0x808050, Green = 0x609060;

    private List<Sender> _senders = new();
    private Sender? _open;
    private Guid _chosen;
    private HashSet<Message> _new = new();
    private bool _reply;
    private int _row, _first, _scroll, _length, _lines = Rows;

    /// <summary>Whose portrait to look for: the one chosen.</summary>
    public Guid Friend => _chosen;

    /// <summary>True on the page with someone's mail.</summary>
    public bool Letter => _open != null;

    /// <summary>Shown in place of someone's mail until the next button: why a reply could not be started.</summary>
    public Event Notice { get; set; }

    /// <summary>True once after Reply was chosen, for the person in <see cref="Friend"/>.</summary>
    public bool TakeReply()
    {
        var r = _reply;
        _reply = false;
        return r;
    }

    public void Start(Mail mail)
    {
        Notice = Event.None;
        _reply = false;
        _open = null;
        _row = _first = 0;
        Update(mail);
    }

    /// <summary>Takes over what changed in the mail while the mailbox is open.</summary>
    public void Update(Mail mail)
    {
        _senders = mail.Senders();
        if (_open == null)
        {
            var at = _senders.FindIndex(s => s.Id == _chosen);
            if (at >= 0 && _row > 0) _row = at;                      // someone new came on top
            Keep();
            return;
        }
        _open = _senders.Find(s => s.Id == _chosen);
        if (_open == null)
        {
            Notice = Event.None;
            return;
        }
        foreach (var m in _open.Mail.Where(m => !m.Read)) _new.Add(m);
        mail.MarkRead(_chosen);
    }

    private void Keep()
    {
        _row = Math.Clamp(_row, 0, Math.Max(0, _senders.Count - 1));
        _first = Math.Clamp(_first, Math.Max(0, _row - Rows + 1), _row);
        _chosen = _senders.Count > 0 ? _senders[_row].Id : default;
    }

    /// <summary>A button. Returns the menu sound that goes with it (0 = none) and whether the mailbox closes.</summary>
    public (int Sound, bool Close) Press(int pressed, int repeated, Mail mail)
    {
        if (Notice != Event.None)
        {
            if ((pressed & (Triangle | Circle | Cross | Square)) == 0) return (0, false);
            Notice = Event.None;
            return (0x13, false);
        }
        var page = _open != null ? _lines : Rows;
        var step = (repeated & Down) != 0 ? 1 : (repeated & Up) != 0 ? -1 : (repeated & Right) != 0 ? page : (repeated & Left) != 0 ? -page : 0;
        if ((pressed & (Cross | Triangle)) != 0)
        {
            if (_open == null) return (0x13, true);
            _open = null;
            _row = Math.Max(0, _senders.FindIndex(s => s.Id == _chosen));
            Update(mail);
            return (0x13, false);
        }
        if (_open != null)
        {
            if ((pressed & Square) != 0)
            {
                _reply = true;
                return (0, false);                                    // the game's side plays the sound that fits
            }
            var to = Math.Clamp(_scroll + step, 0, Math.Max(0, _length - _lines));
            if (to == _scroll) return (0, false);
            _scroll = to;
            return (0x11, false);
        }
        if (_senders.Count == 0) return (0, false);
        if ((pressed & Circle) != 0)
        {
            _open = _senders[_row];
            _scroll = 0;
            _new = new();
            Update(mail);
            return (0x12, false);
        }
        if (step == 0) return (0, false);
        var row = Math.Abs(step) == 1 ? (_row + step + _senders.Count) % _senders.Count : Math.Clamp(_row + step, 0, _senders.Count - 1);
        if (row == _row) return (0, false);
        _row = row;
        Keep();
        return (0x11, false);
    }

    /// <summary>Nothing to show but one line, for which a small window is enough.</summary>
    public bool Small => _senders.Count == 0 || Notice != Event.None;

    /// <summary>Why a tell to this person could not be started, as a small window shows it.</summary>
    public static List<Line> Why(Event why, string name)
    {
        var lines = why switch
        {
            Event.NoDirectInput => ["Sending needs Direct Input.", "Turn it on in the Chat options."],
            Event.NotFriend => Split($"{name} is not in your Member Addresses, so a tell can't be sent."),
            _ => Split($"{name} is offline."),
        };
        var top = 210 - Step / 2 * (Math.Min(lines.Count, 3) - 1);
        return lines.Take(3).Select((l, i) => new Line(67, top + Step * i, White, l)).ToList();
    }

    public List<Line> Draw(DateTime now, bool face = false, Func<string, string>? cover = null)
    {
        cover ??= text => text;
        if (_open != null && Notice != Event.None) return Why(Notice, cover(_open.Name));
        return _open == null ? People(now, cover) : Letters(_open, now, face, cover);
    }

    /// <summary>Splits a text at its spaces into lines that fit. The game's font has letters of 7 and, for Japanese, 14 pixels.</summary>
    internal static List<string> Split(string text)
    {
        var lines = new List<string>();
        var line = "";
        var width = 0;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var size = word.Sum(Size);
            if (width > 0 && width + 1 + size <= Width)
            {
                line += " " + word;
                width += 1 + size;
                continue;
            }
            if (width > 0) lines.Add(line);
            line = "";
            width = 0;
            foreach (var c in word)
            {
                if (width + Size(c) > Width && !char.IsLowSurrogate(c))
                {
                    lines.Add(line);
                    line = "";
                    width = 0;
                }
                line += c;
                width += Size(c);
            }
        }
        if (width > 0) lines.Add(line);
        return lines;
    }

    private static string Cut(string text, int width)
    {
        if (text.Sum(Size) <= width) return text;
        var n = 0;
        for (width -= 2; n < text.Length && (width -= Size(text[n])) >= 0;) n++;
        if (n > 0 && char.IsHighSurrogate(text[n - 1])) n--;
        return text[..n] + "..";
    }

    private static int Size(char c) => c < 0x250 ? 1 : 2;

    /// <summary>The names of everyone in the mailbox.</summary>
    public IEnumerable<string> Names => _senders.Select(s => s.Name);

    private List<Line> People(DateTime now, Func<string, string> cover)
    {
        var r = new List<Line>();
        if (_senders.Count == 0)
        {
            r.Add(new(67, 210, White, "No Flash Mail yet."));
            return r;
        }
        for (var i = _first; i < Math.Min(_senders.Count, _first + Rows); i++)
        {
            var s = _senders[i];
            var y = Top + Step * (i - _first);
            var color = i == _row ? Yellow : White;
            if (i == _row) r.Add(new(53, y, Yellow, ">"));
            r.Add(new(67, y, color, cover(s.Name)));
            if (s.Unread > 0) r.Add(new(250, y, Yellow, $"{s.Unread} new"));
            r.Add(new(355, y, color, When(s.Mail[0].Time, now)));
        }
        r.Add(new(67, Foot, Blue, $"{_row + 1} / {_senders.Count}"));
        return r;
    }

    private List<Line> Letters(Sender s, DateTime now, bool face, Func<string, string> cover)
    {
        _lines = face ? RowsFace : Rows;
        var top = face ? TopFace : Top;
        var all = new List<(uint Color, string Text)>();
        foreach (var m in s.Mail)
        {
            all.Add((m.Sent ? Green : _new.Contains(m) ? Yellow : Blue, When(m.Time, now) + (m.Sent ? "  You" : _new.Contains(m) ? "  New" : "")));
            all.AddRange(Split(cover(m.Text)).Select(l => (m.Sent ? Green : White, l)));
        }
        _length = all.Count;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _length - _lines));
        var r = new List<Line>();
        for (var i = _scroll; i < Math.Min(_length, _scroll + _lines); i++) r.Add(new(57, top + Step * (i - _scroll), all[i].Color, all[i].Text));
        var page = _length > _lines ? $", page {(_scroll + _lines - 1) / _lines + 1} / {(_length - 1) / _lines + 1}" : "";
        r.Add(new(57, Foot, Blue, Cut(cover(s.Name), (int)(ReplyX - 57) / 7 - 1 - page.Length) + page));
        r.Add(new(ReplyX, Foot, White, ReplyText));
        return r;
    }

    private static string When(DateTime utc, DateTime now)
    {
        var t = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return t.ToString(t.Date == now.Date ? "HH:mm" : t.Year == now.Year ? "MMM d, HH:mm" : "MMM d, yyyy", CultureInfo.InvariantCulture);
    }
}
