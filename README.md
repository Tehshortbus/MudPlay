# MudPlay

<!-- current-version:start -->
> **Version 3.215.0**
>
> - Quest Status can run one picked quest by itself on Anomaly: Auto-run… shows the plan, Start runs it, with Pause, Resume and Stop
> - A run checks each step against the quest flag the server reports, never a Complete box, a tick, a death or an item
> - Anomaly's ability package, when Active, marks quests and ticks checklists from its granted values
> - An `abil` reply gives a quest its value from the granted row only, not from worn or spell rows
> - Kill steps the engine runs are drafted as kills, with the room the monster stands in
> - `goodability` is read as the alignment gate it is
> - A quest step an NPC's keyword leads straight to is drafted with its `ask`
> - A quest with no known level reads "Level unknown" and comes last on its Quest Status shelf
> - Progress marks (gryphon roost marks, the weapon voucher) no longer show as quests; their values are still read
> - A quest run's preview counts the sys goto its walk would take: Rhudaur's steps are no longer "no route"
> - A quest run kills a monster whose death hands over an item a step needs, after checking the flag's value and the pack
> - A walk whose sys goto lands on the goal itself is no longer refused
> - A quest run hunts a door's key that only monsters drop (Rhudaur's black serpent key, 20%), shown in the preview, bounded by kills and time
> - A key hunt patrols the droppers' lairs nearest the door and leaves an empty one at once; it no longer waits in rooms the monster only wanders through
> - A key hunt counts every dropper killed, and picks the key up wherever it lands, whatever Auto-Get is set to
> - A quest run's preview names a teleport its walks need and offers it for that run only; left unticked, the run pauses before that walk and asks
> - A quest run switches evil warnings off itself for a fight the game refuses because of them, and back on after it; the preview marks such a kill before Start
> - A flag read ticks the shipped guides' checklists too (every alignment quest has one), by the step each line names; before, only drafted checklists were ticked
> - A checklist line that fetches something is ticked as soon as the pack holds what it brings, as many as the hand-in takes, so each line is ticked as a run moves on from it
> - A written checklist line is matched by any wording the game data lists for its step (`harvest mushrooms` for `cut mushrooms`) or by the item it names
> - Ticking a step by hand no longer drops the flag values other quests' ticks are read from
> - A step several script lines can set off is read as the game runs it: the flag values each line runs at, class, race and alignment; the run no longer stops on "ambiguous" for lines that come to the same
> - A step that hands over different things by the way it is done (the Bishop's Quest's chalice: the bishop or, for an evil character, the greasy thief) is yours to tick in the preview; a way your character has no way to is left out
> - A quest run gets an item from a monster that always drops it, a hand-over or a trade anywhere in the game data, or a hunt of its droppers, as many copies as the step takes; a trade's own items are fetched first
> - A quest run gets what opens a gate on its way (a hazard's counter, a key, a pass) before the walk, and only for a gate with no way round it
> - A quest run asks an NPC for a transport where no walk leads (Jorah's to the Floating Citadel for the Neutral quests) and brings a step's monster a room command summons
> - A pause for a walk with no way names the item the way needs and why the run couldn't get it
> - A quest run sends `who` itself when the client hasn't seen your alignment yet, and plans by it
> - A quest run's walk goes into a boss room marked stop-before instead of ending one room short and waiting out its 20 minutes
> - A monster your combat engine kills as you walk in still counts for the item its death hands over: the pack is read before the run calls it missing
> - The journal no longer tags a quest with an alignment when only some of its lines ask for one
> - A quest run takes a walk the walker gave up part-way up again three times, fifteen seconds apart, before it pauses (moves refused while confused go through once it wears off)
> - A gate's item whose dropper stands past a teleport is planned with that teleport offered before Start, instead of reading as a gate nothing opens
> - A quest run reads where a hand-over sends you (the duergar lord's `transport` in the Evil 3rd quest) and lays the next walk out from there
> - A quest run types the room command that brings a monster whose death hands over a step's item (`tip coffin` for the Death Mist of Ozrinom's black gem)
> - A quest run hunts a dropper only another monster's death brings where that monster stands (the Mayor of Arlysia, then the arachnigoth)
> - A pause for an item only another quest hands over names that quest and its step
> - A quest run farms an item on the loop the game data holds for it (the darkwood ring on the Elder Grove Darkwood Ring Loop) until it is in the pack, then goes on with the quest
> - A quest run buys only from a shop that always restocks the item; an item a shop only trickles in is hunted or farmed instead
> - A hunt or farm at a low drop chance runs to as many more kills and minutes (60 kills or 80 minutes at 5%)
> - Leading a party, a quest run gets one copy each of an item an exit wants in every pack
> - A quest run follows a walk through the walker's own side trip instead of pausing where the side trip ends
> - An item already in the pack when a run comes to fetch it (a boss the combat engine killed on the way in) is no longer a pause
> - A quest run waits out a bank or sell trip instead of pausing, and takes up again a walk the walker let go of
> - A quest not yet begun has its checklist ticked from the pack while the ability package is Active
> - A guide's lines for what opens the way (a key a boss drops, the ring for an arch) are ticked from the pack, and stay ticked once the item is spent
<!-- current-version:end -->

A modern Telnet terminal client for **MajorMUD** and other BBS door games, built in C# / .NET 10 with [Avalonia](https://avaloniaui.net/). It renders a faithful CP437 cell grid with full VT100/ANSI parsing, and layers a MegaMUD-style automation suite (combat, party, navigation, healing, and more) on top — all in modeless, dockable windows so the terminal stays live while you configure anything.

Linux is the primary platform; Windows and macOS are supported through Avalonia.

## Features

- **Faithful terminal** — Telnet (NAWS, TERM-TYPE), full VT100/ANSI parsing, and crisp CP437 rendering.
- **Profiles** — per-character profiles across multiple BBSes and accounts, auto-logon and auto-reconnect; settings layer defaults → all characters → BBS → character.
- **Combat** — attack and spell priority, backstab, debuffs and room spells, immunity-aware fallbacks, and per-monster rules.
- **Healing & buffs** — HP / mana thresholds, resting, cures, buff upkeep with a **Buff Watchdog**, and a **Spell Book** with cast odds and damage.
- **Navigation** — a room map with go-to routing, loops, **Auto-Lair**, doors, traps, hazards, tolls, boats and teleports, plus exp/hour estimates.
- **Party play** — shared healing and buffs, wait / follow coordination, party auto-train, and remote `@`-commands gated by per-player permissions.
- **Items & cash** — auto loot / sell / buy / stash / bank, drop / hide / equip sweeps, and gear sets that swap themselves.
- **Character Workshop** — stats, Equipment Manager and Item Finder, CP plans, level projection, quests, bosses, death recovery, and calculators.
- **Game Data** — import MajorMUD `.mdb` sets; browse, filter and override every monster, item, spell and room; **Monster Intel** answers "can I fight this?".
- **Automation** — macros, aliases, triggers, scheduled events, per-engine toggles, and a one-press kill switch.
- **Chat** — a conversation window with channel filters, search and history.
- **Help & diagnostics** — a built-in Help guide, step-by-step Visual Guides (the first-run setup tour among them), update checker, scrollback search, program log, session stats, wire inspector, and a one-click **bug reporter**.
- **Your layout** — editable toolbar, rebindable keys, a custom right-click menu, and windows that snap together.

## Getting started

### Requirements

- The [.NET 10 SDK](https://dotnet.microsoft.com/) (the exact version is pinned in `global.json`).

### Build & run

```bash
git clone https://github.com/Tehshortbus/MudPlay.git
cd MudPlay
dotnet build      # compile check
dotnet run        # launch
```

If local state ever gets weird, `dotnet clean` and rebuild.

### First connection

1. **Add a board.** File → **Profile Management** → BBSes → **Add**. Drops you into its settings.
2. **Fill it in.** Host, port, your username + password. If the board needs it, add the **logon steps** — a message to wait for, the reply to send — that walk you from the BBS menu into the game.
3. **Add a character** under that board (Profile Management → Characters → **Add**).
4. **Connect.** **Alt+H**, or File → Connect. You're in.
5. **Want the automation?** Open **Game Data** → **Import .mdb** and pick a MajorMUD database. That fills the monster/item/spell/room tables the engines read from. The terminal works fine without it — the robots don't.

On a fresh install a **setup tour** walks you through these steps; **Help → Visual Guides…** has step-by-step guides to the rest. **Help → Help topics…** explains every feature and setting.

### Where your data lives

Everything is stored under a single app-data folder, resolved per platform:

- **Linux** — `~/.local/share/MudPlay/`
- **Windows** — `%AppData%\MudPlay\`
- **macOS** — `~/Library/Application Support/MudPlay/`

Profiles, per-BBS settings, global settings, imported game data, and logs each live in their own subfolder. Settings files store only deltas from the tier beneath them, so they stay small and easy to back up.

## Reporting a bug

MudPlay has a **built-in bug reporter** that snapshots the client's state at the moment of the problem — far more useful than describing it from memory. Please use it when filing an issue:

1. **Capture** — click **Bug Report** in the menu bar (or right-click the terminal → **Bug report…**), type a short description, and confirm.
2. MudPlay writes `<realm>-<timestamp>.md` to your **Desktop**: your settings, character name/stats/inventory, movement-engine state, the program log, and up to 3,000 lines of scrollback — all frozen at click time.
3. **File the issue** at **https://github.com/Tehshortbus/MudPlay/issues/new**, and **attach the `.md` file**.

A short description still helps me target it faster, and you can review the report before sending. ***It does NOT include your BBS login name, password, or logon-menu steps.***

## Contributing

- The build is **zero-warning** (`TreatWarningsAsErrors` + `EnforceCodeStyleInBuild`) and XAML bindings are compile-checked — a clean `dotnet build` is the baseline.
- `dotnet test` runs the xUnit suite (parsers, structural invariants, and critical decision logic).
- Coding conventions, architecture rules, and the per-change Definition of Done live in [`CLAUDE.md`](CLAUDE.md).

## License

MudPlay is licensed under the **MIT License** — see [`LICENSE`](LICENSE).

It bundles third-party components under their own licenses. The full text of each is viewable in-app under **Help → About**:

| Component | License |
|---|---|
| [Avalonia](https://avaloniaui.net/) | MIT |
| [JetDatabaseReader](https://github.com/diegoripera/JetDatabaseReader) | MIT |
| [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono) font | SIL Open Font License 1.1 |
| [IBM Plex Sans](https://github.com/IBM/plex) font | SIL Open Font License 1.1 |
| [Px437 / Mx437 (Oldschool PC Fonts)](https://int10h.org/oldschool-pc-fonts/) | CC BY-SA 4.0 |
