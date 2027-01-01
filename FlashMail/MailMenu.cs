using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using ChaosGate;

namespace FlashMail;

/// <summary>A tell: whose mail it goes in, the other person, and whether the player sent it to them.</summary>
internal readonly record struct Tell(Guid Player, Guid Other, bool Sent, string Name, string Text);

/// <summary>One text on a page: where, in which colour (0xBBGGRR), and what.</summary>
internal readonly record struct Line(float X, float Y, uint Color, string Text);

internal enum Window { None, Mailbox, Message }
internal enum Event { None, Offline, NoDirectInput, NotStarted, NotFriend }

/// <summary>
/// Everything that touches the game: the "Flash Mailbox" entry of the SOCIAL menu, "Send Flashmail" on a friend's page,
/// and the tells that come in and go out. The code is in dev/flash_mail.asm. It is only put in when all the game code that it relies
/// on looks exactly as in client 0.1.825a; in any other version the plugin does nothing.
/// Sending only opens the game's own chat line with the friend chosen. The player writes the tell and sends it.
/// </summary>
internal sealed unsafe class MailMenu : IDisposable
{
    private const string ListSig = "55 41 57 41 56 41 55 41 54 56 57 53 48 81 EC 88 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 00 FE FF FF FF 44 89 C3 48 89 D7 48 89 CE";
    private const long List = 0x1406C2EA0;           // where that is in 0.1.825a; the other addresses below are too
    private const string NotesKey = "ChaosGate.FlashMail.Notes";

    // The notes, as in dev/flash_mail.asm
    private const int Open = 0, Sound = 4, Presses = 8, Banner = 0x0C, Queue = 0x10, Page = 0x50, Label = 0x58, Face = 0x60,
        Like = 0x64, Drawn = 0x68, Scale = 0x6C, Wide = 0x70, Reply = 0x74, ReplyTo = 0x78,
        Wait = 0x88, EventNote = 0x8C, NameLength = 0xA0, Name = 0xA8, Me = 0xE8, LoggedIn = 0xF8, Tells = 0xFC,
        Ring = 0x100, RingSize = 64, TellSize = 0x100, NotesSize = Ring + RingSize * TellSize;

    // The table at the end of the blocks: 0 = the notes, else a game address
    private static readonly long[] Table =
    [
        0, 0x1406B79E0, 0x140C30D30, 0x141545990, 0x141545998, 0x14077D550, 0x1414D7B90, 0x1406C2EA0, 0x1406B7C20,
        0x1406918A0, 0x14079E100, 0x140716570, 0x1407DE920, 0x1407DC0C0, 0x140761680, 0x14062C350, 0x1407FAAE0, 0x1407E04D0,
        0x1406D8401, 0x1406C2FCA, 0x1406E6CA6, 0x1406E6C7E, 0x1406C3435, 0x1406B9118, 0x1406B7D45, 0x1406BB81A, 0x1406BC62A, 0x140701545,
    ];

    // Which block goes where, in the order they are put in. The two that show something new to choose are last.
    private static readonly (int Block, long At)[] Places =
        [(0, 0x1406D83F9), (6, 0x1406B9111), (5, 0x140701540), (2, 0x1407600DF), (3, 0x1406E6C72), (4, 0x1406C3430), (8, 0x1406BB813), (7, 0x1406B7D40), (1, 0x1406C2FC2)];

    private const int BufferSize = 0x4000, LabelSize = 256, Buffers = 4;

    private readonly List<CodePatch> _patches = new();
    private byte* _notes, _pages, _labels, _frame;
    private int _drawn;
    private double _drawnAt = -1;
    private int _page, _label, _tells, _presses;

    public bool Added => _patches.Count == Places.Length;

