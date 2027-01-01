using AddOnsMenuEntry;
using ChaosGate;
using Hud = HudLook.Look;

namespace FlashMail;

public sealed class Config
{
    public bool Banner { get; set; } = true;
}

public sealed class Plugin : IChaosPlugin
{
    private PluginContext _ctx = null!;
    private Config _config = new();
    private readonly MailMenu _menu = new();
    private AddOnsEntry? _entry;
    private readonly Dictionary<Guid, Mail> _mail = new();
    private readonly Pages _pages = new();
    private string _status = "Waiting for the game...";
    private string _label = "";
    private bool _tried, _confirmClear, _face;
    private Window _shown;
    private Event _event;
    private double _bannerAgain, _redraw;
    private (float Y, int Rows, List<Line> Lines, bool Pick)? _page;
    private string[][]? _hidden;                     // names that Streamer Mode hides now

    public bool HasSettings => true;

    public void Initialize(PluginContext context)
    {
        _ctx = context;
        _config = _ctx.LoadConfig<Config>() ?? new Config();
        Directory.CreateDirectory(_ctx.ConfigDirectory);
        _entry = new AddOnsEntry("FlashMail", "Flash Mail", () => [$"Pop-up for a new tell\t{AddOnsEntry.OnOff(_config.Banner)}\tShows \"You have Flash Mail\" when a tell comes in."],
            (_, _) => { _config.Banner = !_config.Banner; _ctx.SaveConfig(_config); });
        _ctx.Update += OnUpdate;
    }

    public void Dispose()
    {
        _entry?.Dispose();
        _ctx.Update -= OnUpdate;
        _menu.Dispose();
    }

    private Mail MailOf(Guid player)
    {
        if (!_mail.TryGetValue(player, out var m)) _mail[player] = m = new Mail(_ctx.ConfigDirectory, player);
        return m;
    }

    private void OnUpdate()
    {
        if (!_ctx.Memory.Available) return;
        if (!_tried)
        {
            _tried = true;
            var result = _menu.Add(_ctx.Memory);
            _ctx.Log.Info($"Flash Mailbox in the Social menu: {result}");
            _status = _menu.Added ? "On. In the game: Social > Flash Mailbox." : "Not working. If the game was just updated, the addon needs an update too.";
            if (!_menu.Added) _ctx.Notify("Flash Mail", _status, NotifyKind.Error);
        }
        if (!_menu.Added) return;
        _menu.Match(Hud.Shared);

        var now = _ctx.Game.Time;
        var changed = false;
        var received = false;
        foreach (var t in _menu.TakeTells())
        {
            MailOf(t.Player).Add(new Message { From = t.Other, Sent = t.Sent, Read = t.Sent, Name = t.Name, Text = t.Text, Time = DateTime.UtcNow });
            changed = true;
            received |= !t.Sent;
        }
        if (received) _bannerAgain = now + 3;                         // a quick talk shows it once, not for every line
        _menu.BannerReady = _config.Banner && now >= _bannerAgain;

        var why = Event.None;
        switch (_menu.TakeEvent())
        {
            case Event.None: break;
            case Event.NotStarted: _ctx.Notify("Flash Mail", "The chat could not be opened. Try again.", NotifyKind.Error); break;
            case var e: _event = e; why = e; break;
        }

        var shown = _menu.Shown;
        if (_menu.Player is not { } player)
        {
            if (shown != Window.None) _menu.Close();
            _shown = Window.None;
            return;
        }
        if (shown != _shown) _page = null;
        var mail = MailOf(player);
        var presses = _menu.TakePresses();
        if (shown == Window.Mailbox) Mailbox(mail, presses, shown != _shown, changed, now, why);
        else if (shown == Window.Message) Message(presses, shown != _shown);
        _shown = _menu.Shown;

        var label = mail.Unread > 0 ? $"Flash Mailbox ({mail.Unread})" : "Flash Mailbox";
        if (label != _label) _menu.SetLabel(_label = label);
    }

    private void Mailbox(Mail mail, List<(int Pressed, int Repeated)> presses, bool opened, bool changed, double now, Event why)
    {
        if (opened) _pages.Start(mail);
        else if (changed) _pages.Update(mail);
        var hidden = HiddenNames.Now;                                 // a new array each time it changes
        var draw = opened || changed || now >= _redraw || _face != _menu.HasFace || hidden != _hidden;
        if (why != Event.None && _pages.Letter)
        {
            _pages.Notice = why;                                      // the answer to a reply that could not be started
            draw = true;
        }
        foreach (var (pressed, repeated) in opened ? [] : presses)
        {
            var (sound, close) = _pages.Press(pressed, repeated, mail);
            if (sound != 0) _menu.Play(sound);
            if (_pages.TakeReply()) _menu.StartReply(_pages.Friend);
            if (close)
            {
                _menu.Close();
                return;
            }
            draw = true;
        }
        if (draw)
        {
            _redraw = now + 1;
            _hidden = hidden;
            _face = _menu.HasFace;
            var face = _face && _pages.Letter && _pages.Notice == Event.None;
            var (y, rows) = _pages.Small ? (176, 4) : face ? (148, 12) : (56, 18);
            var lines = _pages.Draw(DateTime.Now, face, hidden == null ? null : HiddenNames.Cover(hidden, _pages.Names));
            _menu.Show(y, rows, lines, _pages.Friend, face);
            _page = (y, rows, lines, !_pages.Letter && !_pages.Small);
        }
    }

    private void Message(List<(int Pressed, int Repeated)> presses, bool opened)
    {
        if (opened)
        {
            var name = HiddenNames.Now is { } hidden ? HiddenNames.Cover(hidden, [_menu.Friend])(_menu.Friend) : _menu.Friend;
            var lines = Pages.Why(_event, name);
            _menu.Show(176, 4, lines);
            _page = (176, 4, lines, false);
            return;
        }
        if (!presses.Any(p => (p.Pressed & 0xF0) != 0)) return;
        _menu.Play(0x13);
        _menu.Close();
    }

    /// <summary>The page in Custom HUD's look, only while Custom HUD draws the Social menu. Without it the game draws the page.</summary>
    public void Draw()
    {
        if (!_menu.Added || !Hud.Shared || _menu.Own(_ctx.Game.Time) is not { } own || _page is not { } page) return;
        if (Hud.Begin("flashmail-page", own.Wide, own.Scale, _ctx.Game.Time))
            Hud.Page("Flash Mail", page.Y, page.Rows, page.Lines.Select(l => (l.X, l.Y, l.Color, l.Text)), page.Pick);
        Hud.End();
    }

    public void DrawSettings()
    {
        Ui.TextWrapped(_status);
        var banner = _config.Banner;
        if (Ui.Checkbox("Show \"You have Flash Mail\" when a tell comes in", ref banner))
        {
            _config.Banner = banner;
            _ctx.SaveConfig(_config);
        }
        Ui.TextWrapped("The tells you receive and send are saved on this PC only, for each character.");
        if (!_menu.Added || _menu.Player is not { } player) return;
        if (MailOf(player).Problem is { } problem) Ui.TextWrapped($"The mail could not be saved: {problem}");
        if (MailOf(player).Count == 0) return;
        if (!_confirmClear)
        {
            if (Ui.Button("Delete this character's Flash Mail")) _confirmClear = true;
            return;
        }
        Ui.TextWrapped("Delete it for good?");
        if (Ui.Button("Delete"))
        {
            MailOf(player).Clear();
            _confirmClear = false;
        }
        if (Ui.Button("Keep")) _confirmClear = false;
    }
}
