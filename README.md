# ROB RUN – POTATO GRAPHICS PRO (source, v1.0)

Native Windows app: C# / .NET 8 / WPF. No Python. Self-contained publish + Inno Setup installer.

## Build (on Windows 10/11)
1. Install the .NET 8 SDK and Inno Setup 6.
2. `powershell -ExecutionPolicy Bypass -File build.ps1`  ->  `dist\Setup.exe`
   (or open `RobRun.csproj` in Visual Studio 2022 and press F5).

## STATUS — read this
* This source was written without a Windows machine and **has not been compiled or run yet**. Expect a few
  compile/XAML fixes on first build, and test every feature on a real PC before trusting it.
* `Setup.exe` is produced by `build.ps1` on Windows; it does not exist yet.

## What it does
* Detects CPU/GPU/VRAM/RAM/OS/DirectX (dxdiag)/display/storage/driver/free space; heuristic score + tier.
* Detects Roblox, FiveM, GTA V, Minecraft Java, VALORANT, Fortnite, CS2, all Steam/Epic games; manual add.
* Editors for real settings files, only for keys that already exist in the user's file (never invented):
  Roblox GlobalBasicSettings_13.xml, GTA V settings.xml, FiveM gta5_settings.xml, Minecraft options.txt,
  Fortnite GameUserSettings.ini (sg.*), CS2 cs2_video.txt.
  VALORANT (Vanguard) is never edited; an in-game checklist is shown.
* 5 levels: NORMAL LOW, POTATO, SUPER POTATO, EXTREME POTATO, ULTRA EXTREME POTATO; modes BALANCED / EXTREME LOW / ULTRA POTATO / CUSTOM.
* Plan -> per-setting approval -> backup -> write -> re-read and verify -> auto-rollback on failure.
  "Verified" means verified **in the file**; in-game effect must be checked by the user.
* Backups with SHA-256, conflict detection, undo, history, restore of generated files.
* Potato file generator: PotatoFiles\{Roblox,FiveM,GTA5,Minecraft,Fortnite,CS2,CustomProfiles};
  generated config, structural validation, conflict check, install, remove; Minecraft low-res block-texture pack
  built from the user's own jar. Packages are flagged "Not tested" until the user confirms.
* Benchmark: CPU/GPU/RAM sampling always; **FPS, 1% low, frame-time stability only via PresentMon** (user supplies PresentMon.exe;
  needs Administrator). Without it FPS is shown as "not measured". No FPS is ever estimated or invented.
* Requirements analyzer (data in Data\requirements.json — values are marked UNVERIFIED, check publisher pages).
* Updateable profile DB: HTTPS + host allow-list + SHA-256 per file + optional RSA signature; JSON data only, never executes anything.
* Windows tweaks: Game Mode toggle (reversible); background/startup/power-plan analysis is recommendation-only.
* Arabic (RTL) / French / English for navigation and main buttons; other text is English for now.

## Honest limits
* "AI discovery" is rule-based (config parsing + documented catalog), not a language model.
* Setting names/values come from public documentation and community knowledge; GTA/CS2/Roblox/Fortnite key sets and
  value ranges should be verified against your game versions. Fortnite may rewrite its file on exit.
* Generic texture/model/shader asset generation exists only for Minecraft block textures. Other engines' asset formats
  are not rewritten (would risk game files and anti-cheat).
* Never touches executables, injects code, edits anti-cheat files or disables Defender/security.