    /// <summary>Puts the blocks in; returns what happened, for the log.</summary>
    public string Add(GameMemory mem)
    {
        var list = mem.Resolve("flashmail.list", ListSig);
        if (list == 0) return "not found";
        foreach (var (at, code) in MailCode.Expected)
        {
            var now = new byte[code.Length];
            if (mem.ReadBytes(list + at, now) != now.Length || !now.AsSpan().SequenceEqual(code)) return $"different at {at:X}";
        }
        nint Real(long address) => (nint)(list + (address - List));

        // The notes outlive the plugin, as the blocks do, since the game may still be in a block when the plugin is turned off.
        if (!nint.TryParse(Environment.GetEnvironmentVariable(NotesKey), out var notes) || notes == 0)
        {
            notes = (nint)NativeMemory.AllocZeroed(NotesSize + (BufferSize + LabelSize) * Buffers);
            Environment.SetEnvironmentVariable(NotesKey, notes.ToString());
        }
        _notes = (byte*)notes;
        _pages = _notes + NotesSize;
        _labels = _pages + BufferSize * Buffers;
        Close();
        Set(Wait, 0);
        Set(EventNote, 0);
        Set(Banner, 0);
        Set(Sound, 0);
        Set(Reply, 0);
        _tells = Get(Tells);
        _presses = Get(Presses);
        _drawn = Get(Drawn);
        Set(Like, 0);
        _frame = (byte*)Real(0x1406EFCC1);
        SetLabel("Flash Mailbox");

        var blocks = (byte[])MailCode.Code.Clone();
        int Offset(int i) => BinaryPrimitives.ReadInt32LittleEndian(blocks.AsSpan(i * 4));
        for (var i = 0; i < Table.Length; i++)
            BinaryPrimitives.WriteInt64LittleEndian(blocks.AsSpan(Offset(Places.Length) + i * 8), Table[i] == 0 ? notes : Real(Table[i]));
        var cave = mem.WriteCodeCave("flash-mail", blocks.Length, _ => blocks);
        if (cave == 0) return "no room for the code";

        foreach (var (block, where) in Places)
        {
            var at = Real(where);
            var old = new byte[5];
            if (mem.ReadBytes(at, old) != 5) { Dispose(); return "not readable"; }
            var call = where == 0x1407600DF;                         // the text of an entry is a call and stays one
            var jump = new byte[5];
            jump[0] = call ? (byte)0xE8 : (byte)0xE9;
            BinaryPrimitives.WriteInt32LittleEndian(jump.AsSpan(1), (int)(cave + Offset(block) - (at + 5)));
            var skip = call ? 1 : 0;                                 // its first byte is in another 8-byte block
            var patch = mem.PatchCode(at + skip, old.AsSpan(skip), jump.AsSpan(skip));
            if (patch == null) { Dispose(); return $"not changed at {where:X}"; }
            _patches.Add(patch);
        }
        return "added";
    }

    private int Get(int note) => Volatile.Read(ref *(int*)(_notes + note));
    private void Set(int note, int value) => Volatile.Write(ref *(int*)(_notes + note), value);
    private void SetPointer(int note, byte* value) => Volatile.Write(ref *(nint*)(_notes + note), (nint)value);

    /// <summary>The player's character, or null while not logged in.</summary>
    public Guid? Player => Get(LoggedIn) != 0 ? *(Guid*)(_notes + Me) : null;

    /// <summary>
    /// Looks who draws the menu that the page opens from: Custom HUD turns the game's call for the menu's frame (E8) into a jump (EB).
    /// Only asked while nothing is open, since Custom HUD gives the menu back when nothing of it shows.
    /// </summary>
    public void Match(bool shared)
    {
        if (!shared) Set(Like, 0);
        else if (Shown == Window.None) Set(Like, *_frame == 0xEB ? 1 : 0);
    }

    /// <summary>The plugin should draw the page now: the menu scale and if the screen is wide.</summary>
    public (float Scale, bool Wide)? Own(double now)
    {
        var drawn = Get(Drawn);
        if (drawn != _drawn) (_drawn, _drawnAt) = (drawn, now);
        if (Get(Like) == 0 || Shown == Window.None || _drawnAt < 0 || now - _drawnAt > 0.1) return null;
        return (BitConverter.Int32BitsToSingle(Get(Scale)), Get(Wide) != 0);
    }

    public Window Shown => (Window)Get(Open);

    public void Close()
    {
        Set(Open, 0);
        SetPointer(Page, null);
        Set(Reply, 0);
    }

    /// <summary>Starts a tell to this person from the mailbox, like "Send Flashmail" on a friend's page: the game's own chat line opens
    /// with the friend chosen, or an <see cref="Event"/> comes that says why not.</summary>
    public void StartReply(Guid to)
    {
        *(Guid*)(_notes + ReplyTo) = to;
        Set(Reply, 1);
    }

    /// <summary>A sound of the game's menus: 0x11 move, 0x12 confirm, 0x13 cancel.</summary>
    public void Play(int sound) => Set(Sound, sound);

