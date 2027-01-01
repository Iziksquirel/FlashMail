# Flash Mail

A [ChaosGate](https://github.com/dotChaosGate/ChaosGate) plugin for .hack//Epitaph. It keeps the tells you receive and send in a mailbox, so you can read them after the chat has scrolled away.

- **Social > Flash Mailbox** lists everyone you exchanged tells with. Pick a person to read both sides, newest first; your own are green and marked "You". For a friend, the portrait panel from the friend page is shown above them.
- **Send Flashmail** on a friend's page opens the game's own chat line with a tell to that friend. You write it and send it yourself. If the friend is offline, it says so.
- **Reply:** press Square while you read someone's mail. The menu closes and the chat line opens with them chosen. If they are offline or not in your Member Addresses, a small window says so.
- **"You have Flash Mail"** appears at the top left when a tell comes in. It can be turned off in the plugin's settings, or in the game under **AddOns** with [AddOns Menu](https://github.com/Iziksquirel/AddOnsMenu).

While [Streamer Mode](https://github.com/Iziksquirel/StreamerMode) 1.2.0 or later hides names, the mailbox shows stars instead of them, also when Custom HUD draws the menus. The saved mail keeps the names.

## Your messages

Tells are saved on your PC only, one file for each character, in the plugin's settings folder. The last 1000 are kept. They are plain text files, so anyone who can open your files can read them. A button in the plugin's settings deletes them.

Only tells received or sent while the plugin is on are saved. The mailbox can be read only while you are logged in.

## How it works

- **Tells:** when the game adds a tell to its chat log, the plugin copies the other person's name and id and the text. Your own are noted when the server sends them back to your chat log.
- **Social menu and friend page:** one entry is added to each. The windows, text, sounds and portrait are drawn by the game's own functions. While the Custom HUD plugin (0.18.5 or newer) draws the game's menus, this plugin draws the mailbox pages itself, in that look; the portrait is still the game's.
- **Send Flashmail and Reply:** call the functions the game uses to open the chat line and choose who a tell goes to. Direct Input has to be on in the game's Chat options.
- Nothing is automated, and no login data or server address is read.

Instructions are replaced with `GameMemory.PatchCode` by jumps to blocks written with `GameMemory.WriteCodeCave`. Turning the plugin off restores all of them. No game files are changed.

- [`flash_mail.asm`](dev/flash_mail.asm) is the source of the machine code in `MailCode.cs`, and [`build_mail.py`](dev/build_mail.py) assembles it with NASM.
- [`test_mail.py`](dev/test_mail.py) runs the game's own functions with it in an emulator, also together with [Notification Sounds](https://github.com/Iziksquirel/NotificationSounds).
- [`test`](test/Test.cs) checks the pages and the saved mail: `dotnet run --project test`.

Made for client 0.1.825a as updated on December 31, 2026. It is added only if the game code it relies on is exactly as in that version. After a game update it does nothing until it is updated, and says so in its settings.

## Build

With the .NET 8 SDK, against a ChaosGate checkout or an install:

```
dotnet build FlashMail -c Release -p:ChaosGateRepo=<full path to a ChaosGate checkout>
dotnet build FlashMail -c Release -p:ChaosGateFramework=<ChaosGate install>\framework
```

## License

[MIT](LICENSE)
