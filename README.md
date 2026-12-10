# LARP Trainer

English · [简体中文](README.zh-CN.md)

A keyboard and mouse trainer for LARP story mode on Windows. Set your balance, adjust player stats, clear a wanted level or enable a toggle from the panel or with a numpad shortcut. The panel shows active toggles in green and plays different sounds when you turn them on and off.

[Download 0.4.0-beta for Windows x64](https://github.com/Yoshi-233/larp-trainer/releases/download/0.4.0-beta/larp-trainer.exe) · [Beta release notes](https://github.com/Yoshi-233/larp-trainer/releases/tag/0.4.0-beta) · [Stable 0.3.0](https://github.com/Yoshi-233/larp-trainer/releases/tag/0.3.0)

## Beta story tools

Close LARP, select its launcher folder and click **Set up components**. In free roam, choose a **Story tool** and click **Run / open in game**. Quick actions run in the current session. Editors open at their corresponding game menu. The panel distinguishes an opened menu, a toggle state, a dispatched callback and a refusal. A dispatched callback still needs visual confirmation.

| Area | Available in the Beta |
| --- | --- |
| Player and movement | Restore health and body protection, clean player, no ragdoll, wanted level and lock, sprint multiplier, super jump, midair dash, three-second anti-gravity and noclip. |
| Vehicles and weapons | Spawn and tune vehicles, repair, wash, flip, stop, refuel, set power or speed, hold vehicle protection, replenish reserve ammo, no reload, weapon catalogues, loadouts and bullet effects. |
| World and travel | Time presets, freeze clock, change or lock weather, slow motion, saved named bookmarks, landmarks, five-metre nudges, map reveal, densities and area tools. |
| Characters and camera | NPC or animal models, protagonist restore, body and wardrobe, bodyguards, gestures, radar, free camera and field of view. |
| Optional Menyoo DX12 | Auto-drive, manual gearbox, nitro, neon, saved/personal vehicles, fire/explosive ammo, recoil controls, first-person/PostFX, superpowers, scene editor, co-op/chat, scripts and plugins. |

**Four favourites** start at Ctrl + Num 6–9 (heal, repair, named places and air dash). Choose a slot, tool and binding, then save it. Controller shortcuts are opt-in (XInput Back + A/B/X/Y). Keyboard and controller shortcuts require the game in front. Game-menu navigation uses arrows, Enter and Backspace. The F5 Kerosene menu is available separately.

**Menyoo setup** downloads the unmodified official 3.4.5 archive on demand (70 MiB), verifies its SHA-256 and runs its installer for your selected launcher. Start LARP and press RB + D-pad Down or F7. Rebind F7 if it conflicts with LARP first person. Test gameplay changes in single-player; co-op is a separate Menyoo feature. This Beta needs live feedback on visible gameplay effects, controllers and multiplayer. [Menyoo features](https://github.com/joeplenty/menyoo-dx12/blob/v3.4.5/docs/FEATURES.md) · [Chinese testing guide](docs/0.4.0-beta.zh-CN.md)

## Verified LARP launchers (Windows NVIDIA)

You can try a newer LARP launcher as soon as it is available. The trainer uses known launcher hashes to display a version label. For in-game actions, trainer 0.4.0-beta checks for Kerosene 0.10.1-alpha and game build 1.0.2.1.

This table records the official launchers tested so far. Each one loaded the ViceHook 0.3.2 plugin bundled with trainer 0.3.0. New tags can be added as they are verified.

| LARP release | Verified tags |
| --- | --- |
| 1.3.0 | `v1.3.0` (stable), `v1.3.0-rc.1` |
| 1.3.1 release candidates | `v1.3.1-rc.1`, `v1.3.1-rc.2`, `v1.3.1-rc.3`, `v1.3.1-rc.3-test1` |

The panel shows **Unrecognized build** for these tags. You can still use the panel when you see this label. The tests stopped before loading a story save, so individual actions such as setting money or enabling invincibility still need in-game verification on these versions. [Windows test results for all six tags](https://github.com/Yoshi-233/larp-trainer/actions/runs/48447710925)

## Getting started

1. Open `larp-trainer.exe` on 64-bit Windows 10 or 11. You can keep it on your desktop. If Windows asks for .NET Framework, install the [Microsoft .NET Framework 4.8 runtime](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48).
2. Choose **English** or **简体中文** under **Language / 语言** at the top of the panel. On first use, Chinese-language Windows defaults to Simplified Chinese and other systems default to English. You can switch while the panel is open. Your choice and presets are saved for the next session.
3. Click **Set up components**. The EXE contains ViceHook and the adapted Kerosene 0.10.1-alpha and verifies them offline. If you have several installations, first use **Choose LARP folder** to select the one containing `bin\larp.exe` or `larp.exe`.
4. Keep the panel open. Start LARP as usual, load your story save and enter free roam. If LARP was running during first-time setup, save and restart it once. When the panel reports that ViceHook is loaded, click a button or turn on **Num Lock** and use a shortcut with the game in the foreground.

Trainer 0.2.0 was play-tested with LARP 1.2.6-rc.1 and game build 1.0.2.1 (1794606036). Version 0.3.0 adds localization. The gameplay results are recorded in the [0.2.0 test notes (Chinese)](docs/0.2.0.md).

## Keyboard shortcuts

| Shortcut | Action | How it works |
| --- | --- | --- |
| Num 0 | Invincibility | Toggle protection for the current character. |
| Num 1 | Unlimited magazine | Toggle for the character who enabled it, using an existing weapon. |
| Num 2 | Set balance | Choose wallet, bank or stash, enter a target, then apply it. |
| Num 3 | Maintain minimum balance | Refill the selected account when it drops below the target. Higher balances are kept. |
| Num 4 / Num 5 | Log bench press / treadmill set | Record 12 reps or 60 seconds and check the workout count returned by the game. |
| Num 6 / Num 7 | Set hunger / fatigue | Apply the chosen value (0–100) to the current character. |
| Num 8 / Num 9 | Clear / maximize wanted level | The panel shows the level the current chapter accepts. |
| Alt + Num 1 | Set relationship | Apply the selected relationship tier, subject to story restrictions. |
| Alt + Num 2 | Set criminal profile | Choose Jason or Lucia and a profile. Special story profiles are preserved. |
| Alt + Num 3 / Alt + Num 4 | Refill / keep focus full | Refill once or keep topping up the current character. The game controls skill availability. |
| Alt + Num 5 | Stealth | Ask pedestrians and police to ignore the current character. The character model stays visible. |
| Alt + Num 6 | Max strength and cardio | Queue the current character’s autosave for processing after the game exits. |
| Alt + Num 7 | Clear police attention | Clear and verify residual police attention, including at zero wanted stars. |
| Alt + Num 8 | Unlimited stamina | Fill stamina and disable drain. Turning it off restores the previous drain multiplier. |
| Ctrl + Alt + Home | Pause / resume hotkeys and automatic refills | Use this temporarily during other activities. Turn off character toggles individually. |

The wallet accepts **1–20,000** and the bank and stash accept **1–999,999,999**. For example, select **Stash**, enter **3,600**, then press **Num 2**. The target account must already exist in the game. On exit, the panel attempts to restore the character toggles it applied.

## Maxing strength and cardio

Select the character in game, then press **Alt + Num 6**. Save normally and exit the game with the trainer open. Press the shortcut again before exiting to cancel. First use downloads and verifies about 34 MiB of StorySave 1.0.0. Later runs reuse the local copy.

Wait for the panel to show the verified levels, then start LARP and choose **Continue**. Jason’s strength cap is 4, Lucia’s is 5, and both cardio caps are 4. The operation uses the latest story autosave. It checks the new revision before publishing it and preserves manual saves, the other protagonist and body weight. If you use a custom `LARP_DATA_DIR`, start the trainer with the same setting. The in-game workout counter has been tested. Daily progress on the phone’s fitness page still needs verification.

## Teleport and collectible groups (0.4.0-beta)

| Shortcut | Action |
| --- | --- |
| Ctrl + Num 1 | Set a waypoint on the map, close the map, then press to land at ground level. |
| Ctrl + Num 2 | Enter `X Y` for a ground landing or `X Y Z` for an exact position. Use decimal points and spaces. |
| Ctrl + Num 3 | Bookmark your current position for this game session. |
| Ctrl + Num 4 | Return to the bookmark. When driving, Kerosene moves your current vehicle. |
| Ctrl + Num 5 | Queue the selected collectible group for the next load. Press again to cancel. |

For collectibles, switch to the character who should receive missing cards. Choose one group or **All supported groups**, press **Ctrl + Num 5**, save normally and exit LARP with the panel open. Wait for the panel to report the changes, then choose **Continue**. The trainer includes the editor and its Python runtime. Its first autosave operation downloads the same verified StorySave package used for fitness.

- **Cards** registers up to 480 cards and gives the selected protagonist one copy of each eligible missing pocket item. Cards already held by either character and cards recorded as sold are respected. In-game set turn-ins and trophies have their own triggers.
- **Publications** registers 11 identified magazine issues and one additional book/comic entry. The in-game category also includes other publications.
- **Watches** registers up to 34 discovered styles. Eight hideout watches follow the individual hideout rewards. Wardrobe items are separate.

Before committing an edit the trainer reopens the new save and verifies a backup of the original revision under `<LARP data>\LarpTrainer-backups`. The panel prints the exact backup directory. To restore it, exit LARP and the trainer, move the matching active autosave slot to a safe location, recreate that slot with the same name and copy the backup's entire `vN` subdirectory into it. Manual save slots are separate. The new features have automated coverage with simulated game replies and synthetic save data. In-game results on a player's save still need verification.

The collectibles integration is an unofficial modification of Save Garage. It uses the v1.56.0 collection rules. [Collection logic and upstream sources](https://github.com/NotHGM/save-garage/blob/v1.56.0/engine/collectibles2.py)

## Setup and troubleshooting

- Components normally go in `%LOCALAPPDATA%\larp\mods`. A matching manual installation can also be used. The trainer stores the language, folder and presets in `%LOCALAPPDATA%\LarpTrainer\panel.cfg`.
- If an action times out, unpause in free roam and check the selected folder. In the active mods directory, `ViceHook.log` should contain `[Kerosene] v0.10.1-alpha-lt-beta1 ready (game 1794606036,`. Another tool may be using `Kerosene\lab.run`. If an old command remains after a crash, exit the game and the tool that created it before renaming the file.
- If ViceHook is still missing after a restart, check the active mods folder and whether the launcher environment sets `LARP_NO_MODS=1`. LARP applies its own search order when multiple installations contain the same plugin. [LARP plugin discovery](https://github.com/larpcity/larp/blob/v1.2.5/apps/larp/src/mods.rs)
- To disable the bundled components, exit the game and move `Kerosene.asi` and, if no other mod uses it, `ViceHook.dll` to a backup folder. The `Kerosene` directory may contain personal settings.
- For a bug report, include the trainer and LARP versions, character, shortcut or button, exact panel message, and the in-game values before and after. Include the story chapter when relevant. [Report an issue](https://github.com/Yoshi-233/larp-trainer/issues)

## Building on Windows

Run these commands in Windows PowerShell. The build uses Git for Windows with the 64-bit .NET Framework C# compiler and Visual Studio 2022 C++ x64 build tools. It pins the Save Garage source revision and verifies the Kerosene and embedded Python downloads before packaging.

```powershell
git clone https://github.com/Yoshi-233/larp-trainer.git
cd larp-trainer
.\build.ps1 -Test
.\build\larp-trainer.exe
```

The output is `build\larp-trainer.exe`. Use `.\build.ps1` for a build only. The test run exercises simulated game responses, launcher detection, component setup and repair, and switching and saving the panel language. Running the workflow manually also checks plugin discovery against three LARP releases.

## Credits and license

LARP Trainer is licensed under GPL-3.0-or-later. It bundles ViceHook and a modified Kerosene 0.10.1-alpha build. The patch and catalogue in native/ connect the panel to existing gameplay menu callbacks. Their notices are installed under `Kerosene\licenses`. Character mechanics draw on **worldsmith by worldsmithh**. [License](LICENSE) · [Kerosene release](https://github.com/ACDevkit/Kerosene/releases/tag/v0.10.1-alpha) · [ViceHook](https://github.com/0x000NULL/vicehook) · [Worldsmith attribution](notices/worldsmith.md)

Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)

Training uses the character fitness fields documented by Save Garage and Cuebert’s StorySave to read and verify autosaves. [Save Garage attribution](notices/save-garage.txt) · [StorySave 1.0.0](https://github.com/Cuebert/gta6-save-editor/releases/tag/v1.0.0)