    /// <summary>True while the next tell will show "You have Flash Mail".</summary>
    public bool BannerReady
    {
        get => Get(Banner) != 0;
        set => Set(Banner, value ? 1 : 0);
    }

    public Event TakeEvent()
    {
        var e = Get(EventNote);
        if (e != 0) Set(EventNote, 0);
        return (Event)e;
    }

    /// <summary>The name of the friend whose page "Send Flashmail" was chosen on.</summary>
    public string Friend => Encoding.UTF8.GetString(_notes + Name, Math.Clamp(Get(NameLength), 0, 64));

    /// <summary>The tells that came in or went out since the last call.</summary>
    public List<Tell> TakeTells()
    {
        var r = new List<Tell>();
        var count = Get(Tells);
        if (count - _tells > RingSize) _tells = count - RingSize;
        for (; _tells != count; _tells++)
        {
            var t = _notes + Ring + (_tells & (RingSize - 1)) * TellSize;
            var text = new ReadOnlySpan<byte>(t + 0x78, 0x78);
            var end = text.IndexOf((byte)0);
            r.Add(new Tell(*(Guid*)(t + 0x10), *(Guid*)t, *(int*)(t + 0x24) != 0, Clean(new ReadOnlySpan<byte>(t + 0x28, Math.Clamp(*(int*)(t + 0x20), 0, 0x50))),
                Clean(end < 0 ? text : text[..end])));
        }
        return r;
    }

    private static string Clean(ReadOnlySpan<byte> text) =>
        string.Concat(Encoding.UTF8.GetString(text).Select(c => char.IsControl(c) || c == '\uFFFD' ? ' ' : c)).Trim();

    /// <summary>The buttons pressed since the last call: pressed now, and the same with repeats while held.</summary>
    public List<(int Pressed, int Repeated)> TakePresses()
    {
        var r = new List<(int, int)>();
        var count = Get(Presses);
        if (count - _presses > 16) _presses = count - 16;
        for (; _presses != count; _presses++)
        {
            var b = (uint)Get(Queue + (_presses & 15) * 4);
            r.Add(((int)(b & 0xFFFF), (int)(b >> 16)));
        }
        return r;
    }

    /// <summary>True while the game has a portrait for the friend given with the page that is shown.</summary>
    public bool HasFace => Get(Face) != 0;

    public void SetLabel(string text)
    {
        _label = (_label + 1) % Buffers;
        var at = _labels + LabelSize * _label;
        *(int*)at = Encoding.UTF8.GetBytes(text, new Span<byte>(at + 4, 250));
        SetPointer(Label, at);
    }

    /// <summary>Shows a page: a window from y down, with that many 16-pixel rows between its edges, and the texts on it.
    /// With a friend's id the game looks for the portrait; with showFace it is also drawn, above the window.</summary>
    public void Show(float y, int rows, List<Line> lines, Guid friend = default, bool showFace = false)
    {
        _page = (_page + 1) % Buffers;                               // the game may still be drawing the one before
        var page = _pages + BufferSize * _page;
        var item = page + 48;
        var text = item + 24 * lines.Count;
        var end = page + BufferSize;
        var count = 0;
        foreach (var l in lines)
        {
            var size = Encoding.UTF8.GetByteCount(l.Text);
            if (size == 0) continue;
            if (text + size > end) break;
            Encoding.UTF8.GetBytes(l.Text, new Span<byte>(text, size));
            *(float*)item = l.X;
            *(float*)(item + 4) = l.Y;
            *(uint*)(item + 8) = l.Color;
            *(int*)(item + 12) = size;
            *(nint*)(item + 16) = (nint)text;
            item += 24;
            text += size;
            count++;
        }
        *(int*)page = count;
        *(float*)(page + 4) = y;
        *(int*)(page + 8) = rows;
        *(int*)(page + 12) = showFace ? 1 : 0;
        *(Guid*)(page + 16) = friend;
        *(float*)(page + 32) = 39;
        *(float*)(page + 36) = y - 100;
        SetPointer(Page, page);
    }

    public void Dispose()
    {
        for (var i = _patches.Count - 1; i >= 0; i--) _patches[i].Dispose();
        _patches.Clear();
        if (_notes == null) return;
        Close();
        Set(Wait, 0);
    }
}
