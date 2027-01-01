// Checks the mailbox pages and the saved mail without the game. Usage: dotnet run --project test
using FlashMail;
var dir = Directory.CreateTempSubdirectory().FullName;
var me = Guid.NewGuid();
var n = 0;
void Check(bool ok, string what) { n++; if (!ok) throw new Exception(what); }
const int Up = 0x1000, Down = 0x4000, Circle = 0x20, Cross = 0x40;
var now = DateTime.Now;
bool Has(List<Line> l, string t) => l.Any(x => x.Text.Contains(t));

var mail = new Mail(dir, me);
var pages = new Pages();
pages.Start(mail);
Check(Has(pages.Draw(now), "No Flash Mail yet."), "empty");
Check(pages.Press(Circle, Circle, mail) == (0, false) && pages.Press(Cross, Cross, mail) == (0x13, true), "empty buttons");
var a = Guid.NewGuid(); var b = Guid.NewGuid();
mail.Add(new() { From = a, Name = "Friend", Text = "first", Time = DateTime.UtcNow.AddDays(-2) });
mail.Add(new() { From = b, Name = "Other", Text = "hey", Time = DateTime.UtcNow });
mail.Add(new() { From = a, Name = "Friend", Text = "second", Time = DateTime.UtcNow });
mail = new Mail(dir, me);                                            // the client was closed and started again
Check(mail.Count == 3 && mail.Unread == 3, "saved");
Check(new Mail(dir, Guid.NewGuid()).Count == 0, "another character has its own");
pages.Start(mail);
var d = pages.Draw(now);
Check(Has(d, "Friend") && Has(d, "Other") && Has(d, "2 new") && Has(d, "1 new"), "people");
Check(pages.Press(Circle, Circle, mail) == (0x12, false), "open");
d = pages.Draw(now);
Check(Has(d, "first") && Has(d, "second") && !Has(d, "hey") && d.Count(x => x.Text.EndsWith("New")) == 2, "letters");
Check(d.FindIndex(x => x.Text == "second") < d.FindIndex(x => x.Text == "first"), "newest first");
Check(mail.Unread == 1 && new Mail(dir, me).Unread == 1, "read");
mail.Add(new() { From = b, Name = "Other2", Text = "again", Time = DateTime.UtcNow });
pages.Update(mail);
Check(Has(pages.Draw(now), "second"), "stays with the same person");
Check(pages.Press(Cross, Cross, mail) == (0x13, false), "back");
d = pages.Draw(now);
Check(d.First(x => x.Text == ">").Y == 100 && d.First(x => x.Text == "Friend").Y == 100 && Has(d, "Other2"), "back on the same person");

// the player's own tells: in between, marked, never new
var c = Guid.NewGuid();
var unread = mail.Unread;
mail.Add(new() { From = a, Sent = true, Read = true, Name = "", Text = "my answer", Time = DateTime.UtcNow });
mail.Add(new() { From = c, Sent = true, Read = true, Name = "", Text = "to someone", Time = DateTime.UtcNow });
mail = new Mail(dir, me);
Check(mail.Unread == unread && mail.Senders()[0] is { Id: var top, Name: "Unknown" } && top == c && mail.Senders()[1].Name == "Friend", "own tells");
pages.Start(mail);
pages.Press(Down, Down, mail);
pages.Press(Circle, Circle, mail);
d = pages.Draw(now);
Check(d[0].Text.EndsWith("  You") && d[1].Text == "my answer" && d[0].Color == d[1].Color && Has(d, "second") && !Has(d, "New"), "both sides");
pages.Press(Cross, Cross, mail);

var rnd = new Random(1);
string Word() => new(Enumerable.Range(0, rnd.Next(1, rnd.Next(4) == 0 ? 120 : 12)).Select(_ => rnd.Next(8) == 0 ? 'あ' : (char)rnd.Next(33, 126)).ToArray());
int Size(string s) => s.Sum(c => c < 0x250 ? 1 : 2);
for (var i = 0; i < 3000; i++)
{
    var t = string.Join(" ", Enumerable.Range(0, rnd.Next(0, 9)).Select(_ => Word()));
    var l = Pages.Split(t);
    Check(l.All(x => Size(x) is > 0 and <= 55) && string.Concat(l).Replace(" ", "") == t.Replace(" ", ""), "split: " + t);
}
var ids = Enumerable.Range(0, 30).Select(_ => Guid.NewGuid()).ToArray();
for (var i = 0; i < 1100; i++) { var k = rnd.Next(30); if (i % 40 == 0 || i > 1060) mail.Add(new() { From = ids[k], Name = "Player" + k, Text = Word(), Time = DateTime.UtcNow.AddHours(-i) }); }
pages.Start(mail);
for (var i = 0; i < 20000; i++)
{
    var k = 1 << rnd.Next(4, 16);
    var hold = rnd.Next(3) == 0;
    if (pages.Press(hold ? 0 : k, k, mail).Close) pages.Start(mail);
    if (i % 500 == 0) { mail.Add(new() { From = ids[rnd.Next(30)], Name = "P", Text = Word(), Time = DateTime.UtcNow }); pages.Update(mail); }
    var face = rnd.Next(2) == 0;
    d = pages.Draw(now, face);
    Check(d.Count > 0 && d.All(x => x.Y >= (face && pages.Letter ? 172 : 80) && x.Y <= 348 && d.Count(y => y.Y == x.Y) <= 4 && x.X + 7 * Size(x.Text) <= 455 && Size(x.Text) > 0), "inside the window: " + string.Join("|", d.Where(x => x.X + 7 * Size(x.Text) > 455)));
}

