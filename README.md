# Boss Archive

Replay past Bloons TD 6 boss events as local Boss Challenges on Windows. Browse **286 bundled events** by year and boss, compare Normal and Elite rules, and play solo or with friends in private co-op.

**[Download BossArchive.dll from the latest release](https://github.com/sommerzz/BTD6-BossArchive/releases/latest)**

## Installation and updates

This release was built for Bloons TD 6 **58.2** on Windows with MelonLoader 0.7.2 and BTD6 Mod Helper 3.6.15. Install MelonLoader and Mod Helper first.

- **Mod Browser** — Search for **Boss Archive** by **sommerzz** and choose the install option. The listing may take time to appear. If you cannot find it, check the [Mod Browser visibility settings](https://github.com/gurrenm3/BTD-Mod-Helper/blob/master/Wiki/Appearing-in-the-Mod-Browser.md) or use the manual download.
- **Manual download** — Download `BossArchive.dll` from **Assets** on the [latest release](https://github.com/sommerzz/BTD6-BossArchive/releases/latest). Place it in `BloonsTD6/Mods` alongside `Btd6ModHelper.dll`, replacing any older copy.

Restart the game and open **Events → Boss Challenge → Archive**. Look for the button near the top of the screen, just left of center.

**Upgrading from 1.0.1 or an earlier test build?** Install 1.1.4 or later once using either method above. From 1.1.4 onward, Mod Helper can check GitHub for new releases and offer updates in the Mods menu. Review the release notes before accepting. [Catalog updates](#catalog-updates) fetch new events separately.

## Play an archived event

1. Open **Bosses** for all events with **Event rules**. Choose **Map only** to play the original boss and map with standard rules.
2. Use **All years**, **All bosses** and **All progress** to narrow the list. Each dropdown checks one option. The counts next to the boss icons reflect the current tab, year and progress filter. Pick the first option to reset that filter or click outside to cancel. Scroll with the mouse wheel or trackpad, or use the arrows to move five rows at a time.
3. Click an event row or its blue **i** button to open the event page. Select **Ranked** to filter for events with archived solo leaderboards.
4. Choose **Normal** or **Elite** and review the five reward tiers. **Rules** shows the selected difficulty's restrictions and modifiers. The game's hero selector, Double Cash, and Fast Track controls stay in their usual positions when available.
5. Choose **Start** or **Co-op**. Regular save slots and overwrite prompts apply. Canceling an overwrite prompt keeps the archive open.

Use **Back** to return from **Rules**, hero selection, or **Co-op** to the event page. Press **Back** again to restore your scroll position and filters. Starting a game or returning to the main menu clears this return point.

If you close the archive with an event selected, **Start Boss Challenge** opens its event page directly. In that case **Back** returns to Boss Challenge. Choose **Clear selection** in the archive list to return to regular play.

### Resume a saved boss

For archive runs saved with version 1.3.2 or later, use **Saved Game** in Boss Challenge. The mod looks up the saved event ID in the catalog and reapplies its Normal or Elite rules before the game loads the round. Historical Ranked keeps its original scoring mode even if you change the browser filter. Turning on Rewards later cannot enable rewards for a run saved with them off.

Boss Archive adds a small `sommerzz.BossArchive.run.v1` entry to the boss save's metadata. This works independently of the experimental profile copy. BTD6 still manages the save slot, round, money and towers. A missing catalog entry or unreadable archive marker stops the load so you can refresh the archive without overwriting your save.

**Older saves** have no event ID. If you know which event you started, open **Archive**, switch off **Ranked**, choose the original event and select **Restore rules → Load with rules**. This option also appears for ordinary unmarked Boss Challenge saves on the same boss and map. Confirm only when you know the event matches. The game uses the saved difficulty. Your next in-game save records the event ID. This recovery uses standard archive play and cannot undo rounds already played with different rules. Use the regular **Saved Game** button to load an unmarked challenge unchanged.

### Historical Ranked

Enable **Ranked** in the header or on a supported event page. Choose **Normal** or **Elite**, then **Leaderboard** to inspect the archived scores and prizes or **Start ranked** to play. Choose **Standard** to return to regular archive play. Selecting **Map only** also turns Ranked off. Ranked is solo only. It disables powers, Insta-Monkeys, Double Cash and Fast Track. **Rewards** controls both boss tier rewards and [placement prizes](#placement-prizes).

After tier 5, the comparison shows your estimated position, the players around you, your personal best and a target for beating the next archived result. Click a top 10, 50, 100 or 1,000 cutoff to jump there when its page is available. Use the arrows or scroll wheel to browse. **My run** returns to your most recent result.

- **Fastest Time** compares game times in milliseconds. **Least Cash** and **Least Tiers** use game time to break ties. Higher boss tiers come first. Identical results share a projected place because a replay cannot reproduce the original submission order.
- The bundled snapshot covers 19 events and 38 solo leaderboards. 26 include the first 1,000 entries. The other 12 stop at a gap. Ten of those also have a separate 1,000th-place cutoff. A missing page produces a range or a limit on the estimate. A cutoff alone cannot identify every player between two ranks.
- Historical results use the [BTD6 Open Data archive](https://btd6data.com/bosses). Snapshots can differ from later official results. Replays use the installed game balance. The mod never submits a historical run or awards official ranked medals.
- Last runs and personal bests are local to this PC under `UserData/BossArchiveRanked/Records`. Each profile, event, difficulty and scoring method has its own record. The experimental profile copy covers wins and claim markers only.

### Completed events

A green check beside **Normal** or **Elite** marks a tier 5 victory in the event list. Finish both difficulties to see both checks. Each event has its own record, even when several events use the same map.

Open the progress dropdown on the right of the filter row. **Show completed** lists events won on at least one difficulty. **Hide completed** keeps only events with no wins. You can also show or hide wins on Normal or Elite separately. Choose **All progress** to see everything. The selected option applies to both tabs and persists between sessions. Older **Hide wins** settings carry over automatically.

The list also checks official boss event results still present in the active player's BTD6 profile. Each difficulty needs an explicit completion flag. The mod matches event IDs directly. For older entries with date-based archive IDs, it can also recognize a unique boss name and edition number in the official ID. This fallback depends on consistent numbering. Missing history, ambiguous names and medal totals alone cannot establish a win. Reading these results only affects badges and filters. It never changes official records, awards items or marks archive rewards as claimed.

Starting with 1.1.6, wins are saved per profile on this PC in `UserData/BossArchiveClaims` as separate `.clear` files, even with **Rewards** off. A win leaves unclaimed rewards available for a later run. Older wins appear if the mod recorded a successful tier 5 reward for that difficulty.

### Experimental profile copy

Version 1.1.10 keeps local records and also stores a compact copy of wins and reward claim markers in the player profile. The copy uses the `sommerzz.BossArchive.progress.v1` metadata key on one existing Standard map save. The mod never creates a map slot or edits rounds, towers, other mods' keys or official event history for this feature. Importing markers does not grant rewards.

1. Update both PCs to 1.1.11 or later and restart the game on the PC where you earned the win. After you reach the main menu on your usual account, Boss Archive automatically merges local records with the profile. You can leave the archive closed.
2. Let the game save and sync, then close it before switching PCs. On the other PC, load the same BTD6 profile and reach the main menu. Import runs automatically there too.
3. To check the result, open **Archive**, choose **Show completed** and look for your wins. The footer shows **Profile copy · map name** when a copy exists. **Profile copy ready** means there are no local archive records to copy yet.

**Local · Save a map first** means the mod needs an existing Standard game with a metadata field. Leave a normal game saved on a free map and return to the main menu. The mod checks again on each visit, when you open **Archive** and after a new win or reward claim.

The footer confirms a copy in the local profile. Whether BTD6 transfers custom map metadata through cloud sync still needs testing on two real devices. Offline sessions can have different claim histories. If a map save is replaced or removed, the copy can disappear. Reopening **Archive** on a PC with the local records and an eligible saved game rebuilds it.

An unreadable copy or a copy from a different player is left untouched. To use local records only, set `ProfileCopy = false` under `[BossArchive]` in `BloonsTD6/UserData/MelonPreferences.cfg` while the game is closed. This leaves existing records in place.

### Private co-op

Everyone needs the same mod version. On each computer, open the same event and difficulty from **Archive** and use that event page's **Co-op** button to host or enter the private room code. Keep the map and boss unchanged. Each player loads the event locally. Check **Rules** in the lobby before starting. The mod reapplies the selected rules when the game loads in case the lobby rebuilt the challenge.

If your archive boss matches the live event, BTD6 may substitute Bloonarius or Lych while creating a co-op challenge. Boss Archive restores the original boss before the game generates its rounds. This correction runs only for a matching private archive challenge. Automated tests simulate the substitution. Live cross-platform play still needs testing.

## Optional rewards

**Rewards is off by default.** Turn it on before starting a new run to earn rewards as you defeat each boss tier. The setting is saved locally. Rewards can change your signed-in profile, so use a separate test profile if you want to keep your main profile unchanged.

In solo and private co-op runs, newly earned rewards for tiers 1–4 use the game's boss reward screen with its localized title, item layout and **Play On** button. Previously claimed tiers 1–4 are skipped. With **Rewards** enabled, tier 5 shows the boss event reward panel in place of the Boss Challenge banner. Replays show the game's already-claimed message. The mod saves each claim before displaying it. Closing a menu never grants a second reward.

The archive lacks a complete weekly reward history. It uses a [standard boss event reward schedule](https://bloons.fandom.com/wiki/Boss_Bloon#BTD6_(Boss_Bloon_Event)). MM stands for Monkey Money. Each Insta-Monkey is drawn at random from the indicated tier.

| Boss tier | Normal | Elite |
| --- | --- | --- |
| 1 | 50 MM | 100 MM |
| 2 | 50 MM | 100 MM |
| 3 | 75 MM, MOAB Mine | 150 MM, 5 trophies, Cash Drop |
| 4 | 100 MM, 5 trophies, Banana Farmer, T2 Insta | 200 MM, 15 trophies, Super Monkey Storm, T3 Insta |
| 5 | 125 MM, 25 trophies, Tech Bot, T3 Insta, medal | 250 MM, 50 trophies, Monkey Boost, T4 Insta, Elite medal |

If a Collection Event is active at the start of the run and when you defeat tier 5, the mod adds 35 collection items on Normal or 70 on Elite. The mod uses the game's reward system. Online services determine whether trophies and other online rewards are credited.

The mod tracks each claim once per profile, event, difficulty, and tier in `BloonsTD6/UserData/BossArchiveClaims`. A green check means the mod processed that tier. An exclamation mark indicates an interrupted claim that the mod will not automatically retry. The [experimental profile copy](#experimental-profile-copy) includes both kinds of markers.

### Placement prizes

With **Rewards** enabled, your first qualifying solo **Historical Ranked** win earns one extra prize per profile, event and difficulty. Only the best bracket reached on that run pays out. For example, finishing 42nd earns the top 50 prize. Improving to 8th later earns no further prize on that difficulty. You can practice with **Rewards** off to keep the prize available. Previously claimed tier rewards do not affect eligibility.

Boss Archive uses its own prize table for all archived events. The victory comparison shows the outcome of the current run. Viewing the leaderboard and loading a previous personal best never grant items.

| Estimated place | Monkey Money | Normal trophies | Elite trophies | Other items |
| --- | ---: | ---: | ---: | --- |
| 1–10 | 500 | 30 | 40 | T4 Insta, Cash Drop |
| 11–50 | 450 | 25 | 30 | T3 Insta, Cash Drop |
| 51–100 | 400 | 20 | 25 | T3 Insta |
| 101–1,000 | 300 | 10 | 15 | T2 Insta |

Ties qualify. On a partial board, only a bracket confirmed by the available scores can pay out. If the first 125 entries and the 1,000th cutoff are available, a score between those two boundaries earns the top 1,000 prize. Without the cutoff, a result behind the last available entry leaves the prize open for another run.

Use version 1.3.0 or later on both PCs to include placement claims in the [experimental profile copy](#experimental-profile-copy). Offline or unsynced profiles may have different claim histories.

## Which rules are included?

Replays use the current game's balance, heroes, and boss mechanics. The **Bosses** tab lists all events with rules in date order, newest first.

| Tab and label | Bundled events | What to expect |
| --- | ---: | --- |
| Bosses · **Event rules** | 251 | All events use the same Normal and Elite rule format. BTD6 Open Data provides 19 events and Bloons Wiki records supply 232. Some historical modifiers and custom rounds may differ. |
| **Map only** | 35 | Play the original boss and map with standard Boss Challenge rules. Weekly modifiers are unavailable. |

Dates and times use your local time zone. The list leaves scoring details to the Historical Ranked event page.

### Historical details

- **Max Monkeys.** An archive value of 9999 uses the game's **Default** setting. Explicit limits on total monkeys, individual towers and Paragons still apply.

- **Upgrade limits.** A zero in a wiki upgrade limit leaves that path unrestricted. For example, the Banana Farm limit of `0-2-0` on Resort on January 4, 2025 translates to path caps of `5-2-5`. Normal crosspath rules and tower count limits still apply.
- **Special rounds.** Seven older events reference round sets in wiki links or tooltips. The mod looks for these sets in your game and tries `chimpsboss` if `chimpsbloonarius` is missing. If a set is unavailable, the game keeps standard Boss Challenge rounds and MelonLoader logs a warning.
- **Missing scoring data.** An event needs a matching solo leaderboard and archived rules to appear in Ranked. A scoring method alone is insufficient.

## Catalog updates

The DLL includes a compressed catalog and solo snapshots. The mod checks BTD6 Open Data on reaching the main menu, then every 30 minutes while the game runs. Failed catalog requests retry after two minutes. **Refresh** starts a check when one is not already running.

After each catalog check, the mod looks for missing solo leaderboards for finished events. It saves up to 1,000 results per difficulty under `UserData/BossArchiveRanked`. New boards are checked again after the event has settled. Partial downloads are retried while the event is recent. A shorter download cannot replace a longer snapshot. Cached boards work offline. The mod cannot collect data while BTD6 is closed or recover results that the source no longer exposes.

An event is added once it has ended and both difficulty rulesets are available. The mod saves new entries in `BloonsTD6/UserData/BossArchive.json` and loads them on startup, even offline. Long gaps between updates can leave holes in the archive because the data source only exposes a limited history. New bosses and maps require a game version that supports them.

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
.\tools\verify-profile.ps1
.\tools\verify-reward-view.ps1
.\tools\verify-resume.ps1
```

The build writes `bin/BossArchive.dll`. The default paths assume the Steam installation, Roslyn from Visual Studio 2022 Build Tools, and .NET 6.0.36. Use `-Game`, `-Compiler`, and `-Runtime` to override the game directory, compiler executable, and runtime directory.

The offline checks read the embedded catalog and verify sorting, categories, tower caps, special rounds, and differences between Normal and Elite. The tests also check menu return behavior, reward tiers, and claim tracking. Pass `-Binary` with an absolute DLL path to check an installed copy.

The offline suite simulates merging progress between two PCs. The separate profile test runs the save adapter against in-memory game objects to check map isolation, missing slots, rollback and recovery after replacing a save. The reward view test simulates solo and co-op menus, delayed popups, retries and the victory screen. The resume test checks both difficulties, ranked settings and manual recovery. It also runs the co-op setup, preview and launch hooks against simulated game objects for every bundled event. Each test replaces the challenge with defaults before preview and launch to check that event rules survive a lobby rebuild. Run the standalone tests in separate PowerShell sessions to isolate their game doubles. These tests do not contact the BTD6 cloud service.

Run `.\tools\verify.ps1 -Online` to recover a missing event and exercise download, persistence and reload of its Normal and Elite solo boards in a temporary directory. The upstream data service can change.

### Regenerate the catalog

Back up `archive.json` first. The upstream sources cover a limited time window, so a fresh download may omit older events. With Node.js 22 or later, run the following command from the repository root.

```sh
node tools/catalog.mjs .cache --download
```
