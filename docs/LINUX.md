# HunterPie on Linux

Native Linux port of [HunterPie](https://github.com/HunterPie/HunterPie) for games running under Steam Proton/Wine.
Primary target: **Monster Hunter Wilds**. HunterPie itself runs natively (.NET 10), not inside Wine.

![Overlay demo (--snapshot)](images/overlay-demo.png)

## Status

| Piece | Status |
|---|---|
| Core / game readers (`HunterPie.Core`, `HunterPie.Integrations`) | Already cross-platform (net10.0), compile and run on Linux unchanged |
| Process detection (Proton) | ✅ `/proc` scan, matches Wine `argv[0]` (`...\MonsterHunterWilds.exe`) |
| Game version | ✅ Read from the PE `VS_VERSIONINFO` of the `.exe` (no `FileVersionInfo` on Linux) |
| Base address | ✅ From `/proc/<pid>/maps`, fallback to PE `ImageBase` (verified by reading `MZ`) |
| Memory reading | ✅ `process_vm_readv` |
| Memory writing | ✅ `/proc/<pid>/mem` (ignores page protection; only Rise patches use it) |
| DLL injection (`HunterPie.Native`) | ❌ Not supported (only Monster Hunter World chat/damage hooks need it) |
| Window focus / title | ❌ Not available on Wayland; game is assumed focused, attach waits `HUNTERPIE_ATTACH_DELAY` (15s) after process start |
| Settings registry / credential vault | ✅ `~/.config/HunterPie/{registry,credentials}.json` (0600). TODO: libsecret |
| Console client (`HunterPie.Linux.Cli`) | ✅ Live monster table / logs, `doctor` diagnostics, `run` Steam wrapper |
| Overlay (`HunterPie.Linux.Overlay`, Avalonia) | ✅ Monster widget (HP, capture line, stamina, enrage, crown, parts, ailments) + damage meter, gamescope external overlay |
| Settings window / other widgets (abnormalities, wirebug…) / main window | ⏳ Not started |

## Build

Requirements: .NET 10 SDK (`~/.dotnet` via [dotnet-install.sh](https://dot.net/v1/dotnet-install.sh) works on immutable distros like Bazzite).

```sh
git clone --recurse-submodules <this repo>
cd HunterPie-Linux
./Scripts/linux/publish.sh            # -> dist/hunterpie-linux (self-contained, no .NET needed to run)
dist/hunterpie-linux/HunterPie.Linux.Cli doctor
```

## Overlay (gamescope)

The overlay is a transparent, click-through X11 window tagged with `GAMESCOPE_EXTERNAL_OVERLAY`,
so gamescope draws it on top of the game (the same mechanism MangoHud's `mangoapp` uses).
`hunterpie-launch` starts the overlay, which starts the game as its child:

| Where you play | Steam launch options |
|---|---|
| Game mode (Bazzite/SteamOS gamescope session) | `"/path/to/hunterpie-launch" %command%` |
| Desktop, nested gamescope | `gamescope -f -W 1920 -H 1080 -- "/path/to/hunterpie-launch" %command%` |

Preview without the game: `HunterPie.Linux.Overlay --demo` (live window) or
`HunterPie.Linux.Overlay --snapshot out.png` (renders a PNG headlessly).

Widget positions and options live in `~/.config/HunterPie/linux-overlay.json` (created on first run):
`X`/`Y` are fractions of the screen (0..1), plus `Scale`, `Enabled`, `ShowOnlyTarget`, `ShowParts`,
`ShowAilments`, `ShowStamina`, `MaxParts`, `ShowDps`, global `Opacity` and `RefreshMs`.
Env: `HUNTERPIE_RENDER=glx` tries GPU rendering (default is software, which guarantees an ARGB window).
`HUNTERPIE_MODE=cli` makes `hunterpie-launch` use the console client instead.

## Memory access permissions

Reading another process' memory needs ptrace rights. Most distros ship `kernel.yama.ptrace_scope=1`,
which only allows it when HunterPie is an **ancestor** of the game. Pick one:

1. **Steam wrapper (recommended, no system changes)** — set the game's launch options to:
   ```
   "/path/to/dist/hunterpie-linux/hunterpie-launch" %command%
   ```
   HunterPie starts the game as its child. Logs: `~/.local/state/hunterpie-linux/hunterpie.log`.
2. **Relax ptrace until reboot**: `sudo sysctl kernel.yama.ptrace_scope=0`, then run
   `HunterPie.Linux.Cli` from any terminal for the live table.
3. **Capability on the binary**: `sudo setcap cap_sys_ptrace=eip dist/hunterpie-linux/HunterPie.Linux.Cli`
   (needs to be redone after every publish).

## Usage

```sh
HunterPie.Linux.Cli            # wait for the game, redraw a monster table every 500ms
HunterPie.Linux.Cli --log      # only log events
HunterPie.Linux.Cli doctor     # check ptrace, game version/address map, memory reading
HunterPie.Linux.Cli run -- CMD # start CMD as a child and attach (used by hunterpie-launch)
```

Env vars: `HUNTERPIE_ATTACH_DELAY=<seconds>` (default 15).

## Game patches

Every game patch needs a new `Address/MonsterHunterWilds.<version>.map`, published by upstream.
Keep this fork in sync:

```sh
git fetch upstream && git merge upstream/main
```

## Architecture of the port

- `HunterPie.Core/Domain/Process/Service/GameProcessInfo.cs` — `IProcessAttachStrategy.CanAttach` now takes
  this platform-neutral record (title may be null, version comes from the platform) instead of a
  `System.Diagnostics.Process` with Windows-only `MainWindowTitle`/`MainModule.FileVersionInfo`.
- `HunterPie.Platforms/Linux/*` — Linux implementations, registered by `LinuxPlatformModule`
  (each platform module only registers on its own OS).
- `HunterPie.Linux.Host` — shared headless runtime (`GameSession`): mappers, DI, scan loop, localization without WPF.
- `HunterPie.Linux.Cli` — console client on top of the host.
- `HunterPie.Linux.Overlay` — Avalonia 11 overlay. Feeds (`LiveFeed`, `DemoFeed`) produce immutable snapshots each tick; view models diff them so bars update in place.

## Roadmap

1. **Test against the real game** (`doctor`, then live table during a hunt) and fix offsets/edge cases.
2. **More widgets** in `HunterPie.Linux.Overlay`: player abnormalities (buffs), quest/clock, damage graph,
   monster icons (HunterPie CDN). The Windows widgets live in `HunterPie.UI/Overlay/Widgets` (WPF) and are
   the reference for features.
3. **Settings UI**: in-game you can't click the overlay (gamescope doesn't give it input), so a separate
   desktop window (or Steam-gamepad-friendly page) that edits `linux-overlay.json` and reloads live.
   Hotkeys via the XDG GlobalShortcuts portal for "toggle overlay".
4. Discord Rich Presence (DiscordRichPresence lib uses named pipes; on Linux Discord exposes
   `$XDG_RUNTIME_DIR/discord-ipc-0`), tray icon (StatusNotifierItem), hotkeys (global hotkeys are
   restricted on Wayland — use the XDG GlobalShortcuts portal).