// Reply
var m3 = new Mail(dir, Guid.NewGuid());
m3.Add(new() { From = b, Name = new string('n', 60), Text = string.Join(" ", Enumerable.Repeat("word", 300)), Time = DateTime.UtcNow.AddHours(-1) });
m3.Add(new() { From = a, Name = "Friend", Text = "hello", Time = DateTime.UtcNow });
const int Square = 0x80;
pages.Start(m3);
Check(!Has(pages.Draw(now), "Reply") && pages.Press(Square, Square, m3) == (0, false) && !pages.TakeReply(), "not in the list of people");
pages.Press(Circle, Circle, m3);
Check(Has(pages.Draw(now), "Square: Reply") && !pages.TakeReply(), "hint");
Check(pages.Press(Square, Square, m3) == (0, false) && pages.Friend == a && pages.TakeReply() && !pages.TakeReply(), "reply once");
Check(pages.Press(0, Square, m3) == (0, false) && !pages.TakeReply(), "holding Square does nothing more");
foreach (var (why, text) in new[] { (Event.Offline, "Friend is offline."), (Event.NoDirectInput, "Direct Input"), (Event.NotFriend, "Friend is not in your Member Addresses") })
foreach (var key in new[] { Cross, Circle, Square, 0x10 })
{
    pages.Notice = why;
    d = pages.Draw(now);
    Check(pages.Small && Has(d, text) && !Has(d, "hello") && d.All(x => x.Y is >= 190 and <= 230 && x.X + 7 * Size(x.Text) <= 455), "why: " + text);
    Check(pages.Press(Down, Down, m3) == (0, false) && pages.Small, "stays");
    Check(pages.Press(key, key, m3) == (0x13, false) && !pages.Small && !pages.TakeReply() && Has(pages.Draw(now), "hello"), "back to the mail");
}
pages.Press(Cross, Cross, m3);
pages.Press(Down, Down, m3);
pages.Press(Circle, Circle, m3);
d = pages.Draw(now);
var foot = d.Where(x => x.Y == 348).ToList();
Check(foot.Count == 2 && foot[0].Text.Contains("nn.., page 1 / ") && foot[0].X + 7 * Size(foot[0].Text) < foot[1].X, "a long name leaves room: " + foot[0].Text);
Check(Pages.Why(Event.NotFriend, new string('n', 80)).Count == 3, "a long name in the small window");
pages.Notice = Event.Offline;
pages.Start(m3);
Check(!pages.Small, "opened again");

// Names hidden by Streamer Mode
const string Key = "ChaosGate.HiddenNames";
void Share(object? o) => AppDomain.CurrentDomain.SetData(Key, o);
Check(HiddenNames.Now == null, "nothing shared");
foreach (var odd in new object[] { "x", new string[1][], new string[2][], new[] { "a" } }) { Share(odd); Check(HiddenNames.Now == null, "not the lists"); }
Share(new[] { new[] { "Jo", "Jo Smith", "\u30ab\u30a4\u30c8", "Ann", "A", "" }, new[] { "Izzy", "Jo Smithson", "Ann Lee" } });
var cover = HiddenNames.Cover(HiddenNames.Now!, ["Sender", "Izzy"]);
foreach (var (text, want) in new[] { ("Jo", "**"), ("hi Jo!", "hi **!"), ("Jo Smith", "********"), ("Jo Smithson", "Jo Smithson"), ("Joe and MoJo", "Joe and MoJo"), ("\u30ab\u30a4\u30c8x", "******x"), ("Ann Lee, Ann", "Ann Lee, ***"),
    ("A", "*"), ("A dog", "A dog"), ("Izzy", "Izzy"), ("Sender, page 1", "******, page 1"), ("", "") }) Check(cover(text) == want, $"{text}: {cover(text)}");
var m2 = new Mail(dir, Guid.NewGuid());
m2.Add(new() { From = a, Name = "Longname", Text = new string('x', 50) + " Jo Smith and Ann", Time = DateTime.UtcNow });
pages.Start(m2);
cover = HiddenNames.Cover(HiddenNames.Now!, pages.Names);
Check(Has(pages.Draw(now, false, cover), "********") && !Has(pages.Draw(now, false, cover), "Longname") && Has(pages.Draw(now), "Longname"), "sender hidden");
pages.Press(Circle, Circle, m2);
pages.Notice = Event.Offline;
Check(!Has(pages.Draw(now, false, cover), "Longname") && Has(pages.Draw(now, false, cover), "******** is offline."), "hidden in the small window");
pages.Notice = Event.None;
foreach (var face in new[] { false, true })
{
    d = pages.Draw(now, face, cover);
    Check(!Has(d, "Longname") && !Has(d, "Jo") && !Has(d, "Smith") && Has(d, "and ***"), "letter hidden, also over two lines");
}
Share(null);
Check(HiddenNames.Now == null && m2.Senders()[0].Name == "Longname", "over, and the mail keeps the name");

File.WriteAllText(Path.Combine(dir, $"mail-{me:N}.json"), "{broken");
Check(new Mail(dir, me).Count == 0 && File.Exists(Path.Combine(dir, $"mail-{me:N}.json.damaged")), "damaged file");
Console.WriteLine($"checks passed: {n}");
namespace FlashMail { internal enum Event { None, Offline, NoDirectInput, NotStarted, NotFriend } internal readonly record struct Line(float X, float Y, uint Color, string Text); }
