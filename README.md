# Boss Archive

Replay past Bloons TD 6 boss events as local Boss Challenges on Windows. Browse **286 bundled events** by year and boss, compare Normal and Elite rules, and play solo or with friends in private co-op.

**[Download BossArchive.dll from the latest release](https://github.com/sommerzz/BTD6-BossArchive/releases/latest)**

## Installation

1. Install MelonLoader and BTD6 Mod Helper. This build uses MelonLoader 0.7.2 and Mod Helper 3.6.15.
2. Under **Assets** on the release page, download `BossArchive.dll`.
3. Place it in `BloonsTD6/Mods` alongside `Btd6ModHelper.dll`. Replace any older copy of `BossArchive.dll`.
4. Restart the game. Open **Events → Boss Challenge → Boss Archive**. Look for the button near the top of the screen, just left of center.

## Play an archived event

1. Pick a tab. Start with **Event rules** for events with archived data for both difficulties.
2. Use the year and boss filters to narrow the list. Scroll with the mouse wheel or use the arrows to change pages.
3. Click an event row to compare rules, then choose **Open Boss Challenge**. To skip the preview, click **Select** on the row.
4. On the Boss Challenge screen, choose **Normal** or **Elite** and start a new game. The usual save slots and overwrite prompts apply.

To return to a regular Boss Challenge, reopen the archive and choose **Clear selection**.

Replays use the current game's balance, heroes, and boss mechanics. They do not count toward historical leaderboards or award past event prizes.

### Private co-op

Everyone needs the same mod version. Before hosting or joining a private room through **Co-op**, each player must select the same archived event and difficulty. The lobby does not sync these selections. Keep the map and boss unchanged in the lobby.

The catalog has passed automated checks. Gameplay and private co-op still need in-game testing.

## Which rules are included?

| Tab | Bundled events | What to expect |
| --- | ---: | --- |
| **Event rules** | 19 | BTD6 Open Data provides separate event metadata for Normal and Elite. |
| **Recreated** | 232 | Bloons Wiki records cover tower limits, upgrade restrictions, economy, and modifiers where available. Some rules and custom rounds may differ. |
| **Map only** | 35 | Play the original boss and map with standard Boss Challenge rules. Weekly modifiers are unavailable. |

Dates and times use your local time zone. Entry counts combine recorded scores for Normal and Elite. The archive marks missing counts as unavailable.

### Historical details

- **Upgrade limits.** A zero in a wiki upgrade limit leaves that path unrestricted. For example, the Banana Farm limit of `0-2-0` on Resort on January 4, 2025 translates to path caps of `5-2-5`. Normal crosspath rules and tower count limits still apply.
- **Special rounds.** Seven older events reference round sets in wiki links or tooltips. The mod looks for these sets in your game and tries `chimpsboss` if `chimpsbloonarius` is missing. If a set is unavailable, the game keeps standard Boss Challenge rounds and MelonLoader logs a warning.
- **Missing scoring data.** The wiki lists no scoring method for Dreadbloon on May 20, 2023 or Bloonarius on May 27, 2023. Both show **Unknown**.

## Catalog updates

The DLL includes a compressed catalog. The first time you open the boss menu in a session, the mod checks BTD6 Open Data for completed events. Use **Refresh** to check manually. The mod saves downloaded entries in `BloonsTD6/UserData/BossArchive.json` and loads them on startup.

For manual updates only, set `AutoRefresh = false` under `[BossArchive]` in `BloonsTD6/UserData/MelonPreferences.cfg`.

## Data sources

- [BTD6 Open Data](https://btd6data.com/bosses) supplies historical dates, maps, and archived Ninja Kiwi metadata. The tests use [Diamondback #9](https://btd6data.com/boss/Diamondback9_mx9p70l0) as a reference event.
- [Bloons Wiki](https://www.bloonswiki.com/Event_history:Boss_Bloon_Event) supplements the archive for 2021–2025. The catalog generator converts the yearly tables into game settings. The missing map for Phayze #28 was identified as Streambed using [this event guide](https://www.youtube.com/watch?v=JTsALD9Egkk).
- Mod Helper loads artwork from your installed game. The DLL contains no game artwork.

## Build and verify

From the repository root, run these commands in PowerShell 7 on Windows with the game and mod dependencies installed.

```powershell
.\build.ps1
.\tools\verify.ps1
```

The build writes `bin/BossArchive.dll`. The default paths assume the Steam installation, Roslyn from Visual Studio 2022 Build Tools, and .NET 6.0.36. Use `-Game`, `-Compiler`, and `-Runtime` to override the game directory, compiler executable, and runtime directory.

The offline checks read the embedded catalog and verify sorting, categories, tower caps, special rounds, and differences between Normal and Elite. Pass `-Binary` with an absolute DLL path to check an installed copy.

Run `.\tools\verify.ps1 -Online` to test online updates and cache loading. The upstream data service can change.

### Regenerate the catalog

Back up `archive.json` first. The upstream sources cover a limited time window, so a fresh download may omit older events. With Node.js 22 or later, run the following command from the repository root.

```sh
node tools/catalog.mjs .cache --download
```
