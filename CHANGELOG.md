# Version history

## 3.240.2

- A fumble under an effect that fails every command (petrification, sleep, stun) is no longer re-sent over and over
- A fumbled command is re-sent at most 10 times in a row
- `@do` splits its command on `^M` and `;`, sending each as its own command
- bug reports addressed: paradigm-20270102-104110

## 3.240.0

- `@spawns` remote command, on an Experimental realm: your spawn flags, summon charges banked and available, and the next timed charge

## 3.239.10

- `@timer` on an Experimental realm reports your spawn flags beside the boss timers, ordered by whichever ends later
- On an Experimental realm, killing a summoned boss no longer restarts its respawn timer

## 3.239.8

- `spawns` read in its new form: the summon-charge timer is no longer taken for a boss mark
- `spawns` with no marks now clears every mark the client held
- Summon-charge lines read in their corrected form; a lootbox collect refused on another player's box no longer hangs

## 3.239.5

- Built-in spell messages corrected to the realm data's own lines, Stock and Paradigm
- Spells the built-in messages lacked now have the realm data's lines (146 records)

## 3.239.3

- Following the leader through a command exit and monster entrances work on newer game data exports again
- A long memo that ends on a short last page imports whole: MudRev no longer warns on import
- MDB import warnings name each cell, key and exit in the program log
- bug reports addressed: stock-20261231-134022

## 3.239.0

- Boards can be reached over SSH: Settings → BBS picks Telnet or SSH beside the host
- Each character keeps its own SSH login: username with a password or a key file (and its passphrase)
- A board's SSH host key is shown on first connect and kept; a changed key warns before connecting
- A login the SSH server refuses isn't redialed

## 3.238.2

- MudPlay builds on .NET 11; building from source needs the .NET 11 SDK
- A source build's update rebuilds into the folder it runs from, so it restarts on the new build
- Built from source on an older version: after updating, start MudPlay from `bin/<config>/net11.0` once

## 3.238.1

- A Mystic's `stat` screen sets its max Kai, and gear's +max mana no longer adds to Kai
- Mana or Kai over the max after a potion or new gear is no longer taken as the new max
- bug reports addressed: paradigm-20261228-201704

## 3.238.0

- Settings → Discord posts the moments you tick — deaths, boss kills, level ups, status reports, watched items, chat, remote commands — to Discord channels through webhooks
- Each Discord moment picks its channel and can ping you; webhook addresses are saved encrypted
- Triggers and Events can post their own Discord message

## 3.237.3

- Debuff Watchdog's Apply to all bosses opens a menu of your debuffs to tick on or off for every boss; one ticked goes on only where it can land

## 3.237.2

- Settings: the Health and Healing tabs are one tab, Health + Healing
- Healing groups kept per combat profile are tinted the profile's colour, as the other tabs' are

## 3.237.0

- Debuff Watchdog lists every debuff you can cast for every boss, ticked; untick per boss
- Its bosses include the boss list's, not just the game data's
- Apply to all bosses copies one boss's ticks to every other, leaving what can't land unticked
- Keep-up in a boss fight only after a debuff cycle on that boss, until it dies
- New @debuff <boss> remote command runs the cycle and answers "debuffing <boss>"; @debuff config <boss> lists and toggles its debuffs

## 3.236.6

- Settings has a Healing tab, the same as Party & Healing's, saved with OK; each shows the other's changes
- A combat profile added in Settings gets its healing before it's saved
- Round meter's menu sets the terminal round table too; Settings → Combat has the meter's options; each mirrors the other

## 3.236.4

- Heal over time Below tickers are full width, so their numbers aren't clipped

## 3.236.3

- Each heal over time slot has its own "below" line, as the direct heals do
- Each heal over time slot has a recast cooldown (m:ss), counted from when it lands; empty is the spell's duration
- The program log says why each heal went out: HP against every line, and each heal over time's state

## 3.236.0

- Minor and Major heals over time for yourself, one party member and the whole party
- A heal over time goes ahead of its band's direct heal; while it runs, the direct heal tops up
- A lesser heal over time is never cast where it would strip a running higher one
- The party's heal over time goes ahead of your own when it lands on you too

## 3.235.0

- Party window is now Party & Healing, with Party / Healing / Both tabs
- Every heal and cure setting moved there from Settings → Health, Spells and Party; profiles and combat profiles migrate as they were
- Healing tab: combat profile chips, In profile boxes, Healing yourself / the party, Frame Click Healing, Cures
- New frames: name, class and level on the HP bar, violet kai bar, heal and wait lines, a brief damage animation, numbers toggle
- Left / right click a frame, an ailment chip or a party heal chip to cast that spell next
- Simulate party button (Program Log → Simulate buttons) to try the frames with nothing sent
- Settings → Display → Party & Healing appearance: font, size and every colour
- Combat heals no longer have a mana floor; resting heals fall back to the Major heal when no Minor is set
- ☰ menu: show or hide rank chips, class and level, HP and mana numbers, mana bars, HP colours, the hit animation, each ailment chip
- Send par defaults: every 15 seconds, and after a round with unknown damage
- Visual guide: Party & Healing: set up and use

## 3.234.8

- Buff Watchdog: Timers / Config / Both tabs, and timer bars in the Combat Round Meter's style
- Buff Watchdog's config side is picked from its ☰ menu; Settings → General no longer has it

## 3.234.7

- An update stages in MudPlay's data folder when the temp folder is too small (Linux tmpfs /tmp), and says so before downloading when neither has room

## 3.234.6

- Anomaly's "You are talking too fast" is read: a dropped party relay or keeper ask is sent again
- A leader's party relay goes out alone, its own ask a second behind, so the party never misses a flight
- Party checks are said once to the room; Settings → Talk can telepath each one instead
- Bug report's Github submit says each step, and shows the issue it opened or why none was

## 3.234.3

- Debuff Watchdog: debuffs a boss is spell-immune to are struck through, can't be added, and say why on hover
- The cycle and the fight keep-up never cast a debuff the boss is immune to

## 3.234.2

- Debuff Watchdog: a party leader re-invites only the members in the room with it
- Held in the boss's room, the leader invites each member as they come into the room
- The leader checks `par` first and invites each member once, skipping anyone already listed

## 3.234.0

- New Debuff Watchdog window (View menu): set up the debuffs you want on each boss once, from a compact boss picker (green when you're next to its room)
- Run debuff cycle steps into the boss's room on each round from the next room, casts one debuff (longest-lasting first) and steps out, until all are up
- In a party the leader disbands first and re-invites after; a follower asks its leader for a re-invite
- While the cycle runs every other between-round cast waits; held in the boss's room, it's abandoned and casting goes on as configured
- Keep up during the fight recasts a boss's debuffs in the round before they wear off
- Bars show each debuff's time left on the boss and a millisecond countdown to the next round
- Log pane → Simulate buttons → Simulate debuffs button: made-up debuffs and rounds to try the window
- Auto-sneak now starts off by default

## 3.233.4

- Settings → Party has a Heal over time slot: cast on a member under the Minor threshold before the instant heal, and not again until it runs out
- A spell only another player can take (renewal on Anomaly) is never cast on you from a heal, HP Regen, cure or Cast when full slot, and Settings → Spells marks the slot

## 3.233.2

- Settings → Spells has a Cure major disease slot beside Cure disease
- With both set, the cure that removes the disease is cast: picked by its line or the room's monsters, and the other one goes when a cure lands and the disease stays
- A party member whose disease a cure didn't end says `.@diseased` again, so the curer tries the other cure

## 3.233.1

- A mana-regen buff's "Cast before resting for mana" box now reads "Cast only when resting for mana"
- bug reports addressed: paradigm-20261224-223731

## 3.233.0

- Round Totals is now the Combat Round Meter: each fight as bars with totals, share, damage per round and its round count
- Party, other players and monsters each have their own bar colour; a boss on the boss list is starred
- Hovering a bar lists that combatant's attacks with min, max and average damage; an Unknown bar lists the lines no one was credited for
- The last 50 encounters are kept per character, every fight or boss fights only, and ▼ shows one or the current encounter
- The meter's menu also switches damage done or taken, the totals lines, and the terminal's per-round printout; clicking the title picks the encounter
- Settings → Display sets the meter's font and the colours for you, party, other players, monsters and bosses
- Damage per round reads "rnd"; a monster's on-hit spell on you (an acid slime's burn) is credited to it, not Unknown

## 3.232.0

- Anomaly gryphon roost flights: walks fly between roosts you have stood on, asking the keeper once, and walk on from the landing
- A keeper's refusal ends the flight wait at once, and one for an unvisited roost marks it as not yet stood on
- Roost marks are read from the game (GMCP, else `abil` at login) and from standing in a roost, and remembered per character
- A leader asks each follower `@roostcheck` before a flight, and names whoever lacks the mark or the fare
- Flights are listed in Settings → Teleports; a walk the client starts by itself flies only where they are ticked

## 3.231.0

- Update the Client works for a MudPlay built from source: it brings the git checkout forward to the release and rebuilds it, or switches to the published build
- An update closes all the MudPlay clients running and reopens each on its profile, reconnecting the ones that were connected

## 3.230.0

- Daily and weekly tasks can run a loop of yours in place of their own steps (Quest Status → STEPS)
- A task hunt that starts far from its lairs loops through them from the nearest, not the nearest rooms (Enemy Intelligence)
- A task hunt reaches lairs behind a door whose key a shop sells, buying the key on the way
- A task's monsters that share a name keep to the place its directions say they gather (Temple Intelligence's Shadow Fist Temple)
- An empty pack ("You are carrying Nothing!") no longer reads as an item called "nothing!", which was discovered as one
- Quest and task detail panes give the name its own line above the buttons, so a long name isn't squeezed

## 3.229.18

- The weeping horror's wail is recognized: "You are paralyzed with fear!" holds you until the fear passes
- That fear no longer reads as paralysis, which stopped a priest's heals for as long as it lasted
- An ailment whose cast line names its monster times out on that monster's spell, at its level

## 3.229.17

- A Messages-table line linked to no spell is used when it is one shipped message's own, so Anomaly's bola wears off on its own line
- Manage Game Data copies or moves all of a set's data or single picked items: loops, message edits, record edits, discoveries

## 3.229.15

- Opening a ? room on the map shows the room it joins, not a lone ?

## 3.229.14

- The map redraws around you when a refresh leaves your room off it, so a room found in play no longer loses you
- Exits facing each other across one unvisited room are linked as a guess, shown not walked yet until walked
- bug reports addressed: stock-20261220-185003, stock-20261220-185055

## 3.229.11

- A step into an unknown room isn't taken for a look-alike the map draws elsewhere
- A monster that walks in unknown to the data is filed and read as Neutral, not attacked first
- bug reports addressed: stock-20261220-164840

## 3.229.10

- A step into an unknown room showing fewer exits than a look-alike is a new room, not the look-alike
- A step into an unknown room isn't taken for a look-alike whose walked way back leads elsewhere
- A step into an unknown room that fits several known rooms is a new room that way, not a lost position
- A discovered room's way back is assumed until walked, so the map no longer shrinks to one room after a restart
- Rooms discovered in play get a cyan ring on the map
- Exits not walked yet are drawn dashed orange, per direction, like traps
- Game Data Browser: the editors and imported tables share one scroll bar
- bug reports addressed: stock-20261220-134052, stock-20261220-135000

## 3.229.3

- Game Data Browser: a new Corrections tab adds, edits and undoes room and shop corrections
- The Rooms tab shows a corrected room in place of the game data's row
- The Shops tab marks a shop found in play new or corrected
- Undoing a room correction puts the game data's room back at once
- A room marked as a trainer gets its map chevron at once
- A trainer marked by the player shows its fee as unknown, not priced
- Unrecognized Lines no longer catches room names, a swing glancing off armour, or the shop and who lists

## 3.228.2

- Monsters are known only from the set's game data and the monsters discovered in play
- The shipped Stock monster name list is removed
- A log's unknown-name row: Add as monster files it as a discovered monster
- A monster missing from the data is discovered when the room lists it, a lower-case name at once
- A discovered monster that attacks first is made an Enemy, once

## 3.228.0

- Rooms missing from the game data are discovered as they are walked into, kept in discovered_rooms.json
- A new room is checked with the game at once (`rm` / `sys st`) and takes the number it gives
- A room the game reports that the data has but shows differently asks which to use, showing both
- Without a way to ask the game, a room gets a client number in map 500, from room 1
- A client number takes the game's once it can be asked, or folds into an imported room
- Exits not walked yet show on the map as unvisited rooms, a slate box with a ?
- Discovered rooms are edited in the Browser Rooms tab
- Game Data menu: No game data, to play a realm with none and discover it as you go
- Discovered items take their worn slot, weapon or key type from the inventory
- Monsters the shipped name list knows but no record holds are discovered
- A room reached by a typed command asks which way to draw the exit, or to draw it as a teleport
- Rooms that look alike are told apart by the move's echo; an unanswered step draws no exit
- Map right-click: Forget this room, on discovered rooms, with the rooms it orphans
- A shop's list files what it sells, its prices, and makes the room a shop (a correction, in a room of the game data)
- Map right-click on a discovered room: Mark as trainer, with the levels it trains
- bug reports addressed: stock-20261219-233443

## 3.227.0

- Items and monsters missing from the game data are discovered in play and announced on the terminal
- Discovered records are kept in discovered_items.json / discovered_monsters.json and edited in the Game Data Browser
- A discovered monster is only fought back until it is given an alignment
- With no game data loaded, discoveries go into a new set made for the realm
- Manage Game Data merges discovered records into another set, skipping what it already has
- An import that names a discovered record replaces it

## 3.226.0

- Esc closes any window but the main one, as its Cancel or X would
- Settings with unsaved changes asks Save, Discard or Keep editing on Esc
- Settings BBS tab no longer counts its own loading as a change

## 3.225.5

- Monster Intel lists monsters that only cast spells (amazon shaman)
- Hits You % counts a monster's spell attacks: cast chance less your chance to resist, none if your gear negates it
- Simulator: monster spells meet your magic resist and worn negates, one between-rounds spell a round
- Chat and transaction logs no longer lose their last lines on Windows while another program reads the file

## 3.225.1

- A realm's spell line that has the spell's name where the target goes still recognises your own cast (Anomaly dragonfire counted as unknown damage)

## 3.225.0

- Game Data → Import MegaMUD install…: BBSes, characters, item and monster settings, GOTOs, avoided rooms and loops from a MegaMUD folder in one go
- Navigation imports several .mp files or a whole folder: paths refused, loops MudPlay has left, clean ones saved, the rest reviewed one by one
- A loop or GOTO whose room can't be found can be placed by map/room or skipped
- Import .mdb reads a copy of the file and swaps the set in only when every table is written; missing tables, columns, duplicate keys and broken exits are reported
- 19 shipped GOTOs pointed at the wrong room (bosses, gang-house entrance, Crystal Lake dock and more): corrected, existing lists too
- Two Stock GOTOs with no name are no longer shipped; existing lists show them as Unlabeled to rename or delete

## 3.224.5

- Walks through the Lost City treetops no longer rock east and west: a room description starting `You climb…` keeps the room's name
- No more `stat` every minute with the server's vitals (GMCP Char.Vitals) Active: the stat screen counts for the rest basis again
- bug reports addressed: paradigm-20261218-034804, paradigm-20261218-140645, paradigm-20261218-183314

## 3.224.3

- A party follower the leader brings in sneaking opens with a backstab in every room, not just the first
- The Backstab set goes back on before the re-sneak after a fight, when following or walking by hand
- The combat log and bug report say why a backstab opener was spent
- *Run if BS fails* fights when no run can start (following a leader, walking by hand) instead of standing still
- bug reports addressed: paradigm-20261216-000037

## 3.224.2

- Monster names are no longer pieced back together across commas: Anomaly's bosses have dropped theirs (re-import Anomaly's game data)

## 3.224.1

- Stock lair respawns are `Delay` minutes, as MMUD Explorer shows them: tooltip, monster table, lair timers, Auto-Lair

## 3.224.0

- Route cards offer to make the key a walk stops for: farm what's missing near the door, put it in, walk on
- The dragon key: the five fangs farmed off the serpents' lairs and put in the slot in order
- Keys that only drop (black star key, black serpent key) get a card that farms one near the door

## 3.223.6

- Route cards offer a walk with no teleport beside a token whose overland walk teleports
- A walk whose only way on foot stops at an obstacle (a key door) is a card beside the teleport, not taken unasked
- GAME_MECHANICS: the dragon key's five fangs, in order, at the Unholy Temple door
- bug reports addressed: paradigm-20261207-174025, paradigm-20261207-203357, paradigm-20261207-212232

## 3.223.3

- Monsters named with a comma (Anomaly bosses like Hraldir, the First Stormking) are recognised and attacked
- Attacks and casts at such a boss name it by the part before the comma

## 3.223.2

- Navigation Management's Go To tab re-marks missing rooms when the game data changes while it is open

## 3.223.1

- A saved Go To or recent destination missing from the loaded game data says so and starts no walk
- Such rooms are marked (not in this game data) in the GOTO lists and menus

## 3.223.0

- Paradigm boss marks: `(Petrified)` monsters and refused attacks are left out of combat
- Room spells still hit the other monsters beside a marked boss; resting goes on beside it
- Spells and heals on others the game refuses for a boss mark wait until you leave the room
- Your own lootbox is collected after the fight (Cash + Items setting, on by default)
- Lootboxes and the Adventurer's Board are never picked up; lootbox passwords are masked
- A boss's natural-kill line sets its earliest respawn window to open when the line says
- Weekly quest hand-ins, rewards and returned quest items keep the inventory right
- Experimental realm checkbox (BBS settings, Paradigm data): death HP by level, personal boss spawns
- Bosses table: a Your mark column on an experimental realm
- Boss marks are read with `spawns` on entering an experimental realm
- Exp estimates on an experimental realm: +10% per kill, about half for a boss
- A login lockout is waited out before redialling

## 3.222.0

- Auto-run is now Auto-run Solo, with Auto-run Party beside it on quests and daily/weekly tasks
- Auto-run Party says each step to the party as `.@party <command>`, so every member does it too
- Party runs check each member with `@quest` and wait for them on rolls and kills before moving on
- A quest step that rolls (the red and blue books) is tried until it passes, not just 10 times
- `@quest task` reports your daily and weekly under way, with counts

## 3.221.11

- Select this task, and clicking a task card, now pick the card instead of jumping back to the first one
- Auto-run on a quest or task stops your loop, Auto-Lair or walk and takes over
- Run this daily again: re-runs a turned-in daily while the day has slots left

## 3.221.8

- Time Analysis counts your rests, with rests per lap
- Loop laps show damage taken per lap

## 3.221.6

- Session Stats and the loop name no longer carry a quest run's circuit name onto your own next loop
- Time Analysis gains a Per lap column: resting HP/mana, blinded, poisoned, diseased, confused, held and the rest, averaged per lap
- Loop laps show kills, exp and coin per lap
- Kills/hour and Exp/hour graphs show their time axis: the window's start, middle and now
- bug reports addressed: paradigm-20261204-232409, paradigm-20261204-232447

## 3.221.3

- Visual Guides list gains a search box: type words to find a guide
- New Visual Guide: Make an avoid chip; the Avoid rooms and Stash rooms guides use the new editors
- New Visual Guides: Display, Statline, Toolbar and shortcuts, Talk, Traps and doors (Other), Character sheet, Realm rankings, Session stats, Program Log, the exp/hr estimator, the Simulator, Navigation Management, the Gear Finder

## 3.221.0

- Navigation window: new AVOID / STASH ROOMS section with chips that put whole sets of avoided rooms on and off
- Built-in sets: Silvermere toll gate, Black Wasteland, Negative Power Plane, Old Mines spiders, Darkwood green dragons; all can be changed, deleted and restored
- Create / edit sets… builds a set by typing rooms or clicking them on the map
- The avoid / stash rooms editor shows whether each avoid is Manual or from a chip, and warns before removing a chip's room
- New Visual Guides for avoid rooms and stash rooms; the Roomba guide marks its rooms on the map

## 3.220.3

- A quest's kill steps loop through the monster's lairs, as a daily's hunt does, not just its nearest rooms

## 3.220.2

- A follower whose leader fights a monster it can't hurt no longer crashes the client (stack overflow); it picks its own target or moves on
- bug reports addressed: 2026-12-04_10-23-53-p456-recent-b

## 3.220.1

- A daily's kill loop runs through the monster's real lairs, not every room it roams (Vermin Control's sewer lap)

## 3.220.0

- Auto-run takes only the ways a quest's stage has opened: Sunstone walks back to Meia, not into the spoken passage
- Evil 2nd Alignment Quest enters Silverwood by the evil way under the Dark Cave, not the Warded Arch
- Auto-run farms an item on a loop through its droppers' lairs; Start asks before it fights Friend or Neutral monsters
- Auto-run crosses the Warped Asylum: in with the maze solver, out by leaving the game and coming back, a party sent `@relog` first
- Start asks whether an auto-run walks into the stop-before boss rooms its steps are in; no pauses outside them
- Auto-run waits out a step that takes time and retries one that rolls (the Secret Library's red book)
- Auto-run climbs the Great Pyramid to the Pharaoh's tomb and lets the Elemental Plane throw it out
- Auto-run kills the monster that always carries an item its way needs and picks the drop up (the Apparatus Quest's bracelet)
- Auto-run trades for a key, fetches a hazard room's counter, and goes for an item itself where a walk's side trip is shut
- Of two gated ways to a room, auto-run takes the one whose items it can get
- A walk no longer fails at a door standing open that it has no key for
- Auto-run takes a walk up again by another way when the way it was planned by has shut
- Auto-run types `destroy apparatus`, not the wording the game's own `attack` takes
- Auto-run's plan measures later walks at the stage and items the quest has by then; portal ways no longer read as no route
- A monster only a red iron weapon hits is named before Start; the run pauses when the game refuses the attack
- A quest's card ticks as a run confirms each step, and completes at the end

## 3.219.16

- Auto-run does Healer's Supplies: buys a ladder on the way, picks apples tree by tree, turns in at ten
- Hide combat lines no longer hides the items lying in a room when you look mid-fight

## 3.219.14

- A task boss whose directions name no room is found where the game data places it (Hearts of the Dragons' sand dragon)

## 3.219.13

- A daily done today stays under Available while dailies are left; the same one can be run again
- Once the day's five dailies (or the week's weekly) are spent, every one of them moves to Done

## 3.219.11

- 17 more Visual Guides: Auto-Train, Auto-Light, resting and healing, banking and items, party, heals and cures, PvP, teleports, room spells, sounds, quest auto-run, daily tasks, boss timers, deathpiles, boss chests, Roomba
- Quest Status's alignment paths are three chips instead of a label and checkboxes

## 3.219.9

- A run that dies with no crash report (a native crash, a stack overflow, a forced close) is reported by the next start

## 3.219.8

- Pull requests are checked by CI: zero-warning build, tests, version history, test checklist and code rules

## 3.219.7

- A task run's hunt reads `quest` only after 5 minutes with no kill count, not every 2 minutes
- A task's finishing count and its "is done, return to…" line are read, so the run turns in after the boss
- The exp the dailies and weekly still pay is a share of the level's span, not the next level's total
- The game's bright-green task text is no longer queued as unknown messages
- A task's kill loop goes through the most lairs within ~30 rooms on a lap of up to 50, round rather than back and forth
- Quest Status lists tasks beside quests on every shelf; a Standard chip lists the one-time quests alone
- Daily and weekly cards are edged blue and yellow with a badge; with no slot left they show ✕, their Auto-run crossed out, and the header count turns red
- bug reports addressed: paradigm-20261204-060210, paradigm-20261204-060526, paradigm-20261204-060805, paradigm-20261204-062632, paradigm-20261204-062806

## 3.219.1

- Opening Quest Status no longer sends `quest`; the task ledger is read on login and after accept, turn in or abandon

## 3.219.0

- Anomaly's game data is recognized by the textblock directives only its engine runs
- Bosses tab on Anomaly: one Early column counting down to each boss's 70% or 50% point, also used by @timer, events and sounds
- An item's Game Data page shows its race restriction on Anomaly
- A background the game paints black stays the terminal's background when the palette's Black is changed

## 3.218.12

- Auto-run gets the items a walk's only way needs before it walks: the quest's own hand-over, a farm, or a give or shop on the way
- Phoenix Feather: the run buys a levitation potion per party member, picks up the titanium fork and walks to the necromancer
- An item an earlier step made (the magical rod) that isn't carried pauses the run before it pays for anything
- Auto-run waits as long as the quest's guide says (Morukai's 10 minutes before the rod)
- Auto-run's preview names the Settings → Teleports line to tick for a room only an unticked teleport reaches

## 3.218.8

- Daily and weekly tasks list under Daily and Weekly chips in Quest Status, with cards and a detail pane like quests
- A task run shows in the run strip; the header tile shows dailies left and the resets
- The run strip shows only while in use: Currently running, Current action, and Select this quest when another is picked
- Under a task chip the header counts the day's or week's slots, the tasks by status, and the exp the slots left pay
- Picking the Daily or Weekly chip no longer freezes the client
- Daily & weekly tasks tile drops its Read button; the ledger is read on entering the game and on every quest
- The quest reply with all five dailies done reads as none left
- Auto-run stops on a giver's refusal (five dailies done, wrong level) with the giver's words
- The run strip shows one run: a quest's preview replaces a finished task run, and the other way round
- bug reports addressed: Hang-20261203-205305

## 3.218.0

- Manage Bosses has a Find bosses to add button: the game data's boss monsters the list doesn't track (shopkeepers left out), filtered by exp and respawn, to tick and add
- Manage Bosses has an Anomaly column; Anomaly's game data shows the bosses ticked for Anomaly, which follows ParaMUD until changed
- A monster whose only room has a shop is no boss anywhere: no boss timer, and left out of route and loop exp estimates

## 3.217.6

- `spells` typed mid-fight shows its whole table with combat lines hidden; listing rows are never read as fight lines
- Map tooltip and Room Info list one wording per teleport, the shortest; a monster's Game Data page lists every keyword per destination
- A room spell that sets a quest flag reads as that, with the rooms the flag opens, instead of "nothing"
- A spell's effect tree shows every step: items given and taken, coins, experience, prices, flags and every roll of a chest
- Quest Status opens on the Available chip
- Items the game won't let you `get` (scenery, script-given quest items) are marked and left by Auto-Get

## 3.217.0

- Quest Status shows Anomaly's daily and weekly tasks: each giver's tasks, the one under way with its counts, and what's done today and this week
- The task ledger is read from the game's `quest` on entering the game, opening Quest Status, and after accepting, turning in or giving up a task
- Auto-run on a daily or weekly takes it from the giver, does its goals in order (hunts, boss calls, room commands) and turns it in
- The `quest` reply's last line no longer shows in Conversation as something you said

## 3.216.4

- Settings → Combat's weapon boxes lock once a gear set besides Default is enabled; weapons are then set in the Equipment Manager
- bug reports addressed: paradigm-20261203-211224

## 3.216.3

- Saving a change to a board's shared logon steps first names the other characters who log on with them
- bug reports addressed: paradigm-20261203-190345

## 3.216.2

- Visual Guides ring what each step wants clicked, in whichever window it's in
- New Visual Guide: backstab gear for the opening stab, back to your fighting weapon when it fails

## 3.216.0

- Auto-run: a quest's card runs that quest start to finish on Stock, Paradigm and Anomaly, ticking its steps as they're done
- Each step is checked with the server's flag (`abil`, or `sys god abil` on Stock), or on Stock without sysop powers by the guide and the quest's own replies
- Items come from the quest itself, the walk's own fetches, or a farm on the item's loop or with Auto-Lair
- Kill-count quests farm a loop through the 30 nearest rooms their monsters turn up in
- Their checklist line says so, and clicking it lights those rooms on the map
- Quest flag reads (login sync, `@quest`, a run) wait their turn instead of spoiling each other
- Opening the Navigation window no longer adds redraw handlers that pile up for the session
- Start asks before a run attacks a good monster, and puts evil warnings back when it ends
- A walking route is offered as a card beside a teleport route whenever the teleport saves a room

## 3.215.2

- Hidden monster misses on you also hide the swings a monster takes as you walk in, before the fight starts
- bug reports addressed: paradigm-20261203-150113

## 3.215.1

- Navigation Room Info follows the room you're in; a clicked room holds for the map's recentre time

## 3.215.0

- Application theme: Dark, Light or your own colours
- New Display settings tab gathers the theme, terminal colours, navigation lines and Conversation channel colours
- BBS + Display tab renamed BBS + Status Bar
- Dialog warnings, the Wire Inspector and chart labels follow the theme

## 3.214.7

- The terminal background colour can be set under the colour-blind and Custom colour choices

## 3.214.6

- A class-only NPC transport names the class instead of its number

## 3.214.5

- Anomaly's griffon flights aren't routed as sure trips while a dragon alive can divert them
- Anomaly's pledge-good steps show their Good-or-better range
- The monster greet popup shows the pledge's alignment check instead of dropping it
- A room command that takes a quantity names the item it takes on Anomaly too

## 3.214.1

- Anomaly's and Paradigm's own boards always log in with their own steps, whatever game data the realm uses
- bug reports addressed: paradigm-20261203-085942

## 3.214.0

- Hovering an item link shows the item's stats (shop lists, floor items, drops, chests, Workshop items, quest chips)

## 3.213.0

- The BBS's own messages show in the Conversation window (SERVER): sysop broadcasts, shutdown and time-limit warnings, pages
- Settings → BBS + Display has a Messages section to set a board's own wording, with the board disconnect line
- The game's `The gods tell you:` sysop messages show under SERVER
- Anomaly's REALM FIRST boss-kill announcements show in the Conversation window (SERVER)
- Anomaly's daily maintenance start and end show there too
- Anomaly rerolls clear what was stored on that character and drop them from the toplist; relationship and settings stay
- Crafting and trade hand-ins show every item they take with its count (Anomaly's counted words and Stock / Paradigm's repeats alike), and Anomaly's no longer pass as free gives
- Those announcements are no longer read as the boss arriving and attacked

## 3.212.2

- Hiding unknown fight lines no longer hides a monster's death message the game data doesn't carry
- Monster death messages get their own Hide combat lines box

## 3.212.0

- Anomaly's quests read by the names its quest book gives them, offline too (Corwick's Job, the alignment tiers)

## 3.211.0

- Quest steps that need an alignment show the range they take, with its titles (alignment quests)
- Written quest guides pick up a step's alignment from the step they match

## 3.210.16

- Quest steps reached by asking an NPC now name the ask and the NPC's room (naga tail hand-in)
- Drafted quests no longer drop steps an NPC's keyword leads straight to (Archmage's Release)
- Anomaly quest kills that hand over an item read as kills, with where the monster is (Corwick's Job)
- A kill line says the room command that summons its monster (`lift latch`, `enter portal`)
- Item chips on quest steps open the item's record; kill drops and source chests are chips too
- A quest whose only reward is exp no longer lists its quest flag as the reward

## 3.210.7

- Quest Status opens at a size that fits it; Available quest exp sits beside the shelf bar
- Quest steps show what they hand over, in shipped and edited guides too
- A quest reward that differs by class shows your class's item (Good 4's cloak)
- Items and stats you receive share one chip colour, apart from commands
- A step's room no longer reads "no route" where a walk would find a way
- Game Data → Quest Flags says what each flag is to the quests and places NPC lines

## 3.210.0

- Quest Status tab redesigned: a quest list with step progress and the next step, a detail pane, and a summary header
- Quests sort onto Available, Not yet, Locked out and Done shelves, each saying why
- Once your quest flags show an alignment path started, the other two paths read Locked out
- Quest step rooms show by name with how far away they are; needed and gained items show as chips
- Kill steps link a room for monsters that only appear when something summons them
- Flags a quest sets mid-way, and passes an NPC hands out, no longer show as quests

## 3.209.18

- Loop lap count, last and average lap carry on through a bank, sell or training trip
- Auto-train keeps the loop running until the money and the way to the trainer check out
- A lap wait holds on every lap, a first lap joined partway round included
- Session Stats resets start the current lap over, and lap waits read the same clock
- Delay and the lap wait sit side by side in the waypoint and loop editors, each explained
- Settings Auto-Trainer tab scrolls again
- bug reports addressed: paradigm-20261202-152742

## 3.209.13

- One board file that can't be read no longer breaks the Settings BBS tab or the built-in boards check at launch

## 3.209.12

- A level trained by hand during an auto-train trip finishes the trip and spends the CP plan
- A death or flee right after a fight no longer leaves walks paused waiting on a coin pickup
- A loop whose room is put in doubt after it arrives walks on instead of standing still
- bug reports addressed: paradigm-20261129-140107, paradigm-20261129-183033, paradigm-20261129-183621, stock-20261201-093728

## 3.209.8

- The route picker shows a sys goto shortcut as a card of its own when it beats the walk
- A route picked from the other cards is walked as shown, with no sys goto added
- bug reports addressed: stock-20261128-014442

## 3.209.7

- A walk's boat shortcut keeps the walk's teleport, trap and avoid rules on the way to the dock and from the port

## 3.209.6

- A spell's own line naming a monster ("Your vision returns to normal.") no longer puts a phantom on the roster that stalls combat
- A walk's sys goto shortcut keeps the walk's teleport, trap and avoid rules after the jump
- A sys goto you fire mid-walk pauses navigation like a typed move instead of the walk jumping you back
- bug reports addressed: stock-20261127-175832, stock-20261128-014442

## 3.209.4

- A sys goto sent as you die no longer reads the respawn room as its landing and warns that the table row is wrong
- bug reports addressed: stock-20261124-183300

## 3.209.3

- A cast line naming its caster rules out the holds that monster can't cast, so a curse no longer holds you through wrathful curse
- A sys goto typed mid-fight sends break, then the goto itself once combat stops
- With Auto-All off, a typed sys goto goes exactly as typed, table or not
- bug reports addressed: stock-20261124-101930, stock-20261124-183300

## 3.209.1

- Remote settings: a BBS pick moves every character on the BBS, a realm pick every character on that realm
- Picking "This character only" now changes only that character

## 3.209.0

- Settings → Combat can hide any kind of combat line from the terminal, per character; the client still reads every line

## 3.208.2

- A follower no longer sends a false @comeback when the leader's departure line arrives after the follower has already moved
- A leader fetching a member who never stopped following resumes at the next `par` instead of waiting out the timer
- The map window's loop list also highlights the loop you're standing on, following you as you walk
- bug reports addressed: stock-20261122-163705

## 3.208.0

- A sys goto that lands somewhere other than its table row now warns on the terminal, naming both rooms, and stops the run
- Toolbar Pause stays lit while paused, and pressing it resumes
- Start opens the Loops tab by default; Settings → Toolbar + Shortcuts can switch it to Go To
- Loop and Go To filters stay in view while the list scrolls
- Favourite loops and Auto-Lairs sit at the top of their lists
- Navigation Management highlights the loop you're standing on
- bug reports addressed: stock-20261122-124831, stock-20261120-072254

## 3.207.0

- Players table can keep remote permissions, party toggles and Don't-delete per character, across a realm, or across the whole BBS
- Each character's own settings are kept and return when sharing is turned off

## 3.206.7

- A party walk short of a gate item only for members who didn't answer the count (a client that refuses `@have`), with no copy to be fetched, now asks whether to walk on instead of failing
- bug reports addressed: paradigm-20261120-172705

## 3.206.6

- A character can keep its own logon steps on a BBS (Settings → BBS + Display, "Only for this character"), for accounts whose characters each pick their own slot or realm
- Characters whose old logon steps differ from their BBS's get them back as their own on update

## 3.206.5

- Logon steps are the BBS's, shared by every character on it; login name, password and sysop powers stay per character
- Each board takes its characters' existing logon steps once on update (the ones you set first, then the most shared)
- bug reports addressed: stock-20261118-083629

## 3.206.4

- A self buff that a party buff knocks off you (greater zeal under unholy fanaticism) is recast when its wear-off line comes, even when that line is shared with other buffs

## 3.206.3

- A monster's hit that prints no damage figure (the game data's Messages table: `The giant crab sweeps your feet out from under you!`) counts as it attacking you, or whoever it names

## 3.206.2

- Every failure line of the game data's Messages table (asleep, afraid, turned to stone…) re-sends the command it ate, like a confusion fumble; lines that are also an effect's start line are left out

## 3.206.1

- A failed trap disarm is recognized by every trap line of the game data's Messages table, so a realm's own traps (MudRev's sawblade) are retried like the Stock ones

## 3.206.0

- A boss or lair monster's death text from the game data's Messages table counts as its death even when someone else made the kill: its boss timer and lair clock start
- Following a leader through a command exit (`Ragnar slips into the dark alley.`) keeps the map sure where you are
- A monster appearing in the room (`A moss zombie rises from the ground!`) re-reads the room during a fight
- These lines are no longer listed as unrecognized; the bug report shows how many the set has and the last death read from one

## 3.205.0

- Spell messages use the realm's own lines when the game data has a Messages table (Nightmare Redux 1.8.4 exports): its cast, incoming and start / wear-off lines replace the built-in ones, which fill in the rest
- Spells the built-in messages lack get a message from that table, flagged by what the spell does
- Your message edits still apply on top of the realm's lines
- A database table named like one of MudPlay's own files is imported as `Mdb<name>.json` instead of being left out
- Bug report: *Game data: realm message lines* says what the table changed
- A time to level more than a year away reads `Over 1 year`, and no longer crashes the client when it runs to thousands of years
- bug reports addressed: Crash-20261114-125113

## 3.204.0

- Class and level guesses from a player's `who` title use the realm's own titles when the game data has a Titles table (Nightmare Redux 1.8.4 exports)
- Paradigm's Thief title `Master Rogue` is read as one title, not two, so later Thief titles map to the right levels
- Bug report: *Game data: class titles* says which titles are in use
- A quest whose experience adds up past 2.1 billion (MudRev) no longer crashes the quest list's background build
- bug reports addressed: Crash-20261114-072453

## 3.203.3

- A buff cast while a step is still landing now counts toward the round the step lands in, so the loop waits at the lair's door instead of walking in on a spent cast
- Help guide: a lone monster already standing at a lair's door is fought during the door wait, the same as one that wanders in
- bug reports addressed: paradigm-20261113-113243, paradigm-20261113-140650, paradigm-20261113-141913

## 3.203.0

- New item option **Carry only one** (Game Data → Items, and the batch editor): Roomba moves the item one copy a trip, Auto-collect and Auto-buy stop at one
- Carry only one starts ticked for every Unique Pool item in the game data (the orbs, city tokens, coin bag)
- Roomba recognises `An unseen force prevents you from grabbing that item!` instead of re-sending the same `get` every lap
- Roomba leaves a one-only pile alone when you already hold one it didn't pick up
- `@auto-get <item>` ends its reply with `(carry only one)` for such an item

## 3.202.12

- Session Stats: new Rounds/kill row, the average combat rounds a monster took to die this session (also a status-bar item)

## 3.202.11

- Auto-Light reads the inventory when a room stays dark under a light it thinks is lit, and lights a spare
- A class with no mana no longer sends `stat` every minute looking for a mana line it never prints
- bug reports addressed: stock-20261110-180204 (issue #1206)

## 3.202.10

- A highlighted line no longer pulls the Conversation window (or the program log) back up to it as new lines arrive

## 3.202.9

- A loop no longer stalls on a text exit (`move rubble`) into a room that looks like the one it left
- A loop step through a text exit or teleport is watched for a stall like any move
- A `look` refused at a shut door no longer reads as a refused move
- A monster the game data can't name stays a monster after the room redisplays, and is attacked
- Profile Management follows a BBS renamed or removed in Settings
- Scrollback holds up to 1,000,000 lines, with memory taken only as it fills
- MMUD Reborn's `sys stat` reply is read for the room
- A between-round cast no longer goes out into a round already spent when the game's clock jumps (while meditating, or on an attack spell's round)
- Connecting with no game data loaded says so on the terminal
- bug reports addressed: stock-20261109-225059 (issue #1204), stock-20261107-160125, stock-20261107-160203, stock-20261107-164322, stock-20261108-101329, stock-20261108-101445, paradigm-20261109-224453

## 3.202.0

- Bug report window: Github submit files the report as an issue, with the full report in a secret gist
- Sign in with GitHub's device code, or use your own token; the sign-in is kept and renews itself
- If GitHub fails, the report is written to the Desktop instead
- A sent report's gist is deleted once its issue is closed, checked at launch and daily

## 3.201.0

- Anomaly gang satchel: the client looks in it and counts its house keys, emblems and keyrings as held (doors, routes, Max to get, `@have`)
- Gang satchel is treated as loyal: never dropped or hidden, never expected in a deathpile

## 3.200.0

- Local API `GET /stats`: Session Stats as JSON numbers (exp/hr, kills/hr, time to level, collected, time analysis, combat)
- Local API `/scrollback?since=`: the game's lines since the last poll, each line once, numbered, with chat and prompts flagged

## 3.199.3

- Roomba rooms can sort by the Worn slot (severed heads, emblems)

## 3.199.2

- A friend's corpse recovered right after a move sent with it (`nw`, then the recover) is recorded under Corpses to hand back again
- bug reports addressed: paradigm-20261106-102704

## 3.199.1

- Paradigm one-way buff removals: a buff is skipped only on the characters its remover is actually cast on, so a remover ticked for no one (or for members who left) no longer keeps it from being cast, and members the remover misses still get it

## 3.199.0

- `@spells` remote command: your learned spells with cast codes, the spells you can learn now, or whether one spell is learned (new Query spells permission)
- A loop or Roomba sweep that can't reach one of its rooms (a door that locked behind it) walks on to the next room instead of getting lost
- When a fight switches from the attack spell to the weapon, the program log and the bug report say why the spell was passed over
- bug reports addressed: paradigm-20261106-024151

## 3.198.6

- Drafted quest checklists buy an item from a shop that restocks it rather than farming a chancy drop or roll (Mandos: buy the opaline crystal, no Giovanni kill)
- An NPC's `message` keyword is asked like any other, so Mandos lists `ask ethereal figure message`

## 3.198.4

- Roomba ignore list: ticked items in the Master List are never picked up or moved by a sweep

## 3.198.3

- A monster whose death ends the hold, blindness or confusion it cast (a yeti's roar, a darken beast's blind globe) no longer leaves party members marked with it
- A hold that's over within its round isn't announced to the party
- bug reports addressed: paradigm-20261103-092609

## 3.198.1

- Death tab: a long corpse-handoff item list wraps instead of stretching the Workshop window off the screen

## 3.198.0

- Combat tab: an Undead spell slot, cast at undead monsters in place of the normal and alternate attack spells
- Quest Status cards: name, then the flag as last read, then a Quest Flags button opening that flag's steps

## 3.197.1

- A proc on your hit that the monster resists (the weapon's or a class buff's) no longer makes the client give up the fight, and moving resumes right after the kill
- bug reports addressed: paradigm-20261102-183246

## 3.197.0

- Typing `!@<command>` runs a remote command on your own client and prints its replies in brackets
- Quest Status cards show each quest's flag as last read; any `abil` read updates it
- Walking with backstab on keeps the Backstab set's armour on too; the travel sets dress only the other places
- A friend's corpse recovered with `recover corpse of <name> <password>` is recorded for hand-back, its password masked
- Anomaly's `stat` sheet: max mana and AC are read when no space follows the colon
- Rest and heal thresholds follow the live max HP / mana while the Default gear set is disabled
- Log-file exit test no longer misses the failure notice when the disk fails on the file's header
- bug reports addressed: paradigm-20261102-134506

## 3.196.4

- Walking with backstab on keeps the backstab weapon in hand, a failed sneak included; the attack weapon goes on only to fight

## 3.196.3

- A release build no longer stops on a log test that timed out while the machine was busy

## 3.196.2

- After an NPC's port (the Grey Lord's `teleport`), the map is sure of the room his port leads to
- A room with a hidden or text exit is no longer mistaken for a look-alike in another town
- The hang-up death check and death-arrival learning still read a room the map can't tell from its twin
- A route between two other places never cuts through the Isle of Bones and its bone caverns; walks to and from them still go
- The exit west at the top of the Isle of Bones stairs is never walked: it teleports every time, never onto the isle
- bug reports addressed: paradigm-20261102-042424

## 3.196.0

- Nine new startup scenes from the realm: a cave bear fight, Zanthus on Crystal Lake, the Champion of Blood, the adult red dragon, Goru-Nezar, Gnaj the Creator's laboratory, Devil Fiend Malivek, the storm giant king and a look out over the desert
- Every startup scene now opens on a clear screen, so the hand-off between them never jumps
- Drawing with the CPU on Linux keeps each window's frame, halving the idle client's CPU and its GC pauses

## 3.195.28

- Windows are drawn with the CPU by default, saving about 120 MB per client
- Settings → General can switch drawing back to the graphics card (after a restart)

## 3.195.27

- The room map and its indexes take about 23 MB less memory; room lookups are a straight array read

## 3.195.26

- A sneaked room opens with a backstab again when the server's status data is on, not a bash
- With Auto-Combat off, a monster that walks in without attacking is left alone and the rest goes on
- The Navigation window opens without freezing; a big map draws a moment after
- Loading a profile reads its game data and loops ahead, so the switch freezes the window far less
- bug reports addressed: paradigm-20261101-201452, paradigm-20261101-201549, Hang-20261101-201809, Hang-20261101-201847, Hang-20261101-201853

## 3.195.21

- A null or missing field in a hand-edited settings file loads as its default instead of crashing
- Triggers, bosses, emotes, leaderboard, Roomba, unrecognized-line and other realm files skip unusable entries
- Importing an unreadable boss table says so instead of crashing
- bug reports addressed: Crash-20261101-185257

## 3.195.19

- Game Data → Spells no longer crashes on a set imported from a newer Anomaly database
- Importing skips a database table that would overwrite one of MudPlay's own files
- Walks step straight through a hidden exit the game data marks walkable instead of searching it
- Settings → Auto-Trainer: choose the closest or cheapest trainer, and how party trips pick stops
- Bug report shows the trainer choice, both rankings, the last pick and the last party trip plan
- A leader who trains by hand re-invites the party when it leaves the trainer screen
- bug reports addressed: Crash-20261101-094634, Crash-20261101-094635, Crash-20261101-100406, Crash-20261101-100632, paradigm-20261101-161309

## 3.195.14

- Chest Offload no longer plans sales at shops that aren't in any room
- bug reports addressed: paradigm-20261101-080712

## 3.195.13

- Fixed a crash when a profile load or resize sent the window size to a dropped connection
- Chest Offload lists what a chest gave again with the server's inventory (GMCP) on
- Chest Offload items no shop buys get a Drop button
- Chest Offload shop headers show the shop's name and its room's map/room and name
- bug reports addressed: Crash-20261030-095446, Crash-20261030-095447, paradigm-20261101-080712

## 3.195.8

- A party train waits at each trainer until everyone is back in the party, up to "If leading, wait only", then carries on
- A party train re-invites its members even with "Re-invite lost party members" off
- bug reports addressed: paradigm-20261101-033147

## 3.195.7

- After a party train, the leader re-invites the followers standing with it when the server lists the room's occupants
- bug reports addressed: paradigm-20261101-033147

## 3.195.6

- Fixed a crash on saving the profile with the Round Totals window open
- bug reports addressed: Crash-20261031-145330

## 3.195.5

- The waypoint dialog sizes to fit, so nothing is cut off
- The waypoint dialog names the loop's start room and says ticking the box moves it
- The loop editor's start column is now "Always Start Here"
- The loop editor's column headers line up with the cells under them
- Discard in Navigation Management clears the loaded loop's name and notes too

## 3.195.0

- A loop room can be marked as the loop's start: starting the loop always walks there first
- Auto-invite now invites players in a room list long enough to wrap onto two lines
- Auto-invite also reads the server's room list, and looks at the room when a flagged player logs in beside you
- A room attack keeps going when the followed leader names one monster, instead of switching to it
- With GMCP stats on Active, a `stat` no longer stops the CP plan checking its rows
- bug reports addressed: paradigm-20261031-093854, paradigm-20261031-094159, paradigm-20261031-101847

## 3.194.3

- A loop that gives up because the wifi died before the drop is counted now restarts after the reconnect
- So does a loop whose walk there failed that way; the Lost window it opened closes at the drop
- Recovery no longer takes the server's last room data as an answer while a move is still unanswered
- bug reports addressed: paradigm-20261031-051153, paradigm-20261031-051327

## 3.194.1

- With GMCP Room.Occupants on Active, a loop no longer walks past a monster the room shows that the server's list hasn't named yet
- Bug reports list the last 150 GMCP messages from the server with their times
- bug reports addressed: paradigm-20261031-014901

## 3.194.0

- Buff Watchdog: a buff only another player can take (renewal on Anomaly) shows member boxes and no Self, and is never cast on you
- Request healing (`@heal`) goes out on say by default, with a channel drop-down (Say / Gangpath / Broadcast) in Settings → Party, even if it ends a sneak
- Healers heal a party member who asks with `@heal` at once, and a player outside the party who asks on gangpath or broadcast once the party needs no heal (Settings → Party: Answer @heal from outside the party)

## 3.193.7

- In a dark room shown again before the next move's echo, the map no longer runs a room ahead (the pyramid solver walking off its route)
- With server vitals on Active, `@exp` and `@level` give exp needed and time to level from the server's data instead of "type exp"
- `@exp` sends `exp` first when the last `exp` line read is over an hour old, then answers
- Settings → BBS: All Off / All Shadow / All Active buttons set every GMCP package at once
- Hang reports name the frozen code from its call stack on Windows, and say on every system whether the client was computing, waiting or paused for memory clean-up
- bug reports addressed: paradigm-20261030-213114, paradigm-20261030-221217

## 3.193.2

- With server room data active, a door opened by a lever or room command (`lift portcullis` at 8/909) is opened that way again instead of being picked or bashed
- A bug report masks a saved login or password of three letters or fewer only where it stands as a word of its own, not inside words like "Program"
- bug reports addressed: paradigm-20261030-182928

## 3.193.0

- Quests take the realm's own names when the server sends them (Anomaly GMCP 1.2.0 `Anomaly.Quests.Names`): no more `[Ability 3200 Quest is Now Available]`
- A quest's name: the one you gave it, else the realm's, else the shipped guide's, else its flag's; in the announcements, the Quest Status journal, Game Data's Quest Flags and `@quest`
- The realm's names are never saved into your quest guides and go when the session ends
- Availability announcements no longer say "Quest Quest" for a name that already ends in Quest

## 3.192.6

- No more crash on a click after a long session on Windows: the client keeps its unpacked files open so temp clean-up can't remove them
- A crash report on a missing file names the file
- Buy spells finds the scrolls for spells still to learn after the server's spell list stood in for the text's
- Recovering a friend's corpse with `recover <name> <password>`, the form the game takes, is recorded for hand-back and its password masked
- Session Stats: hovering over Waiting shows what held you still and for how long; the other categories say what counts
- Session Stats: a move on its way counts as Moving, no longer as a second of Waiting after every kill
- bug reports addressed: Crash-20261030-084406, Crash-20261030-084407, paradigm-20261030-111436, bug-report-recover-corpse-for-another-player, paradigm-20261030-133853

## 3.192.0

- Triggers can apply to only this character, every character on the realm, or every character on the BBS
- Of triggers sharing a name the nearest is used, so a character can change or switch off a shared one for itself
- A shared trigger edited on one client works on the others within a second or two

## 3.191.0

- GMCP Shadow takes the server's data as a fallback: vitals, stats, spells, inventory and party until the text first reads them
- A stalled walk, loop or Auto-Lair resumes from the server's room instead of walking back or going Lost, ahead of any `rm` or `sys st`
- With nothing driving, a room display no single map room fits places you in the server's room when the names match
- A monster with no max HP in the game data shows the server's HP
- The program log and bug report say what the Shadow fallback wrote and where the server's room placed you

## 3.190.6

- A profile file damaged by a power cut no longer stops the client from starting; it opens the default profile and says why
- Settings and profiles are written to the disk in full before they replace the old file
- GMCP shadow compares vitals as the server sends them, so regen ticks no longer flood the warnings
- An exit taken by a command (`go path`) no longer counts as a shown exit with server room data
- The status bar's last-tick regen items show a dash instead of vanishing when no recent tick is known
- Settings → Other gets a Hidden exit max searches setting (0 is no limit), and saving that tab no longer resets it
- bug reports addressed: Crash-20261029-161814, paradigm-20261029-213729, paradigm-20261029-230237

## 3.190.1

- Windows open on the client's monitor: centred over the window they were opened from, or at their remembered spot moved onto that monitor

## 3.190.0

- Tools → GMCP Monitor records what the server sends, with an export to share; off until Record is ticked
- Settings shows the GMCP modes only for a board whose server offers GMCP, with its connection status
- With server data Active, a mid-fight cast no longer ends the fight early
- A room step no longer replays the old inventory and party as fresh reads
- The leader still goes back for a member left behind under the server's party
- Coin weight and auto-deposits are tracked with the server's inventory
- The party check asks the server instead of sending `par`
- The server's room roster leaves out hidden players and the leader you follow, as the game's room list does
- A follower's drag with server room data no longer leaves a move stuck in flight
- The server's monster numbers are checked against the game data, so a friendly NPC isn't read as an enemy
- With the server's room list, a monster arriving mid-move no longer starts a fight in the old room, and walking out of a fight is noticed
- A boss that walks out under the server's room list no longer starts its timer as if killed
- Server room data no longer wipes the map's trap, teleport, ticket and boat-fare exits
- The Conversation window no longer freezes the client when a profile change reloads its history
- A kai class reads its spell list with `pow`, and nothing is sent before the character has mana or kai
- Game Data → Monsters: lair respawn and monsters-per-lair filters and a Lair Respawn column; the old Respawn filter is Regen time (hours)
- With server room data, a move just after a `look <dir>` that showed nothing is no longer left unconfirmed
- A downed party member who is invited back and accepts no longer gets asked `@health` every 5 s
- `trai stats` and the other short forms of `train stats` give the trainer form the arrow keys and space bar
- With the server's room list, a kill no longer sends an extra Enter to re-read the room
- With the server's vitals, level-up announcements fire again
- bug reports addressed: Hang-20261029-110908, paradigm-20261029-142922, paradigm-20261029-150822, stock-20261029-170825

## 3.189.2

- With server room data, a step waits for who is in the room, so a loop no longer walks past a monster standing in it
- bug reports addressed: paradigm-20261029-071539

## 3.189.1

- Too heavy to move: our own @wait echo no longer restarts the wait, which flooded @wait and `i`
- bug reports addressed: paradigm-20261028-190625

## 3.189.0

- Anomaly Mud and Paradigm come built in: board, port and logon steps set, only a username and password to type
- A board's logon steps follow its realm's game data (Anomaly, Paradigm, else Stock), filled in only where blank
- Apply setup beside the BBS tab's Connection heading puts a setup in over what's there
- No account, character or password ships with them

## 3.188.2

- Buff Watchdog: one mana floor sets every buff at once, and new buffs start at it

## 3.188.1

- Trainer spells the game data doesn't tie to a class (AMud's warlock chaos shield) are in its spell book
- A spell `sp` or a learn line names is marked learned even when the data says the class can't learn it

## 3.188.0

- GMCP server data with per-package shadow and active modes in BBS settings
- Scoped text fallback and monster identity recovery across room changes and reconnects
- Live server vitals, stats, conditions, rooms, occupants and exact monster HP
- Server inventory, shop stock, learned spells, effects, abilities and party formation
- GMCP chat reaches history and triggers once per event
- Inspect server snapshots and request item cards and usability in BBS settings
- Active GMCP rooms no longer send `rm` on every step
- A spell bought from a trainer counts as learned at once, so the Buff Watchdog offers it

## 3.187.8

- Bosses: a boss followed out of its rooms and killed where it was seen walk in now starts its timer
- Bosses: a kill in any room the boss's own record spawns it in starts its timer, not just the listed rooms
- bug reports addressed: paradigm-20261028-182509

## 3.187.6

- Switching to a just-imported game data set no longer crashes when another program briefly holds a table file
- Party: a follower left behind right after its @ok is asked for a fresh one, not waited on for the full window
- bug reports addressed: Crash-20261028-135630, Crash-20261028-135631, Crash-20261028-135632, paradigm-20261028-102116

## 3.187.4

- Party: a member kneeling to meditate is seen at once, not on the next party list

## 3.187.3

- Party: a follower also rests or meditates when another member does and the leader has stopped moving

## 3.187.2

- A swing left unanswered by a dropped link no longer sends a room re-display at the dead connection
- Map: Shift+Ctrl+right-click follows a room's down exit and Shift+Alt+right-click its up exit, even when it has both
- bug reports addressed: Hang-20261027-165432

## 3.187.0

- Waypoint action: wait in a room until the current lap has run at least a set time

## 3.186.30

- A room's command edited in the builder of a paused loop is saved to the loop and kept on resume, restart or stop
- Heal (rest) goes out while resting, meditating or idle, and for a party follower between fights; only our own walk or loop holds it
- Cast when mana full goes out again each time mana is back at the top, even when its own cost never drops mana under the full mark
- Party rank is sent again on a re-invite after the party broke up (every join starts mid); the game's answer is logged
- bug reports addressed: paradigm-20261027-092353, paradigm-20261027-094915, paradigm-20261027-123536

## 3.186.25

- Item Finder: a More stats filter for every bonus column (Quickness, Charm, resists, …)

## 3.186.24

- A realm's game data set that isn't installed here is kept on save, shown as "(not installed)"

## 3.186.23

- `train stats` is no longer abandoned on a room display or prompt that answers something sent just before it
- Party telepath replies and `par` polls no longer get typed into the trainer screen's Family Name box
- Auto-train reads the trainer screen once it is fully drawn, and types nothing when the game answers without one
- Each kind of trainer screen is recognised by what it shows, whatever the realm, the cursor-drawn box included
- After `train stats` the keyboard is held up to 10 s for the trainer screen; Stock's refusals let it go at once
- A trainer screen that turns up just after that is still taken back and filled
- A trainer screen left on the terminal from before isn't taken for the new one, nor planned from
- A dropped link, a reconnect or a profile change lets go of a trainer screen's hold
- Telepaths queued just before the trainer screen wait until it closes
- A training MudPlay started that can't save what it typed now leaves the trainer screen with QUIT, nothing saved
- Bug reports show how far the game's answer to `train stats` got
- bug reports addressed: paradigm-20261026-225703, paradigm-20261026-225718, paradigm-20261026-225733

## 3.186.22

- Loops through a lever exit opened from other rooms walk the lever detour every lap, as a walk-to does, instead of stopping at the shut exit
- An exit the arrival's room display shows open is crossed as it stands, by walks and loops alike
- A lever door or gate seen open (ours or anyone's) isn't pulled shut again while it can still be open when we get there
- A loop never joins partway through a lever detour; a refused lever crossing is walked levers and all, and a loop whose lever room can't be reached isn't started
- bug reports addressed: paradigm-20261026-220231

## 3.186.20

- A board's count of deaths that contradict the standard arrival list is now saved, so two mark it as having edited rooms
- OK in Settings no longer undoes a realm's death floor or death count written while the window was open, a renamed realm included

## 3.186.18

- Conversation window with a full history opens without freezing
- Starting on the unnamed profile skips building its game data until something needs it
- bug reports addressed: Hang-20261026-215238

## 3.186.16

- Route searches several times faster, with far less memory churn, most of all on Windows
- Chest Offload's shop trip worked out about 13× faster
- BBS settings read for a check (PvP, death floor, coin name) are parsed again only when bbs.json changes
- Hang reports and the program log now name a slow room-change, inventory or Chest Offload step
- Background route searches no longer risk corrupting the room-spell counter check
- bug reports addressed: paradigm-20261026-201217

## 3.186.15

- Editing a loop-builder step's action no longer crashes the client when the builder closed while the editor was open
- Live edits from the running-loop rail, and a loop editor's "Restart now", are dropped if that run has ended meanwhile
- bug reports addressed: Crash-20261026-212906, Crash-20261026-212908

## 3.186.13

- New Cash + Items setting, on by default: an Enter after killing a monster that can drop an item, to see if it did

## 3.186.12

- Chest Offload no longer freezes the client after a chest open: the shop trip is worked out in the background
- Gatehouse wheel (and any room command also listed as the exit's action) sent once per try, so the gate opens
- A walk that's refused on every try now names the step it gave up on
- bug reports addressed: paradigm-20261026-150710, paradigm-20261026-201217

## 3.186.9

- Startup splash stops animating while the window is minimized
- Loops folder followed by change notification plus a check every minute, instead of a full rescan every 3 s
- Game-data names, lair tags and attack names kept once per set instead of once per index
- Windows build runs its assemblies unpacked, so clients share them; older versions' unpacked copies removed
- Idle clients, and minimized ones, compact their memory now and then

## 3.186.4

- Picking a Recent destination from the Navigation map's or the terminal's right-click menu now closes the menu

## 3.186.3

- Monsters the shipped list doesn't know (a custom realm's own) now default from their alignment: good ones are Friend (no longer attacked), neutral ones Neutral, evil ones Enemy
- The shipped list now names every Stock 1.11p and Paradigm 1.9.1 monster, so the ones it sets nothing for stay Enemy
- A shipped monster default applies only when its name matches the set's monster of that number
- Bug report and `@relation` log say where a monster's relationship came from
- Saved Simulator area rankings on custom-realm sets are dropped once, since which monsters get fought changed

## 3.186.1

- Paradigm's party invite messages recorded as the same as Stock's in the game-mechanics reference

## 3.186.0

- New remote command `@relation <monster> [relationship]` reports or sets a monster's relationship for this character, under Alter settings
- A shared monster name is refused with each one's number; `@relation #<number>` names one
- A leader also recognises a member it invited back by hand after a reconnect

## 3.185.54

- A follower's @wait reaches the leader again after a reconnect left the client unsure who leads
- A leader answers a reconnected member's @comeback "got you" when they already followed its invite, instead of "party is full" and @forget
- bug reports addressed: paradigm-20261025-114837

## 3.185.53

- CP plan's CP Left no longer double-counts the current level's CP or shifts as a stat buff comes and goes
- Monsters' own appear lines (golden mist's "A mist of gold appears in front of you!" and 31 others) are recognised as arrivals: straight onto the room list, or a room check
- bug reports addressed: paradigm-20261025-010655, paradigm-20261025-011825

## 3.185.51

- Settings tab Periodic Damage Room Spells renamed Room Spell Config
- Room spells whose damage only comes with moving you out (the ice slide), the class filters and the Great Pyramid traps left off the resting list, never bar a rest
- A spell code two classes share (Druid blaze / Priest blazing light, `blaz`) is judged by the character's own spell, so a Druid casts blaze again
- Program log notes when a game-data gate keeps a configured combat spell off a target
- bug reports addressed: paradigm-20261024-195420

## 3.185.48

- Expanding a quest in the Player Workshop no longer crashes the client
- Quest-step and chat links are now hot-text in the line, same look and click; no longer reachable with Tab
- bug reports addressed: Crash-20261024-150744, Crash-20261024-150914

## 3.185.46

- Four starter GOTOs pointing at the wrong map corrected, existing favourites fixed on update

## 3.185.45

- Settings → Spells + Ailments gains "Cast when HP full" and "Cast when mana full": any spell, cast once each time the pool refills
- Buff Watchdog's when-HP/MA-full buffs count "full" where the rest stops, Default-gear basis and gear caps included
- MegaMUD profile import brings Cast-when-full commands into the new slots, target included

## 3.185.44

- Spell combat's 'Ignore mana' checkboxes sit in their own column with the other per-profile settings

## 3.185.43

- Game Data Monsters filters by cash: any, drops cash or no cash, narrowed to chosen currencies
- Game Data Monsters "Placed in" checkbox shows only monsters a room places

## 3.185.40

- Status bar can show HP and mana regen: the last tick, and what your stats say a tick should give
- Buff Watchdog's mana per tick and the Stock mana-regen roll read count race, class and quest ManaRgn, not just gear
- Stock Mystics rest instead of meditating
- Expected HP regen is right with a negative HP-regen bonus on Paradigm

## 3.185.37

- A monster your weapon can't hit is fought with any attack spell that can hurt it, room spells and a spell set as the attack command included
- The "cannot attack" log line names each weapon and spell weighed and why it was ruled out
- New "Fire regardless of current mana" box on the attack spells: in a party the spell is cast whatever your mana
- Monster Intel ranks room spells as usable against spell-immune and element-resistant monsters

## 3.185.35

- A damaged settings file's rescued copies stay in the order made when several share one millisecond or the clock is set back
- Two timing-sensitive tests no longer fail under a loaded machine

## 3.185.32

- The map, mana chart, terminal and realm rankings free their text drawings instead of leaving them to pile up
- bug reports addressed: Hang-20261021-035337, Hang-20261021-065221

## 3.185.31

- Updated to Avalonia 12.1.4, with its Windows rendering and memory-leak fixes

## 3.185.30

- Another player's gear swap no longer reads as a monster arriving
- Blindness clears once a move or a look shows a room, or a cure blindness lands on you, ending the self-cure loop
- Darkness spells (infernal darkness, Stock's sandstorm) no longer count as blindness, and a web cocoon is only a hold
- Loops wait at a lair door when a cast just before the round may still hold it, and a refused lair debuff no longer holds the attack spell
- A monster that turns up silently and swings a weapon at you or your party is now fought
- Manaspring Source's "A figure materializes..." summon now engages the monster it brings
- A loop waiting at a lair's door now fights the lone monster that wanders in, even under Min Monsters or "Only attack in lair rooms", then goes in
- Stop while a walk's route is still being worked out calls the walk off and closes its route cards; the toolbar Stop stays usable then
- Stop and closing a loaded loop's route cards both unload it, so Start opens the loop list again
- Idle Pause and Stop toolbar buttons fade instead of looking lit
- Route cards count their lever trips' rooms and hazards, so the Temple Sanctum walk no longer fails right after the pick
- Route cards and walk starts no longer freeze for seconds working out shops and sailings
- Own token uses are recognized again: the buff hold ends on landing, a token route walks on at once, and the use clears every buff and ailment on its user
- An ailment whose wear-off never shows ends once its spell's longest possible time is up
- A dropped connection now says so in the terminal, and says when auto-reconnect is off for it
- Client notices in the terminal show dashes and arrows as plain text instead of "?"
- Unrecognized lines are saved in the background and capped, so a long grind no longer stalls the window
- Auto-collect logs say what wrote them, which windows were open and what holds native memory; bug and hang reports show the same
- Bug reports name each active condition, the line that set it and when it expires, and the last link drop
- bug reports addressed: paradigm-20261020-203400, CureBlindlessBugReport, paradigm-20261023-001124, paradigm-20261021-085438, paradigm-20261022-174021, paradigm-20261023-005038, paradigm-20261022-170426, paradigm-20261021-135647, paradigm-20261022-164244, paradigm-20261022-074654, Hang-20261021-035337, Hang-20261021-065221

## 3.185.17

- Picking a long route no longer freezes the client before the walk starts
- Walk-or-teleport route cards also offer the fewest-traps route when the teleport crosses a trap
- Freeze reports name the route pick, the walk's step build, the map preview and a dialog's close
- bug reports addressed: Hang-20261020-103254, Hang-20261020-104120

## 3.185.14

- Conversation window no longer grows memory on a busy channel
- Closing the Navigation window now frees its memory

## 3.185.13

- Reopening Settings soon after closing it no longer freezes the client for good (the closed window's radio choices fought the new one's); freeze reports now name the tab, save or profile change at fault
- bug reports addressed: paradigm-20261019-095332

## 3.185.12

- Conversation window header shrinks to one row: channel filters become coloured pills labelled like the rows' tags
- Search stretches across the rest of the row; Auto-scroll and Clear All move into a ⋯ menu at its end

## 3.185.11

- An exit's own move text (the skiffs, the refuse pit) stays in the terminal instead of filling the Conversation window as an action
- Following a leader through such an exit keeps the leader's leaving line out too

## 3.185.10

- Data-loss fix: the in-app update no longer deletes the other files in the folder MudPlay runs from (it wiped a Downloads folder); it replaces only MudPlay's own files
- An update puts in only the downloaded release's own files and deletes nothing else; a download holding anything odd stops the update untouched
- A failed update puts back every file it changed from a backup in the temp folder, not beside the install
- A renamed copy (e.g. `MudPlay (1).exe`) now updates under its own name
- Leftovers of older versions are removed at startup by exact name only, each one logged
- Removing toolbar buttons narrows the window to fit the toolbar, but never so far that the terminal screen is cut off

## 3.185.8

- CP plan applies its latest row at or below your level, so training past the plan's last row still spends it
- A MegaMUD member's `@have` answer with a full stop (`Yes: 1.`) is counted, so a party holding its passes buys none
- bug reports addressed: paradigm-20261018-221236, paradigm-20261019-041600

## 3.185.6

- Program-log switch race test no longer fails when its loggers finish before the switch flips

## 3.185.5

- A setting written by name in a hand-edited profile (`"HpThresholdMode": "Absolute"`) now reads, where the automation used to run that whole section on defaults
- A MegaMUD-imported profile's Health, Combat, General, Party and Cash settings now reach the automation and the Settings tabs
- An @-command, toolbar toggle or profile upgrade never resets a section: one it can't read at all is left as stored, with a warning
- A settings section that can't be read is used as its defaults with a Program Log warning, never silently

## 3.185.4

- A door the client sees open stays open to routes for the 5 minutes it can't lock again (less the last minute), whoever opened it, so the way back needs no key; each new sighting starts the 5 minutes again
- The door across it counts too when our own open or bash opened both; a door marked any picklocks/strength stays open for good
- A held door is let go when it's seen shut, the game says it closed or locked, or a move into it is refused, and on a relog, a change of character, realm or game data
- A walk doesn't go to fetch the key of a door it holds open

## 3.185.3

- A door the game data gives only a key for is bashed where your realm has answered it as a door; elsewhere a bash is only tried when nobody in the room could be hit by it and the realm has no PvP; a list of Stock's doors ships with the client and each realm learns the rest, two agreeing answers to overturn the list
- Game Data → Doors tab: see where each such door's kind comes from, set or reset it, or forget what the realm learned
- A keyed door is picked first when you have Picklocks, then bashed where it can be, then keyed
- A door that's only shut is opened before any pick is tried
- Paradigm's `You do not have <key>.` ends the key try at once
- A key the game says you don't have, or that crumbles on its last use, leaves the key ring at once
- On Paradigm, a charge look answered `You do not see <item> here!` takes the item off what is held
- A pick that has no effect isn't tried at that door again this session, and routes go round it
- A key door marked any picklocks shows it on the map
- bug reports addressed: paradigm-20261018-192819

## 3.185.2

- Out-of-range numbers in global.json, a bbs.json or a profile.json load at their setting's limits, with a Program Log warning
- One unreadable value in a profile no longer drops the client onto the default profile; only that setting is left out
- A file with a value left out is first copied beside it (`<file>.unreadable-<time>.bak`), so a save can't lose the original
- A huge terminal size or scrollback in a settings file no longer makes startup allocate tens of gigabytes
- A huge player-cleanup window no longer crashes startup

## 3.185.1

- With Auto-collect logs on, a slow or locked disk no longer freezes the client on a log line: the program log file is written in the background
- A stuck disk drops the oldest waiting lines and the file says how many; a failed write is noted once and retried
- Lines still waiting reach the file before the client exits or a crash report names it

## 3.185.0

- A freeze of 5 seconds or more writes `Hang-<time>.md` to the Desktop, naming the code the client was running, with file and line
- The Hang file adds how long the freeze lasted if the client comes back; the Program Log warns of it too
- The Hang file notes memory use when the freeze began, as it went on, and in the minutes before
- Loading or switching a game-data set counts as a freeze only past 30 seconds
- Bug reports list the freezes seen this session
- Help: new *If the client freezes* section

## 3.184.39

- A failed or stuck chat / transaction log write can no longer freeze the client on a profile swap, Clear chatlog or a line-count change; it is logged instead

## 3.184.38

- `@auto-get <item>` reports one item's Auto-collect and Max to get; `on` / `off` and `max <n>` / `max none` set them for this character
- `@auto-get` starting with `on` / `off` is always the Auto-Get Items toggle; words after it are ignored
- Game Data item and batch editors save only the boxes changed: an untick over a Global or realm tick is off, and an item set back to its installed defaults returns to them
- Moving an item's Use tier and pressing OK saves the shown values at the new tier
- Auto-Light picks lights up off the floor by its own settings, whatever the light's Auto-collect says
- The item record opened from the Roomba Master List now saves
- An open item editor no longer overwrites a change made by another client or `@auto-get` meanwhile
- A game-data override save that fails to reach the disk no longer shows as saved

## 3.184.32

- Lost-recovery walk-back no longer reverses a step the game refused or dropped, and does reverse a flee's steps
- Lost-recovery walk-back starts from the room the failed step landed in, not the room before it
- Lost-recovery walk-back waits for the map to read each room before the next move back, and stops cleanly when the game refuses or never answers one
- Lost-recovery walk-back also leaves out a step lost to a dropped connection or a teleporting step the game never took
- A dark room or "You are blind." right after a reconnect no longer counts the moves sent before the drop as taken, and every one of several lost moves leaves the trail
- Unsure of your room, a move into a room that reads like the one held no longer re-confirms the held room
- A save right after logging back on, before the room shows, keeps the moves to replay
- A character with no saved room starts with no room, not the last character's; one with only a worked-out room saved comes back at it
- Lost, or the map rebuilt, also drops a worked-out room saved for the next relog

## 3.184.21

- Auto-Lair cut off by a dropped connection restarts once you're back, from the room the reconnect shows, as a loop does
- A light buy cut off by a drop hands Auto-Lair to that restart instead of leaving it stopped
- A loop or Auto-Lair run started meanwhile, or a walk you start, takes the place of a restart still owed; a walk the client starts makes it wait

## 3.184.19

- A loop restarted after a reconnect, and the Default task at a login, plan from the room the game shows, not the room before
- Unsure of that room, they ask the game (rm / sys st), and with no answer start from the room the map believes, with a notice
- Stop calls off a restart still waiting on the room

## 3.184.17

- Combat tests run on one manual clock the whole engine reads, with no real-time waits

## 3.184.16

- Commands the client sends are no longer kept in memory for the whole session
- A prompt cut off by a dropped connection is no longer completed by the next connection's first text
- A loop held for a re-invited party member now resumes when the wait runs out, even after that member's @join reminder has stopped
- The Navigation window's Stop now stops what the toolbar's Stop stops: it holds an errand first, and drops a queued run or a paused walk
- Clear all also shows while building an Auto-Lair setup, and clears its lair markers
- View → Reset layout, which had no panels to reset, is gone from the menu
- Settings search no longer offers "Bless 1" to "Bless 15"; a search for bless finds the Spells tab note that points to the Buff Watchdog

## 3.184.9

- Auto-Light: funding, stash-transfer, sell-detour and spell-shop walks buy the Preferred light first when they run dark, as training walks do
- Auto-Light: a trip's light stop checks the whole trip, buys at the closest shop it can reach before the dark, checks the purse first, and skips a shop that didn't sell for a while
- Auto-Light: a bank or stash run whose way back runs dark keeps the light's price, buys at the shop nearest it, then sets off back

## 3.184.7

- Combat: after a teleport, a drag with no follow line or a fear run, "Attack Not Last" and follow Target Priority hold the new room's first attack again
- Combat: a relog or reconnect starts the room's attack order afresh, even in the same room
- Combat: after a death or teleport into an empty room, a monster that walks in waits for the party's opening too

## 3.184.6

- Lost-recovery walk-back stops after 64 reverse moves and gives up as an exhausted one does
- Unsure of your room, a text-exit move (`go path`) still narrows down where you are
- Unsure of your room, a refused, blocked, rate-limited or unanswered move is no longer counted when the room shows again
- Unsure of your room, moves typed together are each matched to their own room display
- Unsure of your room, a move into a dark room (or made blind) still counts, and so does a Lost room display that fits no room exactly
- A walk's forward re-locate reads every step's landing in order; a room it, the walk-back or an unsure re-match settles on is never saved as your known room, and a relog lands back on it

## 3.184.0

- Auto-Light: the room-light spell is read by its cast code again, so the Add-buff dialog offers "Only when the room is dark" (re-tick it on a slot the old bug cleared) and the spell counts toward lighting a route
- Auto-Light: the room-light spell goes first, one room before a dark room; a light item covers only what a buff leaves short, and illuminate's light ball is lit instead of a carried light
- Auto-Light: a spell found not enough isn't recast for rooms as dark until the dark stretch ends
- Auto-Light: "Only use my room-light spell" lights only the spell (and a light ball it made) and buys nothing
- Auto-Light: walks, training walks and loops that cross dark rooms with no light first make a trip to buy the Preferred light
- Auto-Light: a loop's dwindling light is restocked on a light trip off the loop
- Auto-Light: bank and training trips stock up at a light shop within 25 steps of the way back
- Auto-Light: a light lying on the floor is picked up, up to the Carry-hours shortfall, unless its item rules say otherwise

## 3.183.41

- Combat: Attack Order "Attack Not Last" attacks again when the party walks into each room behind you
- Combat: "Attack Not Last" and follow Target Priority never cost a round; unanswered, they attack before the round fires
- Combat: a party member seen fighting releases those holds, and the followed player's hits set the target
- bug reports addressed: paradigm-20261017-050150

## 3.183.39

- Your own death is read from `You have been killed!`: the death sound, the death-floor refinement (now only ever lowered) and the round reset now run
- A party member's death is read from `<Name> is dead.`; the `has been slain by` and `has died` lines were never sent by the game
- A party member's death sends one `par`: dropped from the roster when no longer listed, uninvited by the leader when listed Invited (never without a seen death line, nor after a re-invite)
- After a party-splitting teleport, a member is sent 3 `@join` nags before the wait for them can end
- The `@join` nag is no longer stopped by the game's echo of the invite it follows

## 3.183.34

- Combat: a guarded monster's death no longer leaves a guard retry aimed at its corpse; the room is re-read after a kill in a guard fight and the retry waits for it (in a dark room it retries at once)
- Combat: a monster that walks in just as a kill pays you exp is no longer attacked off the stale room list; the room is re-read first

## 3.183.32

- A renamed room not yet shown, redisplaying mid-step, no longer loses the map's place or (with a move echo) names the room ahead
- With no move echo, two look-alike house rooms no longer lend the room ahead the name of the one beyond
- A gang-house room renamed to a name the game data has elsewhere is re-learned
- A look into a named room next door no longer names the house room ahead

## 3.183.28

- Game Data → Open Browser… shows its real shortcut (F3 by default) instead of Ctrl+G
- Stale on-screen text and tooltips corrected to match what the client does
- Message editor's Use tier box removed (message edits always stay with the game-data set)
- Auto-Lair's idle penalty setting removed (it had no effect)
- Monster records show HP regen every 30 seconds, not 90

## 3.183.23

- Backscroll and How did I Die? draw a vector terminal font smooth (antialiased), like the live terminal

## 3.183.22

- Character Info: a carried container's chest icon is drawn as a link, not a plain grey button
- Navigation: Save, Accept and Go buttons that were meant to stand out now show in the accent colour
- Field labels in Settings General and Events and on the Roomba tab now use the dimmed label style

## 3.183.19

- Sync Timers: the first telepathed player's answer waits while your next telepath request is still unconfirmed
- Sync Timers: a pick you apply no longer reads "changed since you asked"
- Sync Timers: what you held when you asked is taken as you press Enter, not when the game echoes it
- Sync Timers: a request typed into the open window before Request Timers is now collected there
- Sync Timers: an expired timer of yours counts as none, so a reply for it merges in
- Help: a request typed at a non-game prompt opens no window where the board shows nothing back

## 3.183.13

- A line whose condition was left out by who can cast it here is logged at Info, naming both sides
- Bug report shows the who-casts index's load, why the room list isn't whole, and the last narrowed line
- A failed who-casts index build is logged as a warning and shown in the bug report
- Bug report shows the broadcast channel's answer and refusal counts this minute, without names
- A negated cast's log line counts the records sharing the spell's name instead of listing them

## 3.183.9

- Paradigm's scorpion paralysis (#5110) now holds and stops attacks, like the other paralysis, instead of confusing
- Yellow fungus's paralysis now holds and stops attacks instead of confusing, on both realms

## 3.183.7

- A realm whose name can't be a folder gets no realm-tier game-data overrides instead of sharing the holding folder
- A profile whose game data set's name can't be used says so on the terminal, not only in the log
- A loop or Auto-Lair folder name that can't be a folder is refused as you type, and the holding folder stays out of the tree
- A renamed loop is saved under its new name before the old one goes, so a failed save loses nothing

## 3.183.3

- `@do` and `@party` relays send plain text: a character outside ASCII goes out as `?` or its plain spelling, as in every reply
- `@divert` forwards telepaths as plain text too
- The `@do` and relay-back `suicide` refusal reads the word as sent: a non-ASCII letter beside it no longer hides it

## 3.183.0

- Help → Visual Guides: step-by-step guides to loops, Auto-Lair, walking, loop settings, MegaMUD imports, macros, aliases, triggers, events, Monster Intel, the Workshop, Item Finder, the Game Data Browser, player permissions, buffs, gear and combat profiles, Settings and bug reports
- Each guide ticks its steps as you really do them, keeps your place, and can be restarted
- The first-time setup tour is one of them and still opens on its own on a new install

## 3.182.0

- Recovering a friend's corpse with `recover corpse <name> <password>` records every item and coin taken from it
- Death Recovery lists those corpses; Corpse handoff gives everything back to the name you type, paced, and keeps what was refused or unanswered
- The recover password is never saved or logged, and is masked in the Commands-sent capture, Up-arrow recall and bug reports
- Recovering a friend's corpse no longer marks your own open pile recovered

## 3.181.32

- Shared condition lines read who can cast a spell from the item, textblock and room tables, not just the spell's cut-off caster list
- Spells cast by an item, a textblock or an exit that the caster list missed are never ruled out (Stock's blazing comet, Paradigm's clean room)
- A spell that lands when another spell with a duration runs out is never ruled out by who is in the room

## 3.181.29

- A buff a party member negates is no longer cast on them; their Buff Watchdog box shows red until re-ticked
- Only a negate line about a cast you sent counts, matched by spell name and member; a resisted cast is not a negate
- A resisted attack spell counts toward its cast cap and as a miss, like a negated one
- A buff a party member negated or resisted is no longer counted as a miss of yours

## 3.181.26

- A message record switched off in Game Data still keeps its line from latching another spell's shorter text
- A cast line naming a caster the room didn't list stops conditions being ruled out by who is listed
- A player's hostile spell is ruled out unless a player outside the party is in the room on a PvP realm
- Help lists every rule for a line several records fit

## 3.181.23

- Start-up clean-up of saved rankings no longer waits on a ranking file that won't open
- A ranked tour on the map is cleared when its ranking is dropped on a game-data reload
- Saved rankings ignore a game-data set folder that is a symbolic link

## 3.181.20

- Learned arrival rooms: a file another program holds is retried, not set aside as damaged
- Two clients writing learned room names or arrival rooms at once take turns, so neither loses the other's
- A temporary file left by a write that never finished is removed when the realm or set loads
- A renamed realm keeps its learned room names, saved or not, with or without a names file yet
- A room name learned on a walk reaches the trainer, bank and item-giver lists once the walk goes quiet

## 3.181.15

- A telepath the game refused on every try, or whose letters fit two players, is let go at once
- A later telepath to that player no longer makes them the one a timer request asked

## 3.181.13

- Loading another character drops a loop held for a reconnect or loaded to start, with a notice
- Stopping a pyramid climb or asylum maze solve stops the door it was bashing
- A destination queued in the Navigation window is dropped when the game data changes
- A Roomba sweep cut short says it stopped, and why, not "complete"; an event's Then counts it as not done
- Roomba's Resume refuses an unfinished queue saved on other game data
- A boss room picked after a game data change is not walked to
- Route cards closed by a game data change say the walk was not started
- A party's gate-item count asks nothing more once the game data changes
- Help: switching game data forgets party hand-overs too
- A second Stop or Reset States ends a party training trip waiting on the leader's own train
- One failing held start no longer keeps a game data change from stopping the rest

## 3.181.2

- Deaths remember the game data they were recorded on, shown in a new Game data column
- Recover Now, Auto-Recover and the map's skull skip a pile recorded on another game data; older deaths, and those of a game data no longer installed, count as the active one's
- A hang-up death keeps the game data the link dropped on
- @death names the game data of a death recorded on another one

## 3.181.1

- Settings search highlights matching tabs like Help's search, and no longer hides the rest
- It searches what each tab shows, tooltips included, with a match count under the tab list
- The open tab highlights its matching settings and scrolls to the first
- The search stays while you move between tabs

## 3.181.0

- Quest steps: a command in backticks, single quotes or two-word-plus double quotes is clickable; the shipped guides all use backticks
- Drafted quest checklists read like the shipped guides: what a step needs comes first, "(gleaming shard required)", each tier ends with its own reward hand-in, and the next opens with "-Complete <tier> first-"
- Drafts add a line to fetch each item a step needs: the quest's own give, a sure drop, the NPC or room that gives it, other drops or a chest, and a fetch for what that NPC wants in turn; a drop off a monster the quest already kills is noted on that kill
- A give drawn from a room's roll table names the command that draws it (`mine vein`), never the roll number, and drafts mark it "(on a roll)" after any surer source
- A quest tier reads complete after its reward hand-in (Evil 3/4/12/14, Good 6/8/17/19, Neutral 7/8/11/13), the line its draft ends on
- A quest keeps the class lock of the lines that start it, though its hand-in names no class (Conquest 1 and 2, Tarl, Luca Prodigio)
- bug reports addressed: paradigm-20261011-230844

## 3.180.46

- Monster Intel's Hits You % counts your dodge, shown to the tenth below 10%
- Your Matchup's Melee line uses your class's to-hit floor (1% for Silk on Paradigm) and matches the list
- Applied debuffs move the list's Hits You % and rounds to kill, not just Your Matchup
- Your Matchup lists each of a monster's physical attacks under the Melee line
- Your hit % on a monster counts its dodge too, in Monster Intel, the Workshop Calculators and the Item Finder; the Calculators' monster attack rows use your class floor
- Bug reports carry the AC, dodge and class floor the hit chances are worked from
- Loop simulator rolls swings both ways at the same chances, so dodge counts there too (area rankings saved before are dropped)
- bug reports addressed: paradigm-20261014-121847

## 3.180.43

- A follower still held (knocked down) when it follows the leader again says `@held` and re-sends its `@wait`, so the party can cure it instead of waiting it out; the same for blind, confused, diseased and poisoned
- bug reports addressed: paradigm-20261014-214037

## 3.180.42

- Logon steps run without a saved username or password: that step is left for you to type, the menu steps after it still go
- The active combat profile's weapons follow the Default gear set when the Workshop changes it
- A run that finds no way out (knocked flat) fights back instead of standing there; a refused move no longer re-opens the backstab
- Attack last: no third attack when another member's re-fire crosses ours
- Players Seen counts a player beside you before any `who`
- Party window shows mana for a MegaMUD member whose health reply carries status text
- Route items: party members' `@have` answers are counted (MudPlay and MegaMUD), the climbing harness isn't asked about for a rope-and-grapple route, and a rope fetched for a member isn't auto-dropped
- Bank and sell trips keep the loop's own no-attack and lair-only rooms on the way out and back
- After a bank trip the loop's step counter keeps the numbers it had
- Loop room-command delays are set in minutes and seconds and run in real time from the command, fights included
- A typed `rest` rests again after its pre-rest gear, instead of standing up and going back to Default
- Window snapping waits for the drag to end and never pins a window behind the taskbar
- Settings no longer changes the terminal font on open, or swaps a font it doesn't list for the default
- Adding a toolbar button widens the window to show it
- bug reports addressed: paradigm-20261012-134537, paradigm-20261012-134718, paradigm-20261013-092344, paradigm-20261013-153710, paradigm-20261013-173152, paradigm-20261015-085123, paradigm-20261015-095304, paradigm-20261016-031735, paradigm-20261015-160835, paradigm-20261014-180148, paradigm-20261015-202943

## 3.180.27

- Importing game data with Profile Management open no longer looks frozen: the import closes that window first
- Profile Management: **Add** on the unnamed default profile makes it the new character (anything set up on it is kept) and closes the window; on a named character Add only adds
- First-time setup tour: the character step ends with that character loaded, so a new player isn't left on the unnamed default profile
- Closing the client again while its close questions are up no longer stacks a second copy of them
- bug reports addressed: paradigm-20261013-173505

## 3.180.24

- Auto-Hide hides only once you have stood still for three seconds with nothing walking you; a walk or loop no longer sends `hid` in every room it passes through, nor with a monster that could attack in the room

## 3.180.23

- New characters and the default profile start with the starter GOTOs for their game data again
- Navigation Management: **Restore defaults** on the Go To tab adds the starter GOTOs a character doesn't have, and on the Loops tab puts back the packaged loops the game data no longer has; your own are left as they are
- **Save** on an unnamed profile asks for a name and saves it as a character; the default profile can no longer be changed from the client
- Closing the client, or loading another profile, with an unnamed profile you set something up on asks first: name it, discard it, or stay
- Updating puts an existing default profile back to the installed defaults, once; if that launch starts on the unnamed profile, what it held is loaded there to be named

## 3.180.20

- Each client uses much less memory when many fonts are installed: the installed fonts are no longer all opened at every launch (about 200 MB less on a machine with 687 font families); the font pickers offer the same fonts
- Program log and bug report say where the font lists came from

## 3.180.19

- Greeting an NPC no longer starts a fight: a reply worded like a swing ("The old man looks at you curiously, …") is not taken for an attack
- bug reports addressed: paradigm-20261012-132421

## 3.180.18

- A loop waiting at a lair's doorstep to debuff no longer stands there while a monster it won't fight in that room swings at you: it enters the lair on a free cast and fights it there
- Held at the doorstep for the debuff's mana, the loop fights a monster in the room, whatever its attack settings for that room
- bug reports addressed: paradigm-20261012-080902

## 3.180.17

- A walk whose route was still being worked out when the game data changed is not started on the old data's room; the terminal says why
- A game data change also drops what was only held to start later: the run a PvP fight stopped to put back, a leader's party training trip between two trainers, and the default task waiting for the party to rebuild
- Loading another profile that changes the game data on the way says the profile was closed or loaded, and that the game data changed with it
- After a switch to another game data set, route items still wanted and the party's counts and hand-overs for them are forgotten: nothing is picked up or handed round by an old item number
- Edit Loop's two error lines wrap instead of running off the window

## 3.180.12

- Opening the map on a room (a Game Data double-click, a room link, a search pick, a favourite) while walking stays on that room; it flashed there and went back to your own area
- bug reports addressed: paradigm-20261011-191624

## 3.180.11

- A room spell's own line no longer sets another spell's condition: the Underwater Passage's "You are freezing cold!" was read as confusion and held navigation
- "You are poisoned for N damage!" is read as damage, not as being poisoned
- A line several spells share is read by which of them the room or a monster present can cast, while the room's occupants are fully known; a hold, blindness or attack-stop is never ruled out
- Negated and resisted cast lines are recognised and tied to their spell; no condition is read off them
- bug reports addressed: paradigm-20261011-165726

## 3.180.10

- Remote commands are read on the broadcast channel when "Disallow @commands from broadcast" is unticked, under each player's permissions, and answered there: once a minute per player, four players a minute
- A relay-back (`&@command`) heard on broadcast is sent back on broadcast
- Sync Timers, one player asked by telepath: their timer is merged in when you hold none and synced when it differs
- Sync Timers on gang, say or broadcast: replies are gathered for 10 seconds and judged together; merged in only if all agree, listed for you to pick otherwise
- A timer of yours that changed after you asked is never replaced by a sync answer; the boss is listed instead
- Only a `@timer sync`, `@roomba sync` or `@loop send yes` you sent yourself counts as your request; one your client sent for another player's remote command merges nothing
- Picking the active game-data set again keeps its saved Simulator rankings; one is dropped when its tables changed, or at the next load when it has no record of them
- Saved Simulator rankings older than 180 days are deleted at each start, for every character

## 3.180.6

- A learned room name is kept per realm and put back on the map each session; `Rooms.json` is no longer written
- A room the game data leaves unnamed takes a new name when the board prints one as you walk in, and asks once whether to save it in place of the old
- A learned name shows in the trainer, bank, quest, item and spell lists
- Saving a learned name says in the terminal when it could not be kept, and why

## 3.180.4

- Switching to another game data set, or reading the active one in again (an import, Manage Sets, or picking it again), stops a loop, Auto-Lair or walk in progress and anything held to restart one
- The Auto-Lair setup editor and the .mp import review won't save, verify or take a room until the game data they were opened on is active again; their add-room list, and Edit Loop's, lists no rooms meanwhile
- Lair marks on the map are dropped, with a notice, when the game data changes to another set, and a set of marks is never mixed across sets
- `@loop last` won't run a loop last run on other game data

## 3.180.2

- Yells from other players are read as chat and show in the Conversation window; before, only your own yell was
- A yell heard from the next room shows as from Someone with where it came from, e.g. Someone (from the north), and the talk log keeps that

## 3.180.1

- A BBS renamed by capitals only keeps its characters' saved Simulator rankings

## 3.180.0

- Simulator: area rankings are kept between sessions, one file for each character on each game data, read back when that character and game data are next on show
- A saved ranking is dropped, not listed, when the game data's tables, the monster seed or the Simulator itself has changed since, or after 180 days; it is stamped with the data this client loaded, not the files as they are now
- A kept ranking says what has changed since (stats or gear, spells, settings, game-data edits, reach, your loops), or that the character hasn't been read on this connection, and is shown muted
- The mark follows the character while the ranking is on show: set and cleared at each `stat`, inventory, level change and save
- A renamed or moved character keeps its saved rankings; a deleted one's are deleted; a copy of a character or of a set's edits gets none
- Bug report: where the listed ranking came from, its age, what it is marked for, and whether the character has been read

## 3.179.13

- An emote package can no longer write an image outside the folder it is unpacked into; two images with one file name keep the first
- The holding folder for refused names is no longer listed as a game-data set, BBS or profile
- A profile pointing at a game-data set name that can't be a folder gets no set and the log says why; a realm name that can't be a folder gets no realm data folder
- A navigation sub-folder name can't lead outside the Loops folder
- An update download's name is kept to one file name in the update's work folder

## 3.179.12

- A BBS, realm, profile or game-data set name that can't be a folder's name is refused wherever a path is made from it; a name like `..` could delete a BBS with its characters, or the whole data folder
- The naming boxes refuse the same names and say why as you type; the Settings BBS Name box is checked too
- Profiles, realms and BBSes already under such a name still load and can be renamed

## 3.179.11

- Game data imported again over the active set: monster spawns, item sources, room floor items, quest flags and the spell-ailment and cure lists now rebuild from the new data, not only after a set switch or a restart
- Loading a game-data set reads each table file once; Rooms was read twice
- A lookup caught mid-switch can no longer be answered from the other set's table, and nothing worked out mid-switch from the last set's textblocks, rooms or shop stock is kept for the new set

## 3.179.9

- Switching game-data sets: the indexes built from each set (monster drops and spawns, room hazards, quest steps and others) build several times faster and allocate a fraction of the memory; the first item window and first room hover after a load no longer pause to read the Rooms table back
- Program log shows how long the per-set indexes took on each set load

## 3.179.8

- `@loop send` now works by telepath only; asked or confirmed on another channel it says so and sends nothing
- `@roomba sync` now works by telepath or gangpath only, no longer by say
- `@timer sync` also works on the broadcast channel (`br`), as a fourth choice in Sync Timers; timers heard there are always a pick, never adopted on arrival
- Settings → Talk: new "Disallow @commands from broadcast", ticked by default; untick it on both clients to sync timers there
- Sync Timers reads answers only on the channel you asked on (after a say, telepathed answers too)
- On the broadcast channel the client answers each player once a minute and four players a minute in all

## 3.179.4

- The room map holds its exits in a compact form: about 37 MB less memory with a Paradigm set loaded (16 MB on Stock)
- Finding a route and laying out the map allocate half the memory they did

## 3.179.3

- Simulator: an area ranking belongs to the game data and character it was made on; a switch lists that pairing's own ranking or none, and switching back lists the first again
- Nothing ranked on one game data can be picked, drawn on the map or saved as a loop under another; a game-data switch also clears the estimator's sketch
- Rankings are kept while the client runs (the last eight), through closing the Navigation window and a rename of the character; a set imported again, deleted, re-picked or changed in Manage Sets loses the ones made on it
- A ranking listed again says when it was made and at what level, and is marked once the character has levelled since
- A loop being built is dropped, with a notice, when the game data changes to another set; the Edit Loop window won't save or take a room until its own game data is active again
- Bug report: the Simulator section names the game data and character its results are for

## 3.179.0

- New remote commands `@events` (lists your Events by number, each on or off) and `@event <name or number> [on|off]` (one event's state and schedule, or switches it); both need Alter settings
- Answers give an event's name, state, schedule and kind only, never what it sends or the loop, room or boss it uses
- The Events tab shows an `off` badge on a disabled event; the tab and an open event editor follow a remote switch at once

## 3.178.1

- A game-data set whose empty text blocks link round in a circle no longer freezes the client as it loads; the program log names the blocks

## 3.178.0

- The client learns where a room's dead arrive from a death it sees, keeps it with the game-data set for every client on it, and shows it in the bug report
- One death stands for its land (the rooms walked to from it on its map); a room's own reading wins
- Two readings of one room: neither is used until one is seen again, and a reading in use gives way to another seen as often
- Hang-up death check: back in a learned room counts as where the dead arrive, never as "the wrong room"; with no lives count it also needs HP read at the first prompt
- Stock: two deaths the standard list doesn't allow mark the board as having edited rooms; the list then only says yes there
- Paradigm: map 1's dungeon rooms (1/2171 to 1/2188) send their dead to Newhaven's healer; Albion takes in rooms only a same-map room command reaches

## 3.177.5

- `@loop send`: a loop you already hold as a numbered copy (`<name> 2`, `<name> 3`) is rejected too, and the notice names which one it matches
- `@loop send`: the offer carries the loop's code; the loop that arrives is checked against it and not saved when it doesn't match
- `@loop send`: the asking client tells the sender whether the loop was saved (and under which name), already held, or has to be sent again

## 3.177.2

- Simulator area ranking: **Save as loop** turns a ranked area's tour into a saved loop you can run, with how it was tested in the loop's notes
- A picked ranking now shows its route (the first 20 rooms in order, and how many more) and what it was tested at (level, runs × hours, walk pace, start room)
- A tour that is already one of your saved loops is not saved again; a name that is taken gets a number

## 3.177.0

- Imported game data is held in a compact form instead of parsed JSON: about 25 MB less memory through a Paradigm session (14 MB on Stock), and 80 MB less in the first minutes after a set loads
- Loading a set's tables allocates a third of the memory it did
- Program log shows what each game-data table holds when a set loads

## 3.176.10

- Stock: a follower an exit left behind is still on the leader's list, and is now brought back with a `join`, not an invite it never sees
- Stock leader: tells that member to `@join` when it reaches them, and invites only if they aren't following 5 s later
- Stock follower: joins the leader it asked back by itself on `found you` or on seeing them; on `You must be invited first!` it waits for the invite
- Stock: Auto-Lair's promised invite on its next pass is now kept
- Stock: a party of six no longer answers its own left-behind member `my party is full`
- Stock: a loop's invite wait that runs out no longer uninvites a member who was following before
- Stock: after a follow is given up, a `par` of `[Invited]` rows no longer makes the follower a party leader
- Paradigm unchanged

## 3.176.3

- A loop's Only attack in lair rooms and Wait to enter lairs settings are now each character's own; a loop a character hasn't set them for runs with what the loop file holds
- Ticking either no longer rewrites the shared loop file
- `@loop send`: a loop whose name you already have is rejected when it is the same loop, and saved as `<name> 2` when it differs; your own loop and its settings are never changed

## 3.176.1

- Switching game data sets is quicker: the room map's doors, teleports, boats and lookups build about three times faster, with far less memory churned
- Program log: the room map's load line says how long the build took

## 3.176.0

- New Cash + Items setting, off by default: Fund party members' tolls / rides if short
- Changed from 3.172.0, which paid tolls for members unasked: with the setting off, a short or silent member closes tolls, NPC rides and sailings to the party for the trip
- On: the leader keeps the larger of its own crossings (this one and those further on the route) and Minimum cash to keep on hand; only coin above that is handed over
- No exact change: the smallest larger amount your coins make is handed over, with no other limit; the terminal says how much over
- Paid NPC transports and sailings are checked and funded like tolls
- A bank stop already being made (training trip, item purchase, a stash room set as the Bank) also draws what the party is short of the tolls ahead
- A hidden member can't be given coin and counts as not funded; coin give refusals are read on every realm

## 3.175.17

- Loops and Auto-Lair setups saved, edited, renamed, moved or deleted in one running client now appear in the others within a few seconds, without a restart
- A loop already running, paused or staged keeps going from the copy it started with
- A loop is now written before its old copy is removed, so a client reading at that moment never sees it missing
- bug reports addressed: paradigm-20261010-225215, paradigm-20261010-225246

## 3.175.15

- Remote commands: a sender without the permission gets only the Failure message; `@suicide`'s lives rule and `@do suicide` answer only a sender who holds it
- Every refusal (bad or missing word, can't be done, state not read yet, mortally wounded) follows the Warn setting; answers another client waits on are still sent
- A `&@` relay asked for on say goes by telepath while sneaking
- `@loop` and `@goto` say they started only when they did, and why not otherwise
- `@lair` on a running Auto-Lair keeps the run: `already running` for the same lairs, `updated` for others
- `@deposit-all` in a room surely not a bank answers `not in a bank - nothing deposited` and sends nothing
- `@kill` naming a player you won't fight (PvP off, your party, another fight) attacks nothing and says why
- A follower waits longer on a leader's `@comeback` answer only when it says the leader is coming
- Replies are plain ASCII: a hyphen where a long dash was
- Reply wording: `can't be hidden`, bare `@profile` without doubled braces, `My party is full: …`
- A trailing `!` on any command (`@stop!`) is ignored on every path
- `@help` texts and Talk tab tooltips corrected

## 3.175.2

- A room title or prayer line shown mid-fight is no longer read as a miss (Wire Inspector's Classified tags; a monster's attack under a `break` hold); only dark cyan is one
- Classified: your room spell's damage line is tagged `You Hit`, not `Monster Hit (you)`
- bug reports addressed: paradigm-20261010-215619

## 3.175.0

- Bug report: your login name, login password and suicide password are masked everywhere in it, and in a crash report
- Bug report: the `*` the game echoes for a suicide password is masked too, so its length isn't shown
- Bug report: racist and other offensive words on chat lines are masked, in the report only
- Bug report: a list of every command sent, held or dropped, with who sent it (typed, an alias, a window, the Local API, an engine, a macro / trigger / event, a route step)
- Bug report: Holds and waits near the top: the send gate, each movement gate with who raised it and since when, time in state for every engine, what each is waiting on
- Bug report: the whole program log with millisecond times; warnings and errors kept apart so routine lines can't push them out; 3,000 lines of scrollback
- Bug report: the build, when the client started, your system, the connection, open windows, pending work, triggers / aliases / macros, remote-command permissions, death history
- Bug report: state first, settings after, histories last and oldest first; under 1 MB without the wire sections
- The wire sections follow the Wire Inspector's tick boxes and show when each read arrived
- The last 3 to 6 minutes of the program log are always on disk, for a hang or a forced kill (Logs folder, `…-recent-a.log` / `-b.log`)
- Program log: a startup block, a status line every 3 minutes, and how a walk ended even with the Navigation window closed
- `@suicide` sends the stored password only when the game asks for it
- A custom statline counts as the game prompt, for `@suicide` and for the list of commands sent
- Local API: `/log`, `/scrollback` and `/events` mask the same account details; `/scrollback` sends only rows from inside the game
- Chat masking follows a chat line onto its next row only where the terminal wrapped it; game text is never changed
- The last-minutes log never holds the client on a stalled disk, and says what it dropped

## 3.174.6

- Hang-up death check reads the room you come back in: where that room's dead arrive agrees with a death; back where you left rules one out, and so does any other room on unmodified Stock data and the zones Paradigm shares with Stock
- Lives not read before the hang-up: back stripped where the dead arrive is now recorded as a death; owning nothing a death takes, the room alone is enough
- Paradigm: back in the Burial Vault (14/1077) after hanging up in Albion (any room you can walk to from it without a boat) counts as where the dead arrive
- The death record and notice name the room you came back in
- A hang-up while dropped in an arena room is recorded as an arena death (nothing lost, no pile), on any realm, with or without a lives count from before
- Sysop god lives asks no life back after an arena death, on either realm
- Bug report shows where the stored list's dead arrive, how far that is trusted, and the room come back in

## 3.174.3

- Used on also lists the rooms where a command needs the item held to work an exit (lever, rubbed orb, titanium fork), naming the exit it opens

## 3.174.2

- No fight is opened from a room you are stepping out of (a swing at you, a hit line, a room re-run); the attack used to land in the next room
- A lair entered that way opens with its debuff, then the room attack
- A step with no landing or refusal within 3 s counts as not taken: the attacker is fought back where you stand
- Bug report shows an engage held for a move in flight
- bug reports addressed: paradigm-20261010-231540

## 3.174.1

- Item records show a Used on section listing every exit that names the item as the one needed to pass (a key on a locked door, an item to carry, a ticket): room, map/room and direction, one line per exit

## 3.174.0

- Timers of the buffs on you stop while you are out of the game (dropped link, relog, the board's menu) and run on with the time they had left
- None of yours is recast for time spent away; a buff on a party member keeps its real end, as before
- A whole-party buff stands still on you only: in a party it is recast when it would have run out had you not left
- Your own buffs' time left is saved with the character and put back after MudPlay is closed
- A client killed while in the game saves none, and buffs afresh
- Changing profile with a character in the game tosses its buff timers
- A buff's wear-off line is read after a reconnect or a restart; a hang-up death found late drops the buffs carried over
- Bug report says whether the timers are running or standing still, and what a load put back

## 3.173.0

- Loops: a third way to wait before a lair, Wait for priority buff spells: every due Priority buff is cast first, other buffs held
- Held buffs are let through once the debuff has gone out in the lair, two rounds into its fight at the latest, and held again at the next lair's door
- A buff held at one lair with no cast since gets one cast at the next door first
- Every lair wait also holds while mana is under what the debuff needs: its Min mana per cast, never less than the spell's cost, the higher of the two debuffs' (nav chip: Waiting for Mana to Debuff); mana-regen buffs still go out
- A fight at the doorstep holds no buff
- At a lair's door a buff you can't pay for is passed over for the next due one
- A lair wait ends at once when the loop is stopped or paused, or Auto-Combat or the master switch goes off
- Entire Loop Settings offers the lair wait while a loop walks to its first room
- Program log and bug report say what a lair wait is for, what it holds back and why it ended

## 3.172.0

- Leading a party at a toll: every member's purse is asked (`@wealth`) before stepping through; no answer counts as can't pay
- Members who are short are handed exactly what they lack when you can spare it and your coins make the amount; the step waits for the game to confirm it
- Otherwise the route goes round the toll, or the walk or loop ends naming the toll and who can't pay
- A member paid for at a toll that still turned them away is not paid for twice there

## 3.171.0

- Hazard buff (desert waterskin) tracked: drinks again only shortly before it runs out
- Auto-Sneak on: from 60 s before, with a hazard room here or within 5 steps, the drink waits for a room with no NPCs, then re-sneaks before stepping on
- Auto-Sneak off, or the last 15 s: it drinks where you stand; a sneak spent that way counts as lost there
- Kept up while you stand in a hazard room by hand too, with Auto-All on
- The drink takes the round's in-between cast; a refused one is retried next round or set aside
- The step into a hazard room waits for the drink's answer
- A dropped link pauses its clock; death, a buff-stripping room or room command, and a token end it
- Paradigm: the desert's thirst line is read, and counts the buff as off
- Bug report shows the tracked hazard buff

## 3.170.0

- A `break` you type holds Auto-Combat's attack until you attack, the monster dies or leaves, or you leave the room
- A party member's `@do break` or `@party break` holds it the same way; an attack they relay lifts it
- The hold ends when any monster of that name dies or leaves
- A round with no attack from it makes the client look at the room: gone ends the hold, still listed keeps it; in the dark the silence alone ends it
- A neutral you hit and then broke from isn't fought again until you attack it again
- A flee still runs under the hold; a loop or walk waits
- Typed `backstab`, `punch`, `kick` and `jumpkick` count as taking the round yourself; a text exit such as `jump pool` doesn't
- Room-spell kills are counted against every monster the room listed, neutrals included
- Only the room spell's own damage line counts as the spell landing
- Stock: a room spell is left running through the `*Combat Off*` after its kill
- Temp-death response goes out once for a room spell's kills, mixed rooms included

## 3.169.1

- Help: remote @-commands rewritten as a full reference (forms, matching, replies, situations)

## 3.169.0

- A carried item that negates a room's spell is worn for you (phoenix feather, else magma amulet, against magma heat)
- On when you come next to such a room, on inside it, off one room clear; kept on when the route's next step is next to one again
- Sneaking past things (Auto-Sneak on, Auto-Combat off), it goes on in a room with no NPC
- Giving the slot back never breaks a sneak that is being kept
- A teleport, a drag or a typed step still gets the wear before or on arrival; a held step waits three seconds at most
- The piece the game took off for it, or the current set's, goes back on
- A wear the game refuses or never answers is set aside and tried again later, not every room
- Wear and remove lines of hyphenated item names are read
- Routes no longer count a negating item you carry but won't have on
- Settings → Periodic Damage Room Spells: a tick box for it, on by default
- Off with the master switch
- Bug report lists what was put on this way and what was set aside
- Periodic Damage Room Spells: Paradigm's desert rows show desert damage, 5–20, cast without the waterskin buff
- Periodic Damage Room Spells: chaos storm and the drowning spells show their set damage, no "more with level"

## 3.168.1

- An arena death is recorded with nothing lost: no deathpile, no recovery, no re-wear

## 3.168.0

- A follower left behind sends `@comeback`: a follow that failed at an exit, the leader seen leaving without it, or (Stock) its own `par` showing the leader `[Invited]`
- No `@comeback` after an uninvite, a typed `leave`, a move of your own, a death or a teleport split
- One request per split; it waits out Auto-All off or a party train trip, then goes out
- The leader asked back is rejoined on its invite, whatever Join party if invited says
- A party follower never flees: low HP or mana, Hit and Run, a failed backstab, PvP, a Flee monster
- `[Invited]` rows in `par` no longer make a follower's client think it leads
- Leader: followers left behind together are fetched one after the other
- At an exit that turns a member away: a loop refuses, Auto-Lair invites on its next pass, a walk-to goes back once then ends; a Stock follower whose leader refuses or never comes stops following
- Party train: nothing stops the trip, members hold their request, and the leader fetches everyone it left when the training is done (not after a trip you ended yourself)

## 3.167.21

- After a death, walks and loops avoid tolls, fares and sailings until the inventory is re-read; an arena death takes nothing
- A toll or fare the game refuses isn't sent twice; it reopens once you carry the price
- A walk with no way round an unpayable toll says so on the terminal
- A loop over an unpayable toll isn't started, and stops if refused mid-lap (it could crash the client)
- A sailing you can't pay for isn't walked to
- The purse re-read after a refusal or a death stays owed until it goes out
- Program log and bug report show the purse a toll was judged on
- bug reports addressed: paradigm-20261010-145529

## 3.167.17

- An item whose use, eat or drink casts a spell ends the sneak; the next move re-sneaks
- Sneak-ending commands and a sent direction drop a hide too

## 3.167.15

- A new attack's `*Combat Off*` is no longer read as a kill (an attack sent at the survivor of a room spell)
- The survivor stays the target, the room isn't taken for cleared and the loop doesn't walk on
- A buff cast right after that attack is followed by the attack again at once
- A typed `break` just after a kill isn't counted as another
- No lair-timer kill, kill count or kill sound for a kill that didn't happen
- A room read again after a room spell's kills is never emptied by them
- A room spell's kills count one each as they happen (session kills, lair timer, drop re-look, summon re-scan)
- A command's `*Combat Off*` is recognised with a prompt or other lines between it and the echo
- Program log notes a `*Combat Off*` that answers a command
- bug reports addressed: paradigm-20261010-145330, paradigm-20261010-215619

## 3.167.12

- Roomba adds a room's hidden copies to its visible ones
- A hidden count is the highest any one search showed
- Item-location log written once per room
- Sort takes visible copies first, hidden ones after a search
- A stack smaller than recorded is re-read and what's there picked up
- Copies taken from a stack that ran out are still delivered
- A hidden stack the search missed is reported as not found
- Final lap rewrites each room's item-location entry
- A room changed after the sort is logged once
- After "You cannot carry that much!" the room's other pickups wait for the pack read
- Roomba's program log is one line per room
- Bug report shows Roomba's floor counts

## 3.167.7

- A room wiped clean by a room spell no longer holds the walker 1–2 s as a fight walked out on
- A prompt that just matched is no longer reported as one the statline can't read
- Run-out buff timers of members who left the party are dropped
- Engaged combat profile logged in full when it changes, always at Info; a short line on repeats
- A spell that lands no longer counts as a missed weapon swing in Monster Intel's observations
- Monster Intel's saved weapon swing counts are cleared once per character: older versions counted spell casts as misses
- Lair timer log lines print local time
- Paradigm: the farm fields' haze line is no longer logged as unrecognized
- bug reports addressed: paradigm-20261010-145330

## 3.167.0

- Auto-All is a true master switch: off, nothing automatic acts
- `@auto-all` is the only remote command followed while it is off
- Switching it on gives back what was ticked when it went off
- A walk, loop or Auto-Lair started with it off is refused, with a notice
- Low-HP hang-up now needs Auto-Rest on
- "Allow hangup in all-off mode" follows the master switch
- Events held more than 5 minutes by it: you pick which still run

## 3.166.0

- New Settings tab **Periodic Damage Room Spells**: per room spell, whether it bars resting
- Each spell's record, damage, how it comes, what counters it, and its rooms as map links
- No rest or meditate in a barred room (by default: volcano heat, swamp poison, a river with no raft)
- The walk carries on and the rest starts in the next room that isn't barred
- *Heal (rest)* is cast standing while that rest is owed
- A follower dragged into a barred room releases its `@wait` and asks again outside it
- With the room's counter in effect, resting is as normal: a negating item worn, a raft or the sunstone wristband just held
- A room's own damage no longer puts you in combat, swaps gear, sends an Enter or counts in Round Totals
- A gear command from a macro, alias, trigger or event mid-fight re-attacks at once
- A stopped spell fight is picked up on the next round tick, not only on a combat line
- Paradigm: freezing cold, ocean drowning, bog poison and murky drown lines recognised
- Bug report: the room's spell and whether it bars resting, and the spells changed from the default

## 3.165.10

- A handed-back item counts toward a Missing deathpile from anyone, at any time

## 3.165.9

- Paradigm: a pile is marked Missing only off a confirmed death-room display
- Paradigm: Recover Now marks Missing when the look shows no corpse
- Recover Now on a Missing pile walks there and looks again
- A party member's hand-back reopens a Missing pile
- A single spare of a worn item is recorded in the deathpile
- The lit light and keys are recorded in the deathpile
- A light that burns out comes off what you hold at once
- Stock: being placed in a death room is not an empty floor
- Bug report shows where the death-room pickup stands

## 3.165.1

- Conversation window: a picture emote no longer draws over the lines above and below it

## 3.165.0

- Auto-open opens a flagged container on arrival; it did nothing before
- Its contents go on the Chest Offload list
- It waits out a fight, a rest and a kept sneak, one container at a time
- Off with Auto Get Items or Auto-All; never during a Roomba sweep
- Chest Offload: pickups during an open aren't listed as the chest's
- Chest Offload: an item given away leaves the list
- Chest Offload: the coin tally clears with the last listed item
- Chest Offload: `op <chest>` is tracked, `open <direction>` is not
- Chest Offload: one inventory read the game never answers no longer leaves every later open unread
- Auto-open: a copy opened by hand clears the open owed if it returns, and a hang-up's ends with its item check
- Bug report shows auto-open's state

## 3.164.0

- Events run one at a time, start to finish, in the order they fired: one that fires while another is running waits its turn
- A loop or Auto-Lair event with a Stop after rule finishes (its Then included) before the next starts; one with no rule is done once it has started
- With an event waiting, the finished one's "go back" or loop passes to it, so the loop is restarted once, after the last
- Logoff events start at once; every other event waits its turn
- An event isn't queued twice; Settings → Events sets how many may wait (10) and for how long (30 minutes), and one dropped at either says so in the terminal
- Stop, dying or Reset States ends the running event and drops the waiting ones; Stop now ends an event that is waiting or resting too
- A lost connection keeps the waiting events: they run, in order, once back in the game
- A bank or sell trip, a flee or a reconnect no longer ends an event's loop or walk: it goes on afterwards, laps and Stop after rule intact
- A walk refused as an automatic walk says so in the terminal and names the Settings → Teleports line to tick
- Bug report: the events waiting, the queue limits and what the last Then came to
- Settings → Events: how long a paused event may stand still before it is given up (5 minutes)
- bug reports addressed: paradigm-20261009-185106, paradigm-20261009-220128

## 3.163.0

- A monster set to **Flee** is run from on sight, while a walk or loop is running
- It is the Health tab's flee: the Combat tab's run distance and direction
- With no run coming (idle, paused, no way out, a follower) it is fought back if it attacks
- Go backwards if running unticked: the run goes on past it, and a loop carries on from there
- Ticked: a monster on your route is run from on every return
- A low-HP or low-mana flee set to run forwards now carries a loop on too, instead of returning to the fight room
- A forward flee no longer starts with the step just walked
- A flee ends when you die, disconnect or load another character
- Two monsters ship set to Flee; set Neutral or Enemy to turn it off
- A flee stops short of Crystal Lake's teleporting rooms

## 3.162.4

- Hang-up death check: on Paradigm anything still worn rules a death out, as on Stock

## 3.162.3

- Routes never enter Crystal Lake's teleport rooms, boat or not
- No raft or skiff offered, fetched or bought for the lake
- A walk the lake blocks says why in one line
- Stock: White Forest reached along the coast at level 50+ with a boat
- Paradigm: one card to cross to the Bloodwood Weald room
- Lake crossings are named on the card and logged once
- Isle of Bones never reached across the lake
- The lake's spell-free rooms stay ordinary ground
- Standing in a teleport room, you are planned out
- A loop waypoint in a teleport room is refused at start
- A key-only route goes round the lake and asks for the key alone
- bug reports addressed: paradigm-20261009-123349, paradigm-20261009-135049, paradigm-20261009-135314

## 3.162.0

- A death by the hang-up penalty (dropped or low on HP when the link went down) is recognised on re-entering the game and recorded
- Only on a life lost: Death Recovery gets the room, time and pile; loops, walks and a waiting default task are stopped
- A life lost on another client, or after a clean exit, is not recorded here
- The item pickup stands down for it, and nothing is recorded when it can't be told
- Lives are read again after a life is given back or a level trained
- Settings → BBS: a box for boards that penalise every hang-up, not only one made in a fight

## 3.161.16

- Auto-discard counts copies, not pack entries: an item with Min. to keep of 1 or more is now discarded down to that amount (it never was before)
- Worn copies count toward Min. to keep and are never the copy discarded
- A flagged light is discarded lit or not; the lit one counts as a pack copy
- A discard waiting to be sent is checked again before it goes, and taken back on a Roomba sweep, the switch going off, an unticked flag or a raised keep
- An inventory read landing before a pile's answers no longer has the pile sent twice
- Taking off a lit light on Stock no longer adds a pack item named `<light> and extinguished it` or leaves the light listed as lit

## 3.161.10

- Locks under 25% a pick are gone round when the way round is short
- A door the picks run out on is gone round, not stood at
- Auto-Lair waits one step short of the lair, on its own route
- Auto-Lair leaves out a lair it can't reach, and retries a failed entry slower each time
- Auto-Lair keeps a door only if you can't open it; a fair-odds door is retried next visit
- Log and bug report name the doors gone round and the lairs left out

## 3.161.9

- Exp/Hr estimator and loop simulator: room-spell summons now read in the graveyard, bone dock, strange rift, manaspring and the farnholme / talgarn portals
- One-at-a-time bosses with a regen wait a room spell summons are no longer counted: lowers estimates through the Ancient Fortress (Angelic Hunter)
- A summon that needs an item in the room (the graveyard's Death Shrieker) isn't counted
- Every monster a summon roll brings is counted, and an empty-room-only summon line only in an empty room
- Program log lists the summoning room spells and each summon left out

## 3.161.8

- Party window: a member's level is the one they state, no longer the level their exp could train to
- MegaMUD `@level` replies that count past the next level (`Needed: N (L60)  Will level in: +2 in 2-3 days`) are now read
- Party window: a member's exp line names the level their figure counts toward

## 3.161.7

- Party item gates: after crossing, one `par` checks a member credited with a copy from memory
- A member `par` no longer lists as following loses that credit, so the next trip fetches for them

## 3.161.6

- The client no longer stands still reading a very long line: a search in a room holding hundreds of items froze it for seconds each time
- Every line from the game is read faster (a slowdown that came in with 3.157.8)
- Roomba logs one line per room searched, with counts, in place of the full hidden list after every search
- The program log warns when one line held the client up for a quarter of a second or more, with its length and how long it took
- Bug report: how much is on the floor here and Roomba's slowest floor read
- bug reports addressed: paradigm-20261009-164508

## 3.161.5

- A room's heat (*You are seared by the flames*) no longer counts as a combat round
- No more heals or buffs sent mid-round into `You have already cast a spell this round!`
- A fight stopped just after an attack is re-attacked on the next round line
- A typed `eq` / `wear` / `wield` / `rem` mid-fight re-attacks at once
- A refused cast no longer leaves a re-attack armed
- Exp/Hr and the loop simulator: Paradigm room spells roll every 6.05 s, not every round
- The giant hellhound's death line is recognised
- Program log and bug report show re-attack decisions
- bug reports addressed: paradigm-20261009-120757, paradigm-20261009-122342

## 3.161.2

- A walk or loop held by a fight asks the game where you are before stepping on when the map lost its place during the fight (Paradigm: `rm`), instead of walking into a wall and standing there
- A step sent while the map was unsure of its room and left unanswered for 10 seconds now asks too, instead of waiting for good
- bug reports addressed: paradigm-20261009-082958

## 3.161.1

- Party item gates: a member who never answers the `@have` count is no longer fetched another copy on every trip
- A copy you handed them and the game confirmed is remembered until the party changes

## 3.161.0

- Stock death recovery follows the game's spill order: up to five rooms out, behind doors and hidden exits
- With items still missing, it searches the rooms walked before the death (never a stash room)
- The sweep runs for Recover Now or your own walk-to; a loop's or Auto-Lair's arrival only looks next door
- It walks to 12 rooms at most and returns; Stop and Pause reach it
- It gives way to other engines, following and any other walk; silent during a rest, a pause or Auto-All off
- Stock: loyal, major-cursed and "returned to its rightful place" items no longer waited for
- Stock: a partly recovered pile keeps its count; an empty death-room floor no longer stalls recovery
- Stop calls off a Recover Now that was still walking (both realms)
- Bug report: the pile's missing items and the sweep's plan, state and blockers

## 3.160.4

- Gear sets, backstab armour, location gear and weapon swaps equip a piece the pack holds two or more of
- Combat no longer counts out an alternate weapon the pack holds two or more of

## 3.160.2

- Chest Offload Drop / Drop All hide when Hide items when discarding is on
- Hidden items leave the Chest Offload list
- A hide a full room refuses is retried in each new room
- A sale, drop, ✕ or Clear list calls a waiting hide off
- No hide sent for a copy not in the pack
- Refused or unanswered auto-discard drops no longer stay counted all session
- No discard after a death or reconnect until the inventory is read
- Items named after a coin (iron crown) no longer read as coin

## 3.160.1

- Navigation map: the Spells overlay can colour spell rooms by teleport: red = teleports outright or at random, yellow = only on a condition, green = no teleport
- In that mode the room tooltip and the Legend name the colours

## 3.160.0

- Items a hang-up penalty dropped are picked up on re-entering the game
- Only on a realm set to drop items, and never more than it drops
- The gear set last equipped is applied again for pieces that came back
- Loops and walks wait for the check
- Never changes when the client hangs up

## 3.159.27

- A monster set to **Hangup** (Game Data → the monster's record → Fighting it) now hangs the client up as soon as it is seen in the room
- It is the Health tab's hang-up: Disable hangups stops it, it follows Allow hangup in all-off mode, and it is not dialled back
- After reconnecting from such a hang-up the watch is off for a minute, counted down beside the status bar's connection light
- The room's list of who is here no longer outlives a disconnect
- Hang-ups called for in the same moment (low HP, a PvP enemy, a Hangup monster) send one exit command, not one each
- During a fight with a player the PvP actions come first: a Hangup monster is hung up on when the fight ends
- With Disable hangups on, or in the minute after a reconnect, a Hangup monster that attacks is fought back

## 3.159.26

- A trap handed to a party member: their client now says it has accepted, and every result it reports is understood (a "No trap" or "Couldn't disarm" answer no longer leaves the walk waiting)
- A sneaking member's telepathed trap answer is read
- If nobody accepts a handed-over trap in 10 seconds, the walk goes through it instead of waiting forever

## 3.159.25

- Settings → Party: "Help leader open doors" says it only works while the leader bashes (a leader picking a lock shows the room nothing)

## 3.159.24

- A `;` that starts a word is sent to the game as typed (`;o`, `/name @do ;o`, a `;)` in chat) instead of splitting the line; `n;s` still sends two commands
- Typing `;;` before a word keeps one `;` for the game: `;;time` sends `;time`
- Sending `;o` drops the connection and reconnects; sending `=x` drops it and stays off
- `@hangup` and `@relog` are obeyed with Disable Hangups on
- Events and the pre-/post-rest commands split their commands by the same rule as macros, aliases and triggers
- bug reports addressed: paradigm-20261009-081205

## 3.159.21

- The inventory is read again after a death, so gear handed back afterwards can be put on with a gear set (it used to read as already worn until you typed `i`)
- bug reports addressed: paradigm-20261009-105244

## 3.159.20

- A buff is no longer recast because the game refused something you typed in the same round (`You have already cast a spell this round!` answering your own `use` or cast, not the client's)

## 3.159.19

- Settings → BBS: a realm can record the board's hang-up penalty, with the HP lost and items dropped for a hang-up in PvP and, separately, in combat with monsters
- The program log says what the realm takes when a hang-up goes out, and the bug report lists it; when the client hangs up is unchanged

## 3.159.18

- Auto-light relights a spare when a Stock lamp, lantern, moon-lamp, light ball or other light burns out, not only a torch
- A player seen sneaking in is read on Stock too (`You notice <name> sneak in from the <dir>.`)
- A party member's death is read from Stock's `<name> is dead.` as well as `<name> has died.`
- `who` on Stock: a row ending in `EDITED` no longer carries the word into the title or gang
- A martial-arts strike is told by the game's own short forms: kick from `kic`, not `ki` (a saved `ki` draws a warning in the log)
- A typed `sm` no longer counts as taking the round's attack (smash starts at `sma`), and `aa <direction>` is a door bash like `bash <direction>`
- Auto-buy moves on to the next ware when a buy is refused as out of stock, not sold here or too much to carry, and drops its queue on leaving the shop
- Cleanup log-off: an exit the game calls off waits for the room to stay safe for a round and exits again, up to three times, instead of dropping the connection mid-fight
- A stunned follower left behind on Stock asks the leader to come back
- Four more fixed Stock game replies are kept out of the unrecognized-lines list
- Cleanup log-off on Stock also finishes on the game's own `[MAJORMUD]:` prompt, not only the board's "character has been saved" message
- Roomba leaves an item alone once the game refuses it with `A strange force stops you from getting this item.`
- A gear-set piece the game says can't be worn (`<item> may not be worn!`, `You have no more room to wear that item!`) blocks its slot without being read as an alignment change
- A room command that opens a hidden exit on a stat roll (`clear rubble`) is sent again when the step after it finds the way still shut
- Confusion: a fumbled attack is re-sent only until `*Combat Engaged*`; a fumble in a fight under way no longer starts the attack over
- `set follow blind` is noticed (from `pro` or the command's reply) with a one-time warning that the map can't track a follower in that mode; the mode is in the bug report
- `who` in Stock's technical style (`set style technical`) is read like the usual list

## 3.159.1

- Game Data Browser → Monsters: new **BS Def** column (backstab defence) in the column picker, with a range filter

## 3.159.0

- Game Data Browser → Quest Flags: one row per script line, with **Command**, **Level**, **Class**, **Race** and **Items** columns
- Double-click a Quest Flags row for **Quest Flag Steps**: that flag's steps in walking order, with what to type or kill and what each needs and gives
- A flag number typed in the Quest Flags filter shows that flag only
- Quest tab: a drafted step that happens on a monster's death now reads **kill <monster>** with its room, instead of *obtain <item>* or nothing
- A saved column layout no longer hides new columns on a table without a column picker

## 3.158.9

- Round totals: a monster's damage shield striking back (the razor boar's spines) is credited to that monster, not to "unknown" or to no attacker
- A strike-back in wording the client hasn't seen is still credited when the game data gives the monster just hit a damage shield
- bug reports addressed: paradigm-20261009-023430

## 3.158.8

- Players Seen: double-click a row to open the map on the room that player was last seen in, flashed green like an `@where` reply

## 3.158.7

- A `bank` reply taken while standing in a bank, which shows that bank alone, no longer counts as the full list of your deposits; train funding and the route picker ask again from outside one

## 3.158.6

- A route card's trade trip starts with the first step, in a party too
- A party walk sent to fetch an item waits for the party's count before setting off
- An invited member who hasn't joined is no longer waited on for item counts
- A party member who doesn't answer an item count is fetched a copy too
- bug reports addressed: paradigm-20261009-011133

## 3.158.2

- Looking at a corpse no longer sends a `get` for the coins it holds, and its contents are no longer read as items on the floor
- A look at a player's corpse is no longer listed as an unrecognized line
- bug reports addressed: paradigm-20261009-001932

## 3.158.1

- Terminal colours: Custom keeps the same two columns as the other choices (normal left, bright right) instead of one long list

## 3.158.0

- New in Settings → General, under Global client settings: **Visual impairment: terminal colours**. Choose how the 16 game colours are drawn: Default, Deuteranopia, Protanopia, Tritanopia or Custom
- The three colour-blindness choices keep each colour near its usual hue and spread the 16 as far apart as they go for that kind of colour blindness, all readable on black
- Custom sets each colour yourself, with a reset per colour and for all; the terminal and Backscroll repaint on Apply

## 3.157.11

- Starting a loop from the toolbar, the Manage dialog or `@loop` closes the map's loop builder when it holds that loop, so the running loop is no longer drawn as the build line
- Program log and bug report record the Navigation window's mode and what switched it
- bug reports addressed: paradigm-20261008-225930

## 3.157.10

- Unrecognized Lines no longer fills with counterstrike damage, party members' gear swaps (wields too), glancing blows, other people's dodges and door work, a look at a player, or the tail of a wrapped exits row
- A monster's death message is still dropped when a wear-off line sits between it and the experience line
- bug reports addressed: unrecognized-lines-20261008-214608

## 3.157.9

- Profile lists no longer fail when another client renames or removes a BBS at that moment
- Test suite: the Conversation window, profile-listing and auto-train tests no longer fail at random in a full run

## 3.157.8

- Globe of darkness is no longer taken for a blindness: no `@blind` call to the party and no cure blindness cast for it
- The desert's and two dungeon room spells' flavor lines, and the hordeling's death screech, are recognised
- bug reports addressed: unrecognized-lines-20261008-214608

## 3.157.6

- The golden idol's passage: the room you land in is read from the game's own second display; MudPlay sends an Enter only when that display doesn't come

## 3.157.5

- A trade the sleazy shopkeeper refuses (no brooch, no orb) ends the wait at once instead of after 8 seconds

## 3.157.4

- A party buff whose cast line doesn't name the member (angelic halo) is timed from the cast, so it is no longer recast on the same member every round while the others go without
- Paradigm: frenzy's cast line is read with its target's name in the right place
- bug reports addressed: paradigm-20261008-222838

## 3.157.2

- Closing MudPlay or restarting for an update with Settings open saves the changes you hadn't applied yet
- A change Settings would have warned about first (a statline missing HP, mana or resting) is left unsaved on the way out, and logged

## 3.157.1

- A pick the game answers with `Your command had no effect.`, or an open answered `That is not a door or a gate!` (no door that way here), ends the door attempt and re-routes, as a bash already did

## 3.157.0

- A door key an NPC trades for an item in your pack can be fetched from the route card: with the opal brooch, the card for the dark-elf archmage's tower reads "glowing key (ask sleazy shopkeeper, in trade for your opal brooch)", and picking it makes the trade on the way
- A trade is only ever made from a card that names it, for the one walk that card starts: only for a door key nothing else yields, only the item the card named, and never one you are wearing
- Picking a route card during another walk no longer loses what the card was to fetch; a card with both a hazard counter and a gate item fetches both; and the fetch stays with the walk through a light-buying or selling detour
- Without that item the card names the trade and what drops the item, in place of the bare key name
- Route cards say what their pick will do about each item (ask / buy / dropped by), ticked Auto-obtain or not; a pick that only walks somewhere and stops names no source
- A key handed over, bought or picked up for a door is seen to arrive at once; the detour no longer waits out its window
- A walk that stops at a locked door for want of its key names the key
- bug reports addressed: paradigm-20261008-175938

## 3.156.0

- The golden idol's passage in the Earthen Catacombs is treated as the party-splitting teleport it is: a leader's walk or loop waits in the landing room and re-invites everyone there, and no longer goes back for the followers it drops
- That passage needs the golden idol: a walk-to through it says so (and offers it on the route card) instead of circling round to it again, and a loop through it won't run without one
- Your position follows the passage to the room you really land in, which is then shown with one Enter; nothing is fought, picked up or invited in the room it only passes you through
- Going back for a party member ends as soon as they are following you again, and never starts for a move you made yourself
- After a reconnect, a loop holds its first step until the party re-invite has seen the room
- Players seen through a `look <direction>` are no longer invited, and no longer count as arrived for a party re-invite
- bug reports addressed: paradigm-20260923-092317, paradigm-20260929-221642, paradigm-20261007-134305, paradigm-20261007-134824

## 3.155.0

- A route card's walk now takes the route the card showed: the route that goes round an optional shortcut no longer heads for the shortcut's exit and stops there for an item you don't have
- A card whose route uses a teleport (a hole, a hatch, a vortex) takes it and says so on the card; picking it no longer walked a far longer way on foot
- The Shortcut card lists everything its route needs, and no longer names the key of a door you can pick or bash
- A walk you start keeps its route for the whole trip: through a re-plan, a detour to fetch an item or buy a light, and picking up again after a sell trip, a flee, a party comeback or an event's Resume
- Crossing a hazard is agreed for the hazard rooms on the card you picked: a walk picked up from somewhere else never enters a different one
- Side trips to fetch an item for such a walk go on foot when they can, and aren't held to the automatic-walk teleport list
- Stopping or redirecting a walk while it is opening a door no longer reports the walk as failed
- Stop while a walk waits at a giver, shop or item source between two legs ends it; nothing walks on afterwards, and a Stop in a PvP flee room calls off the walk back
- bug reports addressed: paradigm-20261008-173911, paradigm-20261008-174023, paradigm-20261008-174236

## 3.154.0

- CP plan is typed from the trained stats and CP Left on the `train stats` screen, so a buff on `stat` no longer throws it off
- The trainer screen must show what was typed before it is saved; if it doesn't, MudPlay stops and leaves the screen open
- `train stats` is never sent into a trainer screen that is already open
- A plan row is cleared only once the game shows its CP was spent
- `stat` values marked as modified are worked back to the trained ones (the listed effects, and worn gear on Paradigm); one that can't be accounted for is flagged on the CP Allocation tab, and rows aren't rewritten or pruned from it
- Stock: the CP plan waits while a stat is altered, as the game refuses `train stats` then; new **Wait for altered stats at the trainer** setting on the Auto-Trainer tab (120 s by default, 0 = don't wait)
- Opening `train stats` yourself is only typed into when the plan has something to raise
- bug reports addressed: paradigm-20260930-160602

## 3.153.19

- A bash the game answers with `Your command had no effect.` (no door that way here) ends the door attempt and re-routes, instead of re-bashing forever
- A door attempt is dropped once the map shows you in another room than the door's
- A pause that comes and goes while a door is being opened (a party `@wait` / `@ok`) no longer restarts the walk underneath it
- A Paradigm `rm` answered before a move sent just after it has landed no longer cancels that move
- bug reports addressed: paradigm-20260924-053941

## 3.153.18

- A `rest` or `meditate` typed by hand no longer re-wears Default pieces the moment the Pre-rest set goes on: slots the set leaves blank keep what you put on (a phoenix feather was swapped off in the lava caverns)
- The gear readout keeps showing the Pre-rest set through such a rest instead of flipping to Default
- A gear-set swap never takes off (or wears over) the item protecting you from the room you are in or the next one, such as a phoenix feather in the volcano
- Bug report lists the gear set last applied
- bug reports addressed: paradigm-20261008-202210

## 3.153.16

- Quests: a quest with two level gates in one step now needs the higher one, as the game does
- Paradigm: Meditate is announced to a Mystic at level 27, not 23
- bug reports addressed: paradigm-20260925-123004

## 3.153.15

- Fixed: a Mystic attacking with punch, kick or jumpkick walked past monsters that need hit magic (and didn't fight back when they attacked): the client judged the strike by the weapon in hand, which a strike doesn't use
- A class's own hit magic now counts: a Mystic's strikes and a Witchunter's swings hurt magical monsters whatever the weapon
- A `Your fists / feet have no effect` line from a strike writes that monster off, like the weapon line does
- Stopping movement yourself (Stop, or a party member's `@stop`) now puts the auto toggles back to their base modes, as a walk-to arriving does, so Auto-Combat switched off for a trip comes back
- bug reports addressed: paradigm-20260928-164335, paradigm-20260929-220653, paradigm-20260930-182409, paradigm-20261002-192542, paradigm-20261007-150934, paradigm-20261008-113129, paradigm-20261008-181821, paradigm-20261008-181901, paradigm-20261008-182349, paradigm-20261008-182456, paradigm-20261008-183736, paradigm-20261008-183931, paradigm-20260923-163805, paradigm-20260923-163843, paradigm-20260923-164004

## 3.153.0

- New **Log session statistics** box in the Program Log window: writes everything the Session Stats window shows (Player Statistics, Time Analysis, Session Statistics) to its own file in the Logs folder
- Written every N minutes (1 to 120, 5 by default) while the character is in the game, and once more on leaving it; the Session Stats window doesn't need to be open
- Off by default; saved for all characters

## 3.152.4

- Settings → Party: **Send `par`** is now a tick list — every N seconds (as before), after each combat round, and when a combat round has unknown damage. Any mix, or none
- *After each combat round* can include combat you only witness, so it still sends `par` with Auto Combat off
- With none ticked MudPlay never sends `par` itself; members' HP then moves only from the round totals

## 3.152.3

- Events: the Walk to boxes list matching rooms as you type, like the Navigation room search (room names, coordinates, boss names, GOTO favourites); picking one fills in the room
- A Walk to box shows the room's name beside its number, including when an event is reopened
- Events: a Walk to whose room is a boss room marked Stop before entering says so, with a tick box to ignore the stop and walk in; unticked, the stop is kept and the Then block spells out that the event stays outside the room and what Then does from there
- Fixed: an event walking to a Stop before boss room stopped one room short and then never finished, so its Then step never ran

## 3.152.0

- New **Import MegaMUD profile…** in Profile Management: makes a new character from a MegaMUD character file (.ini)
- A review lists every setting that comes across, under its MudPlay name, and every one that doesn't with the reason, before anything is created
- Carries over the auto switches, Health, Spells, Combat, Party, Cash, Talk and Other settings that mean the same in both clients; MegaMUD's profiles become combat profiles and its blesses become Buff Watchdog slots
- The file's BBS user ID and password can be stored as the new character's login, encrypted; it is a tick box in the review
- Every value in the review can be changed before importing: switches, numbers, spells and commands
- Party rank comes across (front, mid or back)
- The pre / post rest commands are highlighted in the review, in red when they change gear (rem / eq / wear): gear swaps belong to the Equipment Manager's Pre-rest sets
- MegaMUD's redial and cleanup settings can be written onto the BBS, by a tick box that starts ticked only for a BBS with no characters yet

## 3.151.9

- Bosses tab: filter the table by what it takes to hurt a boss. **Hit magic** takes a lowest and a highest (one level alone, or several together); **Spell immune** shows the bosses immune at that level or lower, the ones a spell of that level lands on
- Hovering a boss's name shows the hit magic and spell level it takes to hurt it
- A bug report no longer copies the board's login screen: its Scrollback and raw-wire sections take only what was written while in the game, from the first game prompt until a disconnect or an exit to the menus, the menu itself left out. The terminal, Backscroll and Wire Inspector still show everything
- Exiting to the board's menu without disconnecting no longer leaves the client sending into it: the party poll, buffs, `sn`, statline repair and loop steps are held until you're back in the game
- A selection typed at the board's menu (`e` to enter the realm) is no longer tracked as a move
- The board's menu and the exit wait lines are no longer listed as unrecognized lines
- bug reports addressed: paradigm-20261008-125639

## 3.151.6

- Favourite loops and auto-lair setups are each character's own: favouriting one no longer adds it to every character's Favorites menus. The loops and setups themselves stay shared with the game data
- Each existing character keeps the loop and auto-lair favourites it could already see; a new character starts with none

## 3.151.5

- The line others see when a Gypsy shuffles their deck (`<name> shuffles their deck of cards.`) is recognized on Paradigm, instead of being listed as an unrecognized line

## 3.151.4

- Player Workshop tabs regrouped: **Auto-Train** holds CP Allocation and Level Projection, **My Equipment** holds Equipment Manager and Item Finder, **Record Keeping** holds Bosses, Chest Offload, Roomba and Realm Rankings
- Item Finder is a sub-tab of My Equipment instead of a window opened from a button on Equipment Manager
- Chest Offload is a sub-tab of Record Keeping instead of a window opened from a button on Bosses; the chest icon on Character Info jumps to it
- Realm Rankings moved out of Calculators to its own sub-tab, with the table filling the tab
- Menu entries and shortcuts that open a Workshop tab still land on it, now as a sub-tab; new *Workshop: Item Finder* and *Workshop: Chest Offload* entries are available
- Item Finder: the Gear Finder panel shows the trial set's damage with the selected attack type: accuracy, hit chance, damage range, swings, crit and Quick & Deadly, and damage per round
- New **Configure Estimates** window sets what that is worked out against: your level and stats with nothing worn (the trial set's bonuses go on top), and a target's armour class, damage resist, dodge and BS defence, typed or filled from a monster lookup
- Item Finder filters level one of two ways, picked by radio buttons: usable at a level, or a required-level range (min / max)
- The Workshop opens at the size its opening tab fits, the same as switching to that tab, instead of the size it last closed at
- Character Info sizes the Workshop to its own height, instead of taking the Equipment tab's and scrolling
- Showing the Gear Finder panel on a maximized window no longer lays it out off the edge of the screen; switching Workshop tabs while maximized no longer resizes the window either
- Gear Finder **Missing?** button tints each trial slot by what you're wearing now: green worn, red not worn, yellow nothing picked; it stays on until pressed again
- Gear Finder panel regrouped: the Find Best controls sit together, and Import from live / Clear sit on the trial set's slot list
- Auto-stash hides the whole stack of a flagged item in a stash room, instead of one copy a visit, when the pack lists it as one counted line (`9 green dragon hide`)
- Auto-stash also hides flagged keys, which sit on the key ring and were never stashed
- Auto-stash keeps Min. to keep in hand when Must have minimum is ticked, and hides only the copies above it
- bug reports addressed: paradigm-20261008-063323

## 3.150.13

- Stop before and Grab All on the Bosses tab are each character's own; the boss list itself stays the realm's. A character starts from the ticks the realm's list held
- The map shows a loop's ring while you are still walking to it, and the status names the loop the walk is for
- bug reports addressed: paradigm-20261008-014635

## 3.150.11

- An exit open to one race only shows the race by name (*Gaunt One only*) instead of its number, and routes keep a character of another race off it, as they do for class-only exits

## 3.150.10

- *Clear hostiles when sneak broken by see-hidden monster* has two ticks under it, While solo and While in a party, so it can clear when you're alone and keep running when you're grouped; both on by default
- A Great Pyramid climb is drawn on the map and named in the Navigation status and Current Nav list, with a countdown of the time left on floor 1
- Room Info names the command that opens an action-gated exit, including one you ask an NPC (`ask stone sphinx e`), and puts a long requirement on its own line
- bug reports addressed: paradigm-20261007-234656

## 3.150.7

- Auto-Sneak stands down, with a line on the terminal, while you carry something that takes your Stealth to nothing (a log raft), instead of resending `sn` in every room; it sneaks again once the item is gone (Settings → Other sets the sneak chance it stands down under, 15% by default)
- The route card names the avoided rooms a route crosses, not just how many; bug reports list the character's own avoid rooms
- A spoken password a route needs (`say gazmuldduhaz`) is sent even while sneaking past NPCs, instead of being held back as chatter
- A walk you start that passes through a boss room marked Stop before, on its way somewhere else, respects the mark: with another way there the route card offers walk around, walk up to it and wait, or walk through; with no other way it pauses in the room before
- Paused beside the boss room, Play walks on through; so does stepping in yourself, or a new walk started from that room
- bug reports addressed: paradigm-20261007-213809, paradigm-20261007-215302, paradigm-20261007-224918, paradigm-20261007-225617

## 3.150.3

- Room commands that only work in an empty room are read from the game data: a walk holds the step and clears the room before sending, which also covers the ones that refuse without a word
- Loops keep the same wait instead of spending their recoveries on the refusal
- A winch pull refused for a monster in the room is recognised; the pull waits for the room to clear instead of repeating until it gives up

## 3.150.0

- Gear Finder under a Target weight: the weapon is picked first, then the other slots get the combination with the best total that fits, instead of each slot taking the first item that fits from the top down
- With a search order, the weapon goes to the first criterion that finds one before any other slot is filled
- New Find Best criterion **Backstabbing**: picks the backstab weapon first, then the gear that takes your backstab minimum as high as it will go (on Paradigm, +min until it flips with the max side, then enough max to keep climbing; on Stock, min wherever a slot has it and max where it doesn't)
- bug reports addressed: paradigm-20261007-181401

## 3.149.13

- Leading a party past an exit that needs an item (a darkwood ring, a rope and grapple): the party is asked how many each holds before the route is planned, and if there isn't one each the route card names the item and the count instead of the leader crossing alone
- bug reports addressed: paradigm-20261007-183903

## 3.149.12

- A monster that needs a magical weapon is judged by the weapon in your hand when the combat profile names one you no longer carry, instead of being skipped as unhittable
- After killing a monster that turns into or summons another as it dies (the Champion of Blood's greater hellion), the next target is picked once the room shows the newcomer
- A follower who walks off by themselves (sent on with `@do`, say) is no longer gone back for as if your move had left them behind
- A locked door you can't pick or bash whose key a shop sells (the skeleton key): the route card names the shop, and picking that route buys the key on the way
- A room command that only works in an empty room (the Dark Alley's `go hole`), refused because a monster followed you in: the room is cleared and the command sent again, instead of the walk stalling
- Room commands that cast a spell now show on the map tooltip and in room info (the Tarl quest's `lift latch`, `pray — casts …`); a command that both summons and casts was hidden altogether
- A walk paused on its way to pull a lever or turn a statue no longer resumes past it: it carries on from where it stood, even when the route comes back through that room
- bug reports addressed: paradigm-20261007-182916, paradigm-20261007-185740, paradigm-20261007-183903, paradigm-20261007-192215, paradigm-20261007-194430, paradigm-20261007-194642, paradigm-20261007-202509

## 3.149.5

- An item another player hands you (`<Player> gives you <item>.`), one or several at once, is added to your carried items straight away, so route gates and other "do you carry it" checks no longer wait for the next `i`
- Items you hand over in that wording (`You give 2 darkwood ring to <player>.`) leave your carried items straight away
- Coins given, shared or received (`<Player> gave you 30 gold`, `<Player> gives you 30 platinum pieces`) reach or leave your purse straight away, on every realm
- A key you give, are handed, pick up, drop, hide, buy or sell joins or leaves your key list straight away
- The receiving lines are no longer flagged as unrecognized
- bug reports addressed: paradigm-20261007-164408, paradigm-20261007-182345, paradigm-20261007-182434

## 3.149.1

- The Walk it / Teleport choice is no longer skipped when an item you lack would shorten the teleport route further
- bug reports addressed: paradigm-20261007-164408

## 3.149.0

- New Settings → Teleports tab: Allow automatic walks to use the following teleports, one line per teleport spot from your game data with both ends' map/room numbers; none are ticked by default
- Automatic walks (bank and sell trips, training trips, Auto-Lair, events, remote commands) use only the teleports you tick; a trip that needs another stops and names it
- Starting a loop from off the loop is now a walk-to to it, with every route card a walk-to shows; the loop begins when you arrive. Recover Now goes through the route cards too

## 3.148.9

- Bosses the game gives one name are separate rows, each with its own room and timer: nahr (spheres) and nahr (spaceghost), master assassin (cob key) and master assassin (dying assassin)
- A boss's respawn time is read from its own monster record, not the first monster of its name: the great green dragon is 15 hours and the giant roc 6 on Paradigm
- Six bosses added to the list: haggard witch, master torturer, giant toad-beast, small stone box, dark-elf queen chests, pastor lander's box
- Two rows are named for what the boss dies into: lord chisholm (malformation) and mayor of arlysia (arachnigoth). Each keeps the first one's timer, started at its death
- Grab All follows a boss that dies into another monster (Lord Chisholm into the malformation, the mayor of Arlysia into arachnigoth): it grabs the drops of whichever one just died
- Out of combat, a between-round cast (a buff, a deck of cards draw) no longer runs into "You have already cast a spell this round!": rounds are projected at the board's measured length and the cast goes just after the round
- A see-hidden room met after a quiet walk is held and cleared: the stall watchdog no longer drops the fight a moment after it starts and lets the walker leave
- With Auto-Combat off, a see-hidden, failed-sneak or rest-blocker clear moves straight on to the next monster after a kill
- A sneak broken by a see-hidden monster stays broken until you sneak again: you stop and clear the first room inside your Min/Max monsters, then re-sneak and carry on
- bug reports addressed: paradigm-20261007-141844, paradigm-20261007-143049, paradigm-20261007-184625, paradigm-20261007-185046

## 3.148.2

- The map switches to the floor you are on once you stop browsing it, even when the walk ended on the step that changed floors
- A boss killed in a room too dark to list it starts its timer: named by the fight's damage lines, then told from its adds by the size of the exp gained

## 3.148.0

- New loop option, Wait to enter lairs until I can debuff: the loop stops one step short of a lair until the round's between-round cast is free, so the debuff goes out on entry
- Two ways to wait: Wait for spells (cast what is due first, three rounds at most) or Block spells (hold buffs back and enter within a round)
- bug reports addressed: paradigm-20261007-120006

## 3.147.9

- A boss's Grab All waits out the boss's death spell and is sent once, instead of being thrown away at the kill; coins dropped by the kill are picked up then too
- Bosses whose death spell had no cast response on record now get the default one
- A room spell that kills one of two now re-reads the room and switches to the single-target attack for the survivor
- The attack is no longer sent twice when a monster walks in right after the pre-attack debuff
- A loop's "only attack in lair rooms" and "no atk" no longer switch combat off while the loop is stopped (Pause or @stop) or you are following a party leader
- A custom statline with exp-to-level no longer raises a mismatch when that number goes negative
- Bosses tab: Last Killed is wide enough to show the whole date and time
- Bosses tab: column widths you drag are remembered
- bug reports addressed: paradigm-20261007-111929, paradigm-20261007-122734, paradigm-20261007-125228, paradigm-20261007-125915, paradigm-20261007-131120

## 3.147.1

- A blacklisted room is left out of an item record's Placed in, Room command and Given by lists

## 3.147.0

- Item records show a Room command group: commands that hand the item over in a room, with the chance and the rooms, for game data exported by Nightmare Redux for Linux
- Those entries also fill in rooms the export's cut room lists dropped; other exports work as before
- A set imported by an old version that damaged long text is now detected and named, with the fix (import its MDB again)
- Two clients on the same realm no longer overwrite each other's boss timers or boss list; each sees the other's changes within a second
- The program log no longer says a profile's keybindings were reset on every upgrade
- A held character with a step just sent fights back instead of waiting on a move that can't happen
- A walk no longer sends a step twice after swapping gear for the room ahead
- The MDB IMPORT COMPLETE line says whether the export has a lairs table and room commands, instead of "old / new format"
- Manage Game Data copies or moves what you tick between sets: loops, message edits and Game Data Browser edits
- The boss list is kept per realm; each realm starts with a copy of the list its game data had
- Triggers are all per character, like macros and aliases; each character takes its own copy of the triggers that were saved to the game data
- GOTO favourites are per character; each character takes its own copy of the shared list, and a new character starts with none
- Unrecognized lines are kept per realm; each realm starts with a copy of the list its game data had
- The player database, Roomba labels and sightings, leaderboard captures and unrecognized lines keep what every character on the realm records; two clients no longer overwrite each other
- Global settings are shared live: a change saved in one client reaches the others, and two clients no longer undo each other's
- A BBS's settings save only what changed, so a Settings window left open no longer undoes what another client saved
- Game Data Browser edits made for all characters or for a realm are picked up by every client on them
- The room blacklist keeps both clients' entries
- Quest guides are kept per game-data set (what you've completed stays on the character); each realm's guides are taken into its set
- Emotes are kept per BBS; each BBS starts with a copy of the shared library
- An item with a Room command group lists only NPCs under Given by; the rooms are in the group
- Item records with long room lists open in a moment instead of a couple of seconds
- bug reports addressed: paradigm-20261006-220135, paradigm-20261006-221209

## 3.146.0

- New spell type priority category, Priority buffs: tick "Priority buff" on a buff in the Buff Watchdog and it casts at that rank instead of with the rest
- A priority buff has a star beside its timer bar
- Default spell type priority reordered: major heals before minor, Priority buffs between the two self heals, downed-ally rescue after them
- A list you never reordered moves to the new default; one you reordered keeps its order with Priority buffs at the bottom

## 3.145.12

- Starting a loop that sits behind a locked door now plans through it and fetches the key from the NPC who hands it over, instead of "no reachable waypoint"
- The jagged bone key for the Library is asked for from the old hermit each time a walk needs it; if he hands nothing over the walk goes on to the door and stops there if it's shut
- NPC hand-overs are asked for with the right keyword when the game's data lists a condition first
- Drop All, Get All and Hide All send up to three times faster
- Every window's title ends with the profile and BBS:realm, like the main window's
- A new profile reads its spell list on its own, and the Buff Watchdog says why it has no buff to add, with a button to read the list
- Transfer Stash to Bank lists each bank by its room name, with the shop name in brackets
- bug reports addressed: paradigm-20261006-095806, paradigm-20261006-112434

## 3.145.7

- A room spell's Max casts now counts each cast as it lands, so Multi-attack 1 hands over to Multi-attack 2 on time
- Max casts also counts mana storm, fireball, song of shockwave, thunderclap, Paradigm dragonfire and Stock soul rip: their messages are corrected against the game's message table
- All four of elemental fury's lines count as elemental fury in Session Stats
- Round totals spread a room spell over every monster even when its line says "your foe", and keep its later rounds yours
- Bug report lists the cast counts behind each spell slot's Max casts
- bug reports addressed: paradigm-20261006-051627

## 3.145.5

- Test run about five times faster: compiled message patterns are shared instead of rebuilt for every test
- A build with nothing changed takes seconds: the starter loops are re-zipped only when they change

## 3.145.3

- A bank run that comes due while you carry Auto-sell items sells them first at a shop near the bank, then deposits (25 steps by default, set under Cash + Items → Detours)
- New Cash + Items option: drop coin, up to a coin you choose, to pick up an Auto-sell item that is over your weight limit
- Cash + Items tab: the coin and item pickup limits are labelled as separate groups
- bug reports addressed: paradigm-20261005-214728

## 3.145.0

- Players can be marked Friend, Neutral or Enemy per realm, with an optional PvP response of their own (Game Data → Players)
- Realm settings gain "PvP is enabled on this realm"
- A player's class is also taken from the top list
- On a PvP realm, room attacks and room debuffs are held while a player outside your party is in the room, and one already running is broken off
- On a PvP realm, a walk or loop carries on past a room where another player is room-attacking
- A Neutral player who attacks you is marked Enemy, saved on their record
- New Settings → PvP tab: hang up, flee, or attack and chase when an Enemy is in the room or a player attacks; flee-to room, gang notice, timed reconnect, PvP spells, tracking
- PvP spells are used by kind: a between-round spell recast when its duration runs out, a combat spell as the attack; otherwise the combat profile attacks
- Room attacks are held after a party member drops out until they rejoin; a name with no player record sends one who
- Attacking a player first is refused by evil warnings unless you opt in to switching them off; they go back on once you are back on your loop
- Chase options: rooms to follow without sight, guessing the way they went, the wait with no way to follow, tracking
- A flee to the flee room runs in Sprint Mode
- @kill naming a player in the room starts a fight with that player, switching evil warnings off first if you allow it
- A party leader who starts a fight with a player sends @kill to the party; gang notices can be set by event and by how often they repeat

## 3.144.27

- A loop waypoint command that is the same text exit the route takes next is sent once, instead of crossing and walking straight back
- A loop's own waypoint command no longer pauses the loop as a move you typed
- A loop waits for the game to answer every command in a waypoint's command before its next move, and stays in the room while a fight the command started runs
- A blank between two separators in a waypoint's command (`pull book;^M`) sends a bare Enter and waits for the room to be shown again
- A cast or attack in a waypoint's command is no longer treated as one you typed
- Packaged loops no longer carry commands the navigation already performs (`go path`, `go fissure`, `move rubble`, `push brick`, `push stone`)
- The corrected packaged loops replace the copies already in a game-data set, once per correction (the old copy is kept as `.bak`)
- Quest Editor: a filter box above the quest list narrows it by name
- bug reports addressed: paradigm-20261005-201733, paradigm-20261005-201859, paradigm-20261005-194751

## 3.144.22

- Stash amounts are kept per realm and shared by every character on it, instead of per character
- Clients running on the same realm pick up each other's hides and pick-ups
- Amounts already recorded on a character move to its realm the next time it loads

## 3.144.21

- A copied profile no longer carries the original character's stats, max HP and mana, carry weight, position, gear-set items, learned spells, death history or stash amounts; its first entry reads `stat` and `i` for the new character
- Health tab's converted figures update as soon as a `stat` re-records the Default-gear max, instead of on the next reopen
- Default-gear max read at another level is dropped when none of the Default set's items are owned, so the live max is used

## 3.144.20

- Player Workshop, CP Allocation: a Buy spells button runs the trainer's shop trip on its own, whether Auto-obtain spells from shops is on or off
- A scroll that shares its name with another item (scroll of resist lightning) is read after it's bought instead of being left in the pack
- The spell trip reads a shop's list at once instead of waiting it out, and skips scrolls marked (You can't use) or (Too powerful)
- bug reports addressed: paradigm-20261005-091552

## 3.144.18

- Stash Transfer chip tooltip: what is left in the stash by value and by coin, how many more trips it takes, a rough time to finish, and what has been banked
- Transaction history: a stash transfer updates the stash's row, Last to what was taken and Total to what is left there
- A stash transfer that finds the stash empty while you still carry coin banks it and ends at the bank
- bug reports addressed: paradigm-20261004-224242

## 3.144.15

- A stash transfer, bank run or trainer trip no longer walks into a hazard room (the Silver River) without its counter; only a route you pick may
- Map other floors: where two shadowed floors share a cell the higher one is drawn, going up as well as down
- bug reports addressed: paradigm-20261004-204354, paradigm-20261004-204610

## 3.144.13

- A flee crosses a text exit (a trail you leave with `go path`) with its own command instead of walking into a wall
- A flee move the game refuses is never sent again that run: it takes another way out of the room, or stands and fights
- Auto-equip on recovery waits while Auto-All is off and puts the gear on when it is switched back on
- A rest broken by a buff set to cast while resting carries on to the rest max, also when a ShadowRest character sneaks first
- The log names the see-hidden monster when a sneaking character opens with a plain attack
- bug reports addressed: paradigm-20261004-201232, paradigm-20261004-201808, paradigm-20261004-201936, paradigm-20261004-202253

## 3.144.9

- New map overlay, Loop lines: show a running loop with numbered steps, as a plain line with no step circles, or not at all

## 3.144.8

- "Bless if above" is set on each buff now (Buff Watchdog → edit a buff → Cast if mana ≥) instead of once on Settings → Health
- "Bless while resting" and "during combat" are tick boxes on each buff now, covering casts on you and on the party, instead of the pairs on Settings → Spells, Settings → Party and in combat profiles
- Buffs you already had keep the values you had set; a new buff starts at 50%, off and off

## 3.144.5

- Auto-Sneak sneaks again after killing a monster that followed you in, even when the kill lands within a second or two of arriving
- bug reports addressed: paradigm-20261004-180252

## 3.144.4

- A condition line that holds another spell's line no longer sets that spell's condition too: the shard creature's `You are stunned by electrical shock!` stopped you without also leaving you marked confused for the rest of the session, and `You are engulfed in flames!` no longer reads as a hold
- A wear-off line clears its condition even when the line belongs to a different message record than the one that set it

## 3.144.3

- `Your spell has no effect in this room!` is recognized: a debuff cast at an emptied room is no longer counted as landed, and a room attack that ran out of monsters is cast again for the next ones
- `<name> retches uncontrollably!` and the other room-side confusion lines no longer show up as unrecognized
- bug reports addressed: unrecognized-lines-20261004-122235

## 3.144.1

- Auto-Sneak: when monsters follow you from room to room it stops sending `sn` and walks on unsneaked (no hold, no stopping to cast) until you leave a room nothing followed you into, then sneaks again
- bug reports addressed: backscroll-20261004-145718

## 3.144.0

- Chest Offload: each open is read against a fresh `i` taken just before it, so items already carried or picked up between chests no longer show as chest loot; a chest opened by typing `open <chest>` counts too
- Chest Offload: Sell All and Sell walk to the shop first when you aren't standing in it, then sell on arrival
- Character Info: a carried chest has a treasure-chest icon that opens the Chest Offload window
- Chest Offload: the list keeps after the window closes (saved with the character) until each item is sold, dropped or taken off with ✕; Clear list empties it
- Chest Offload: a **Say loot to the room** box (off by default) says each opened chest's contents and coin to the room
- Chest Offload: Sell Tour walks to every shop and sells the list after you confirm exactly what goes; every sale is capped at what the chests gave, so items you already had are never sold
- Chest Offload: shop headers and the Sell Tour prompt show each shop's steps and walking time, and the prompt each shop's sale value and the whole tour's walk
- Chest Offload: Sell Tour skips a shop whose items were all taken off the list, sold or dropped, instead of walking there for nothing
- Chest Offload: opening a second chest while the first is still being read no longer drops it — a click waits its turn, a typed open is caught by the read that sees its loot
- Chest Offload: Sell Tour (and Sell All / Sell) walks the default route to each shop without asking about shortcuts, and shows the route cards whenever an Avoid room is on the shortest route

## 3.143.38

- Character Info: Paradigm HP Regen shows the measured ticks — a third of the amount every 10 s standing, and resting every 5 s in three small then three full gains (the tooltip still described the old 10 s cycle)
- Paradigm meditate is timed: a mana gain every 15 s (was taken as 10), on the same grid as the 30 s tick — the meditate countdown, Mana Regen tooltip and Exp/Hr estimate follow
- Paradigm HP-regen gear is measured: the small gains are thirds of the amount before the bonus, and the bonus's extra comes on the third one — the Exp/Hr estimate and HP Regen tooltip no longer run a point short per 30 s
- Paradigm HP countdown follows the HP gains: after a rest it no longer reads 5 s out after each mana tick, and standing up counts from the last rest gain
- Stock rest and meditate countdowns count from the game tick the command landed in, and a rest or meditate gain no longer restarts the 30 s HP / mana countdown
- A heal landing just after a combat round no longer nudges the round countdown
- HP regen countdown tells regen from heals and heal-over-time buffs by the amount regen can pay your character, so a healer's countdown stops jumping onto them
- bug reports addressed: paradigm-20261004-140923, paradigm-20261004-142359, stock-20261004-150847

## 3.143.31

- A cast the game answers with `Your command had no effect.` no longer drops the monster you're fighting: the fight held, no swing at a monster left in the last room, no rest under its attacks
- bug reports addressed: stock-20261004-150645

## 3.143.25

- Stat Breakpoints: **Mana / tick** column under your class's mana stat (Mage INT, Priest WIL, Bard CHA, Druid INT and WIL); none for Mystics or classes without mana
- Stat Breakpoints: **Max HP** (Health), **Carry weight** (Strength) and **Energy / swing** (Agility, for your wielded weapon and load) columns

## 3.143.23

- Emergency heal no longer loses the round to a Major heal picked on a half-landed round: a mid-round HP read is always held until the round settles, whichever part of the client asks first
- A heal sent off a round's hits keeps that round's cast slot, so a second heal isn't sent into `You have already cast a spell this round!`
- New **Cure after combat** box beside each cure spell (Settings → Spells): ticked, that cure waits until the fight is over, on you or a party member, so the round's cast stays free for healing
- bug reports addressed: paradigm-20261004-054304

## 3.143.21

- Only auto-invite while navigation is running: a flagged player already standing with you is invited when a walk, loop or trip (deposit, sell, train, stash) starts, not only when you walk into their room
- bug reports addressed: paradigm-20261004-061346

## 3.143.20

- Tick countdowns run on one clock: a round seen on the wire sets the regen countdowns, and a regen gain keeps the round countdown true between fights
- Paradigm regen countdowns match the game: HP every 10 s, mana every 30 s, a rest gain every 5 s on the round (was 10 s for all three)
- Exp/Hr simulator: Paradigm regen plays as measured — mana every 30 s, standing HP in thirds every 10 s, resting every 5 s in threes of small then full gains (it was overstating rest by a quarter or more)
- A heal that lands between rounds (a deck's Grail card, the engine's own heals) is no longer counted as a regen tick
- Bug report: a Tick timing section — the last 400 combat rounds, HP / mana gains and posture changes to the millisecond; the Debug regen line says how long after a round each gain came
- Auto-rest no longer sends `rest` or `meditate` to a character already doing it, which restarted the wait for the next tick
- bug reports addressed: paradigm-20261004-024314

## 3.143.14

- Map: toggling an overlay (lairs, shops, spells, level gates) shows at once instead of waiting for the view to be moved
- bug reports addressed: paradigm-20261004-013848

## 3.143.13

- Unrecognized Lines: a deck of cards' eight card readings are no longer listed (a line now counts as recognized whenever a message's applied text appears in it)
- Unrecognized Lines: the Blood God cultists' cry is attributed to them, on both realms

## 3.143.11

- A spell your `spells` list shows is marked learned even when the client's last-seen alignment would hide it, so it can be picked in the Buff Watchdog
- Spell Book: lists every spell the class can learn, with Good / Neutral / Evil boxes to filter by alignment
- Priest `word` spells: the one you've learned is the one the client casts and reports, and the other two are no longer listed as spells still to learn
- Bug report: the Spell Book's class, alignment gate and counts, and learned buffs that have no Buff Watchdog slot
- bug reports addressed: paradigm-20261003-215442

## 3.143.8

- Combat: bashing a door open is no longer taken for an attack you typed, so a buff cast on entering the next room no longer leaves the monsters un-attacked
- Combat: after an attack you really did type, an attack spell stopped by the engine's own heal or buff is re-cast on the next round instead of waiting for a monster to land a hit
- Weakness is no longer treated as a hold: no standing still or casting cure paralysis through every weakness or frail
- A monster that misses by reaching for you now counts as a swing, so the client attacks back instead of waiting for a hit to land
- Too heavy to move: a weakness or frail reads `i` straight away, and a character over its max waits (hold chip **Too heavy**) until it wears off or you shed weight; leaders and solo characters included
- Globe of darkness (Paradigm) is no longer treated as a hold either
- Paradigm: shrugging off a monster's spell (`You negate …'s cast of …!`) no longer counts as a miss of yours or as a cast of your attack spell toward its cast limit
- bug reports addressed: paradigm-20261003-194358, paradigm-20261003-201253

## 3.143.3

- Map: zooming a long way out or back in redraws the rooms as you go, so a route line no longer runs across blank space or blurred blocks until the wheel stops

## 3.143.2

- A walk, loop or Auto-Lair paused by a move you typed now says so: a terminal notice, a hold chip naming the command, and the engine badge reads PAUSED instead of LOOPING / WALKING
- bug reports addressed: paradigm-20261003-162514

## 3.143.1

- Map other floors: a floor reachable by more than one chain of stairs is placed by the one that crosses the least ground, so the old world sits beside the lands below the Frozen Cavern instead of on top of them

## 3.143.0

- Pyramid climb: floor 1 route fixed — it stopped one room short of the fire sphinx
- Pyramid climb sends one move at a time and waits to see where it led, on both realms, instead of pacing on a timer
- Pyramid climb checks every step against the room you're in; a climb picked up part-way along a floor starts from there
- A shut gate on floor 1 sends the climb back to push its block again; a refused move is retried
- Toolbar Pause and Stop now work on a pyramid climb; floors 3–5 wait for fights, rests, pickups and party holds like any walk
- Floors 1–2 switch Auto Combat, Nuke, Rest, Get Items, Get Cash, Search, Hide and Light off and restore them at floor 3; switch one back on to override
- A pyramid walk-to to a room on the route stops there instead of climbing to the top
- Floor 3 doors: open ones are walked without a look, shut ones go through the normal door opener (rests when hurt), timer doors are waited for
- Golden lion key: the climb waits for it in the floating key's room, asks a member who picked it up, and steps out and back in when nothing dropped
- Asylum maze solver: the toolbar shows it as navigation running; Pause holds its next move and Stop ends the solve

## 3.142.41

- A stale "held" state now clears as soon as a move goes through, so navigation resumes and the hold cure stops re-casting
- bug reports addressed: paradigm-20261003-161904

## 3.142.40

- Bossing set: new "Keep on while heading to another boss" checkbox for walk-to's; a follower asks the leader's client (`@path`) whether it's walking to a boss room
- Action → Equip: any set but Default now stays on, ticked, with automatic gear swaps off until you deselect it; the terminal says so when you pick one

## 3.142.38

- Monster Intel: Hide 0 exp checkbox beside Hide regen timers drops monsters that give no experience

## 3.142.37

- Route picker opens when a lever needed on your route sits behind a hazard or item gate: obtain the counter or cross unprotected, and the walk runs the whole lever detour
- bug reports addressed: paradigm-20261003-132224

## 3.142.36

- A party cure that doesn't clear the ailment is no longer recast every 5 seconds: the wait doubles each time, from 15 seconds up to 2 minutes
- A lever room on your route that can't be walked back to no longer fails the walk: the levers are worked one-way and the walk comes out at the exit
- A walk that fails because a lever room can't be reached names the exit, the room and what's in the way, instead of "path expansion empty"
- bug reports addressed: paradigm-20261003-131851, paradigm-20261003-132224, paradigm-20261003-132757

## 3.142.33

- A loop that pauses to rest after a trap fires carries on across the exit when it resumes, instead of running a recovery first; same for a door, winch or hidden exit that clears while the loop is held
- Door, hidden-exit, trap and winch tries wait until a rest or meditate is over instead of interrupting it
- bug reports addressed: paradigm-20261003-111800

## 3.142.31

- Conversation window opens about twice as fast with a long history: it builds only the newest rows instead of the top of the log first
- Conversation window: Clear All button beside Auto-scroll wipes the log and its saved copy, after one confirming click

## 3.142.29

- Map's Other floors chip cycles all floors, up only, down only, off
- Other floors on/off checkbox removed from Settings → General; the chip is the control

## 3.142.28

- A party member's knockdown chip clears when the knockdown ends, not after three minutes
- Ailment chips time out by the monster the line names

## 3.142.27

- Fixed a crash at launch in release builds: the installed-font scan could kill the client with no error
- Conversation font list offers every installed font, not only ones with Latin letters

## 3.142.25

- Killing a monster that summons another on death holds the loop until the room is re-read, instead of letting go on the kill itself

## 3.142.24

- Player Workshop opens faster: quest data is worked out once per game-data set and readied in the background when a profile loads
- Performance log names windows closing as well as opening
- The performance monitor's watcher thread only runs while Auto-collect logs is on
- Auto-Get Items checks the floor after killing a monster that can drop an Auto-collect item, and the loop waits for the check
- bug reports addressed: paradigm-20261003-005951

## 3.142.20

- Sysop-status back-off test runs on a fake clock, so it no longer fails at random under a loaded test run

## 3.142.19

- Startup is about a third faster: rooms are read on every core, spell matchers use an index, and housekeeping waits until the client is idle
- Game Data tables use far less memory and load with fewer pauses: Rooms holds about 40 MB instead of 100 MB

## 3.142.17

- Session counters no longer reset when a loop resumes after going back for a party member who fell behind

## 3.142.16

- Game text is handled with a quarter of the memory churn: the BBS file is no longer re-read for every line, and settings and boss lists are no longer rebuilt per line
- Game-data tables stay loaded while in use instead of being re-read after each index build (Monsters was read nine times in a session's first minute)
- Performance log: each minute's summary lists the object types allocated most

## 3.142.13

- Navigation opens faster: its trainer, teleport and level-gate rooms are worked out once per game-data set, not on every open
- Settings opens faster: the bank, trainer and time-zone lists are built once instead of on every open
- Reading a game-data table no longer holds up other lookups while it parses

## 3.142.10

- Auto-collect logs also writes a performance log: every UI hitch (how long, what was running) and a per-minute summary of work timings, CPU, memory and GC
- Program Log settings (Debug, Combat, Auto-collect logs, Hop timing, unrecognized messages) are saved for all characters and apply from launch
- Walking off the drawn map rebuilds it in the background instead of freezing the client (up to 2 s in a big area)
- Auto-train picks its trainer about 10 times faster, and its funding plan reuses route searches instead of repeating them
- Player Workshop opens about twice as fast: Level Projection, Equipment, Calculators and Bosses are built when first shown
- Map no longer redraws when its overlays are republished unchanged or the window above it shifts
- Settings → General: "Draw route lines on other floors" to keep route lines to the floor shown

## 3.142.3

- Session Stats → Time Analysis → Other: new Disarm Trap row, traps disarmed and the disarm success rate
- Paradigm: "The trap is already disarmed." clears the exit at once instead of stalling 8 seconds per retry
- A trap you disarmed is crossed without disarming again until it re-arms (5 min Stock, 2 min Paradigm)
- bug reports addressed: paradigm-20261002-191037

## 3.142.0

- Map: rooms, exits and markers are drawn once and only moved when you pan; walking redraws just the player marker and routes, and off-screen exits are no longer drawn
- Map shows the floors above and below, dimmed, around the one shown: hover, click and walk to them like any other room
- Floors above are drawn before floors below, and a floor landing mostly on drawn rooms is left out
- Settings → General: other floors on/off, how many floors up and down, and the overlap cut-off
- Right-click → Center on this room redraws the map from that room
- Blacklisting a room redraws the map in place instead of jumping back to your room
- Jumping the map to another area no longer freezes the window, and going back to an area is instant
- Map zooms out much further; zooming and panning a big area stay smooth (redrawn once the wheel rests, exit lines worked out once per map)

## 3.141.15

- Terminal draws each colour run as one glyph run instead of one call per character: about ten times less drawing work per frame, pixel-identical
- Scrolling the history window no longer re-lays out every character and timestamp on each wheel tick
- Zoomed CP437 font: the enlarged screen is only re-rendered when something on it changed
- Session Stats: the current lap time keeps counting through a fight instead of dropping to zero
- Drop All / Drop Everything / Hide All leave out what the game won't let go of: no-drop items (tokens, the deck of cards), loyal items, and cursed gear you're wearing
- Get All / Drop All / Hide All send their commands a few at a time, so a long sweep can't overflow the game's command limit
- Chest Offload's Drop All and per-item Drop are paced the same way
- Get All leaves cursed items on the floor
- bug reports addressed: paradigm-20261002-170259, paradigm-20261002-174951

## 3.141.9

- After a connection drop, a move the server never answered no longer leaves the map stuck waiting on it: the first room display after reconnect settles where you are, so Go and the loop restart work straight away

## 3.141.8

- Deck of cards: the card drawn is now recognised, so the Buff Watchdog keeps a ticked card instead of drawing again
- Buff Watchdog timer shows the card that landed (Knight, Priest) instead of the deck
- Card tooltips no longer list GypsyFortune, a marker with no effect
- Stock deck of cards: used once and again when the card wears off, with no card picking and Recast limited to 0 or below (it cannot be redrawn while a card is up)
- Item charges (Paradigm): after the first look, each use counts the charge down instead of looking at the item again
- A use refused because you had already cast that round no longer triggers a look, and spends no charge
- Monster Intel counts an applied buff at the bottom of its roll, so a "sure" kill is sure; the top of the roll is shown beside it
- Stop Stash Transfer on the map menu now stops the walk too
- Right-click a bank room to start a stash transfer into it: the menu lists your stash rooms
- Text painted by cursor positioning (card art and its reading) now reaches triggers and the message matcher
- A stray "79D" no longer appears before the prompt after a card is drawn
- bug reports addressed: paradigm-20261002-140153, paradigm-20261002-140334, paradigm-20261002-142319, paradigm-20261002-142509, paradigm-20261002-142547

## 3.141.0

- Stop during a train trip, stash transfer, bank trip or sell trip holds it instead of ending it; Resume carries it on, Stop again ends it
- Starting a walk, loop or Auto-Lair while one is held asks "Resume it first?"; No drops the trip and starts the new run

## 3.140.2

- Auto-train no longer locks up when a trainer refuses for money and no funds can be found: the run ends, and levels already trained still get their stat refresh and report
- A money trip that starts after a trainer's refusal and comes back short also ends with the stat refresh and report for the levels already trained

## 3.140.0

- Auto-train can go on to buy and learn the spell scrolls your new level unlocks (Settings → Auto-Trainer → Spells from shops)
- Per-spell Get? list picks which shop-sold spells a trip goes after
- Train funding fetches the scroll money with the training fee, and trains anyway when it can't cover both
- Deck of cards: drawing the same card twice in a row is recognised and restarts its timer

## 3.139.0

- Buff Watchdog can keep the Gypsy's deck of cards up: tick the cards you want, and it re-draws each round until one of them lands
- Stash transfer deposits all your cash above the keep-on-hand amount each trip, including what you were already carrying
- Spell Book lists class cast-on-use items that are carried rather than worn, such as the Gypsy's deck of cards
- Stash transfer started with a full purse goes to the bank first instead of back to the stash
- Using the deck of cards no longer marks you Confused: each card is recognised by its own text
- The "Please be more specific" list for an ambiguous name is no longer flagged as unrecognised lines
- The rest of a quoted passage that runs over several lines no longer lands in the unrecognised lines
- bug reports addressed: paradigm-20261002-111650, paradigm-20261002-114043, paradigm-20261002-114620, paradigm-20261002-120516

## 3.138.6

- `@wait` to your leader names the reason: `(HP's too low)`, `(mana's too low)`, `(blinded)`, `(confused)`, `(can't move)`, `(waiting on message condition)`
- A wait reason that keeps your `@ok` from going out is logged, and the bug report lists the reasons held

## 3.138.4

- Events can run a stash → bank transfer: a new Stash transfer action with a stash room and a bank to pick
- Settings → Cash: stash transfers can have party members carry a load too, with a new @get-stash command (search, then take coin up to your weight limits) and @deposit-all at the bank
- Stash transfer picks up coin on the way back to the stash, and each deposit banks everything gained since it started
- bug reports addressed: paradigm-20261002-101410

## 3.138.0

- Right-click a stash room on the map → Transfer Stash to Bank: pick a bank (nearest first) and MudPlay shuttles the stash's coin to it until it's empty
- Each trip searches the stash, carries what your coin weight limits allow, and deposits exactly what it took

## 3.137.5

- Windows: an update keeps the permissions set on the MudPlay program file, so a shortcut to it still opens afterwards

## 3.137.4

- Auto-train funding reads a stash before taking from it: only what the train is short, in the largest coins, and nothing at all if stash plus bank still fall short
- A buff that removes another only clears it on the same target, so smite on one party member and greater smite on another both stay up
- The Witchunter quest is no longer announced as available to other classes
- Auto-Sneak keeps you sneaking when you walk by hand: it re-sneaks ahead of a move you type, after a command that breaks it, and when a fight ends, and waits out a rest instead of breaking it
- bug reports addressed: paradigm-20261001-222332, paradigm-20261002-012234, paradigm-20261001-235024, paradigm-20261002-004148

## 3.137.0

- Round Totals window (View → Round Totals, toolbar button, keybind): each round's damage table in a small window with its own row choices, sized steadily so it does not jump as the room changes
- Status bar: the Location item shows the loop step beside the lap, and Loop step is an item of its own
- Settings → Other: "Show monster HP lookup" is now "Print monster HP in the terminal when I look"; the status bar readout is a bar item you add or remove

## 3.136.0

- Settings → BBS + Display → Status bar: choose what the bar under the terminal shows, on its left, centre and right
- Up to four status bar rows, any of which can crawl as a marquee
- New status bar items: profile, combat profile, gear set, HP and mana, encumbrance, room, loop and lap, party, Session Stats tallies, next event, auto engines, cash, clock and more, plus your own text with live values
- Location, exp rate and time to next level are separate status bar items
- A preview in Settings shows the bar before you accept it

## 3.135.2

- Auto Heal and Auto Rest are separate switches, each with its own toolbar button, Action-menu entry, base-mode checkbox and keybind; the combined Auto Rest / Heal button sets both
- `@auto-heal` and `@auto-rest` now switch healing and resting separately
- The Combat Profile (menu) toolbar button shows the active profile number

## 3.135.0

- Settings → Sounds: per-event sounds, each with its own tone or file and volume, plus a master volume
- Sounds for level up, boss kill and boss timers, loop / kill milestones, finished walks, auto-train and auto-sell trips, telepaths, party, danger and connection drops; all start off
- Trigger sound files now play, and each Event can name a sound of its own
- Sounds play in the background through the system player, so the terminal never waits on them

## 3.134.60

- Test suite: the Conversation window tests no longer fail at random in a full run, or on a UTC+11 clock

## 3.134.59

- Stock odds on the engine's 1–99 roll are now out of 99: resisting a spell outright, a monster's Follow% lock, and the rob chances

## 3.134.58

- Stock hit chance follows the engine's 1–99 roll: an attack lands between 9% and 99% (was capped at 98%)

## 3.134.57

- Transaction history: a stash room's Total line also shows what the coins come to, e.g. (≈ 8.7 platinum)

## 3.134.56

- Unrecognized Lines skips the passage line a named exit prints (`go manhole`, `go path`)
- bug reports addressed: unrecognized-lines-20261001-120022

## 3.134.55

- Transaction history: coin stashed in a room is one row per stash room, showing the last stash, the number of stashes, the average and the total
- Transaction history: selling and buying are recorded, one row per shop visit
- Transaction history: a Keep tick is saved and survives closing the window or restarting
- Monster Intel: what-if resist pickers show the spell damage you would take in a resist set

## 3.134.51

- Stop before defaults to off for Neutral bosses, sheriff lionheart, justicar halford, mayor godfrey, lord of the hunt and the gigantic black ooze
- Bosses tab: Reset to default button puts Stop before and Grab All back to each boss's own defaults
- Manage Bosses: Default Stop Before and Default Grab All columns set those per boss; saving there no longer clears Grab All

## 3.134.48

- Training's fee now comes off the coin tally, so pickups and stashing no longer stop after a train until you type `i`
- A refused coin stash, or a pickup refused for weight, re-reads the inventory once to correct a wrong coin count
- Bosses tab toolbar reordered (filter first), with Stop Before Toggle and Grab All Toggle buttons for the bosses shown
- Stop before is now on by default for every boss
- Stop before checkbox toggles on the first click, like Grab All
- bug reports addressed: paradigm-20261001-085357

## 3.134.44

- Unrecognized Lines skips the engine's fixed command replies (usage lines, refusals, door / bank / shop / gang / channel notices)

## 3.134.43

- Logging in next to a monster no longer drops the fight when the room is re-located, so auto-sneak stops sending `sn` mid-combat
- Character Info: Magic Res tooltip shows the spell damage change and the chance to resist a spell outright
- Monster Intel: each monster spell shows the damage you take after your Magic Res and elemental resists, your chance to resist it, or "ignores MR"
- Unrecognized Lines no longer stages standard command output (shop list, top list, profile, abil, gang roster, descriptions), wrapped room lists, bank / level-up / death lines or unread prompts, and drops queued lines it now recognizes
- Silvermere and temple ambient lines are recognized
- More monster arrivals and departures are recognized (the shade's "materializes in the room", "stomps off to the north", "leaves to", "enters from")
- bug reports addressed: paradigm-20260930-231958, unrecognized-lines-20260930-234907

## 3.134.37

- Walks lever puzzles with long go-pull-return detours, e.g. the two-lever gate to the new master assassin, instead of stopping at the shut exit

## 3.134.36

- Paradigm Attack / Bash accuracy matches `stat all` (it read one high)
- Character Info's skill tooltips show just the chance, any cap and any penalty, on the label as well as the value
- Character Info's attack rows show a buff's rolled bonus as a range, e.g. 10-(20-21)
- The Stealth tooltip counts a completed Perfect Stealth quest (every sneak takes and holds)

## 3.134.32

- Session Stats rates show to a tenth of a percent and never read 0% or 100% unless they exactly are
- Session Stats can show its panels in two columns (I / II, top right), saved per character
- Session Stats' "Walk" row is now "Walk Latency"

## 3.134.29

- Navigation hold chips fade out over 3 s instead of 2
- The "+N.NN lvls" readout rounds down, so it never shows a level banked before it is
- Auto-train's funding counts the trip's tolls and fares, so a toll on the way doesn't leave it short at the trainer
- Auto-train takes the shortest route its money allows: round the tolls when the purse covers the training but not them, or when even the bank can't cover both
- Trip chips read Bank Trip / Auto-Selling / Auto-Training / @Comeback, then "Back to Loop" (or "Back to Lairs") on the walk back
- A sale that crosses the auto-deposit threshold goes to the bank from the shop before returning
- Hold chips show only the holds worth seeing, with clearer names: Low HP, Low MANA, @Wait <name>, Downed Ally <name>, <name> disconnected, Waiting on <name> to join, Buffing / Curing / Healing, Auto-all is off…
- Character Info's attack table counts the buffs being cast on you (e.g. smite, shadowform), with a tooltip showing how each row was worked out
- Session Stats' Sneak % rounds down to a tenth, so a missed sneak doesn't read as 100%
- Character Info shows HP and mana regen per tick (meditate once its quest is complete), and the skill tooltips give the chance each one means
- Door hints on the map, Room Info and room details show your chance to pick the lock
- bug reports addressed: paradigm-20260930-203138, paradigm-20260930-204041, paradigm-20260930-205208, paradigm-20260930-213857

## 3.134.17

- Session Stats panels, graphs included, start collapsed and remember which are open per character
- The Session Stats window sizes itself to show every open panel, up to the screen's height
- Dragging a Session Stats panel no longer stutters or resizes the window, and there's room below the last panel to drop into the last slot

## 3.134.15

- A ShadowRest doesn't hold combat once a fight is on, so a monster attacking you is fought straight away
- No room re-check every 6 s while ShadowResting beside a monster
- While ShadowResting beside a monster, nothing that breaks stealth goes out until rest-max
- Below the run trigger, a monster that follows you isn't attacked; the flee runs on
- A flee never doubles back into the room it just fled; at the walk's start it runs opposite the walk, avoiding boss rooms and big lairs
- bug reports addressed: paradigm-20260930-192645, paradigm-20260930-192727, paradigm-20260930-193005

## 3.134.12

- A ShadowRest rest goes out as soon as its sneak lands, not seconds later at the next HP tick
- A buff cast mid-ShadowRest no longer reads as rested and re-opens combat at low HP
- bug reports addressed: paradigm-20260930-192045

## 3.134.11

- Sell detours and stash pass-through check a running loop's whole cycle, so a shop / stash room further along the lap no longer gets a needless detour
- A loop starts at its nearest room, partway along a leg if that's closest, instead of walking on to the nearest waypoint
- Auto-deposit trips walk back to the loop's nearest room, like sell detours

## 3.134.8

- A sell detour no longer reads a sale as "sold nothing" and puts the shop on a 10-minute wait
- After selling, a loop walks back to its nearest room instead of to where the detour began
- Unticking Auto-sell on an item clears its sell detour and count too
- Without Utilize shadowrest, a buff cast during a rest no longer re-sneaks just for the rest to end it
- bug reports addressed: paradigm-20260930-182742, paradigm-20260930-182838, paradigm-20260930-182854, paradigm-20260930-182949, paradigm-20260930-183614, paradigm-20260930-184343

## 3.134.4

- Navigation hold reasons (sneaking, looting, resting…) show as chips after the status line instead of flashing in its text
- An ended hold's chip fades out over 2 s, so split-second holds can be read; the engine never waits on it
- Bank, sell, training and @comeback trips show a cyan chip while they run

## 3.134.3

- Leading through a party-splitting `go hole` with one follower (the party disbands) holds for the re-invite — fixed in 3.133.8, now pinned by a test
- bug reports addressed: paradigm-20260930-192042

## 3.134.2

- MegaMUD loop import: leave steps out, add rooms and move rows on the MudPlay side, with the map redrawing as you go

## 3.134.1

- Starter loops: the last MegaMUD loops converted — 15 new Stock loops and 23 new Paradigm loops (Strange Mansion, White Forest, Darkwood wyverns / bugbears, Mithril Mines complete, Misty Swamp and more); loop conversion is complete for both realms

## 3.134.0

- Navigation: a running loop's chip stays on Pause through fights and rests; it reads Go only when you pause it
- Navigation: Run is now Go, with a ▾ for Run (Go with Auto-Combat off) and Sprint (Go in Sprint Mode) until the walk-to arrives, the loop begins, or the Auto-Lair reaches its first lair — also in the route picker, Navigation Management and the rail's right-click menus
- Settings → Other: choose whether stopping a Run turns Auto-Combat back on and stopping a Sprint ends Sprint Mode (both off: they stay off)
- Navigation: Ctrl+click a room on the map to queue it as the walk-to destination (engine idle, or from the loop builder)

## 3.133.8

- Party-splitting teleports (Darkwood vortex, chimes): the leader holds and re-invites everyone on landing instead of walking on alone

## 3.133.7

- Stock: a `stat` no longer marks every listed buff freshly cast (on login or any time), so buff timers aren't restarted
- A stat screen's capture closes on its own prompt every time, not just the session's first
- Stock hit chances follow the game engine: 9–98% (was 8–99%) in Monster Intel, backstab verdicts and the simulator
- Monster HP estimates add regen every 30 s on Stock too (was 90 s)
- Simulator: monster hit spells use their base damage and duration (the game casts them with no level)
- Simulator: on Stock only plain damage hit spells burn; damage-ignoring-MR ones hit once on landing
- Simulator and estimate: Stock rooms hold 15 monsters with death summons placed one by one; death spells that target no one (calls for aid) summon nothing

## 3.133.0

- Combat → Backstab: **Clear hostiles when sneak fails** — running with combat off, a failed sneak into a room inside your Min/Max thresholds stops to clear it, then re-sneaks and walks on

## 3.132.0

- Simulator window: **Start simulating** in the Exp/Hr Estimator section opens it, no estimating needed; simulate any saved loop or the estimator's sketch
- Check against my play and Rank areas are tables in their own tabs; picking a ranked row shows its full result and its route on the map
- Simulator plays sneak backstab openers: a sneaking backstabber opens each fight with the surprise stab
- Rank areas level picker fits a 3-digit level
- bug reports addressed: paradigm-20260930-114254

## 3.131.1

- Combat round totals: new **Cap at monster HP** box; off (the default) counts every hit as printed again, so a killing blow reads in full
- bug reports addressed: paradigm-20260930-104446

## 3.131.0

- Exp/Hr Estimator: Rank areas at level plays your character through a lair tour of every hunting area you can reach from where you stand at that level (level-gated boats, portals and exits judged at that level), safe areas best first
- Your own saved loops rank alongside the areas (★), simulated at that level, with what you actually made on each from your logs
- Pick a ranked row to load its tour or loop on the map; options where you died are listed last
- Ranking shows its progress, keeps the client responsive and can be cancelled; each option gets your Runs × Hours
- The top of the ranking is in the bug report and the program log

## 3.130.0

- Exp/Hr Estimator: Check against my play sets every loop you've run an hour or more at one level (from your program logs) against the simulator at that level (exp/hr, kills/hr, deaths)
- Loop simulation can move your character to another level (HP, mana, Spellcasting and level-scaled numbers follow; higher-level spells drop)
- The check's result is in the bug report and the program log

## 3.129.6

- Simulated monster attacks fire their hit spells when they land (damage, envelops-style burns every 3 s that a repeat landing only replaces with a higher roll, knockdown's defence loss and hold)
- Simulated walk pace defaults to your gear's move speed plus lag (Paradigm) or your Auto-Lair hop time (Stock), and no longer rounds each move up
- Loop simulation keeps your Buffs list up (a mana-regen roll spell rerolled below its threshold, its roll feeding mana regen)
- Simulated fights cast your debuffs, follow death-summon chains and summoning rooms, and credit bosses at exp ÷ regen
- Simulated Health run / hang-up triggers: flee (a hostile you can't hurt included), rest away and come back once recovered; a loaded loop's command delays count
- Simulation readout adds damage taken per hour, flees and hang-ups

## 3.129.0

- Exp/Hr Estimator: Simulate my character plays your real character around the sketched loop (stats, gear, spells, per-monster overrides, heal and rest settings vs the monsters' real attacks and lair timers)
- Reports exp/hr with its range over several runs, kills/hr, the attack / move / rest / meditate split, lowest HP and mana, deaths and spells cast per hour
- Simulation result is in the bug report and the program log

## 3.128.11

- Stock lairs time as Stock does — back Delay to Delay + 1 min after the last kill, not Paradigm's (Delay − 1) min + 30 s — in the room tooltip, map timers, lair editors and exp estimates
- Exp/Hr estimate: a Stock lair room refills all at once off one clock, restarted by every kill in it (a placed fixture's too)
- Auto-Lair and the CURRENT NAV countdown time a Stock lair from its last kill instead of the entry, so a long fight no longer brings it back early

## 3.128.8

- A walk-to that turns auto-combat back on now fights the monster already in the room
- A hand-typed move into an occupied room while sneaking opens with a backstab again
- After training stats (the level-11 train moves you), the monster in the new room is attacked right away instead of seconds later
- Spell Book double-click opens the item that actually teaches the spell (e.g. the scroll of arcane enchantment, not an unobtainable tome)
- bug reports addressed: paradigm-20260930-084435, paradigm-20260930-084955, paradigm-20260930-085259

## 3.128.4

- How did I Die? shows the death scene in its original colours

## 3.128.3

- A monster's mid-fight summon ("shouts for aid!") re-displays the room, so the summoned monster is fought instead of the client resting or looting once the summoner dies

## 3.128.2

- Unobtainable now also lists monsters that can never spawn despite being marked in game (Cygani), and says why each row is there
- Room tooltips and room panels no longer show monsters on the Unobtainable list

## 3.128.1

- Players Seen no longer counts the players in your party

## 3.128.0

- Click a base stat's name on Character Info to see every number it feeds and the stat values where each goes up, with your row highlighted, in your realm's formulas

## 3.127.8

- Level Projection's Stealth column shows your sneak chance beside it: 84 (84%), or 100% from the level of a completed Perfect Stealth quest
- Every Level Projection column header explains its figure on hover, with the Paradigm formula when a Paradigm realm is loaded
- Session Statistics is grouped like the other panels (kills & experience, coin, items), with room below its last row
- Stock min melee damage from STR is doubled and max damage drops below 50 STR in Level Projection and the stat tooltips, as the combat math already did
- Paradigm Picklocks counts CHM (weighted double); Paradigm crit has no 75 cap and adds the low-Combat class bonus (+4 for a Mage down to 0 for a Witchunter)
- Carry weight, magic resistance and crit's AGI term are marked confirmed for Paradigm
- Crit chance in the Workshop Calculators, Monster Intel and the Item Finder now includes the crit your level and stats give, not just +Crits gear
- Settings → General's recent-profiles count box is wide enough to show its number

## 3.127.0

- Drag a numbered waypoint chip onto another room to move it, while building a loop or an exp/hr sketch

## 3.126.22

- Alt+click a room on the map to take it back out of a loop you're building or an exp/hr sketch, or to unmark an Auto-Lair room

## 3.126.21

- After a flee (hit and run or a low-health run), a loop walks back to the room it fled and carries on the lap, re-sneaking, instead of restarting from the nearest waypoint
- Trap disarm odds read disarm / failure (no dmg) / failure (dmg)
- "No combat during an auto-sell detour / auto-deposit trip" flips the Auto-Combat toggle itself, and only once the detour has left the loop's rooms
- bug reports addressed: paradigm-20260929-221352, paradigm-20260929-224330

## 3.126.18

- Route details, the map tooltip and room info show your odds of disarming each trapped exit (disarm ~71%, springs 19%) when you have the Traps skill
- Help explains how Traps (finding) and disarming work, and that +Traps gear helps finding, not disarming

## 3.126.17

- Windows updates swap the program in by renaming, so a client still closing or opened mid-update can't crash on a half-copied MudPlay.exe
- Profiles and shared realm files load reliably with two clients on one realm on Windows (a briefly-locked file no longer fails the load)
- A startup profile that fails to load says why on the terminal instead of silently opening the default profile
- A character open in one client follows a realm move made from another client's Profile Management, instead of saving its old realm back over it
- A failed update leaves MudPlay-update-failed.log beside the program, and the restored client points you to it
- Loops disarm trapped exits (or hand them to a capable party member) before stepping through, re-sneaking after the disarm, instead of walking into the trap
- bug reports addressed: paradigm-20260929-215833

## 3.126.13

- A party follower sends @ok only once its HP / mana hold at rest-max, and re-asks @wait at most every few seconds — no more @wait / @ok bursts when HP bounces across the rest floor
- The combat round-totals table is no longer mistaken for a `look` at another player
- bug reports addressed: paradigm-20260929-233636

## 3.126.11

- The Party window's title names your own character and HP (Party — Cidir (100%)) instead of the leader's

## 3.126.10

- Party members who announce @held get your Cure Holds spell (curp) cast on them, first among party cures
- A weapon that has no effect no longer re-swings forever when the alternate weapon can't come to hand — it falls back to a spell or moves on
- bug reports addressed: paradigm-20260929-230346, paradigm-20260929-230446

## 3.126.8

- Combat round totals: same-named monsters either stack on one row with a count (muckworm x3, the default) or get a row each (muckworm #1, #2…)
- Combat round totals count a monster's damage taken, and the dealer's dealt, only up to the HP it had left

## 3.126.5

- After a buff cast breaks sneak, the next move waits for the re-sneak instead of going out first
- Auto-engines reset to your base modes only when a walk-to actually arrives, not when a bank / sell detour replans it mid-route
- bug reports addressed: paradigm-20260929-185544, paradigm-20260929-191106, paradigm-20260929-191251

## 3.126.2

- Settings → Cash + Items: "No combat during an auto-sell detour" and "…during an auto-deposit trip" walk past hostiles until the detour is back on the loop

## 3.126.1

- Combat round totals credit a damage shield's hit back (hellfire shield, shockshield, spikes, counterstrike) to the shield's wearer instead of unknown

## 3.126.0

- Events: every event now has a Then step — go back to what was running, start a loop / Auto-Lair, walk somewhere, or fire another event
- Events: loops and Auto-Lairs started by an event can stop after N laps, N minutes, a boss-timer moment (any column hitting 0, a kill, a cleanup reset), or conditions holding
- Events: new Boss trigger (any Bosses-tab timer column hitting 0, a kill, a cleanup reset, N minutes early) and Wait, Rest up and Bank trip actions
- Events: existing events convert on first load, keeping what they did (a walk-to goes back, anything else stops)
- Bug report lists every event's full settings, whether it's disabled or auto-disabled, its next fire, and the event running now

## 3.125.16

- Monster Intel: the working line under the highlighted Your Matchup row is readable (lighter grey on the highlight)
- Monster Intel: with Backstab picked for Est. Rounds to Kill, round 1 is the stab and later rounds are normal attacks, so Max rounds to kill above 1 lists monsters that need a follow-up
- Discarded coin drops what your inventory says you carry, one drop at a time; a refused drop re-reads your inventory
- bug reports addressed: paradigm-20260929-183044, paradigm-20260929-183240

## 3.125.13

- Party "Return distance" now also caps how far a leader backtracks for a bare @comeback; the separate Settings → Other backtrack box is gone

## 3.125.12

- Game Data item and monster windows: options grouped by what they do, every box explained on hover, no splitter to drag, and they remember their size
- Game Data monster overrides: Debuff lists only debuffs, Spell / Alt spell (were Normal / Alternate) list only attack spells, and a spell of the wrong kind blocks Save
- Monster Spell / Alt spell and Debuff overrides can name a room spell, which is cast with no target

## 3.125.8

- Settings → Combat: "Only my totals" replaced by Me / Party / Other players / Monsters boxes that pick which round-totals rows print (none ticked prints nothing; updating with round totals on starts all four ticked)

## 3.125.7

- Every window's menu, hotkey and toolbar entry opens it, brings it forward when buried, or closes it when already in front
- Settings saves on that close, like OK
- Raising a window now brings it above the others on Linux window managers that ignored it

## 3.125.6

- Settings → Combat: new "Only my totals" option under Show combat round totals prints just your own row each round
- Round totals list you first, then your party, then monsters, biggest dealer first in each
- A party member's room spell is credited to them on every monster, not to unknown
- A leader holding for a dropped member now walks to pick them up when they ask, instead of staying put
- bug reports addressed: paradigm-20260929-161536

## 3.125.2

- A loop resumed from the toolbar or a hotkey after a Navigation pause no longer stays drawn as the red builder line
- bug reports addressed: paradigm-20260929-125946

## 3.125.1

- Leading through a party-splitting teleport (Darkwood's vortex) no longer sends you back for the followers it drops; they're re-invited where you land

## 3.125.0

- The client now spots a game prompt that doesn't match Settings → Statline — Default included, any prompt text, all session — and resets it (`set statline full` on Default)
- A mismatch the reset can't fix shows a terminal notice and a status-bar warning; HP can't be read until it's fixed
- Bug reports carry a Statline section (editor command, live prompt, reset progress)
- The prompt parser reads mana up to four digits, like HP
- Settings → Statline warns (and asks before saving) when a custom statline leaves out current HP, current mana or the resting flag, or runs numbers together
- Custom statlines read mana under any label or none (mana vs kai comes from the stat screen), with forgiving spacing
- bug reports addressed: stock-20260929-111956

## 3.124.0

- Spells tab: new Seed column shows when a spell's message differs from the shipped seed (text edited, fields edited, yours only, removed)
- Spells tab: new Differs from seed filter lists only those spells
- Spells tab: Compare with seed… shows your spell messages beside the seed's, field by field, and puts any you pick back to the seed (deleted seed messages can be restored)

## 3.123.4

- The Game Data Browser's Toggles column sorts like the other columns

## 3.123.3

- A rest a regen tick finished before the game confirmed the sit no longer swaps in the pre-rest set, so the walk doesn't carry rest gear into the next fight
- The pre-rest set goes on before `rest` is sent, so the swap can't break the rest and restart its timer (meditation keeps the gear-after-sit order)
- bug reports addressed: paradigm-20260929-115648

## 3.123.1

- Your message edits are kept on top of the shipped messages, so seed fixes still reach every message you haven't changed
- Added monster names are kept on top of the shipped monster list the same way
- Older per-set message files convert automatically on first load (old file kept as messages.json.pre-delta)
- Changing only a message's flags or links no longer detaches its text from the seed

## 3.123.0

- Party members' HP moves between `par` polls: damage seen on them comes off, heals seen landing on them go on
- Heals without a printed amount count the spell's average at the caster's level (lowest level when unknown)
- `par` and @health replies reset the estimate; party heals react within the round
- Bug report shows each member's HP estimate against the last `par`
- A member's drain heals them by the damage it did
- Close wounds is no longer counted as damage dealt to the member it heals

## 3.122.12

- Session Stats shows Exp needed (with the target level) and Will level in, off the same countdown as the status bar TNL
- Time Analysis gains Sneak % (rooms entered sneaking where it held) and Walk (average seconds per step); loop laps move there too
- Session Statistics value / coins / items table: Collected, Deposit/Sold and Stashed, plus Income rate by value and by coin count
- Deposits and stashes you type by hand count too; bank deposits now count under Deposit/Sold, not Stashed
- Each section's Reset clears exactly the lines under it

## 3.122.6

- Sell detours: a shop that just didn't sell an item is retried after 10 minutes instead of being written off for the session; only a refusal or an unreachable shop sticks
- Round totals: your room spells credit every monster in the room, and monster HP estimates drop for each
- Necromantic bolt's drain counts toward the bolt's own damage in Session Stats, not as a proc
- Mage dragonfire and arcane assault damage lines are recognised as your spell (arcane assault's Paradigm seed wording fixed)
- The update window lists every version you're skipping, and nothing merged after the release you're downloading
- bug reports addressed: paradigm-20260929-060520, paradigm-20260929-063213

## 3.122.2

- Session Stats: backstabs keep their own landed / failed rate; Hit / Miss / Crit rates cover regular attacks only
- A backstab that misses or loses its sneak counts as a BS miss, not a regular miss

## 3.122.1

- Session Stats reads the round-totals ledger: every proc of yours counts, and any spell your class knows gets its own row instead of counting as a swing
- Session Stats Defense shows the blows that hit you: count, damage range, average and hit rate
- Bug report captures the Session Stats combat figures

## 3.122.0

- Your profile saves which windows are open and reopens them where they were when you load it; loading another profile matches its windows
- The Game Data Browser remembers its position
- Weapon procs in the round totals go to whoever just hit that monster, not unknown
- Fixed a crash when a boss kill was logged while a Bosses grid cell was being edited
- bug reports addressed: Crash-20260929-045332, paradigm-20260929-043055

## 3.121.0

- `look <monster>` prints its max HP, its wound band and HP range, and a best guess from the damage it's taken and its regen: `[large orc: 100 HP, Sev: 30-49, ~41]`
- The status bar's TGT HP shows the look's range with the best guess in brackets, following the damage after the look

## 3.120.0

- **Show combat round totals** works: after each round it prints a table of what everyone in the room dealt and took, plus an unknown row
- Poison ticks and other damage nobody dealt count only as damage you took
- Round totals and the Wire Inspector read every damage wording the engine uses (traps, falls, songs, "causing N damage"), and label the smash penalty
- A fall (failed jump) makes navigation re-check where you landed instead of assuming the planned room
- Session Stats' per-round damage counts only your own damage, no longer party members' hits or monster spells
- The Wire Inspector's Classified pane shows who each damage line was credited to, and the bug report carries the last 10 rounds
- The client's own yellow notices are never read as a monster arriving (a notice naming a dead monster made combat re-attack it)
- Auto-sell and sell detours count a stacked entry ("2 crude stone club") as every copy in it, so "Detour to sell if above" is reached
- A sell detour that's due but doesn't go says why in the program log and bug report
- "Detour to sell if above" left blank means no detour (a red warning shows beside it); 0 goes once above Min. to keep
- After a level-up, the Default-gear check waits for auto-train's `stat` instead of sending a second
- bug reports addressed: paradigm-20260928-230226, paradigm-20260928-230456, paradigm-20260928-231225, paradigm-20260928-231447, paradigm-20260928-231609, paradigm-20260928-232024, paradigm-20260929-015929, paradigm-20260929-021448, paradigm-20260929-003750

## 3.119.3

- Walks and loops notice a refused room command ("You cannot do that right now!", a level / alignment / item check) at once, retry once, then re-plan
- Gate refusals (level caps, permission, item, alignment, timed exit) no longer leave a walk waiting on its stall timer
- Toll shortfalls and item / ability exits' own refusal lines are recognised; an NPC who refuses a transport isn't asked again

## 3.119.0

- Auto-sell sells as soon as you walk into a shop that trades the item (no `list`), keeping Min. to keep when it's above 0 (0 = sell all)
- New item option **Make detours to sell this item**: a walk, loop or Auto-Lair turns aside to sell once you carry more than **Detour to sell if above**, at the shops you tick **Sell here**
- Rest / heal / flee percentages use your max HP and mana from a `stat` taken in your Default gear, re-read only after a level-up or a Default-gear change
- An `exp` screen no longer overwrites your max HP / mana with an older `stat`'s numbers
- "Meditation will not help at this time" counts mana as full; a follower swaps back to Default, re-checks, then sends @ok
- bug reports addressed: paradigm-20260928-223148

## 3.118.7

- Heals wait for a round's hits to finish landing before picking Minor vs Major, so the round's one cast isn't spent on the wrong tier
- Emergency heal fires the moment HP crosses its trigger mid-round instead of being locked out by an early Major/Minor heal
- No more doubled heal in one round ("already cast a spell this round")
- bug reports addressed: paradigm-20260928-131549

## 3.118.6

- Typed commands that end a sneak (search, doors, gear, casts) now count, so buffs aren't held on a sneak you'd already broken
- A buff held while sneaking goes out in the next NPC-free room: the walk pauses, casts, re-sneaks and carries on
- A buff held for a backstab goes out as soon as the backstab round is over, before the re-attack
- Walking out of a boss's room (e.g. `go manhole`) no longer starts its respawn timer
- Attack last re-announces after every announce that lands after yours (once the burst goes quiet), so you really land last
- New Settings → Other option: only auto-invite players seen while navigation is running
- bug reports addressed: paradigm-20260928-163051, paradigm-20260928-163621, paradigm-20260928-165844, paradigm-20260928-165954

## 3.118.0

- Monster Intel highlights the attack picked for Est. Rounds to Kill in Your Matchup
- Backstab gets a one-stab verdict: your minimum stab after the monster's DR vs its HP, to-hit against its backstab defence
- A sure one-stab kill must also land at the game's ceiling (100% Paradigm, 99% Stock); Backstab as the rounds pick reads 1 or —
- Backstab is worked out with your Backstab gear set's weapon
- **Apply Buffs** counts your own offense buffs (e.g. shadowform) in Monster Intel as if they're up
- Saving Settings → Other no longer resets Monster Intel's attack and debuff picks

## 3.117.14

- MegaMUD loop import review: **Display on map** draws the recording's moves and our conversion in two colours so you can see where they part

## 3.117.13

- Walking somewhere new now calls off a party member backtrack, instead of each later walk heading back toward where the party split (e.g. a token)
- Using a transport token by hand stops the walk / loop / lair where you land, and the members it drops aren't backtracked for
- A token route from a route card waits for the party to token across, then continues; Stop or a new walk abandons it (Navigation shows it as running)
- Reset States stops every engine and clears their pending walks, detours, recoveries and holds; auto toggles untouched
- Settings → Other: how long the Navigation map holds a browsed view before following you again (default 15 s)

## 3.117.9

- Map right-click: **Center on Destination** jumps the view to where the current walk ends (walk-to target, loop start or next lair)

## 3.117.8

- After opening a door the walk re-sneaks and handles a monster that just walked in before stepping through
- bug reports addressed: paradigm-20260928-125823

## 3.117.7

- Game mechanics reference: how robbing players works on Stock (refusals, Thievery roll, what gets stolen, the evil record)

## 3.117.6

- Monster Intel lists only monsters placed in the realm, matching the Game Data Browser (no Unobtainable records)
- A lowered Max Rnds to Kill also hides monsters the chosen attack can't kill at all
- A door that shuts while you stand in the room ("The door to the north just closed.") is opened on the next move instead of bounced off
- Doors others open, close or re-lock in your room, and lever exits that open or shut, are tracked; an already-open lever exit is walked straight through
- When the game won't let you bash, the door is picked or keyed instead of bashed forever; a key that doesn't fit fails at once
- bug reports addressed: paradigm-20260928-105509, paradigm-20260928-110224

## 3.117.2

- A loop no longer stands still being hit after a reconnect: a fight hold in a room the loop doesn't attack in is released within a second
- bug reports addressed: paradigm-20260928-130856

## 3.117.1

- 35 more MegaMUD loops in the default loop set (15 Stock, 20 Paradigm), converted with the new importer and verified walkable

## 3.117.0

- MegaMUD `.mp` import review: the file decoded (header, path details, every step's options and action) beside the MudPlay loop it becomes, one row per step
- A step that won't translate leaves a blank line instead of failing the import; set a room on it, then Verify loop in MudPlay checks our navigation walks the whole loop before Accept
- Start rooms found from the `-map room` hint (or the Rooms.md it asks for) when the start room's exits changed; Ctrl-Z-terminated and header-less files now read
- New per-room loop options: Rest up here (HP) and (mana) — rest to rest-max there before moving on
- A Stash column adds a step's room to your stash rooms on Accept, ticked already where MegaMUD marked a stash point

## 3.116.41

- Dropping (or selling, giving away, using up) the last copy of a charged item forgets its charges instead of looking at the one on the floor
- bug reports addressed: paradigm-20260928-053429

## 3.116.40

- A reconnecting follower's `@comeback` now waits (up to 5 s) for its room to confirm and sends it, so the leader walks straight there
- A leader honours the `@comeback` of a member who just re-entered the realm, instead of refusing it as not allowed
- A leader backtracking for a member heads for their room once they send it, and one that gave up still recovers them and resumes afterwards
- New Party setting *If leading, accept @comeback for* (default 2 min); a follower offline longer sends no `@comeback`
- bug reports addressed: paradigm-20260928-074527

## 3.116.38

- A party leader's reply to your `@goto` draws their route on the Navigation map, like an `@path` reply

## 3.116.37

- Auto-Sneak keeps the sneak: gear swaps, searches, light changes, in-between spells, optional rests, invites and chat wait until a backstab fires, or until a room with no NPCs, then re-sneak
- Fleeing on the health gates, the emergency heal fires before the re-sneak
- Gear for the next room goes on before the sneak; a command that ends the sneak makes the next move re-sneak; replies go by telepath while stealthed
- ShadowRest (race or class) sneaks before resting; a poisoned Paradigm character meditates instead of waiting out the poison

## 3.116.33

- A pre-attack debuff now waits until after the backstab (a cast ends the sneak, so it ruined the surprise)
- An attack spell in a monster's debuff override is blocked with a log warning (it was overwritten by the attack behind it and never landed); use the attack-spell override
- After a backstab, the round's attack spell is announced once, not twice
- bug reports addressed: paradigm-20260928-030642, paradigm-20260928-031828, paradigm-20260928-032724

## 3.116.30

- Stock mana-regen rerolls read the roll back off the natural mana tick, even while meditating, and take the same rolled-value threshold as Paradigm (old tick thresholds convert once)
- The reroll accounts for gear-set swaps, and the Add-buff dialog lists the roll each Stock mana tick needs
- Mystics' Spellcasting now shows in the Level Projection (a flat 500 plus level and magery tier, matching the game)

## 3.116.28

- While you're afraid, navigation waits for the fear to wear off and the map follows the fear's random moves
- Fear no longer shows as held: the fear message seeds drop Movement prevented, so no Held chip or @held to the party
- Leading a party through a room teleport that's a whole-party spell (e.g. the duergar lord's) no longer relays it or re-invites — everyone moves together
- Spell Book's Success % legend shows the realm's cap (Paradigm 100%) and notes your spell damage bonus
- Evil-only gear and spells now need Outlaw or worse, and an evil-only item's number is checked against your evil points (exact on Paradigm; on Stock, learned from a refused equip)
- CP Allocation no longer lags or churns the disk while you add rows or change CP: the plan saves once you pause, and the Level Projection stops re-reading every room per edit
- GAME_MECHANICS: settled — `*Combat Off*` on both realms, Paradigm's reply to attacking a monster that's gone, Saint treated as Good, how fear traps or runs you, and which teleports split the party (from the Stock DLL)
- GAME_MECHANICS: Lawful Evil aggression on Paradigm, freedom fully clearing knockdown, no searching while engaged, =x at any HP
- Confusions that have no fumble message of their own (e.g. Stock mesmerize, blink, hypnotic hands; card-void, rainbow2) now recognize the engine's default `You look around stupidly and do nothing!` fumble in the message seeds
- GAME_MECHANICS: how the engine picks a confusion's fumble line, Paradigm's search-while-engaged refusal, searches always finding stashed coin, Stock statline options and item-charge countdown
- GAME_MECHANICS: settled — Stock max HP and regen (checked against the DLL), attack order, re-summoning trigger monsters, item charges, drop/drag wording and coins at death on both realms; which message lines Paradigm can change
- GAME_MECHANICS: charm rules from the Stock DLL (your level vs the monster's CharmLVL, duration, what a charmed monster does); Paradigm HP regen divisor; coins don't spread

## 3.116.20

- Your +Spell Damage % now counts in the Spell Book, Monster Intel and the Game Data spell calculator (Stock: damage spells; Paradigm: drain and heal too)
- Game Data spell calculator follows each realm's order and rounding, with a spell damage bonus input
- Paradigm: Spellcasting above 100 adds 1% spell damage per 50
- Monster Intel prices attack spells by their expected damage a round: the average, cut by the monster's magic resist and its chance to resist outright
- GAME_MECHANICS: spell damage compared for Stock and Paradigm, with sources

## 3.116.16

- Paradigm Mystic punch / kick / jumpkick damage no longer adds a strength bonus (Paradigm's strikes have none)
- Stock bash and smash take a monster's damage resist off before the ×3 / ×5, so Monster Intel counts armour 3× / 5× against them
- Backstab follows each realm's engine: Stock adds your accuracy-ability bonus and level-scales race-only stealth; Paradigm counts +min damage and swaps a backstab whose min outgrows its max (Stock raises the max instead)
- Workshop calculator's Paradigm martial-arts range counts +min damage
- Item Finder's Find Best for backstab min / max tries pushing each end of the range and keeps the better set, so it catches a min / max flip that no single piece shows
- GAME_MECHANICS: martial-arts and weapon / bash / smash damage compared side by side for Stock and Paradigm, with sources
- GAME_MECHANICS: how quest stat rewards combine on Stock (`giveability` keeps the highest, `addability` stacks) and Paradigm (all stack)
- GAME_MECHANICS: backstab accuracy and damage compared for Stock and Paradigm

## 3.116.12

- Failed hides on Stock are recognised (Stock puts a space before "You don't think you are hidden.")
- The walker waits out blindness before searching for a hidden exit, instead of stalling on "You are blind."
- Monster Aggro calculator: Stock lawful-evil monsters attack Seedy characters and spare Outlaw and worse
- Stock rest regen countdown uses the engine's 21 s tick
- Paradigm Mystic punch / kick / jumpkick damage follows the server's formula (no rounding, no flat +1, +min damage counts)
- A downed partymate is held for as long as their climb back to positive HP can take (from their HP, or the realm's death floor), then re-invited once they're up
- GAME_MECHANICS: Stock engine facts (10-affect cap refuses the 11th, Blur AC by armour worn, bleeding out and aid, room item slots and stacking, party rank modifiers, meditate timing)
- GAME_MECHANICS: Paradigm server formulas (evil points from attacking, backstab accuracy and defence, damage per round, exact Blur AC, Mystic strike damage)

## 3.116.6

- The title bar shows the BBS and realm (BBS:realm) of the loaded character
- File → Recent profiles show each character's BBS and realm
- Your alignment comes from your row in the realm's player list again (a `who` updates it), so Good/Evil-only gear and spells gate without a `who` every session
- MudPlay asks the game for your alignment (`pro` on Paradigm, `who` on Stock) when a gear set disagrees with it, or when the game shows it moved — no timed checks
- On Stock, Seedy wears gear as Neutral and the "not Neutral" item flag is ignored, matching the Stock engine
- Gear taken off by an alignment change, a refused wear, a victim's forgive, or the dark-cloud line while Good all trigger that check

## 3.116.0

- A BBS can host several named realms (Settings → BBS + Display): each has its own game data, game-menu commands, death floor, boss cleanup time and runic currency name
- What you collect while playing (players seen, room blacklist, leaderboard, Roomba labels and sightings, quest edits, boss timers, realm game-data edits) is kept per realm, shared by the characters playing it
- Characters are put on a realm under Settings → BBS + Display or Profile Management; an existing BBS becomes one realm holding its current settings and data
- The "Only for this BBS" game-data tier is now "Only for this realm"
- Profile Management is laid out as BBSes → Realms → Characters: add, rename and remove realms, pick a realm's game data, and move characters between realms and BBSes
- Removing a realm deletes the characters on it and its collected data, after a confirmation that names them
- A realm's settings in Settings → BBS + Display sit in a frame in that realm's own colour, listing the characters that play it
- Load in Profile Management closes the window once the character is loaded

## 3.115.12

- Good-only / Evil-only gear is no longer flagged "unable to wear" from a stale alignment: your alignment only counts once a `who` shows you this session (a same-named character on another realm of the same BBS was overwriting it)
- bug reports addressed: paradigm-20260927-134201

## 3.115.11

- Health, Spells and Party tabs get the combat-profile chips at the top, with add / remove, so profiles can be switched, compared, added and removed from any of them
- The Party tab's party healing and party bless follow the chips like the other tabs, instead of waiting for Apply

## 3.115.8

- A disarm that sets the trap off is recognised by every trap's own failure line, on both realms (Stock's walker no longer stalls on one)
- The Stock engine's exit refusals (spell, item, level, alignment, timed, add-on, dragging, closed door, too stunned) count as a refused move instead of stalling the walker
- "You took N damage." is no longer read as picking up an item
- Attacks and attack spells hold while you're feared; debuffs, heals, buffs and cures still go out
- A rest refused while poisoned waits for the poison to clear (or retries shortly) instead of leaving you standing
- "Meditation will not help" (mana already full) switches to resting instead of waiting on the meditate
- A disarm with no recognised reply is handled like a trap that went off, and the lines it got are logged for the bug report
- Each "Include in combat profile" group sits in its own profile-coloured border with the checkbox inside; unchecked, the border goes away (Party tab included)

## 3.115.0

- Every combat-profile group in Settings gets an "Include in combat profile" checkbox: uncheck it to share one set of values across every combat profile
- When running away, self bless timing, party healing and party bless now swap with the combat profile
- The Party tab refreshes after a combat-profile switch is saved, and its unsaved edits stay with the profile they were made on

## 3.114.5

- Saving the Combat, Health or Spells tab no longer resets combat profiles on the next launch: every profile's Health, spell picks, weapons, action order and backstab settings were being overwritten with the active profile's

## 3.114.4

- @trap and the walker disarm a trap directly with `disarm trap <dir>` instead of searching for it first; the dead "@trap max searches" setting is removed
- A failed trap disarm is retried up to "@trap max disarms": Paradigm then stops the walk, Stock (whose failure line also means "no trap") then walks on; Paradigm's "Your command had no effect." means no trap, and the walk carries on

## 3.114.2

- Hit and Run tactics now also runs when the sneak breaks on the way in or the backstab misses (no surprise), not just after a backstab lands; it only stays when a backstab kills the lone target
- Run if BS fails greys out while Hit and Run tactics is on, since Hit and Run covers it
- bug reports addressed: paradigm-20260927-125039, paradigm-20260927-125252

## 3.114.0

- Events: new When trigger that fires once your character reaches a state (money in a coin type, encumbrance %, experience, level), compared with ≥ ≤ > < = ≠; list several conditions and it fires when all hold, once per crossing
- Events: new Roomba action starts a Roomba sweep (Sort or Inventory only)

## 3.113.2

- Auto-combat no longer attacks a monster that enters the room you're leaving as you step out (it sent `bs <rat>` into the next room); the room you arrive in decides
- Sneaking with Auto-Sneak, buffs and cures wait until you've arrived in a room instead of going out mid-step, where they broke sneak in the room you were entering
- bug reports addressed: paradigm-20260927-095328, paradigm-20260927-121050

## 3.113.0

- Auto-train confirms your purse with `i` before it travels, so a stale coin count no longer sends it to a trainer it can't pay; while you're clearly short it doesn't keep re-reading
- A trainer's "not enough money" refusal re-reads the purse and fetches the difference from the bank once; if nothing covers it the run backs off instead of walking back and forth
- Auto-train keeps your Settings → Cash keep-on-hand amount: it tops up from the bank rather than spend below it, and under the floor it withdraws enough to restore it and pay the bill
- When your purse is short, auto-train checks your bank balance with `bank` once a session, so it can plan a withdrawal instead of giving up
- New Settings → Auto-Trainer "When short on cash": fetch from stash rooms and/or a bank, pick one bank room (branches listed separately) or stash room, or don't fetch and keep looping until the purse covers it
- bug reports addressed: paradigm-20260927-105726, paradigm-20260927-105932

## 3.112.3

- Dark rooms: auto-combat reacts to a monster that only misses, and to one with a proper name (no leading article)
- Dark rooms: the attacker's name is matched against game data longest-first, so an attack line's verb isn't read as part of the name
- A target the server refuses with `You do not see <X> here!` is dropped, as `You don't see` already was, so a dead or departed dark-room target no longer blocks every later reveal
- Bug report shows the dark-room watcher's last reveal and last hold-off reason

## 3.112.2

- Character Info, Calculators and Monster Intel: Paradigm accuracy and dodge keep the light-load bonus at exactly 33% encumbrance, matching the game's `stat all` (it was 11 accuracy / 7 dodge low there)
- Gear Finder: the Find Best dropdown keeps a steady width instead of resizing to each criterion as you scroll through them

## 3.112.0

- Item Finder: new Backstab attack type — one strike with a backstab-capable weapon
- Item Finder: Dmg/Rnd column (average damage per round for the selected attack, crits included) and Est. BS Dmg column (your backstab min-max and average per weapon)
- Gear Finder: Find Best by computed Backstab Dmg (min / max / avg) and by Damage / Round for the selected attack

## 3.111.29

- Clearer Run if BS fails tooltip and Help: what it covers, when it holds back, and how it pairs with Hit and Run tactics
- Settings → Combat: backstab options grouped under Do BS attacks (greyed out while it's off); the combat-off stealth-running option sits on its own
- Settings → Combat: Kill all engaged moved inside the combat-profile box, since it's saved per combat profile
- Settings → Combat: the Spell combat table fits inside its combat-profile box (the "= mana / %" column no longer spills past it)
- Hit and Run no longer runs from a room your backstab couldn't (broken sneak) or didn't (no surprise) work in; that's Run if BS fails' call alone
- After a backstab round, if the target is still up and you're not running, the round's attack is re-announced (a spell, or `a <target>`), with the default attack timing
- The post-backstab check waits a beat for the round's kill lines, so it doesn't run (or `break`) from a monster the backstab already killed
- A flee holds the loop / walk until it lands even when combat already had it paused, so the route can't step on top of the flee
- Settings → Combat's weapon boxes follow the Default gear set when it's changed in the Workshop (Update from live etc.), and Save no longer writes the old weapon back
- Auto-train logs its trainer choice with every candidate's step count or skip reason, and the bug report shows it; equal-distance trainers go to the cheaper one
- Stopping or replacing auto-train's walk to the trainer (Stop, or your own walk-to) cancels the run and leaves the loop stopped, instead of restarting the loop from wherever you walked
- bug reports addressed: paradigm-20260927-023118, paradigm-20260927-023144, paradigm-20260927-023326, paradigm-20260927-023516, paradigm-20260927-030929, paradigm-20260927-032602

## 3.111.19

- A step waits for the sneak to take (retrying up to 15s), including a loop's first step, instead of walking in unsneaked
- Entering a room without the game's "Sneaking..." line counts as a broken sneak: no backstab, and Run if BS fails / Hit and Run react
- A failed backstab only runs if something's still standing after that round, so no `break` + run when the swing killed it anyway
- Fixed a crash on startup from the new sneak wiring
- bug reports addressed: paradigm-20260927-013820, paradigm-20260927-013856, paradigm-20260927-014032, paradigm-20260927-014105, paradigm-20260927-014325, Crash-20260927-015959

## 3.111.13

- New Combat option "Hit and Run tactics": never fight without a backstab. Once a backstab lands, anything still standing is run from, and so is any fight that would open with a plain attack (a walk-in, a chaser); the loop re-sneaks and comes back to backstab again
- "Give up and fight after N runs" (default 3) caps the runs between backstabs
- A flee that starts while a move is still landing waits for it, then runs back from the right room (no more fleeing off the loop)
- With Auto-Sneak on, the route waits out the post-combat sneak cooldown (retrying sn) instead of walking on unsneaked
- Hit and run: a monster that walks in during the backstab is run from once it lands (no stray attack + break first)
- Loops no longer fail after repeated flees: a deliberate retreat isn't counted as a lost position
- Flees only send `break` when you're actually engaged (no "Your command had no effect" after a backstab kill)
- The sneak sent on arrival holds movement until the game answers it, so a resuming route can't walk in unsneaked
- Hit and run: a fight that starts while a run is already under way doesn't attack or spend another run
- After a flee the loop re-plans straight from the room it landed in, with no `rm` check (no more "getting lost" pauses each lap)
- A flee only counts as landed on a real arrival somewhere new, so it can't "finish" in the fight room and swing at the monster it's running from
- Every flee waits to land before the route resumes, one flee runs at a time, and nothing is engaged on the way out (no stray `bs` landing in the next room)
- A flee whose move is refused stops where it stands instead of hanging; a held run is dropped when the move carried you out of the fight
- A sneak that takes clears an earlier loud entry, so a clean sneak-in isn't mistaken for a failed one
- Picture emotes in the Conversation window are drawn a bit larger, so they're no longer squashed to text height
- bug reports addressed: paradigm-20260926-222210, paradigm-20260926-230605, paradigm-20260926-230835, paradigm-20260926-233241, paradigm-20260926-233357, paradigm-20260927-000454, paradigm-20260927-000542, paradigm-20260927-003231, paradigm-20260927-003304, paradigm-20260927-010144, paradigm-20260927-010239, paradigm-20260927-011624, paradigm-20260927-011659

## 3.110.18

- Flee no longer gives up at a loop's start room: it falls back into the room you came from, and runs again if it lands on a monster while still under run-if-below
- Equipment Manager: new Clear all button empties the selected gear set
- Equipment Manager: ⚠ can't-wear marks clear when Update from live (or @equip … update) empties or re-picks the slot
- Run if BS fails now also runs when your sneak breaks on the way in ("You make a sound…"), instead of opening with a plain attack
- bug reports addressed: paradigm-20260926-221012, paradigm-20260926-221353, paradigm-20260926-222210

## 3.110.14

- Profile Management: New… starts the draft on the BBS you have selected, and Save As… names it there
- Profile Management: new Copy button duplicates a character under a new name on the same BBS
- Paradigm: one-use items that don't recharge (learn-spell scrolls) are no longer looked at for charges
- bug reports addressed: paradigm-20260926-220239

## 3.110.11

- Drop All / Hide All / Equip toolbar ▾ only changes what the button does; nothing is sent until you click the button
- Equip All / Equip Now no longer fill an empty off-hand from your pack under a two-handed weapon, including one they just wielded
- A follower left behind by a hold (can't move) is no longer walked away from: the leader backtracks, re-invites them and holds for their @ok
- A follower left behind right after their own @ok gets the full wait window next time; that @ok is ignored
- Too heavy to move (e.g. frail cut your carry max) now telepaths the leader @wait (too heavy to move), and @ok once `i` shows you back under your max
- Cash + Items: new "Don't collect / get item past 90% encumbrance" gates, to load up but keep headroom
- `@loop send` with no name offers the loop you're running instead of refusing
- Recovery's wait for a re-invited member to follow again now uses "If leading, wait only" instead of a fixed 20s
- bug reports addressed: paradigm-20260926-194514, paradigm-20260926-195517

## 3.110.6

- Action menu: Drop, Hide and Equip are submenus; Equip can wear any of your six gear sets
- Drop All / Hide All / Equip toolbar buttons: the ▾ now picks what the button does (and does it once), saved per character; a keybind on the button follows the pick
- Terminal right-click menu can hold ready-made Drop ▸ / Hide ▸ / Equip ▸ submenus, or just the single actions, including each gear set

## 3.110.5

- Ancient Galleon, Black Ice Cavern, Burning Plains, Chaotic Isle, Darkened Tunnels and Pirate Galleon are areas of their real region, not landmasses, so the Landmass column and filter no longer list them; the temple landmass is named Dinos

## 3.110.4

- Monsters the game marks out of play (In Game = 0, sysop-only or test NPCs) leave the Monsters table and are listed in the Unobtainable table instead
- Unobtainable table now covers Monsters as well as Items, with a Kind column and HP / Exp / Avg Damage / Alignment for monsters
- Game Data tables' Filter… box searches when you press Enter instead of on every keystroke, and each search is a single pass over prebuilt row text — no more lag typing into Monsters

## 3.110.2

- Monsters filter sidebar gains a Location section: Landmass / Region / Area dropdowns that narrow each other, with (not set) to find unfiled monsters

## 3.110.1

- Help search no longer hides topics: matching topics are highlighted and opened in the contents, every match in the open topic's text is highlighted, and the page scrolls to the first

## 3.110.0

- New `@hide-all [full|coins|keys]` and Hide All / Hide Everything / Hide Coins / Hide Keys actions (Action menu + a Hide All toolbar button): the Drop All sweeps, stashed with `hide` instead of dropped
- `@equip <set>` replaces `@equip-<set>` (the dashed form still works); sets answer to default / backstab / resthp / restma / moving / bossing
- `@equip <set> update` saves what you're wearing into that gear set

## 3.109.0

- An `@path` reply (e.g. from your party leader) draws their route on the Navigation map, CURRENT NAV rows and status line in cyan under a FOLLOWING badge, planned from the reply alone
- The drawn route matches the steps they report left — trying teleports, gate items, avoided rooms and level/toll gates when your own route differs — and shortens as you follow

## 3.108.0

- Monsters table gains Landmass / Region / Area columns, filled for every Paradigm monster with a spawn room or a known summoner
- A monster's record has Landmass / Region / Area type-ahead boxes for anything the shipped data leaves unset, saved to the tier you pick

## 3.107.19

- On Stock, a whole-party buff that removes one of your self-buffs one way now layers with it (party buff first) instead of stopping the self-buff
- Spell Book Success % caps at 100% on Paradigm (98% stays for Stock)
- NPC `ask` commands (guardian doors, ask-transports, item givers) send the NPC's full name instead of only its last word
- A monster counts as a boss only when its GameLimit is 1, so placed fixtures like the stock barmaid are treated as instant respawns again
- CLAUDE.md gains a guide to using and editing GAME_MECHANICS.md

## 3.107.15

- GAME_MECHANICS.md reorganised into 16 subject chapters with a linked contents list; duplicate and scattered entries merged into one topic each
- Every topic now carries a status line (confidence, date, source, realm) and a Client use list; stale notes reconciled against the current code; contradictions settled with user-confirmed answers, game data and code (realm splits, mana per fire, portal and spell-700 data, and more)

## 3.107.14

- Code comments corrected where they contradicted the code (shop charm pricing, held-member pause, buff timers across a reconnect, Stock buff-removal timing)

## 3.107.13

- New `@drop-all full` / `coins` / `keys` (bare `@drop-all` unchanged) with matching Drop Everything / Drop Coins / Drop Keys in the Action menu and a ▾ on the toolbar Drop All button
- Drop All drops a stacked item one per copy on Stock (a counted drop only works on Paradigm)

## 3.107.11

- A follower no longer flaps @wait/@ok while a Pre-rest gear set swaps on: it never sends @ok while still below a rest floor or while its max HP/mana is settling
- The Buff Watchdog's mana-regen reroll threshold saves values above 1 again, and on Paradigm the box spans the roll spell's range at your level (negatives included), shown under it
- bug reports addressed: paradigm-20260926-112808, paradigm-20260926-121252

## 3.107.9

- Gear a party member recovers and hands back to you now closes your deathpile and is re-worn (Auto-equip on recovery), instead of sitting unworn in your pack
- bug reports addressed: paradigm-20260926-102406

## 3.107.8

- Party followers now drink their waterskin (or other hazard-buff item) on entering a desert-heat room and on the heat prompt, like the leader's own walk does, and say "I'm out of waterskins!" when they run dry

## 3.107.7

- The Conversation window's font picker lists every installed text font (proportional included) after the three bundled ones, with the terminal's 8–32pt size range

## 3.107.6

- A follower re-sends `@wait` when it drops below a rest floor again or is walked on while still recovering, so a leader whose wait window ran out stops again instead of dragging it along mid-rest
- bug reports addressed: paradigm-20260925-210928

## 3.107.5

- A loop paused mid-move by a fight now fights it: combat no longer judges the room it just left (a non-lair / do-not-attack room) and stands there being hit
- The bug report's combat-suppression line shows the verdict the engine acts on and which room it judged
- Rest / heal / run thresholds count only Default-set gear you actually have (worn or carried), else your live max; each figure is tagged (def) or (live)
- Killing a monster whose death summons another (a stitched zombie's bone snake) re-checks the room even when the kill was inferred from the exp line
- Conversation auto-scroll no longer switches itself off when old lines are trimmed; only scrolling up yourself pauses it
- `@quest update` (and the login flag check) ticks an unfinished quest's checklist up to the step the flag shows
- bug reports addressed: paradigm-20260925-070016, paradigm-20260925-112819, paradigm-20260925-115042, paradigm-20260925-115129, paradigm-20260925-122911

## 3.107.0

- New `@loop send <name>`: asks a player for a copy of one of their saved loops; they offer the best match, and `@loop send yes` sends it encoded (saved to your Loops, never over one of yours) while `@loop send no` calls it off
- `@loop` names ignore apostrophes (`kings road` finds King's Road)

## 3.106.0

- New `&@<command>`: sent to a player who grants you Execute commands, they send `@<command>` back to you on the same channel, so your client runs it as theirs (`&@invite` makes them ask you for an invite)

## 3.105.11

- Game-data triggers no longer vanish from a client that failed to read the shared file (another client's save, a Windows file lock): it keeps its list, retries, and won't save over the file until the read succeeds

## 3.105.10

- A monster's ask-keyword teleports now show on its room: an **NPC transports** section in the Navigation Room info and the map tooltip (`ask Seher'Sahham activate → Damp Cavern, Wellspring (16/637) — 1 runic`), clickable to the destination
- A monster record's greet keywords show as a collapsible tree (like a room spell's conditional effects); a keyword that teleports is labelled `(teleport)` and its destination room is a link
- The walker only takes a paid NPC transport when everyone in the party can pay its fare (each person is charged); the route card shows the fare
- A room whose NPC offers an ask-keyword teleport is marked as a teleport room on the map
- Room info lists the same Room commands as the map tooltip (sailings included), and its rows wrap instead of running off the panel

## 3.105.8

- `@quest <name|flag>` marks the quests its live flag read proves done (e.g. `Abil: 126 step 6` ticks Good align 1) and reports the updated marks
- New `@quest update`: a party member re-reads their quest flags (`abil` on Paradigm, `sys god … abil` with Sysop god lives on stock) and marks every quest they've finished

## 3.105.6

- Release builds ship uncompressed and ReadyToRun-precompiled: each running client uses noticeably less memory (program code is shared between clients instead of copied into each) and starts faster, for a larger download

## 3.105.5

- The Conversation window's message list fills the window again — its scrollbar sits at the window's edge instead of wherever the longest line ends
- Scrolling or dragging up in the Conversation window stays put while new lines arrive — auto-scroll follows only while you're at the bottom — and the scrollbar thumb no longer jumps while dragged
- The Conversation window's scrollbar thumb can be grabbed wherever it sits — a click on it no longer lands on the message row underneath

## 3.105.2

- Auto-combat engages a monster that walks in on the server's generic arrival line (`… moves into the from the northeast.`, `… just arrived from nowhere.`) — a dark room never re-displayed it to catch up
- A monster leaving on the generic `just left …` line is dropped from the room, so the engine stops swinging at it

## 3.105.1

- Monster Intel's **Est. Rounds to Kill** now defaults to **Fastest of all my attacks** — whichever of your melee attacks (Backstab excluded) or attack spells kills each monster soonest — instead of the Normal melee swing, so a caster's monsters no longer vanish behind the rounds cap when its spells kill them in a couple of casts (a saved specific pick is kept; the picker gains a leading "Fastest of all my attacks" radio)
- The rounds-to-kill cap now says how many monsters it is **hiding** (an amber note beside "Max Rnds to Kill"), so a low value can't silently shrink the list; the monster count also refreshes when you switch the rounds attack

## 3.105.0

- **Auto-train party** — a new CP Allocation checkbox that makes auto-train work in a group: members tell the leader when their own auto-train settings say they're ready, and the leader takes the party to train together; needs two or more members on MudPlay with it on (a lone leader uses its solo Auto-train and re-invites the party), and keeps telepaths to one ask per member join plus their own change reports
- The leader goes once a set number of party members (it counts as one) is ready; the rest stay banked and follow, and a power-leveler well above the party is never waited for
- Party trips visit the trainer serving the most members first, chain across level bands, and at the leader's stop everyone trains at once, then the party is re-formed once and the loop resumes
- Short members are covered by party members' spare coin, or withdraw their own fee at a bank stop on the way
- New Settings → Auto-Trainer **Party** options: members needed ready, level gap, and leave the level-11 train to a solo trip
- Party window shows each member's level before their class, and — leading with Auto-train party — their exp, time to level at your exp/hour and train readiness under their bars
- MegaMUD party members' `@level` replies are now read — their level was never recorded — and, leading with Auto-train party, their exp to next level and time at your rate show under their bars
- Auto-login presses Enter at a bulletin pager's `(N)onstop, (Q)uit, or (C)ontinue?` prompt whenever it appears — no menu-nav step needed
- A member's MudPlay version is recorded from any `{MudPlay …}` / `{MegaMud …}` reply, and a stale older-MudPlay record no longer writes them off as another client
- Telepaths are paced 100 ms apart, and any the server refuses (`--- Telepath Not Sent ---`) are resent, so a party-join burst no longer loses probes
- Party window: `Level 1 - Druid` under each name in a larger font; your own exp updates on every kill, and members' exp is estimated from your gains between their reports
- A reporting member still waiting 10 minutes past its projected ready time gets one "ready yet?" ask
- `@level` / `@exp` replies over telepath or directed say (`.@level`) update the member's line
- Combat no longer keeps swinging at a monster a party member killed: an attack the server reads back as `You say "…"` (talk-slow off) drops the target and re-looks the room
- A member's `I can now train to level: N` announcement shows as `can train LN` on their Party-window line — display only, for members that won't be auto-trained
- Following with Auto-train party on, the Party window shows the train lines too — your own status, and the others' from their `@level` / `@exp` replies at your exp/hour
- A member shut out of a combat-restricted trainer room walks in and trains once its fight ends, instead of reporting "done 0" where it stood; the leader re-invites everyone who set out
- The `@join` nag isn't cancelled by a member's automatic `@where`, and a member left in a quiet `[Invited]` slot is re-invited and nagged when seen
- A hand `train stats` with nothing in the CP plan to apply (e.g. before the `train` that earns the level's CP) says so in the Program log
- A CP plan applied from your own `train stats` clears that level's row from the CP Allocation tab, as Train Now does
- TNL counts down like a timer on the status bar, Session Stats and the Party window — one shared clock, so all three match — resetting only when the estimate really changes
- TNL under 10 minutes shows minutes and seconds (`4m 12s`), under a minute just seconds
- One `invite` per returning member: the realm re-entry re-invite, invite-if-seen and the reform no longer each send their own
- bug reports addressed: stock-20260924-011014, stock-20260924-013525, stock-20260924-145334, stock-20260924-145545, stock-20260924-145644, stock-20260924-151140, stock-20260924-163156, stock-20260924-175224

## 3.104.17

- A party member who rerolled (same name, new class) no longer keeps their old character's title and level — the old high title was routing the party around level gates the new character clears
- An `@level` reply now always takes effect: a stored title that can't match the reported level is dropped instead of outranking it
- bug reports addressed: stock-20260924-133615

## 3.104.16

- Pyramid climb re-anchors on the room you're actually in across the door-maze floor, instead of falling a step behind and bashing a door that can't be bashed
- The Golden Spire Secret Library's down exit is opened with `move rug` instead of being searched for 20 times
- The combat log no longer repeats an unchanged spell queue every second, so a bug report's log reaches back far enough to show the walk
- bug reports addressed: paradigm-20260924-151919, paradigm-20260924-154558

## 3.104.14

- Lower memory per running client: the raw Rooms table no longer stays loaded all session, and any game-data table unread for 5 minutes is released (re-read on demand)
- Released game-data buffers go back to the system instead of sitting parked in a shared pool, and the runtime now compacts its large-object heap when it fragments

## 3.104.13

- A walk you chose to take through a hazard ("cross unprotected") keeps that choice when a mid-walk desync re-plans it, instead of failing "all routes blocked by a room hazard"
- A mid-fight buff or debuff that breaks a running room spell no longer leaves you standing there being hit — the room spell is re-cast on the resume
- Mana-regen rerolls (flux / nature tap) wait for the fight to end instead of breaking combat with a recast
- While Moving set: opt-in "Also when moving by hand" wears it for typed moves too, reverting to Default after a user-set number of seconds without a move
- Auto-train stats applies the CP plan after a hand `train` — the CP a train awards ("You gain 15 CPs") is now counted without needing a `stat` first
- A hidden-exit search stops the moment you've moved to another room (a move queued behind a gear swap landing mid-search) and the walk re-plans, instead of spamming `sea` in the wrong room and failing
- bug reports addressed: paradigm-20260924-113530, paradigm-20260924-120529, paradigm-20260924-123009, paradigm-20260924-131441, paradigm-20260924-132158, paradigm-20260924-132507, paradigm-20260924-135311

## 3.104.6

- Window positions and sizes are remembered for panels still open when you quit, not only ones you closed yourself
- A window maximized at exit restores to its real size and position when you un-maximize it

## 3.104.5

- Game Data Browser: drag the column headers on Monsters, Items and Spells to rearrange them; the order is saved per character with the visible columns
- A trigger saved at the game-data location now shows up in every other open client straight away, not only after a restart
- Quest Status map/room links go through the route picker, so a room past a hazard offers its routes (obtain the counter / cross unprotected) instead of failing "all routes blocked"

## 3.104.2

- Inventory **Tab-complete now matches stacked items** — a stack prints as `2 padded helm` (Stock and Paradigm alike) and the count was read as its first word, so `pad` / `padded` never found it and Tab did nothing
- Tab-complete matches a **multi-word** name as you type it — `padded h` → `padded helm` (it only looked for an item *starting* with `h`)

## 3.104.1

- Auto-engines return to your **defined state** when a walk-to ends — arrival, a manual stop, or a failed route — the same way loop-start already reconciles them, so toggles you flipped just for the trip don't stay flipped after you've stopped pathing
- **Self-defense re-arms while a walk is paused** for a rest / hold / wait: it used to stay suppressed on any non-idle walk (a rest-pause still counted as "travelling"), so a monster attacking you mid-rest was ignored; it now stands down only while *actively walking*, so you still run past town guards while moving but defend once you stop
- Rest self-defense now **fights a blocker that's hitting you even when the room roster is stale** — a monster that chased you in and is landing hits (keeping you in combat) with auto-combat off no longer deadlocks the rest (in-combat blocked the rest, an empty roster blocked the clear); the engine re-checks the room and engages it

## 3.104.0

- Triggers: numbered wildcards `{1}`, `{2}`… now work in Literal patterns and responses (were silently treated as literal braces, so the trigger never matched); any letters/digits/underscores is a valid wildcard name
- Triggers: new **Wildcards** button on the Triggers table opens a live viewer of the captured wildcards and their current values, with Clear all
- Triggers: the wildcard store is the trigger system's own — documented and kept separate from alias/macro placeholders
- `@status` / `@path` now report the **specific reason** the navigator is paused — "resting (low HP) en route to X", "meditating (low mana) on loop 'X'", "held", "party asked to wait", or a manual "paused" — instead of always saying "walking" for a walk that isn't actually moving
- Combat switches to the **room (multi-target) attack** the moment a mob arrives mid-fight and the enemy count crosses your MinEnemies, rather than continuing single-target until the next damage tick
- Combat: a between-round area-debuff drawing "already cast this round" no longer **strands the round's combat attack** — the attack slot is independent server-side, so it now fires regardless of the debuff's rejection
- Combat: the **room attack spell is no longer recast** while it's already channeling — a kill or a mob roaming in kept re-sending it, which the game breaks-and-restarts (a wasted `*Combat Off*` / `*Combat Engaged*`); it now persists until the count drops below MinEnemies, MaxCastsPerRoom is hit, or mana falls under the AoE floor
- Combat: **re-attacks promptly after a second party heal** — two heals a beat apart used to leave the second's re-attack paced out for a full round (a lost round + the mob's exp); each heal now resumes the swing right away
- Remote: **a new destination overrides an `@stop`** — after `@stop`, an `@goto` / `@loop` / `@lair` now abandons the pause and starts moving, instead of sitting gated until a separate `@rego`
- Trigger seed trimmed to the six essentials (low-lives x3, slaver-leader surrender, FUgram cancel, teleport `par`) — a fresh install starts with just these
- Workshop → Calculators: the **Monster Aggro** box no longer runs far past the other calculators — its width is capped to the Realm Rankings table's edge and the description wraps there
- Party (AOE) heal now **strictly obeys the "N or more members" gate** — it never fires for a single below-threshold member even when no single-target party heal is configured; below the count the single-target heals the individual, and with none set nothing party-side fires until N members are below
- bug reports addressed: paradigm-20260923-071731, paradigm-20260923-091205, paradigm-20260923-103506, paradigm-20260923-103938, paradigm-20260923-210406

## 3.103.9

- CP Allocation plan now advances after you train by **any** path — the just-trained level dropped off the grid only when the client itself applied the CP, so training via `@train`, a manually-typed `train stats`, or a server-side CP spend left that level stuck on the plan; it now reconciles off your actual level + stats (a level is cleared once reached and its planned stats are met)

## 3.103.8

- Navigation **Recent Destinations** now records *every* user-initiated walk — walking from the terminal right-click favourites, the Navigation manager's Walk buttons, or its footer search used to not stick, while the map right-click and the Run button did; all paths now record through the one shared walk engine

## 3.103.7

- Game Data → Classes: the exp column now shows the real class **exp modifier** (`Exp %`) — the stored MDB value is the delta above the 100% baseline, so it was reading 100 low versus the game / MMUD-Explorer (e.g. Warrior now 420%, Paladin 590%). Display only; exp math was already correct
- `@timer` now lists **every** un-passed early-spawn window per boss, not just the soonest — on Paradigm all three (`-20%` / `-10%` / `-5%`), on Stock the single `87.5%`
- Character query commands no longer go stale between polls: single-coin ("a gold crown") and present-tense coin pickups update `@wealth` / `@enc` live; `@exp` / `@level`'s "to next level" draws down on each kill; and your level updates the instant you **train**, not just on a stat screen
- Carried items now **stack** instead of duplicating — auto-getting into an existing `43 black diamond` stack increments it rather than adding separate rows, so `@inv` / `@have` / `@uses` and the Character Info list stay clean
- Charges: an infinite-use item (e.g. a magical rune) no longer shows phantom `N Charges` from a mis-recorded look — the game-data limited-use flag is now authoritative

## 3.103.4

- Conversation window: hiding the Gossip channel (or any channel) no longer breaks chat auto-scroll — a line arriving on a hidden channel trimmed the oldest visible row without re-pinning the view, so it drifted and jumped; the trim now re-pins to the newest line

## 3.103.3

- Game Data Browser — Monsters tab now shows your per-monster combat settings as columns: **Priority**, **Kill-on-sight**, and **No Backstab** (next to the existing Relationship)
- Items and Players tabs gain a **Toggles** column listing the flags you've configured — items (collect / discard / open / buy / sell / stash, plus no-take / keep-min / loyal / path-get), players (invite-if-seen / join-if-invited / don't-delete, then each granted remote-control permission, collapsing to "All @-permissions" on a full grant); blank when none set, and a crowded cell trims with an ellipsis with the full list on hover
- Items tab filter now understands an auto-toggle word for every flag — type `get` / `collect`, `drop` / `discard`, `open`, `buy`, `sell`, `stash`, `keep`, `loyal`, `notake`, or `path` to list only the items you've set that flag on

## 3.103.2

- Party AoE heal no longer fires for a dip only you have: you still count toward the members-below-threshold gate (you + 1 ally low = 2 of 3 → the AoE fires), but when you're the *only* one below — under the gate — it no longer falls back to the group AoE; your self-heal slots (mihe/mahe) cover you instead
- Downed-ally rescue heal now casts your Emergency-heal-slot spell (the big heal) by name, instead of the party heal — still at the downed-ally priority slot
- bug reports addressed: paradigm-20260922-203540

## 3.103.0

- New **first-run setup tour**: on a fresh install (no BBS, no character, or no game data) a guided card floats just left of the main window (never covering or shrinking the terminal) and walks you click-by-click — it glows the exact control to use next (menu item, Add button, host/port fields, OK) and ticks each checklist line (☑) as you do it, advancing to the next step on its own once a step is complete
- Steps in order — add a BBS (Profile Management → Add → host/port → OK), add a character, import a game-data .mdb — only the ones you're missing show (plus a final Connect); Back/Next move manually
- Dismiss with "Skip — don't show this again" (never auto-shows again); replay your real outstanding steps from Help → First-time setup, or walk the whole thing as a demo (as if nothing were configured) from the Program Log's "Run setup tutorial" button

## 3.102.0

- New **Settings → Other → Location-based auto-equip**: wear a named item while inside a map area (matched by room number(s) and/or a room-name substring, combined via an And/Or dropdown), and revert the slot to your gear set's item on exit
- Driven off room changes, so the walker / loop / Auto-Lair all honour it; the Equipment Manager leaves the location-owned slot alone so a While Moving / Bossing swap can't knock the item off while you're in the area
- The item goes on only when actually carried, and re-tries each step inside the area until you're holding it

## 3.101.3

- Party leader reconnect now re-invites the followers who stayed in the room: a leader-drop dissolves the party, and the followers never "re-enter the realm" to trip the usual auto-invite, so they were left un-invited. The leader now re-invites each once it sees them present (`invite` needs the target in the room), gated by auto-invite-on-reconnect

## 3.101.2

- Auto-train: applying CP (`train stats`) is no longer level-band gated — Train Now allocates your plan at whatever class-valid trainer you're standing in, instead of walking you off to a level-matching trainer (or giving up) just to spend points
- With **Auto-train stats** on, opening the `train stats` screen yourself now fires the CP allocation automatically — no need to press the CP-tab buttons

## 3.101.0

- Combat profiles now carry the **action order** (spells-first / physical-first / custom cycle), **backstab options**, and **kill-all-engaged** per profile — a magic and a physical profile no longer share one setting; existing profiles keep their current value on upgrade
- Combat settings tab regrouped: per-combat-profile settings (spells, weapons, action order, backstab, room thresholds, kill-all-engaged) at the top, shared settings (targeting, display) under a "Shared combat settings" divider at the bottom
- Read-only windows (Conversation, Log, Backscroll, Party, Buff Watchdog, Spell Book, Monster Intel, Session Stats, and the like) now **close when you re-press their menu/hotkey while they're focused** — a buried one still raises to front; edit windows still only raise (never discard edits)
- Cure spells no longer spam when a condition flag is stuck (a cure that can't clear its source, or a falsely-latched flag): the same self-cure is throttled to once every 15s instead of every round, so it can't drain mana to zero
- Fixed a Paradigm game-data slip where the `mirrored shield` record carried haste text, falsely flagging you "blinded" whenever any haste spell landed (the illuminate-spam cause)
- Party heal no longer tries to cast a single-target heal on yourself (some heals, e.g. anno, are other-only) — self is covered by the self-heal slots
- `@comeback` now fires when the party leader leaves while you're knocked down / held / stunned (movement-prevented), not just on the two movement-failure lines
- Attack resumes promptly after a between-round buff recast instead of stalling a round on a stale user-attack override
- Fixed triple-attacking when Attack-Last-Party is set — the round's re-fire is now capped at one
- Spells-First now skips an attack spell the target's type makes useless (turn-undead vs a non-undead mob, a living-only spell vs a nonliving construct) straight to the next spell or the weapon, from game data — no more wasting rounds probing spells that can't work
- Settings window's OK no longer prompts to save when nothing changed
- bug reports addressed: paradigm-20260922-063422, paradigm-20260922-073350, paradigm-20260922-082041, paradigm-20260922-082559, paradigm-20260922-085609, paradigm-20260922-091714, paradigm-20260922-095321, paradigm-20260922-113233, paradigm-20260922-130230, paradigm-20260922-141201

## 3.100.7

- Navigation Management window now focuses its "Filter favourites…" box on open, so hitting the play/Start button and filtering is one motion
- Buff Watchdog mana-budget label is brighter, a bit larger, and spaced off the buttons and table so it reads more clearly

## 3.100.5

- Unrecognized-lines report now filters out benign non-spell chatter it was flooding with: player departures (`X just left to the <dir>.`), disconnects, follow notices, other players' socials/emotes and gear swaps (`X wears/removes …!`), toll payments, empty says, `Also here:` roster rows, the suicide-password advisory, regen/illumination status labels, and the `br` broadcast-channel status (header + member list)
- Each filter is tightly anchored (gear swaps gated to known player names; the channel member list only right after its header) so a genuinely unknown spell/monster/proc line can never be hidden — that's still exactly what the queue surfaces
- bug reports addressed: unrecognized-lines-20260922-014747

## 3.100.4

- Unrecognized-lines report no longer floods with lines the client already handles: the full-`i` inventory dump (carried items, keys, wealth, and every word-wrapped continuation row) and item `Uses remaining: N` lines are recognized and excluded
- A spell record's **3rd party witness** slot can now hold **multiple wordings, one per line** — a room spell that fires several ambient flavor lines is one record, not one-per-line; the editor field is now multi-line
- Seeded the silvermere (#918) and darkwood-forest (#915) room-spell flavor sets, so those atmosphere lines are recognized instead of surfacing as unknown
- bug reports addressed: unrecognized-lines-20260922-014747

## 3.100.2

- Player Workshop → Character Info: keys on the key-ring now show their remaining charges (e.g. `black serpent key - 17 Charges`), matching the readout other limited-use items already carry
- Buff "recast (s)" now accepts **negative** values — a negative recasts the buff that many seconds *after* it wears off (e.g. `-30` on a 60s buff recasts every 90s), letting it lapse on purpose to spread out mana use
- The Buff Watchdog bar shows the post-expiry wait as a **red** extension past the green: the reserved buffer is visible (dim red) even while the buff is up, and fills (bright red) through the wait until recast; the label reads "expired · recast in Ns"

## 3.100.0

- Conversation window now renders emoji / emotes: `:lol:` / `:)` / `:(` and a broad set of common shortcodes become Unicode emoji, and a bundled Pepe image-emote set (`:sadge:`, `:copium:`, `:monkas:`, `:prayge:`, …) renders inline as pictures
- New **Settings → Talk → "Show emoji / emotes in the conversation window"** toggle (default on, applies live). Only the on-screen display changes; nothing sent to the game is altered. Unicode emoji need a colour-emoji font installed; the image emotes always render
- **Custom emotes** — the Talk tab lists every emote (defaults + your own) and lets you build a **global, all-characters** set: map a shortcode to an emoji or an image (click a row to edit it). Override a default, or **remove/hide any default** (with restore) to fully customise the set. Edits are **staged** — they only take effect on Apply/OK. Uploaded images are scaled to a uniform size
- **Share emotes** — **export** your set as a `.mudpack` package (shortcodes + images); **import** a `.mudpack`/zip, or **import a whole folder of images** (which land flagged for you to name)
- **Discord-style `:` picker** in the conversation input box: type `:` plus a few letters and a suggestion popup flies out — arrow keys / click to pick, Enter or Tab to insert (works with the `.` say-slow precursor too)

## 3.99.0

- New `@quest` remote command (gated by a new **Query quests** per-player permission): bare `@quest` lists every quest with a marked-complete band; `@quest <name|flag>` reports one quest's marked bands by ordinal (e.g. `Good align 1, 2, 3 marked complete`)
- On Paradigm — or a stock board where the sender's character has sys-god access — `@quest <name|flag>` also reads the live quest flag off the game and appends its step (e.g. `Abil: 126 step 16`); on stock without sys-god it reports the marked state only
- Names resolve by flag number, the quest's name, the ability name (`goodquest`), or a built-in alias (`good align` / `neutral` / `evil` → 126/127/128)
- `@dupe` now also copies the **Query quests** permission along with the other query/roomba categories

## 3.98.2

- **Esc is now a bindable key** for both toolbar/window shortcuts and macros — a bound Esc fires its shortcut or macro, while an unbound Esc still passes through to the game as before
- In the keybind and macro capture dialogs, Esc now commits as the chord instead of cancelling; click **Capture** again (or Cancel) to abort a capture in progress

## 3.98.1

- `@dupe` now copies only the sender's query and roomba permissions — never Elevated or anything that acts — so a duplicated player can't `@dupe` onward or gain more without you granting it by hand
- Each player can `@dupe` once; it then stays locked until you press the new **Reset @dupe** button under Elevated Commands in the Players edit dialog (nothing sent over chat can reset it)
- Every `@dupe` use and refusal is written to the program log, and the sender's record keeps who they duplicated onto and when

## 3.98.0

- New Attack Order option **Attack Not Last**: hold your pick on room entry, commit once right after the first party member announces, then never re-fire — you slot in behind the first mover instead of chasing the last slot (party of 3+ only; behaves like Default in a party of 2 or fewer). Available in Settings → Combat and via `@atkorder 5`
- Attack-last with a spells-first build no longer reverts to a physical weapon swing — it re-announces your actual attack spell instead (re-announcing costs no mana; mana is spent when the round fires), so a caster lands last just like a fighter
- Attack-last now respects room-vs-room: a party member's room attack ("… moves to attack everyone in the room", or Paradigm's "… is poised to assault the room") counts as their commit, so your own room spell re-announces after theirs and you room last

## 3.97.2

- Self-defense: when a monster is actively attacking you, the engine now fights back even if it wouldn't normally engage it — a Friend NPC you provoked, or a passive neutral that turned hostile, no longer gets to hit you while the client sits idle. Always on with Auto-Combat, while idle / looping / Auto-Lairing. Suppressed during a walk-to (an evil character crossing a guarded town keeps running rather than fighting the guards). Monsters whose relationship is Flee or Hangup keep their run/hangup response, and a "do not attack" room is still honoured
- bug reports addressed: paradigm-20260921-132800

## 3.97.1

- `@exp` now replies with a MegaMUD-style session line — exp **made** this session (zeroed by `@reset` / loop-start auto-reset), exp **needed** for the next level and which level that is (with the banked-levels ratio the status-bar TNL shows, e.g. `(L72, +2.14 lvls)`), the exp/hour rate, and the time to that level at the current rate — instead of only the remaining exp + rate

## 3.97.0

- New `@dupe <player>` remote command, gated behind Elevated Commands: an Elevated player can telepath or gangpath it to copy their own permissions onto another known player (added, never removed) — say, gossip, auction, broadcast, yell, and the local API are all refused

## 3.96.29

- Combat (Spells-first / Physical-first): the engine now climbs back to your attack spell as soon as mana recovers over its threshold, instead of swinging the weapon until an unrelated room re-display happened to force a re-decision. It still deliberately commits to the weapon on a target it already spent the spell's mana/casts on
- Pasting a batch of commands (e.g. a multi-line equip set) now sends each complete line as its own command instead of folding them into one 254-character input line that silently dropped the commands past the limit
- Resting with a Pre-rest gear set that adds max HP/MA no longer thrashes: the rest holds until your Default-equivalent pool reaches the target, so reverting to your Default set doesn't strip the bonus and drop you straight back below the rest trigger (endless gear-swap/rest loop)
- Auto-walker no longer rams a hidden exit while dead-reckoning (blind or dark): it was trusting a stale "obvious exits" set from the last room it actually saw and skipping the required search; it now searches, and the reveal is confirmed even while blind
- Conversation/transaction log Flush and Close now fully drain the background writer, so nothing can read a log mid-write (follow-up to the off-thread log write)
- bug reports addressed: paradigm-20260921-074300, paradigm-20260921-084019, paradigm-20260921-114318, paradigm-20260921-145800

## 3.96.25

- Terminal renderer now caches each glyph (per character + colour) instead of re-shaping a fresh FormattedText for every cell on every frame — the app's heaviest per-frame work. Cuts render CPU and the native text-shaping memory churn under heavy output and with several clients open; rendering is unchanged (same glyphs, same exact per-cell positions). The cache clears on a font or size change

## 3.96.24

- Conversation window now re-scopes to the loaded character on a profile switch: it clears and re-seeds from that character's own chat log, so two characters on the same BBS (e.g. a PVE realm and a PVP realm) no longer share the same conversation view. The on-disk logs were already per-character; the in-memory view used to seed once per app run and survive every swap, leaving the previous character's chat on screen
- Conversation / transaction logs now write to disk on a background thread instead of rewriting the whole file inline on every line, so the Conversation window no longer stutters under heavy chat (or with several clients running) — the window's own thread is never blocked on the disk write

## 3.96.23

- Re-selecting an already-open window's menu / hotkey / toolbar entry now brings it to the front (un-minimizing if needed) instead of closing it — so a window hidden behind another (or behind another running client) surfaces on a second click rather than shutting the thing you were looking for. Windows close via their own X / Cancel / Save controls. Edit windows (Settings, editors, Workshop) no longer save-and-close on a re-press; they just raise, and commit only through Save / OK

## 3.96.22

- Terminal repaint is now coalesced to a frame budget instead of redrawing on every server update: ~75fps while focused, ~10fps while in the background, and not at all while minimized (a restore repaints once) — so running several clients at once no longer burns full render CPU on the windows you aren't watching. Typing, history recall, scrolling and resizing still repaint immediately
- Background/minimized clients also stop the 2Hz cursor-blink repaint

## 3.96.21

- Player chat (gossip, auction, broadcast, telepath, gangpath, yell, say) can no longer make the client react — it is now kept out of every game-output parser, so someone quoting "You are flat on your back!" (or any condition, death, token, item, or combat line) in chat no longer latches a phantom knockdown, pauses your loop, and re-casts cure paralysis every round. Chat still feeds the Conversation window, party `@`-commands, and remote commands
- Conversation window no longer jumps on every new line with Auto-scroll unchecked: once the chat history hit its 5,000-line cap (a long-lived character's replayed talk log fills it at startup) each incoming line rebuilt the entire list and threw the scroll position back; it now drops the oldest row in place
- bug reports addressed: paradigm-20260921-053754

## 3.96.19

- Sneak-aware casting now holds a maintenance buff/cure through an engaging fight when Auto-Sneak and Backstab are both on, until you've thrown your backstab opener (or the room is empty) — a between-round cast breaks sneak, so firing one first forfeited the surprise round and stripped stealth in a hostile room. Once the opener lands, buffing resumes for the rest of the fight; without Backstab, an engaging fight still casts normally

## 3.96.18

- Help guide's remote @-commands section now includes a "Syntax examples" list showing a valid example invocation for each command shape (it previously described the commands but never showed how to type them), and spells out that a `@goto` coordinate accepts a slash, comma, or space between map and room
- Buff Watchdog rows now shorten a long buff name to its spoken in-game form ("protection from evil" → "prot evil") and keep the recast time pinned to its right (still trimming with an ellipsis if a name runs long), so the recast no longer gets pushed off the row; the full name stays on the row's tooltip

## 3.96.16

- Item record view now surfaces the effects of a referenced textblock action (an item that enables a room command): the spell it casts, the room it teleports you to, and the monster it summons — each a clickable link to its record (the teleport row also offers Queue-Walk). E.g. the yellow bone portal now shows it casts a spell, teleports to Zanthus's room, and summons him, instead of reading as having no attached effect

## 3.96.15

- Bosses tab now re-sorts live when a timer starts or clears, so a boss that just went active floats up into the running-timers group without reopening the tab
- Boss kill auto-capture now matches monster names with the doubled/stray whitespace a word-wrapped "Also here:" roster or death line can leave (multi-word bosses like the Colossal Midnight Dragon were silently missed)
- Fixed Zanthus the Lich's tracked room (was the dark mage's room 17/1773; his fight is at 17/785 through the yellow bone portal), so his kill actually registers a timer

## 3.96.13

- Fixed `@uses` (and the Character Info charge readout) mis-reporting a charged item as "isn't a limited-use item" when its inventory name carried stray whitespace from the word-wrapped `i` dump — game-data name lookups now normalise whitespace

## 3.96.12

- Terminal right-click menu editor: added a blanket **Game Data Browser…** entry that opens the window on its last tab (previously only the per-table sections could be added, not the window itself)

## 3.96.11

- Between-round survival casts (heal / cure / buff) no longer sit out a round waiting on the combat attack: a due top-priority cast — including the emergency heal — now fires the round it's queued on its own independent slot, instead of being held for a full ~5s round by the attack-owed alternation
- bug reports addressed: paradigm-20260918-190830

## 3.96.10

- Obtain-then-cross walk-to: the map route line and **Details…** now show the whole journey (to the shop, then on to the requested destination) instead of stopping at the shop the gate item is bought at
- Route picker window now grows to fit the cards when planning finishes, instead of staying at its "Calculating…" size and overflowing onto the buttons
- bug reports addressed: paradigm-20260918-204906

## 3.96.8

- The route **Details…** view now flags each step that crosses a trapped exit in red with the trap's damage related to your HP (e.g. *trap: 36 dmg (~11% of HP)*), so you can see the hit each trap on the path would land

## 3.96.7

- The walk-to **preview** line's default colour is now the gold of the player-position marker (the loop-builder preview line is unchanged) — reset it under Settings → General → nav-line styles to pick up the new default

## 3.96.6

- Clicking empty space on the navigation map now clears the selected room — the cyan crawler ring disappears and the selection goes back to none (a map drag still just pans)
- Trapped exits stay visible under a route — a preview or active travel line running along a trap no longer masks it: the trap is re-drawn on top of the path as a **dashed** red line (same width as the route, clipped to the gap between rooms), so the trap and the route crossing it both read at once
- The current-room and destination markers now draw on top of the route line, so a walk-to line ending at the destination no longer hides its marker — and a queued (previewed) walk-to now marks its destination room too

## 3.96.3

- **Critical**: a between-round self-heal (Emergency/Major/Minor) sent while stunned/petrified/bound was silently swallowed by the server, but the engine still stamped its round cooldown as if it landed — stranding the heal for a full round even after the condition cleared. It now holds off entirely while the condition is already known active, same as combat attacks already did.
- **Critical**: that hold still had a gap — a heal can be sent an instant before the game's own stun message for the SAME round arrives (the tick-driven pass that fires it runs off the damage line itself, before a stun a line later in the same burst has been parsed), and the swallowed cast's un-moved HP/MA then looked like a stale duplicate for a further 8 seconds, outlasting a typical 4-5s stun. Recognizing an AttackPrevented condition landing right after a between-round send now releases the round slot, the cast cooldown, AND that duplicate guard together, so the retry fires the instant the condition actually clears — found from a live session transcript where the first fix alone didn't stop it recurring.
- Corrected `GAME_MECHANICS.md`'s attack-prevented note: stun/petrify/bind block non-attack self casts (heals/buffs/cures) too, not just attacks.

## 3.96.2

- Route picker no longer pushes a transport-token route when buying a boat and sailing directly is shorter — a held token now steps aside for the "buy raft and sail" route instead of teleporting you to a distant town and walking back
- bug reports addressed: paradigm-20260917-233549

## 3.96.1

- Fixed transport tokens getting `look`ed twice — the per-item charge tracker no longer duplicates TokenTracker's own token scan on login or its re-look after a use
- bug reports addressed: paradigm-20260917-115510

## 3.96.0

- New `@uses` remote command — `@uses <item>` (shorthand, best-match) reports a carried limited-use item's remaining charges; bare `@uses` lists every charged item you carry
- Limited-use item charges are now tracked for all charged items and persist per character between sessions (rechargeable items restock at the BBS cleanup time; finite items stay spent)
- Paradigm now keeps counts live on its own: an unknown charged item is auto-looked, and an item is re-looked after a use so a blocked/failed use never mis-counts
- Stock now counts only **successful** uses — a use is confirmed by the item's cast message, so a bonked/blocked use no longer burns a charge
- Worn/wielded cast-on-use gear (rechargeable maces, amulets, and the like) and key-ring keys are now tracked too — previously only unworn pack items were counted, so worn rechargeables read as perpetually full
- Stacked charged items track the top-of-stack copy: Paradigm re-looks when the top is used up or dropped so the next copy's charges take over; stock assumes a fresh copy is full once the top empties
- Character Info's per-item charge readout now reads through the same shared source as `@uses`, so the two never disagree

## 3.95.0

- Session Stats now counts spell combat properly: a spell cast's flavor line ("You scatter some ashes…!") is no longer miscounted as a swing miss, so a spell-only caster no longer racks up a phantom miss every round
- Player Statistics shows one row **per attack spell** — its damage range, cast count, and accuracy — instead of a single lumped "Spell" row. Every damage-dealing attack-spell slot is recognised (normal, alternate, multi-attack, multi-attack-2, drain), not just the single-target slots. Spell accuracy is landed-vs-resisted casts (near 100% for most Paradigm combat spells, which rarely fail to land)

## 3.94.7

- Building a loop no longer cancels a walk-to in progress — entering build mode just collects rooms and leaves your walk running. The Navigation menu's **Run** takes movement over (stops the walk, starts the loop); the toolbar Start/Stop/Pause still control the walk itself
- Re-opening or re-running a cached loop no longer loses its settings — the per-room command / delay / no-rest / no-attack flags and the loop-wide Only-attack-in-lair setting now carry over (previously only the rooms were restored, so e.g. a do-not-attack room came back un-flagged)

## 3.94.5

- Session Stats: the Session Statistics panel now shows a **Loop laps** readout while a loop runs — laps completed, last lap time, average lap time, the live current-lap timer, and the room each lap starts at (one lap = a full completion of the circuit)

## 3.94.4

- Exp/hr estimator: the assumption knobs (I'm Rooming, Seconds per room, Rounds to kill a mob, Real-world multiplier) now live in a **⚙ Estimate Settings** flyout at the top of the panel — mirroring the loop builder's Entire Loop Settings — so the panel leads with the result and room list instead of the knobs

## 3.94.3

- New Loop / Edit Loop editor: the waypoint table's "No rest" / "No atk" checkboxes now line up under their column headers — the ↑↓✕ button columns were auto-sized (empty in the header), which widened the header's Waypoints column and shifted every column after it off its cells
- New Loop / Edit Loop editor: while the dialog is open, left-clicking a room on the Navigation map now appends that room to the waypoint list (no need to type its key/name)

## 3.94.1

- Character Workshop no longer lags on the Player Info tab while the Equipment Manager streams a gear swap — the tab rebuilt its stats/wealth/equipped-list readouts on every one of a swap's dozen-plus wear/rem confirmations; those refreshes are now coalesced into one once the swap settles

## 3.94.0

- Stock realms now show limited-use item charges too (they print no "Uses remaining" line): the client counts the `use`s you send and shows remaining = the item's max charges − what you've spent
- Rechargeable items (align-quest cloaks, tokens) restock to full at your BBS's configured cleanup time; finite ones (the wands) stay spent; the counts persist per character across restarts

## 3.93.0

- Character Info now shows a limited-use item's **remaining charges** next to it (e.g. "token of Silvermere - 5 Charges") — captured from the "Uses remaining: N" a `look` prints on Paradigm; transport tokens fill in automatically (looked on login), any other charged item when you look at it
- (Stock realms print no charge count, so nothing shows there — stock use-counting is a follow-up)

## 3.92.1

- Token route "minimum rooms saved" now defaults to 50 (was 3) — a token's gold + charge + buff-wipe is only worth it for a big shortcut; the spinner now goes up to 300
- Corrected the party-token setting's tooltip to the real order (party across first, leader last)

## 3.92.0

- Buffing now pauses when a transport-token use is imminent (the token's negate magic wipes every buff) — held until the token fires or 30 seconds elapse, then resumes; works whether you use the token yourself or a party leader sends you across (`@party`/`@do use …`, full name or shorthand)
- The **Buff Watchdog** shows a "Paused by token usage" status while the hold is in effect, and clears it when tokening finishes or the timer expires
- Party token retries now re-broadcast `.@party` (a room-local say, so only members still present are re-told) instead of per-member `@do` — no Execute-commands grant needed

## 3.91.1

- Reworked party token routing to the correct order: the leader sends the party across **first** (`.@party use token`), watches each member port, re-directs any stragglers a few times, and only tokens across **itself last**
- New **Settings → Other** checkbox (Paradigm): take a token route even when a party member can't follow — off by default, so the leader waits and fails out in the room (with the reason in the nav header) rather than leaving anyone behind
- Token use lines are now recognized from the token spells' seeded messages, not a separate hardcoded pattern

## 3.91.0

- Party leaders can now take token routes: after the leader tokens, it telepaths each member `@do use <token>`, watches its landing room for each to arrive, and retries a few times (6s apart)
- Fully regrouped → the walk continues; otherwise it fails out with the reason in the nav header and sits for you to sort out
- Fixed the token-use command to send the token's full name, so the "the Lost City" token isn't mistyped

## 3.90.0

- Paradigm route picker now offers a blue **token card** alongside the normal walk when a held transport token reaches your destination faster — never auto-taken, always your pick
- Picking it uses the token and resumes the walk from where it drops you; if the room isn't monster-free it walks overland and uses the token at the first clear room (solo only for now — party regroup is still to come)
- New **Settings → Other** knobs (Paradigm only): turn token routing off, and set how many rooms a token must save before the card appears
- The Paradigm message seed now recognizes each transport token's use lines — your own "You invoke the token…" and the witnessed "&lt;name&gt; invokes a token…" — linked to their token spells

## 3.89.0

- The client now tracks the daily charges of your Paradigm **transport tokens** — on login it `look`s each held token to read its "Uses remaining" count, and re-reads after any `use` (so a use blocked by an NPC in the room, too little gold, or too low a level never mis-counts)
- New **`@token`** remote command — bare, it lists every held token's remaining charges; with a name, it reports just that one
- (Foundation for token-aware routing and party token coordination — those land in follow-up PRs)

## 3.88.32

- **Critical**: an emergency heal could lose its round to an unrelated attack and never fire — a fresh-engage attack and a between-round cast (heal/buff/cure) were sharing one "last cast" clock even though they're independent slots server-side; an attack landing an instant before an emergency heal was due silently blocked the heal for the same reason the attack itself is allowed to bypass that clock. The two are now paced on separate clocks so neither can ever block the other, in either direction.
- bug reports addressed: paradigm-20260916-113009

## 3.88.31

- New per-slot option under the AoE-debuff slot, "Only cast on the first round in a room": the AoE debuff is attempted only on room entry (before the first combat round) and abandoned once the fight is underway — so when a higher-priority buff/heal takes the room-entry between-round slot, the debuff is skipped rather than cast on a half-dead room the next round (wasted mana). Default off: keep offering it each round until it lands once for the room.
- Multi-attack no longer double-fires when a deferred combat-resume runs right after the round's attack already went out — the deferred resume is now abandoned if an attack fired during its delay window (a path the earlier double-fire guard didn't cover)
- Gear no longer strands you travelling and fighting in weak pre-rest gear — resuming the loop after a rest (or after a combat-clear swap-back into a pre-rest set) now reverts to your travel gear: the While-Moving set if enabled, otherwise Default. Before, with no While-Moving set the resume did nothing and left the pre-rest loadout on through several rooms and into combat (getting ravaged). The pre-rest set is now held only while you're actually sitting, and pre-rest swaps are suppressed while in combat
- Meditate no longer flip-flops your gear between the pre-rest set and Default while you sit — a pre-rest set that changes your max mana/HP made the percentage rest-target ride the pool's momentary size as the swap's wear/rem echoes streamed in, so the target briefly dropped under your (unchanged) mana and the rest "completed" without you actually recovering, only to re-trigger a beat later. The rest gate now waits for the pool's max to settle after a gear swap before deciding you've recovered, so it meditates in the pre-rest set until mana genuinely tops off, then reverts once
- Attack spells no longer fire at a "dead thing" — when a monster is killed in the split-second after you enter a room (during the arrival hold that waits for the room to settle), the engine now waits for the room to re-display instead of casting at the just-killed mob's stale roster entry
- bug reports addressed: paradigm-20260916-104702, paradigm-20260916-104923, paradigm-20260916-105458, paradigm-20260916-141344, paradigm-20260916-141742

## 3.88.25

- Running-loop waypoint numbers no longer shift while looping — the runner kept re-rotating the loop's waypoint order to whatever room you entered or recovered at (on every recovery reroute), which renumbered the map/rail and scrambled the saved loop's authored order; the authored order is now immutable and the entry is just a start offset, so the numbers stay fixed to the order you authored and per-room edits stay on the rooms you set

## 3.88.24

- Character Info Exp now matches the in-game value on Paradigm — exp fields widened to 64-bit so totals past ~2.1 billion (into the hundreds of billions) no longer overflow the parse and drift off gain-line accrual
- AoE debuff / attack no longer stalls until the monsters swing when a monster arrives mid-round — the one-per-round between-round cast slot is tracked on the true 5s round cadence (in or out of combat) instead of being masked off during the between-kill *Combat Off* flicker, so a duplicate pre-attack debuff no longer latches the block that delayed the attack
- Multi-attack no longer fires twice when a monster enters the room — the between-round-cast resume is suppressed when the round's attack already fired after the between-round cast
- Spell message "User Definitions" labels renamed for clarity: You casting / Casting on you / 3rd party witness / Buff/debuff applied / Buff/debuff worn off
- bug reports addressed: paradigm-20260916-074131, paradigm-20260916-081052, paradigm-20260916-083245

## 3.88.20

- A monster arriving the instant a between-round self-buff (e.g. a mana-regen reroll) fired no longer gets a free round — the fresh-engage attack was deferring to the next tick behind the client's own burst guard even though a buff and a real attack spell are independent slots server-side; it now fires immediately, same as the debuff-then-attack path already did
- bug reports addressed: paradigm-20260916-032652, paradigm-20260916-033047

## 3.88.19

- A due self-buff recast (e.g. under Self-Bless-While-Resting) standing the character up mid-rest no longer prematurely ends the recovery — the gate used to fall back to the low rest-trigger the instant position left Resting/Meditating, releasing movement with the pool still far short of its rest-max target; it now keeps chasing the real target and re-sits until it's actually reached
- bug reports addressed: paradigm-20260915-211744

## 3.88.18

- Spell Game Data tab: new "Cast in rooms" lists every room the spell is cast in with clickable map links (first 20 inline, the rest behind a "show N more" expander), replacing the old "Cast By" row's capped, unlinked room tokens (non-room casters still shown there)
- Carry-gate rows now labelled with their source command: "Requires carrying (checkitem)" / "Avoided by carrying (failitem)"
- New "Conditional effects" tree surfaces a room spell's percentage-gated logic — level/carry/no-NPC branches → weighted outcomes → summon / cast / teleport effects, each a link to its record or map room; effects read top-down so a mid-line gate nests only its trailing steps; huge teleport sweeps collapse to a one-line summary that expands to the individual rooms; Expand all / Collapse all buttons drive the whole tree

## 3.88.17

- Extended the 3.88.16 fix to the other two route-picker forks that compared only gate-honoured routes: the **teleport** and **trap-avoid** pickers now also defer to an "obtain and cross" route when buying/obtaining an item (e.g. a boat) opens a shorter route, so a buyable shortcut isn't hidden behind a teleport-danger or trap warning — trap-avoid only defers when the obtainable route is *also* trap-free, so a trap warning is never dropped

## 3.88.16

- The route picker now offers an "obtain and cross" route (e.g. buy a boat and sail the river) when it's shorter than detouring around your Avoid rooms — standing at the boatman, a walk to a river destination surfaced only a long avoid-detour vs a through-avoids route and never the far shorter boat crossing, because the avoid-override fork returned before the obtain/cross evaluation ran (the two-route twin of an earlier sole-route fix)
- bug reports addressed: paradigm-20260915-182554

## 3.88.15

- Navigation through the Treetops vine puzzle above the Lost City (the route to the volcano / Undermountain) now solves — its five-gate lever chain (turn knot → move branch → pull vine → push knot → tear bark) sat one level deeper than the walker's nested action-exit auto-solver allowed, so walk-to bailed with "route needs an action-gated exit the walker can't auto-solve"
- Raised the auto-solver's nesting ceiling well past any known chained-lever puzzle (real cycles and runaway length are still caught by their own guards)
- bug reports addressed: paradigm-20260915-163334, paradigm-20260915-163607

## 3.88.14

- The "walk to loop" itinerary in CURRENT NAV now lists only the walk-to steps, not the whole loop appended after them
- A running loop now draws numbered green waypoint bubbles on the map — matching the CURRENT NAV rows — so you can tell which row is which room, the way the loop builder's red numbered pins already do
- A loop no longer leaks one attack into a "do not attack" (or, under "only attack in lair rooms", a non-lair) room on entry — suppression now judges the room you're stepping into, not the one you're leaving, so it's honoured on the entry pass whether the flag was set live or configured before the run
- bug reports addressed: paradigm-20260915-122832

## 3.88.11

- Fix crash (stack overflow, no report) when entering loop-build mode — the CURRENT NAV rail's notification helper introduced in 3.88.10 recursed into itself

## 3.88.10

- CURRENT NAV now shows a running loop as green, live-editable rooms (matching the builder's list) — click a room to change its command, delay, do-not-rest, or do-not-attack, or toggle the whole loop's "only attack in lair rooms", all without stopping or restarting the loop; the current room is highlighted
- Rooms can't be added, removed, or reordered while running; flag and delay edits apply at once, and adding/removing a command takes effect on the next lap

## 3.88.9

- Chest contents now surface in the Item override editor for chests whose open spell stores its loot table in `MinBase` (most Paradigm chests) — the reader only read the ability-slot value before, so those chests showed no drop list even though the record's Other-Info pane named the textblock

## 3.88.8

- Loop's "only attack in lair rooms" no longer walks straight through a lair when its monsters were seen the instant before the room confirmed — combat re-checks the room the moment it's confirmed, so it stops and fights in the lair instead of stepping past (the suppression had been deciding against the previous, non-lair connector room the client still thought it was standing in)
- bug reports addressed: paradigm-20260915-130624

## 3.88.7

- Travel (While Moving) gear no longer flips to Default mid-walk when you step out of a room the game-data Bosses table tags but you have no Bossing set — nothing was worn to revert, so it stays in your travel footwear
- "Swap to default before entering lairs" now holds: Default is worn all the way through the lair (the movement hook no longer instantly re-wears the While Moving set) and swaps back to travel gear the step you leave into a non-lair room; a run of adjacent lairs stays in Default without flapping
- bug reports addressed: paradigm-20260915-061646, paradigm-20260915-061734, paradigm-20260915-124359

## 3.88.4

- Settings → Events: new "NEXT" column shows a live countdown to each event's next fire (At-time / Every while in-game); lifecycle events show —

## 3.88.3

- Emergency heal no longer loses to Major self heal when a profile's priority ranks collide on the same slot (a profile ranked from before Emergency heal existed can still have Major sitting on slot 1, the same default slot Emergency claims) — the equal-priority tiebreak now resolves to Emergency, matching its "leads every between-round cast" contract, instead of silently falling through to Major every round no matter how low HP drops
- bug reports addressed: paradigm-20260915-093211

## 3.88.2

- Fixed the Conversation window (and the persisted talk log) permanently pairing outgoing telepath replies to the wrong question after any one reply's own confirmation went unrecognized — the stale, still-queued reply used to sit there until some later, unrelated confirmation wrongly claimed it (a @roomba answer from hours earlier surfacing under a brand-new, unrelated query). A queued send now expires after 15s of no confirmation instead of waiting forever, so a later confirmation pairs with the real, fresh send
- bug reports addressed: paradigm-20260915-055754

## 3.88.1

- The login-time quest-completion flag check (the `abil` burst on Paradigm / `sys … abil` on Stock) now runs **at most once per day** per character — relogging later the same day no longer re-fires it; the next day's first login checks again

## 3.88.0

- **Batch edit** on the Game Data Browser's **Monsters**, **Items**, and **Players** tables — select multiple rows and a Batch-edit button (between the filter box and the column picker) applies chosen fields to every selected record at once
- Per-field opt-in: enum/text/number fields have a Change checkbox, flags and permissions are tri-state Leave / On / Off (On = grant, Off = revoke for player permissions), so batching one field never disturbs a record's other overrides
- Monsters batch: relationship, attack priority, don't-backstab, kill-on-sight, physical command, and the three spell-override rungs
- Items batch: all auto flags, cannot-be-taken, must-have-minimum, loyal, auto-obtain-for-path, Min-to-keep / Max-to-get
- Players batch: party behaviours + all 15 remote-control permissions, with a Set-all-permissions master
- Monsters/Items batch honours the tier picker (character / BBS / global), and 'Installed defaults' batch-resets the selected records
- Players table gains a **Gang** column showing each player's last-seen gang from the `who` parse
- Game Data Browser opens wider with a minimum width, so a table's filter box and header buttons no longer collide on any tab

## 3.87.0

- **Double-click a boss** in the Bosses tab to walk to it — a single-room boss walks there immediately; a multi-room boss opens a picker listing its rooms **nearest first**, with **Run** (walk now), **Load** (arm the destination only), and **Cancel**
- Double-tapping the Stop-before / Grab-All checkboxes still just toggles them, never firing the walk
- Fixed a crash when clicking **Add boss** in the Manage Bosses dialog (a null grid reference in the scroll-to-new-row handler)
- Default boss list: **minotaur champion** is now only in `1/2124`, and its adjacent room `1/2123` is now the **chest** boss (monster #69, its own respawn timer) — the seed had mislabeled `1/2123` as a second minotaur champion
- bug reports addressed: Crash-20260914-231823

## 3.86.9

- Trigger responses now treat each **newline** as its own command — type one command per line in the Response box and every line is sent with its own Enter (previously you had to join them with `^M` or `;`); the same split now applies everywhere commands are chained (aliases, macros, loops)
- Trigger editor: the empty gap above the Response box (left by a collapsed capture-hints row) is gone
- Help guide: added a **"Writing a match pattern"** how-to for trigger regexes — literal `*` / `{name}` shortcuts plus a .NET-regex primer with a worked `(?<name>…)` capture example
- Help guide: bigger body text, roomier spacing between paragraphs, and every wall-of-text section rewritten as lead sentences with bullet lists instead of giant blocked paragraphs

## 3.86.5

- The "run to the blocked room anyway" route card now shows **why** the route is blocked, as subtext — previously the reason was computed but had nowhere to display, so a blocked card gave no clue what stopped you
- A route blocked only by your level now names the **level gate** (and the level it needs) at the destination itself, routing around level-gated teleport shortcuts a blocked walker wouldn't take — so a walk into the Ancient Fortress names its level-75 gate, not a level-40 portal shortcut on the way
- The Choose-a-route window is wider so its cards no longer get cut off
- bug reports addressed: paradigm-20260914-150959, paradigm-20260914-201123

## 3.86.3

- Bug reports now capture the route planner's decision for your last walk-to: from your current room to the destination you picked, whether it's reachable, and — when blocked — the exact exit it stops at with that exit's raw gate fields, so a "blocked / no reason" route card can be diagnosed from the capture
- bug reports addressed: paradigm-20260914-191158

## 3.86.2

- Gear thrash fixed: the travelling→Default combat swap is debounced, so Paradigm's rapid *Combat Off* / *Combat Engaged* flicker no longer yanks you between your While-Moving and Default gear on every brief engage (the astral-slippers on/off churn) — a fight that outlasts a short settle still gears up
- Boss timers now auto-start on a kill inferred from an exp gain, where the engaged target was dropped before the death registered: the just-killed name is retained and matched against the boss table
- Boss timers also auto-start via a roster fallback — a boss seen in the "Also here:" list that vanishes from a same-room re-parse (with no departure line) is marked killed, covering kills you never engaged
- bug reports addressed: paradigm-20260914-154019, paradigm-20260914-173323

## 3.86.0

- New Emergency heal tier (Spells + Health): a third configurable self-heal that fires the instant HP hits its own threshold (default 20%). It's a reorderable row in the spell-type priority list, defaulting to slot 1 so it leads every between-round cast — but you can rank it anywhere
- The downed-ally rescue is now a row in that priority list too (formerly a hidden always-first cast), defaulting just below the party heals
- Emergency heal fires in any state (combat, resting, mid-walk) and ignores the mana-floor conservation gate — a true last-resort save; it still won't attempt a spell you can't afford the mana for
- Falls back to Major heal, then Minor heal, when its own spell is left unconfigured, so a low Emergency threshold alone still guarantees a life-threat cast
- Emergency heal spell + threshold + both new priority slots are per combat profile

## 3.85.0

- Spell Book: All / Heals / Buffs / Attacks / Party+AoE tabs across the top narrow the grid to what a spell actually does
- A spell can land in more than one tab (a whole-party buff shows under both Buffs and Party+AoE) — switching tabs re-filters the same list rather than sorting each spell into one bucket
- The class spell list (the Spell Book and the Settings → Spells pickers alike) now respects alignment — a not-yet-learned Good/Evil/Neutral-only spell your character couldn't currently learn is left out. The filtering rule already existed in KnownSpellCatalog but was never fed a real alignment; it now reads the same `who`-observed alignment the Equipment Manager's own Good/Evil gear filtering already uses
- A spell you've already learned never disappears if your alignment later drifts away from it — an alignment-quest reward stays yours regardless of where your alignment goes afterward

## 3.84.0

- New map overlay: **Level gates** marks every room holding a level gate with an amber corner wedge, so a doorway that won't let you through reads as shut before you walk to it
- Covers gated exits, level-gated room teleports, and level-restricted boat sailings
- Describes the map rather than your character, so it works unconnected and never goes blank waiting for a level to be read; on by default, saved per character
- Room-command tooltips now show a command's level requirement alongside its cost, on both stock and Paradigm — a captain's passage reads "costs 200 Platinum, Level 50+" instead of hiding the floor
- A room command gated only by level now appears in the tooltip at all, where before it was dropped for having no price


## 3.83.9

- Newhaven's Arena is recognised as level 1-3 only on stock, so a higher-level character is routed around the entrance instead of walking down and being refused

## 3.83.8

- The `gwra` (god's wrath) alt-attack spell's hit line never matched at all — the apostrophe in "god's wrath" broke the attack-line pattern's target capture, so every round/monster-observation stat, the idle-stall watchdog's activity clock, and attack-cast confirmation stayed blind to every gwra hit for the whole session
- A full-dodge outcome that drops the leading "The" and its verb ("whale shark  at you, but you dodge out of the way!") is now counted as combat activity too, via the already-narrow UserDodges pattern — stacked with the gwra blind spot above, a round using both read as total silence and force-cleared a live combat gate, sending the walker off before the mob was dead
- bug reports addressed: paradigm-20260914-055853

## 3.83.7

- A hazard crossing accepts any counter the game does: a carried wooden skiff, silverbark canoe or river punt covers a river the route would buy a log raft for (Crystal Lake still takes only a raft or skiff)
- Party provisioning asks about every boat that works and hands over whichever a member actually has, instead of buying rafts for members who already carry a canoe
- A boat picked up or handed over on the way to the shop cancels the planned purchase
- The route card lists the alternatives after the counter it would obtain

## 3.83.6

- ParaMUD exp needed follows the 1.9 curve (growth tapers from level 34), so auto-train, level-up announcements, the level projection and TNL no longer overstate exp past level 35

## 3.83.5

- A gear swap no longer makes a loop send the same move twice and walk into a wall, which had been desyncing the circuit into a lap that re-blocked every time
- bug reports addressed: paradigm-20260914-054046, paradigm-20260914-054501

## 3.83.3

- A move echo pushed off the prompt line — by auto-sneak firing in the same breath, or a BBS broadcast landing mid-render — is recognised again, so the walker no longer mistakes a real arrival for a re-look
- A walk step that goes out and never confirms now escalates to recovery after 10s instead of parking the walker until you type a move yourself
- Turning auto-combat off the instant after an attack — swing or spell — now still sends the break, instead of running off engaged because the game hadn't said "Combat Engaged" yet
- bug reports addressed: stock-20260914-000112, stock-20260914-000155, stock-20260914-003246

## 3.83.0

- Auto-train now checks it can afford the training before walking anywhere, and collects the difference from your stash rooms and bank when it can't
- Banked levels spanning two trainers no longer strand at the first one's ceiling — the run walks on to the trainer that covers the next level
- A stash that's been emptied by another player is written off on arrival and the run re-prices from where it stands instead of giving up
- When nothing reachable covers the bill, auto-train stays armed and logs how far short you are and roughly how many laps will close it
- Auto-Get Cash is borrowed for a collection trip and restored afterwards; auto-stashing is suppressed so the trip can't re-hide what it collected
- New Auto-Trainer setting: train once this many levels are stacked, so one detour trains several levels
- Auto-train is solo-only — training disbands a party server-side
- A run that trained something offers its purse to auto-deposit once the loop is back up
- Auto-train / Auto-train stats now live only on the CP Allocation tab — the duplicate pair on Settings → Auto-Trainer is gone, and an Apply there can no longer undo a toggle set on the CP tab
- A loop no longer fails with "door open failed" on a door that was already open: the server's past-tense "The door was already open." reply went unrecognised, so the door step waited for a confirmation it had already been given and timed out
- Auto-train sends a bare return on leaving the train-stats screen, so realms that don't redisplay the room on their own no longer leave the client sitting idle after a successful train
- A move refused by a level cap or a permission check is now recognised as a failed move — the walker was never told the step failed, so a return-to-loop through a room you'd out-levelled just stopped dead
- bug reports addressed: stock-20260913-232235, stock-20260913-233911

## 3.82.0

- Level Projection: pick which columns the grid shows, saved per character
- Seven new opt-in columns, all off by default — BS Accy, Spellcast, Perception, Thievery, Traps, Picklocks, Tracking
- BS Accy projects backstab accuracy per level, realm-split, with gear and quests folded in
- Perception and the four thief skills now project per level, gear and quest +skill bonuses folded in
- CP tooltips list the utility skills each stat feeds, and only name a thief skill your class or race grants
- Item and quest +Tracking bonuses are counted at last

## 3.80.1

- A move typed while the prompt still showed "(Resting)"/"(Meditating)" no longer strands the walker in an identically-named room — its echo was being split off with the tag still attached, so the echo gate never recognized it and only a manual `rm` (or the 10s stall watchdog) got it moving again
- bug reports addressed: paradigm-20260913-210626

## 3.80.0

- New Multi-attack 2 slot on the Combat tab: a second room spell that takes over once Multi-attack 1 hits its cast cap or falls under its mana floor
- Lets an expensive room nuke open for a cast or two and a cheap one finish the pack, for far less mana over the fight
- Off by default; shares Multi-attack 1's Min enemies, keeps its own Max casts and Min mana, and resets per room
- The existing Multi-attack row is now labelled Multi-attack 1
- Combat profiles carry both room slots, and a drain now yields to whichever of the two is carrying the round

## 3.79.13

- Route picker: the optional shortcut is now its own selectable card. Pick it and, if you're not carrying the shortcut item, the walker goes to the item's source, tries to get it (kill the dropper and grab the drop), then takes the shortcut if it turned up — or the long route if the source was dead/empty
- Shortcut items are still never auto-fetched on their own; the pick is the consent

## 3.79.12

- An available update now scrolls **UPDATE AVAILABLE!!!** across the title bar, highway-sign style, until you take it — character and BBS stay pinned on the end so alts remain tellable apart
- Updates are re-checked at 9am and 9pm, so a client left running for days no longer sits on its launch-time answer
- Settings → General "Check for updates on startup" is now "Check for updates automatically" and governs both (existing preference is kept)

## 3.79.10

- Updating while connected now closes the connection cleanly instead of letting the socket die with the process
- The update restart reopens the same character, and reconnects on its own when you were connected before it ran
- The profile is reliably saved on the way out of an update (with "Confirm exit" on it could be skipped, and a prompt nobody could answer appeared mid-update)
- File → Quit's "Confirm exit" prompt actually holds the exit now — cancelling it no longer quits anyway

## 3.79.6

- Route picker no longer marks an optional shortcut item as "required": it now tells a genuinely-required gate (the route can't be reached without it) from a shortcut an item merely unlocks, commits the reliable route, and offers the shortcut separately with the rooms it would save
- A required gate item you already carry now shows in the requirement list ("— you have it") instead of silently vanishing
- Shortcut items are never auto-fetched (their source may be unreliable, e.g. a monster drop)
- bug reports addressed: paradigm-20260913-100733

## 3.79.5

- Fixed a crash when opening Game Data → Quest Flags (the index could rebuild on two threads at once, corrupting its sort)
- bug reports addressed: Crash-20260913-120450

## 3.79.4

- Splash update banners now read **UPDATE AVAILABLE!!!**
- The "check for updates" menu entries (Help and Tools) are now **Update the Client**
- The update window shows the new version's CHANGELOG entry instead of the release page's publish boilerplate
- Self-update cleanup: the swap helper now deletes itself along with the download + backup, leaving no temp files behind

## 3.79.0

- Auto-detect completed quests from your in-game flags on login (opt-in, Settings → General) — reads flag values (paradigm `abil`, stock `sys god abil`) and ticks Complete; one-way, never un-marks. Turning it on mid-session fires the check immediately and re-reports what's still available
- Quest editor: per-quest "Completes at flag value" — the crawler's guess, editable to cover quests it can't derive
- Game Data → Quest Flags: Step shown beside the flag name
- Stock flag read uses the BBS "Sysop god lives" sys-god access
- Sync only checks quests you can complete at your current level, and never treats alignment "check" helper flags (internal turn-in markers) as quests

## 3.78.0

- Self-update: **Help / Tools → Check for updates…** downloads the latest release for your platform, verifies its checksum, swaps it in, and relaunches
- Startup update check flags a newer build with red **UPDATE** banners flanking the title on the splash screen — notify-only, never auto-installs
- New Settings → General "Check for updates on startup" toggle (on by default)

## 3.77.15

- The status-bar TNL now shows a bracketed **(+N.NN lvls)** ratio — how far past your current level your exp already sits (e.g. `(+2.91 lvls)` = two banked levels and 91% toward a third) — so a large TNL time on a lower level reads clearly, since TNL counts to the next level you can still earn

## 3.77.14

- `@loop last` re-runs the last loop you ran this session — including an ad-hoc loop that was never saved — so a party member can put you back on it after a stop/@stop
- The Navigation window's Loop button now pre-loads the last loop run this session into the builder, ready to Run again or re-Save; new Settings → General "Load last ran loop" toggle (on by default) turns this off if you'd rather always start empty
- Added a "Clear all" button (left of Save in Loop mode) that wipes every selected step so you can start a fresh loop

## 3.77.11

- Fixed single-target attack spells that never switched to the configured alternate: a spell whose damage line doesn't start with "You " (many narrate the hit in third person, e.g. "Spiritual power strikes X for N damage!") never confirmed its cast, so MaxCastsPerRoom's tally froze and the spell auto-repeated forever instead of capping out
- bug reports addressed: paradigm-20260913-040159

## 3.77.10

- **Auto-connect when profile loads** now fires on the profile you **launch** with — a `--profile` start, or a new instance spawned by Profile Management's **Load** — not only on an in-session open; previously the launch profile loaded before the auto-connect handler was wired and silently skipped it
- Auto-deposit bank runs now **walk to and from** a gated grind area (key-door, hidden exit, summon-drop key, lever/ask-NPC gate) instead of going idle at the bank — the return leg uses the full gate-aware pathfinder, not a plain walk (walking out is easy; walking back in needed it)
- Auto-train trainer runs use the same gate-aware pathing out to the trainer and back into the loop
- Fixed a deposit that ran its completion twice on arrival (the second pass found nothing to bank) and doubled the return walk
- bug reports addressed: paradigm-20260913-005647, paradigm-20260913-022254

## 3.77.7

- `/state` reports whether the client is connected and whether an auto-redial is armed — the first thing you check on a client that looks stuck, and previously only inferable from the log going quiet

## 3.77.6

- A party member's **blind / diseased / held / poisoned** chip now clears the moment you witness *any* cure land on them — including a cure cast by a party-mate using a spell your own class can't cast (a Priest's cure poison, antidote, freedom, cure disease, or a heal+cure). Previously only your own configured cures were recognized, so a cross-cast cure left the chip stuck until the next `par`
- bug reports addressed: stock-20260913-010407, stock-20260913-010452

## 3.77.5

- Removed the non-functional **Sysop map** checkbox (Settings → BBS): the game's `sys map` output can't be reliably matched to the room graph, so it never drove anything — `sys st` remains the working location-recovery power

## 3.77.4

- macOS Cmd+C now copies the selection in the Backscroll and Conversation windows (previously only Ctrl+C or right-click → Copy worked there)

## 3.77.3

- Retired the defunct one-time message-data migrations (pre-split retirement + forced reseed) now that their rollout window has passed — the shipped message seed already refreshes itself on launch
- Documented the clean-install fallback for anyone jumping from a very old build whose catalogue still looks stale

## 3.77.2

- The unrecognized-message capture no longer flags your own `stat` / `exp` / `health` sheet or `spells` / `pow` listing as review candidates — each is read by its own parser, not the message catalogue, so polling one no longer floods the queue with its rows
- bug reports addressed: unrecognized-lines-20260912-235152, unrecognized-lines-20260912-235315

## 3.77.0

- The Local control API can now issue commands: `POST /command` runs any `@`-command through the same handlers a party member's would, `POST /send` types a line at the game, and `GET /commands` lists what's available
- New **Allow destructive commands** checkbox (off by default) — while off, anything that ends the session or can't be undone (`@suicide`, `@hangup`, `@relog`) and the raw-line passthrough are refused; the classification comes from each command's permission category, so a command added later can't default to allowed
- Every command issued through the API is logged at Info, and a bug report now records whether destructive commands were permitted

## 3.76.0

- New **Local control API** (Settings → General, off by default): a loopback-only HTTP endpoint serving live client state, the pause-gate history with who asserted each one, the program log with a tail cursor, the terminal scrollback, and every section a bug report captures — so a stuck client can be inspected while it's stuck instead of reconstructed from a log tail afterwards
- Includes a live event stream (Server-Sent Events) of log entries and gate changes as they happen
- Also serves the reference side: the saved loop library with per-loop exp / danger rollups, one loop's waypoints with the monsters at each stop, any room's monsters grouped lair / placed / assigned, and a monster's full record — so "which loop should I run?" is answerable from the data rather than by opening each one
- Bound to 127.0.0.1 and gated on a bearer token, since any local program — or a web page you're visiting — can otherwise reach loopback; the token is revealed on request in Settings and never appears in the log or a bug report

## 3.75.0

- Tab-completes the word you're typing — in the terminal or the Conversation window — against the leading word of your carried, worn, and key-ring item names (`drop emerald-` + Tab → `drop emerald-hilted rapier`; a "bronze emblem" needs `bro`/`bronze`, not `e`); Shift+Tab steps backward through other matches; never active while a full-screen form (trainer stats, character creation) owns the keyboard
- New Settings → General toggle, "Tab-complete inventory item names while typing" (default on)
- Fixed a ~29s UI freeze on profile load / game-data switch on realms with a large Monsters.json (e.g. Paradigm) — the room→monster spawn index deduped with an O(n) list scan per insert, which blew up into an O(n²) build on rooms with many "Summoned By" references; now O(1) per insert and warmed in the background like the other per-set indexes
- Fixed auto-rest/meditate firing on a momentary HP/MA dip that recovered again a tick later (e.g. a kill's mana cost dipping below the rest-trigger right as a regen tick was about to bring it back up) — the rest command now waits one dispatch tick to reconfirm the pool is still below its trigger before committing, so a blip that self-resolves no longer interrupts movement
- Fixed auto-rest/meditate still firing after a genuine mid-combat dip fully recovered on its own before the fight ended — a confirmed gate was holding out for the full rest-target instead of the ordinary rest-trigger, so combat ending committed to a rest the pool wasn't low for anymore; it now clears at the trigger until the rest command actually goes out
- Fixed auto-rest/meditate still firing on a mid-combat dip that recovered in the very same wire burst as combat ending — HP/MA and the "combat's over" flag can update as two separate ticks off one server read, and when the combat flag lands first the rest command was committing off the about-to-be-overwritten stale low reading; combat ending now re-runs the same one-tick reconfirm the initial breach uses before actually sending
- bug reports addressed: paradigm-20260911-231808, paradigm-20260912-093819, paradigm-20260912-103110, paradigm-20260912-123108
## 3.74.13

- Settings → BBS saves the login you typed even if you click to another board before pressing OK — username, password, sysop flags, Sys Goto table and logon steps were silently dropped on every board but the selected one
- Imported logon steps survive a board switch the same way
- Cancel still discards every board's pending edits, and a character swap mid-window drops them rather than writing one character's logins onto another

## 3.74.12

- Profile Management gains "Edit settings…" on the BBS rail (and double-click a row), opening Settings → BBS with that board already selected
- Adding a BBS hands straight off to its settings, so a fresh board isn't left hostless with nothing pointing at the fix
- Roomba table lists one row per sort rule, so a room's rules can be dealt with one at a time
- Remove drops the highlighted rule(s) instead of the room's whole rule set — the room leaves the list only when nothing is left to sort by
- Remove takes a multi-row highlight (ctrl/shift-click) and clears every highlighted rule
- New Edit button reopens the highlighted row's room in the rule picker, prefilled — fix a rule, add another, or flag catch-all without removing and re-adding

## 3.74.9

- A partymate's ailment chip no longer expires off the wrong number: the duration read a monster's to-hit value as if it were a spell number, so any physical attack whose accuracy happened to equal the ailment's spell number matched, and that attack's damage was then used as the cast level (431 such collisions ship in the Paradigm data — `fear` vs an accuracy of 60 being the common one)
- Monster attacks that can never land no longer influence ailment durations
- bug reports addressed: ailment-duration-misattribution-20260912

## 3.74.8

- Unrecognized-line capture now recognizes **templated** catalogue messages, so known casts (`Raijin casts minor healing on Raijin!`, `You invoke the way of the swan.`) are no longer staged for review — previously every templated message in the game read as unknown
- Buff wear-off lines matched as phrases rather than exact text, so the server's trailing punctuation no longer defeats them
- Shipped templates too vague to identify a line (`The {source} {spellname}!`) are skipped for recognition instead of swallowing genuine unknown messages
- Capture skips `par` party-screen rows, room-light announcements, third-party physical attacks, and another player's failed cast
- Monster death messages dropped by position (the line before an experience gain), and rows captured for them earlier are cleared out
- Engine-issued commands no longer leave their echo (`swan`, `tige`) in the queue
- Unrecognized Lines table updates in place — live capture no longer snaps the list back to the top or drops your selection
- A ranged attack that names ammunition but no weapon (`Suijin shoots an arrow at bandit!`) reads exactly like a projectile spell, so it's settled by the actor's class: a player whose class has no magery can't be casting, so the line is dropped — while the same line from a caster stays captured
- Monster spell messages and ambient room-spell flavour still captured, deliberately
- **Likely source** now derives from the line instead of the room, so it stops answering the same thing for every row: a line naming a room monster gets that monster's spells tagged with how each fires (`bites (#80) — forest spider, on hit`), a line naming none gets the room's own on-entry spell (the source of the atmosphere lines — `An ominous wind blows through the trees` is the darkwood forest spell), and with neither the column is blank rather than a guess
- Never-firing monster attack slots (0% chance) no longer contribute to attribution
- bug reports addressed: unrecognized-lines-20260912-122401

## 3.74.0

- Party-ailment signalling reworked to interoperate with MegaMUD in a mixed party:
  - A partymate's **poison** chip is read from the `par` party-screen `P` flag (set and cleared each poll), so it shows even when they're on MegaMUD; poison is no longer announced on say (the `@wait` to the leader stays). Your own poison chip still comes from your apply/wear-off messages.
  - **Blind / confused / diseased / held** now announce a bare `@blind` / `@confused` / `@diseased` / `@held` on say at apply only (MegaMUD parity — no `on`/`off` suffix); on clear nothing is said.
  - The client now **witnesses a monster's ailment-apply** landing on a partymate and lights their chip, then clears it when the spell's own duration (derived from the casting monster's level) elapses — so a member's chip no longer sticks forever waiting for an `off` that never comes.
  - A member's chip clears on whichever is observed first: a witnessed cure on them, the spell-data duration timing out, the `par` `P` flag dropping (poison), or a `@status` reply.
- **`@panic`** (MegaMUD party bail-out): a leader whose HP crosses the "hang if below" floor can say `@panic` to the whole party and then escape (hang up, or break + sys-goto-wimpy per the Health tab). Two Settings → Party checkboxes: **Use @panic while leading** (send, off by default) and **Ignore @panics** (off by default — an un-ignored `@panic` makes you bail the same way your own low-HP emergency would). A received `@panic` still honours the Disable-hangups master switch for the carrier-drop (it'll wimpy-jump if configured but never be force-dropped).
- Party window now shows **your own entry while solo** (not just in a party), live-updating its HP/mana and ailment chips from your state — handy for watching the client recognize an ailment apply/clear in real time. It's display-only: a lone self row is never treated as a party.
- Settings → Spells ailment section simplified to one **"Ignore X"** checkbox per ailment — it now suppresses **both** the party `@wait` and the say announce (the separate "Don't announce X" checkboxes are gone).

## 3.73.2

- Route picker's "Search en route" now buys the counter at a shop as a last resort — when nothing turns up en route — instead of just stopping at the hazard's edge
- Auto-Search drives the per-room `sea` while moving: picking "Search en route" turns Auto-Search on for the leg and flips it back off once the counter lands (found or bought); the "Obtain, then cross" (buy) card conversely uses a counter found loose en route instead of buying it when Auto-Search is on
- A walk that didn't begin on a teleport route no longer silently switches to one when it re-plans mid-trip (e.g. after a searched-for counter turns up) — it keeps to the walking route and only uses a teleport if walking is genuinely impossible
- Removed the Settings → Other "search rooms if item needed" checkbox — searching for a route item is now driven by the master Auto-Search toggle (which the "Search en route" card turns on for the leg), and the shop/give/drop acquisition is armed by accepting a gated route in the picker

## 3.73.0

- Loop nav-line keeps its approach colour the whole way to the loop; a combat pause mid-walk-to no longer flips it to the running-loop colour — it changes only once you're actually looping
- Condition tracker ignores a corrupt too-short message pattern (a stray 1-character "applied"/"wear-off" left by some older MDB imports) instead of matching it against nearly every line and spamming "condition applied/ended" in the program log
- Such a malformed record now surfaces on the Game Data → Incomplete Messages worklist (flagged "too short") so it can be found and repaired
- bug reports addressed: paradigm-20260911-003738, paradigm-20260911-004201

## 3.71.0

- Navigation can now re-locate itself in a block of identically-named rooms **even with automation stopped** — walking a same-name grid by hand, or being dragged by a party leader: it narrows down which look-alike room you're in from the sequence of moves you make and the rooms they reveal, and silently re-anchors the instant that sequence fits exactly one room
- Sends nothing to the game to do this (pure inference from moves you're already making); if the walk stays genuinely ambiguous it stays Lost rather than guess
- Stands down while an automation engine is driving, so the walker's own recovery still owns that case
- Map: up/down corner badges get a dark rim so they read over a claimed fill (current room, lair, shop, spell) instead of blending in, and are suppressed on rooms where the up/down colour is already the whole-node fill (no redundant triangle-on-itself); the current-room fill is also a touch darker

## 3.70.0

- Navigation no longer loses track of itself looping a block of identically-named rooms (e.g. the Soldier's Quarters grid), reworked across three layers:
  - A movement command the game silently drops to its typing-rate limiter ("You are typing too quickly - command ignored") is un-counted, so the tracker can't run a room ahead of you
  - Position now advances on the server's **command echo** ("[HP=..]:e") — the causal proof your move executed — instead of a timing guess, so a stray room redisplay (a passing mob, a regen tick, a combat redraw) can no longer be mistaken for your move's landing, no matter when it arrives; the echo is read after whatever prompt/statline you've configured, not just the default shape
  - While walking an ambiguous area, the path itself now narrows down where you are and re-anchors you without the slower reverse-walk recovery
- **Fear** is now a tracked condition in its own right (the "You are afraid!" debuff, e.g. a terror beast's shriek): it shows as **Fear** in the Messages game-data editor and the condition log, distinct from a plain movement-held, while still halting navigation so the client doesn't walk while being shoved around
- bug reports addressed: issue #478

## 3.69.0

- Route planning now counts the item a hidden exit's opener needs, so a walk through one fetches it instead of marching to an exit it can't open
- Route picker names that item up front rather than offering the shortcut and going quiet about it
- A locked door's key is fetched when a room command can summon a guaranteed dropper for it — walk there, summon, fight, collect, carry on; a key you can pick or bash, or one that only drops on a low-percentage lair roll, is still left alone
- Room commands that summon, teach a spell, grant an ability, drop an item, or take one now show in the map tooltip instead of nothing at all
- Room info panel gained the room-commands section it was already documented as having
- A locked door whose key id matches no item reads as the plain door it behaves like, instead of naming a key that doesn't exist
- Choosing "obtain then cross" in the route picker now actually fetches the route's gate items — it only ever armed hazard counters, so an item-gated pick crossed the gate having arranged nothing unless "search rooms if item needed" happened to be on
- Auto-search no longer fires a `sea` in every room while detouring for an item an NPC hands over on a keyword — searching stays on for shop items and percentage drops, where finding one loose actually helps
- The walker no longer reads its own multi-action command (`step tile`, `climb rope`) as a hand-typed move and pauses itself mid-detour
- A crossing whose item is already being fetched waits for it instead of being attempted and failed first — no more rubbing an orb you aren't carrying and bonking on the exit
- After asking an NPC for a path item the pack is re-read with `i` instead of trusting the hand-over line — that wording is per-giver flavour text and some givers never name the item at all, so the walk was failing for want of an item it had already been handed
- A gate item a fulfiller had to defer on is offered again on the next walk, so a two-gate route no longer fetches the first item and then dies at the second
- A locked door whose key is being fetched waits for it, instead of the door engine burning its one use-key attempt before the key arrives
- Resuming after fetching one gate item no longer refuses the rest of the route — a two-gate trip used to collect the first item and then declare the second gate impassable
- The room is re-read straight after a summon so the roster sees what arrived, instead of waiting on a redisplay the engine never promised
- bug reports addressed: paradigm-20260911-010954, paradigm-20260911-095404, paradigm-20260911-100708, paradigm-20260911-103025, paradigm-20260911-103315, paradigm-20260911-110624, paradigm-20260911-112005

## 3.68.1

- A "your weapon has no effect" reply is now blamed on the weapon the game confirms is in your hand, not the one the engine has already asked for — a working alternate weapon was getting written off mid-swap, and the monster then read as unkillable for the rest of the room
- A swing that lands damage clears that monster from the weapon's no-effect list, so one stray "no effect" can no longer strand you against something you are visibly hurting
- Monster Intel drops its "physical attacks had no effect" note for a monster once one of your swings lands on it
- Bug reports now show the per-room weapon-no-effect lists behind a monster the engine has written off
- bug reports addressed: paradigm-20260910-214553

## 3.68.0

- An interrupted Roomba sweep no longer dumps its load on you: what it was carrying and where each piece was headed are remembered per character, verified against a real inventory read, and delivered next time
- New **Resume** button on the Roomba tab — carries on from a stopped sweep without re-walking the whole circuit, and survives closing the client
- Auto-get and auto-discard now pause for the duration of a Roomba sweep, so loot can't eat the carry headroom Roomba needs for its moves and nothing Roomba is relocating gets binned
- Roomba now sorts auto-get- and auto-discard-flagged items into their labeled rooms like anything else (the engines that used to fight it are held off during the sweep)
- A Roomba sweep now stops once nothing more can be moved — one fruitless lap plus a verification lap and it finishes, instead of circling the house forever (a sweep once ran 70 laps re-trying moves it had no headroom for); anything left unsortable is listed in the Roomba Log
- The Roomba Log gains an **Out of space** section naming the categories that need another room, and the map rings a Roomba room that ran out of space
- A loop blocked because it lost track of where it is asks the game for its position without waiting out the repeat-ask delay, so the retry isn't denied every time
- Recovery attempts are spaced out, so a reroute that instantly re-blocks can't spend the whole retry budget in one second
- Fixed a crash when fleeing a fight from a room whose way back is a teleport (e.g. the Negative Power Plane) — the retreat now stops at the teleport instead of taking the client down
- bug reports addressed: stock-20260904-135419, stock-20260904-143436, Crash-20260908-181131, stock-20260910-223956

## 3.67.0

- `@help <command>` now replies with that remote command's syntax + a one-line description (the command name is accepted with or without the leading `@`, so `@help suicide` and `@help @suicide` both work)
- Bare `@help` still lists the commands you're permitted to use, now with a "type @help <command>" hint
- `@help` still requires the `@` like every remote command — a plain `help` typed between players in chat won't trigger it

## 3.66.0

- Character Workshop CP Allocation tab: each stat column header now has a mouseover listing everything that stat drives, one effect per line, with this character's next breakpoint for each — spend CP to a real stopping point instead of guessing every 5th/10th point
- Tooltips are complete and class-aware, showing each effect's current value + magnitude: Health shows max HP (gain per point) + HP regen (idle/resting); carry weight shows current capacity + per-point rate (steeper past 100); casters show mana regen AND spellcasting under their actual casting stat (Mage INT, Priest WIL, Druid INT+WIL, Bard CHM — max mana is level×magery, not a stat); accuracy follows the Stock/Paradigm weighting
- Level Projection tab gained derived-stat columns — Accuracy, Crit, Dodge, Stealth, Melee damage, Max encumbrance, Magic resist — projected per level the way HP/Mana already are
- Level Projection now reflects the real character: it folds your equipment's and completed quests' direct bonuses (max HP/mana, regen %, +dodge/crit/stealth/magic-resist/damage/carry) on top of your gear-boosted stats; the HP/tick column shows idle / resting
- Help guide gained a "What your stats do" section explaining what each of the six base stats affects
- Paradigm note: accuracy/dodge/stealth/damage ratios are realm-verified; crit's AGI term, encumbrance and magic-resist use the stock formula for both realms (unverified on Paradigm) and are flagged as such

## 3.65.0

- Combat profiles expanded from spell-only snapshots to full quick-swap loadouts: each profile now also carries the attack commands, room thresholds (min/max monsters, run distance), the primary/alternate weapons (+ off-hands), the entire Health tab, and the Spells tab's between-round priority order + healing/regen picks
- Every per-profile settings group on the Combat, Health and Spells tabs is wrapped in a "Combat profile: <name>" border; shared settings stay outside (Spells cures / bless timing / ailment gates + the Buff Watchdog self-bless slots stay per-character)
- Each profile now has its own distinct colour — its chip, its bordered groups (all three tabs), and the Workshop's Default-set weapon rows all take that colour, so profiles are visually distinct
- New weapon pickers on the Combat tab; a profile's weapons live in the Workshop Default gear set and switch with the profile, so the equipped weapon changes on swap
- Player Workshop Equipment Manager marks the Default set's weapon rows with the active profile name + colour to show they're synced
- The combat-profile chip selector moved to the top of the Combat tab; @profile / the toolbar cycle / the Action menu now swap the whole loadout
- Removed stale "wires in PR 9.x" / phase-plan references from Settings tooltips (General, Health, Combat, Auto-Lair, Other)

## 3.64.0

- Stock: two configured buffs that conflict one-directionally (e.g. greater bless removes chant, but chant doesn't remove greater bless) are now **both kept** — the Buff Watchdog casts the remover first and re-applies the removed buff after each remover recast, instead of letting the wrong cast order silently knock one off
- Only on stock, where a buff's removal fires just at cast; Paradigm (continuous re-strip) still suppresses the loser per #540, and mutual pairs stay last-cast-wins on either realm
- The kept buff's row shows "both kept" instead of a stuck conflict; bug report lists the collision-ordered buffs
- The "mana to maintain" readout now accounts for it — a collision-ordered loser is budgeted at its remover's (shorter) duration since each remover recast re-casts it, and a suppressed loser costs nothing

## 3.63.1

- The pre-engage "can I kill this?" check now weighs per-monster spell overrides, so the walker no longer skips a monster its weapons can't hit but an override spell can (a mana-blocked override reads as wait-for-mana, not unkillable)

## 3.63.0

- Per-monster **combat overrides** in Game Data now cover the whole single-target chain, not just two slots: **Debuff (single target)**, **Normal attack spell**, **Alternate attack spell**, and a new **Physical attack** command — each pinnable against an exact monster
- Override spells now **substitute into their rung and run the same gates** as the configured Combat-tab slot (Max cap, Mana floor, and the immunity / level / element-resist skip) — they are no longer a blanket bypass, so an override the target can't be hit by falls down the cascade instead of wasting the round
- New **Physical attack** override replaces the weapon command only on a round the engine already chose physical — it doesn't force physical or suppress the spell rungs
- The old "Override Attack" raw-verb command moved to the **Physical attack** box (existing data migrates automatically); the spell boxes are now spell-only
- Monster editor relabelled to mirror the Settings → Combat grid; bug report lists all four override rungs per monster

## 3.62.0

- Buff/heal/cure maintenance no longer sits idle forever while Sneaking or Hidden — casting breaks stealth, but that's handled now instead of silently blocking the cast
- New **sneak-aware casting** (whenever Auto-Sneak is on): after any auto-cast the client re-sneaks in place, and while sneaking with Auto-Combat off a due buff/cure/heal waits for the next empty room (then casts + re-sneaks) rather than stripping sneak in a room you're passing through
- A see-hidden room cleared by *Clear hostiles when sneak broken by see-hidden monster* now catches up the held casts there, then re-sneaks and continues
- Emergency survival (life-threatening heal, flee, emergency hangup) always fires immediately; Auto-Sneak off reverts to casting on schedule wherever you are
- Buff Watchdog: unchecking a whole-party buff's **Party** master now clears Solo and stops every future cast, including while alone
- **Add all blesses** now adds whole-party rows fully off (both Party and Solo), matching the UI promise that bulk-added party buffs never start casting until you opt in
- Buff Watchdog: the inline checkboxes and buttons (Self, members, All/None, ▲▼, ✎) are clickable again — the row drag-reorder handler was swallowing every click in the panel
- Buff Watchdog: a buff stripped by a newly-cast buff that removes it now has its timer cleared when the clobbering buff lands, instead of lingering as though it's still up — each spell respects its literal Removes list (e.g. casting greater bless clears an active chant; casting chant leaves greater bless alone)
- Buff Watchdog: re-casting a buff that had earlier been stripped now correctly drops whatever replaced it (e.g. re-casting greater bless while a chant is up now clears the chant instead of leaving it stuck on "conflict") — the stripped buff's applied-latch is released on clobber so its re-cast re-confirms
- Buff Watchdog: when you've configured both a buff and one it permanently removes one-directionally (e.g. greater bless removes chant, but chant doesn't remove greater bless), the loser is no longer cast or timed on anyone — it reads "covered by" the winner instead of a stuck "conflict" (Paradigm only, where an active buff re-strips its removes continuously; mutual pairs like bless ↔ greater bless stay last-cast-wins)
- **Save profile** put back on the File menu with a floppy-disk toolbar icon (quick one-click write of the current profile + settings); New / Open / Save-as profile retired from the menus and shortcut list (Profile Management covers them), and Profile Management gained a **Ctrl+P** shortcut
- bug reports addressed: paradigm-20260909-134825, paradigm-20260909-142359, paradigm-20260909-144119, paradigm-20260909-220212, paradigm-20260910-000144, paradigm-20260910-001023, paradigm-20260910-012303

## 3.61.1

- Switching profiles no longer strands the new character at the game main menu — a stale low-HP hangup from the previous character was suppressing realm auto-entry
- Switching profiles clears the outgoing character's live HP so it can't trip a spurious low-HP hangup on the swap
- Login "quest available" announcements only fire once you're actually in the realm, not while sitting at the login menu
- bug reports addressed: paradigm-20260909-172633

## 3.61.0

- Buff Watchdog config list: re-arrange buff rows by drag (grip handle) or ▲/▼ buttons; the order persists
- New **Cast priority** toggle — Default (by type) casts self→whole-party→item regardless of arrangement; Top→bottom casts in the exact order shown (identical until you re-arrange)
- Once re-arranged, new buffs append at the bottom instead of auto-sorting; **↺ Reset order** restores the automatic grouping

## 3.60.0

- Loops: per-room **"Do not attack here"** flag — the loop skips combat in that room as if auto-combat were off, but a triggered rest still clears it
- Loops: loop-wide **"Only attack in lair rooms"** — only engage in game-data lair rooms; walk through the rest (do-not-attack still overrides on a lair room)
- New **Entire Loop Settings** entry at the top of the CURRENT NAV area — while building a loop, while one is running, and mirrored in the Edit Loop window — home for whole-loop toggles
- Edit Loop table now edits each waypoint's command / delay / no-rest / no-attack **inline as columns** (the ✎ per-row dialog is gone; the build-time strip keeps it)

## 3.59.3

- MudPlay now has its own icon — an amber **M** in a CP437 double-line box — replacing the default Avalonia logo on the window, the taskbar and the Windows .exe

## 3.59.1

- Combat → Room thresholds: new "Kill all engaged" checkbox — once a room is engaged because its count met Min. monsters, keep fighting it per your combat settings until cleared, instead of moving on when kills drop the count below Min. monsters (for areas where mixed HP pools leave the tanky ones alive); off (default) = current behavior, move on from the leftovers

## 3.59.0

- New **Profile Management** window (View menu + toolbar) — one place to add / rename / delete / load characters, move a character to another BBS, and add / remove / rename BBSes
- **Load** is multi-select: tick several characters and the first loads into this client (when idle) while the rest each open in their own new client — bring a whole stable online in one click. If this client is actively connected it's left alone; every selected character opens in a new client instead of a disconnect→swap→reconnect
- File menu's New / Open / Save / Save As collapsed into a single **Profile Management** entry (the Ctrl+N/O/S/Shift+S shortcuts still work); the redundant "BBS list" entry removed
- Characters can now be **renamed and deleted** (neither was possible before), and moved between BBSes via an explicit **Assign to BBS**
- BBS add / remove moved out of Settings → BBS + Display into the new window; that tab keeps the BBS list for selecting and editing a board's connection/display fields
- Selecting a BBS in Settings no longer silently re-homes your loaded character — moving a character is now an explicit action
- Mutating the loaded character (load-swap / rename / delete / reassign) asks you to disconnect first; other characters are freely managed while connected
- New **Settings → General** picker for how many recent profiles the File menu lists (0–10, default 5); the client now remembers up to ten

## 3.58.30

- Fixed a crash: renaming a BBS to a name whose folder already exists no longer takes the app down — it refuses with a "name already in use" notice and leaves the rename undone
- A deleted (or renamed-away) character profile no longer keeps reappearing in File → Recent — stale entries are pruned from the menu and the saved list
- Buff Watchdog: a buff that isn't set to recast now drops its bar the moment its timer runs out, instead of sitting full at 0s until cleared by hand — only a buff set to recast persists as an expired bar
- bug reports addressed: Crash-20260909-133612, Crash-20260909-133613, Crash-20260909-133636, paradigm-20260909-125700, paradigm-20260909-134710

## 3.58.25

- Every Settings tab now shows which persistence tier each setting saves to, via banner-headed sections — Global (app-wide) / BBS (shared by all characters on the board) / Character profile (only the loaded character) — so it's clear where a setting lands instead of the tiers being interleaved. BBS + Display, General, Toolbar + Shortcuts, and Other split into multiple tier sections; the per-character-only tabs (Health, Spells, Combat, Party, Cash, Statline, Talk, Auto-Light, Auto-Lair, Auto-Trainer, Events) carry a single header naming their tier

## 3.58.24

- Mana-flux reroll: bumping the reroll cap / lowering the threshold now re-rolls the flux that's already up (if its last roll falls short) instead of waiting for the next cast — so changing the setting acts on the active buff
- Mana-flux reroll: new "Reroll infinite" checkbox below Max rerolls — keep re-rolling until the roll clears the threshold, no cap (pauses and resumes across meditation if mana runs dry)
- Mana-regen roll spells now reroll regardless of a slot's target flags: flux is a self-only cast (can't be aimed at others), so a slot left on whole-party no longer silently disables its rerolling
- bug reports addressed: paradigm-20260909-113655

## 3.58.22

- Auto-Lair now walks to the closest lair that's up by the time you arrive (a closer lair still on cooldown that pops during the walk counts, and beats a farther already-ready one) and no longer parks in a wait-room idling for a nearer lair unless it'd actually be ready when you get there — maximizing hits per run instead of waiting out long idle timers
- Gear-set swaps no longer send a redundant "rem" before re-equipping a paired ring/bracelet: the worn-slot snapshot now tracks the game's real finger/wrist order, so wearing the ring auto-evicts cleanly
- Mana rest no longer thrashes meditate↔move↔gear-swap every room: a Pre-rest Mana set (which raises max mana) was dragging the rest target below the rest trigger and flapping the mana-rest gate on and off — rest thresholds now stay anchored to your normal loadout's max regardless of which set is worn, so the character sits and meditates once to top off (like an HP rest) instead of stepping between ticks
- Fixed a two-handed item-use buff (a 2H weapon cast) sometimes leaving the 2H equipped over your normal 1H+shield: the restore now falls back to your Default set's weapon and off-hand instead of only the live snapshot, so a stranded 2H recovers instead of persisting across recasts
- bug reports addressed: paradigm-20260909-074126, paradigm-20260909-090029, paradigm-20260909-095419

## 3.58.18

- Auto-Lair routing-heuristic option now spells "minimize" (was the British "minimise")
- Map legend rewritten to match what the map actually draws: current room now shows its bright ring + centre dot (not a flat swatch), and the walk-to destination, up+down exit rooms, deathpile skull, boss crown (plus stop-before-boss halt ring), trainer chevrons, gang-house robot, avoid/stash X-marks, and the @where result flash are all keyed now (route-line colours stay in Settings → General since they're recolourable)
- Custom monster spawn lines with no "into the room"/"from <dir>" wording (e.g. "A muckworm darts out of the mud!") are now recognized: the client spots the yellow-tagged monster name and engages the room a round before the spawn's first swing, instead of only reacting once it hits you

## 3.58.15

- Equipment Manager's gear-set list is taller so all sets (Default, Backstab, Pre-rest HP/Mana, While Moving, Bossing) show at once without a scrollbar
- Auto-search no longer stalls travel: it releases the walker the moment a room's search comes back empty ("Your search revealed nothing.") instead of always waiting out the full settle window, and its per-room pre-search grace was trimmed to just what's needed to catch a hostile walking in — cutting seconds of latency on long search-along-route runs
- Auto-search now also searches the room a walk/loop/auto-lair starts from — previously the very first room (entered before you set off, or at login) was skipped
- Route ETA no longer counts combat dwell for lairs the party won't actually fight (friendly/fled/neutral-not-KOS occupants) — now applied consistently to the walk-status line, the route-picker cards, and the Details window, so a hostile-free path reads close to real walk time everywhere
- bug reports addressed: paradigm-20260909-004947, paradigm-20260909-055045

## 3.58.12

- Confusion/convulsion fumbles no longer leave you stuck: a fumble eats the command the client just sent, so the client now re-sends it — weapon swings, attack spells (immediately, not on the next round), item uses, and other client-sent commands alike — instead of sitting there (e.g. getting beat on while convulsing)
- Commands you typed yourself are never auto-repeated (that stays your call), and a fumbled movement step self-recovers as before
- bug reports addressed: paradigm-20260908-211659

## 3.58.11

- Auto-Lair moves on within seconds when it walks into a lair that hasn't respawned, instead of standing in the empty room for the full engage timeout
- bug reports addressed: stock-20260908-192900

## 3.58.10

- Exp/Hr estimator now counts a room's summon-spell yield by realm: Paradigm re-rolls every combat round plus on entry, Stock on the slower 6-second medium tick plus on room change (replaces the old quick-kill bonus guess)
- Summon spells with a `nomonsters:` gate are credited only on clear pass-throughs (empty on entry), not when arriving to a full lair
- Estimator panel shows the active realm driving the summon cadence; the bug report captures it

## 3.58.9

- Asylum (teleport-maze) solver no longer fails out when a relocalization peek points at a closed door/gate — it bashes the barrier open first, then looks through it
- bug reports addressed: stock-20260908-205441

## 3.58.8

- Auto-Lair leaves a lair as soon as the fight is over and the loot is collected, instead of always sitting out the full 30-second engage timeout (which is now just an upper bound)

## 3.58.6

- Fixed the Conversation window's outgoing-telepath text drifting onto the wrong, unrelated exchange over a long session (e.g. a `@roomba` answer showing up hours later attached to someone else's unrelated question) — an engine-fired reply was being captured twice (once from the raw send, once from its own on-screen echo), leaving one stale entry queued per reply that permanently desynced every later pairing; captures now dedupe against the send still awaiting its own confirmation
- bug reports addressed: paradigm-20260908-134645

## 3.58.5

- Backstab no longer opens a fight in a room that qualifies for room-spelling — the "don't backstab if room-spelling" setting is now honored (it was previously ignored)
- Self-buff timers survive a hangup/reconnect instead of being thrown away, so re-entering the game no longer recasts every buff; only buffs that actually expired while you were offline recast
- Monsters that burst into the room ("… into the room!") with no direction are now detected and engaged a round before their first swing, instead of only once they attack
- Navigation status no longer sticks on "Waiting" after Auto-Lair is stopped and the walker winds down — the chip clears once the engines are genuinely idle
- Navigation log now records walk-to arrival and stop (with the room), so a report shows how a walk ended
- bug reports addressed: paradigm-20260908-210406, paradigm-20260908-205555, paradigm-20260908-210658, stock-20260908-192900

## 3.58.0

- New **While Moving** gear set — worn while travelling (not fighting or resting) so you can carry +quickness movement gear; swaps to Default and engages on hostiles, reverts to Default when a walk-to arrives. Off by default
- **While Moving** has a **"Swap to default before entering lairs"** option: swap the step before a known lair (arrive combat-ready), or enter in movement gear and swap on seeing monsters
- New **Bossing** gear set — worn just before entering a Bosses-table boss room; on leaving it reverts to Default first, then re-layers the While Moving set if you're still travelling. Off by default
- The Equipment Manager's per-set behavior checkboxes are now contextual: the combat-swap option shows for the pre-rest sets, the lair-swap option for the While Moving set

## 3.57.6

- Swap-to-Default-on-combat no longer stalls the fight: after the mid-fight gear swap breaks the swing, combat re-engages immediately instead of idling until the monster attacks again
- Buffs no longer fire at the BBS login/menu after a hangup or reconnect — the cast loop now holds until you're actually back in the game world
- bug reports addressed: paradigm-20260908-051035, paradigm-20260908-095552, paradigm-20260908-053448

## 3.57.4

- Fixed six message-seed fields whose wording never matched the game, so the conditions they track no longer latch forever — a death-dog confuse now clears (unsticking the nav pause + auto-cure), plus ice storm, a creature-illusion distract, a regen effect, and two blur records that had matched almost every line

## 3.57.3

- Conversation window font/size now applies live on Settings → Talk Apply — an already-open window re-fonts on the spot instead of only on the next open
- Conversation per-channel colors now apply live the same way — an already-open window recolors on Apply

## 3.57.1

- Fixed a burst of outgoing telepaths (e.g. a `@roomba` reply with several items) logging only the last message's text in the Conversation window, with the rest blank — sends and their server confirmations now pair up in order instead of racing on a single shared slot
- bug reports addressed: paradigm-20260908-061546

## 3.57.0

- New **Sysop goto** power (fourth per-BBS sysop checkbox): jump to a curated location with the game's `sys goto <name>` command
- BBS tab gains an editable **Sys Goto locations** table — a keyword (sent verbatim), the map/room it lands you in, and an optional min-level gate; seeded with the starter towns (newhaven, silvermere, rhudaur, khazarad, lostcity)
- Terminal right-click, Walk, and nav-map room right-click menus gain a **Sys Gotos** flyout listing your locations; typing `sys goto <name>` yourself is intercepted the same way
- After a jump, MudPlay sends a bare Enter to pull up the landing room (a sys goto shows no message on its own) and re-anchors your position on the map
- Blocked while actively in combat — MudPlay sends `break` and asks you to re-run once the fight stops; a room merely holding hostiles is fine
- New Health-tab **"Sys goto wimpy instead of hanging"** option: at the low-HP hangup threshold, break combat and `sys goto` to a chosen escape location instead of dropping the connection (falls back to the normal hangup if the power's off or the location's gone)
- Navigation now **routes through your Sys Goto locations** automatically: a walk fires a `sys goto` jump and walks from the landing when that's shorter than the overland path (or the only way there). Level-gated locations are skipped by auto-routing when your level is unknown or too low; an engaged fight makes the jump wait, like any step
- Waypoint action commands can now chain with `;` or `^M` (each sent as its own line), matching macros / pre-rest commands
- Settings window is wider by default so the Sys Goto locations table isn't cramped
- Route picker no longer offers a class-restricted teleport (e.g. a bard-only barmaid transport) while your class is still unknown — the gate now holds until the stat screen is parsed, instead of surfacing the shortcut to a not-yet-identified character
- bug reports addressed: stock-20260908-103628

## 3.56.0

- Route picker: when a destination is reachable only through a room you marked **Avoid**, it now offers to route through anyway (warning how many avoided rooms it crosses) instead of failing; when a much shorter route runs through an avoided room, a two-card "respect your avoids / shorter through avoided" fork is offered. Your avoid list is never changed — only that one walk ignores it
- Route picker: "buy at X" for a hazard/gate counter now reveals the bank-withdraw it would do when coin on hand is short, and warns when you can't cover it
- Route picker is now economy-aware in a party: before offering a buy you can't afford from cash, it checks your own **bank** deposits and the party's carried cash (`@wealth`) and whether a member already **has** the item (`@have`), and tells you where the money/item is. When the money is at another bank or spread across the party, Go walks you to the shop and pauses so you can provision the party by hand
- Reads the `bank` command's per-bank deposit listing (self-only, all banks you've used) and maps each bank to its room via the bank-shop catalogue
- Route picker: new **"Search en route"** card for a hazard you'd counter — walks toward it searching each room, grabs a counter if one turns up (then crosses), else stops at the edge; a way to find one free instead of buying
- Search-en-route now actually works: a route counter revealed on the floor by an en-route `sea` is collected by the obtain pipeline itself, no longer dependent on the Auto-Get engine being on and the item flagged auto-collect
- Route picker no longer offers a class-restricted teleport to a character who can't use it (a bard-only barmaid transport was being surfaced to non-bards) — a class-branching transport now binds its gate to the class on the teleport's own branch
- Route picker no longer says "no route respects your avoids" when an obtainable counter would open one — if buying/finding a raft (or any hazard counter, key, ticket) reaches the destination without crossing an avoided room, it now offers those obtain / cross-unprotected / search options instead of only the avoid-override
- Route picker writes its decision to the program log (which fork fired, step counts, the requirement or avoided-room count) so a walk that surfaces one card can be traced
- Route picker reads cleaner: a uniform **"From X to Y"** title over an **Options:** list, and the disabled "no route" explanatory note is gone (the cards carry it)
- Route picker pops faster: it only checks your **bank** (and the party) when cash on hand can't cover a buy — plenty of cash on hand skips the round-trips entirely — and the shared pathfinds each fork needs are now computed once and reused instead of re-run per fork
- Route picker also offers **"route through your avoided rooms"** as an extra card beside the obtain/cross options when that avoid-crossing route needs no counter — so you can plow through instead of fetching a raft
- Route picker tints the risky cards **red** (cross unprotected / route through avoided rooms), orders the safe cards first and the red ones last, brightens the card subtext for legibility, and sizes the window to show every card
- Route picker footnote simplified to a single line — "Click a route to preview it on the map or click Details… to show routing information" — replacing the per-case guidance paragraph
- Route planning for a walk-to now runs off the UI thread when you're standing still, so the app no longer freezes for up to ~1s while it computes a route on a big map; if planning takes a beat, the picker window pops up immediately showing **"Calculating…"** and swaps the cards in when it's done (a quick plan skips the window and opens the picker fully-built). Planning stays on the UI thread if a walk is already in progress
- bug reports addressed: stock-20260907-175035, paradigm-20260907-212758, paradigm-20260907-215048

## 3.55.8

- Roomba reroutes around a destination room that's full, to the next room labelled for the same category and then the catch-all, instead of re-sending refused drops every lap
- A full room's mark lasts the rest of the sweep — it becomes a preferred place to collect *from*, since emptying it is the only thing that frees its capacity — and clears on the next sweep
- Roomba paces its get/drop commands past the game's rate limit rather than flooding it and losing the whole batch
- Roomba leaves alone what auto-discard would bin, and no longer loses track of items it is carrying
- The carry budget no longer writes off heavy items because the pack was temporarily full, and a pack too full to sort stops with an explanation
- The Roomba Log now names why each item was left behind — a full house reads as such instead of "no matching room"
- bug reports addressed: stock-20260902-224515, stock-20260903-001443, stock-20260903-170905, stock-20260903-175132, stock-20260903-182339

## 3.55.2

- Fixed two clients with "Look back when a player looks at us" mirroring each other forever (each look-back triggering the other's) until one died — the auto-look toggles now fire at most once per player per local day, matching how "Greet players" is throttled
- A look also records when we last auto-looked, so a look whose reply we couldn't read (a shadowy figure) still counts against the daily limit rather than looping

## 3.55.1

- Fixed the LOOK header not parsing when it carries a trailing `-- Immortal !` or `(gang)` suffix — on a realm where everyone's in a gang, every look block was skipped, so a player's race/class/equipment was never recorded and the trap-delegation probe re-`look`ed the same member on every party join
- A LOOK now also records a player's gang (like a WHO row does), filling one in without erasing a gang already known

## 3.55.0

- New **Sysop powers** on Settings → BBS + Display: the old single "sysop / goto powers" checkbox is now a **Sysop map** / **Sysop status** / **Sysop god lives** set (per-character, per-BBS). None of them relate to `@goto`, which stays gated by the per-player Move-player permission
- **Sysop status** reads the game's `sys st` room dump to recover the client's position when the walker gets lost, using its exact map/room number instead of walking backwards to work it out — and it now fires at **every point Paradigm's `rm` re-anchor does** (first mismatch, engine stall, the tier-3 give-up boundary, the terminal pre-Lost shot, the no-engine drift gap, `@where`, and a blocked loop/replan), throttled so the heavier dump doesn't flood the screen
- **Sysop god lives**: on the character's own death, auto-sends `sys god <name> add life` to recover the life just spent
- **Sysop map** records the power (the client will use `sys map` to help locate in a follow-up)
- A tracker that goes lost, or a loop blocked because it lost track of where it is, re-anchors from that instead of waiting for an "I am here" click
- Fixed a loop hanging forever when a move went out and never confirmed, and one sitting idle after recovery had already succeeded
- Sysop status stays trusted once it has answered even once; before that, an unanswered probe backs off and retries rather than switching off for the session
- Recovery attempts are spaced out, so a reroute that instantly re-blocks can't spend the whole retry budget in one second

## 3.54.5

- Prot Good and Vile Ward are now treated as realm-exclusive: Stock realms use Protection-from-Good (ability 25), Paradigm dropped it for Vile Ward (ability 1113) — a stray Prot-Good value no longer lowers a monster's hit chance on Paradigm, and Vile Ward stays Paradigm-only
- Monster Intel's defense simulator now shows a **Prot Good** field on Stock realms and the **Vile Ward** field (with the evil-tier picker) on Paradigm, instead of always showing the Paradigm-only Vile Ward

## 3.54.4

- Unrecognized Lines capture no longer stages room-display titles (e.g. "River Street") — a room name is read by the room parser, not the message catalogue, so it's now matched against the Rooms table and excluded; genuine spell/monster lines that happen to share the room-name colour still capture
- Monster Intel "AC vs Selected Target" now shows AC to the tenth (e.g. 10.1) instead of rounding, and the defense-simulator AC field steps by 0.1 to match — item AC is stored ×10 and the game displays it fractional; the Hits-You-% estimate still uses the whole-number AC the game's to-hit formula consumes

## 3.54.2

- Fixed keyboard input feeling delayed during play — the buff/heal decision pass (which runs each combat round and roughly once a second while idle) re-scanned the entire Spells/Items/Classes tables from scratch on every lookup, stalling the UI thread; the dominant cost was the equipment-stat aggregation doing a full Items scan for each worn item
- Game-data lookups by Number/Name are now indexed once per table load instead of linearly scanned on every call, and the class cast-item list is cached per class instead of re-scanned on every decision pass

## 3.54.1

- Help guide: full audit against the current client — added coverage that was missing for the `@relog` / `@hangup` / `@profile` remote commands, the Import loops (`.mp`) menu item, View → Reset layout, Help → Report an issue / About, the Buff Watchdog window and its layout + snap-windows settings, and the Roomba tab, Flavor Prefixes table, and Bosses Notes/Clear controls
- Help guide: fixed stale text — the "no `--profile` CLI" claim (it exists), the Auto-load-last-profile location (File menu, not Settings → General), and the renamed "Automation section" cross-references; flagged the non-functional "sysop / goto powers" checkbox as such

## 3.54.0

- Buff Watchdog: new **Add all blesses** button — adds a row for every buff you've actually **learned**, on yourself or the whole party, in one click, no dialog, sorted by level requirement (not name). Whole-party buffs are listed but never pre-checked — that's always your call, ticked per-row via Party Wide
- **＋ Add buff** now picks the buff from a **dropdown of your learned buffs** (each shown as its name and the level you learned it at, e.g. *bless (Lvl 2)*) instead of a text box — a buff already in another slot stays listed but greyed out so you can see it's taken
- Where two learned buffs would strip each other off (e.g. greater zeal removes zeal) both are listed but only the higher-level one is pre-checked, so you can swap to another family member by hand; anything that conflicts with a buff you've already configured yourself is listed but left unchecked, never auto-clobbering your existing setup
- Checking a buff that conflicts with another currently-checked one now auto-unchecks the other (and vice versa) — applies live to any row, not just ones "Add all blesses" added
- Buff Watchdog: new **Remove all** button — clears every configured slot in one click, gated behind the "confirm deletes" prompt; it clears the *config*, not running buffs — any buff still up keeps its live timer bar
- A buff that's actually up but no longer configured (cast by hand, or a slot you just removed) now shows a plain read-only timer bar, so clearing config never hides a running buff — and that bar clears itself once the buff wears off (a still-configured buff's row persists as "not up", since it's meant to be recast)
- Fixed the ⚠ conflict marker not appearing on a whole-party buff set to Solo (Party Wide off) — a solo whole-party cast still lands on you, so it now flags a conflict with a clashing self buff just as Party Wide does
- Fixed the buff picker (both **＋ Add buff** and **Add all blesses**) offering instant heals/cures (e.g. minor healing, cure poison) as if they were maintainable buffs — it now requires a real duration, not just zero energy cost and self/member targeting
- Fixed **Add all blesses** recommending a buff your character's current alignment can't actually cast (e.g. an evil character being offered "protection from evil") and, worse, letting that dead pick crowd out the alignment-correct alternative (e.g. never offering "unholy armour" because "holy armour" won the tie-break) — it now reads your alignment from your own `who` observation and filters both directions
- Buff Watchdog: new live mana-budget readout — `Mana/Tick gained: N - Mana/Tick to maintain: N`, both per 30s regen tick so they compare directly: your natural passive regen vs what every checked buff costs to keep recast (single-target counts per person, whole-party counts as one cast); updates on box toggles, roster/gear/level changes
- Fixed both **＋ Add buff** and **Add all blesses** offering only whole-party cast-on-use items (a #item slot) and silently dropping any self-cast one (e.g. a bless-casting crozier or sceptre) — a self-cast item needs no target any more than a whole-party one does, so it's offered the same way now; a previously-configured self-cast item slot is also now correctly weighed by the RemovesSpell conflict checks and the mana-upkeep readout, instead of being invisible to both
- Weapon "on use" (#item) buffs are now offered only when you can actually use them — you meet the item's level and the item is in your pack (carried or worn) — instead of the whole class roster; the list refreshes on your next `i`, and falls back to showing all until an inventory listing is seen
- Buff Watchdog: the config list is now one continuous list ordered aimed (self/single-target) buffs → whole-party buffs → item ("on use") buffs, dropping the "Weapons" separator; removing a buff no longer rebuilds the whole list, so the lag with many buffs configured is gone
- Buff Watchdog: the whole-party toggle is now labelled "Party" (was "Party Wide"), and the config-row headers/labels are white to match the Solo checkbox instead of dim grey
- Buff Watchdog: when two clashing buffs are both up, the one cast last stripped the other — the clobbered buff's bar now stops counting and reads "conflict" with its ⚠ moved to the front, instead of running a false countdown (the game sends no "it faded" line, so it's inferred from cast order)
- Buff Watchdog: an arrow button at the top-right of the timer-bar side collapses or expands the config panel (bars-only vs full), styled like the nav map's collapse chip; sticky per character. Collapsing/expanding also resizes the window along the split axis so the freed space is handed back / reclaimed automatically
- Buff Watchdog: the config/bars splitter position is now saved per character (alongside the collapse state and the window size the layout store already persisted), so the window reopens exactly as you left it
- Buff Watchdog: new **Unlearned spells** button (right of Remove all) prints to the terminal every class spell you haven't learned yet that's within reach — trainable now, plus up to 5 levels ahead — each as `[Spell name - Unlearned, Requires Level XX]`
- Buff Watchdog: the config-side ⚠ conflict marker now shows whenever two clashing buffs are both *configured* (added), regardless of which cast boxes are ticked — a switched-off buff still clobbers the moment it's cast
- Buff timers: fixed shared-message mix-ups between buffs that remove each other and share cast / wear-off messages (e.g. bless removes chant on Paradigm, where one "you feel lucky" line matches several buff records at once). Casting one now refreshes ITS OWN timer (keyed off the buff we sent, confirming only one buff per shared-line burst — it was refreshing a sibling buff and leaving the cast one "not up"), and the shared "wear off" that follows a clobbering cast clears no one, so the survivor keeps counting and the clobbered buff stays up to render as "conflict"
- Buff Watchdog: a bar showing "conflict" now carries its explanation as a tooltip across the whole bar, not just on the ⚠
- Fixed a long buff name painting through the Self checkbox instead of eliding with "…" — the name cell is now properly width-constrained
- Buff Watchdog: double-clicking a row now opens the same edit dialog as ✎ — including the reroll target for a mana-regen roll spell (profane link, nature tap, mana flux, …) that "Add all blesses" added without one configured
- Fixed severe Buff Watchdog lag with many configured buffs (especially right after "Add all blesses") — maintained self-buffs cycling no longer rebuild every timer bar every second
- Fixed the Buff Watchdog config pane / splitter snapping back to its default size on every add or remove — it now stays where you dragged it
- The recast-due timer bar is now a dim amber instead of bright yellow, so the buff name and time remaining stay readable over it

## 3.53.3

- Fixed the Narrow Precipice drawbridge winch (12/2123): the walker would pull it, watch it lower, then time out waiting for a gate-open signal that this exit never sends — now it also accepts the drawbridge's own "lowers with a heavy thud" line and crosses immediately
- bug reports addressed: paradigm-20260906-202008

## 3.53.2

- Whole-party buffs in the Buff Watchdog gain a per-slot **Solo** checkbox (on by default): cast it while alone as well as party-wide — untick to make a whole-party buff party-only
- Unified the buff casting engine — whole-party and self casts now share one path instead of separate self/party branches, so a slot's order in the Watchdog list is honoured, self is blessed before other members, and whole-party casts queue as before

## 3.53.1

- Fixed a whole-party buff (spell or item-cast, e.g. a party-wide "use" item) never firing while solo — it's now treated as a self-cast when you're not in a party, since a whole-party cast still lands on you alone
- bug reports addressed: paradigm-20260906-150624

## 3.53.0

- Buff Panel now warns inline when two of your configured buffs would remove each other (e.g. a whole-party buff superseding a self-cast one) — hover the ⚠ for which buff is involved and in which direction
- Buff Watchdog shows the same warning on its live timer bars, without hiding the real timer — the buff is still genuinely being cast, this is a heads-up, not an automation change
- Sourced entirely from each spell's existing RemovesSpell data — no new game-data import needed

## 3.52.7

- Monster Intel's "Hits You %" now floors at 1% for light-armour Paradigm classes (Silk/Ninja/Leather armour types the game lets drop that low), matching the engine's own minimum instead of stopping at 2%
- Its Hits-You-% filter gains a "≤1%" band in that case; other Paradigm classes still floor at 2% and Stock at 8%

## 3.52.6

- Fixed a crash where a corrupted game-data table (e.g. from a bad or older MDB import) took down every feature that looked it up — the table is now logged and treated as unavailable instead, leaving the rest of the set working
- The MDB importer now re-reads each table it writes and retries that one table once if it didn't parse back, so a truncated/interrupted write is caught during import rather than surfacing as a crash later
- A corrupt table now raises a red terminal notice — both on import (in the skipped-table summary) and at load time — so you know some features will be missing data and can re-import the set
- bug reports addressed: Crash-20260906-081812

## 3.52.4

- Fixed the round heartbeat re-attacking/re-casting at a mob the instant its own killing blow lands — every kill used to waste a round on "You don't see X here!" / "Your command had no effect." before the engine noticed and moved on
- Applies to the routine per-round weapon resume and the Alternate/CustomRoundCycle spell-physical alternation; the existing spell cap-switch protection already handled its own case
- bug reports addressed: paradigm-20260905-205200

## 3.52.3

- Leaving the `train stats` / character-creation form now returns to line-mode input the instant the room or the game prompt comes back, instead of lingering in the form's character-mode until your next command — so a `stat` (or any command) typed right after training is no longer sent a byte at a time and silently mis-handled (even in a dark room with no room display)
- As a safety net, the stat sheet also self-arms its parse off its own header line, so the Player Workshop still updates even if a stat screen ever arrives without a clean `stat` command behind it
- bug reports addressed: paradigm-20260906-090057

## 3.52.2

- Unrecognized-line capture now holds off until you're in the realm — the startup splash, BBS login menu, and connect banners no longer stage candidates
- It also skips the client's own bracketed status notices and the echo of a command you just typed, cutting the noise the queue was catching
- Trimming that volume removes the brief input stutter the capture could cause while it staged and saved a long dump

## 3.52.1

- Fixed the shipped `convulsions` message record so its onset (`You are in convulsions!`) is what actually latches the Confused condition, instead of one of its fumble wordings
- LoopRunner's confusion-aware recovery budget (added 2026-09-02) now actually engages during a real convulsions episode instead of silently never firing — no more loops permanently failing after 3 fumble-caused blocks in under 20 seconds
- bug reports addressed: paradigm-20260905-183956

## 3.52.0

- Game Data Browser record tables (Monsters, Items, Spells, Rooms, …) now have a **Columns ▾** picker at their top-right — check/uncheck which columns show, per table (the engine-backed utility tabs keep their fixed columns)
- The picker also exposes columns that were previously filter-only, so e.g. a monster's per-element resists, spell-immunity, and dodge can be shown as grid columns
- Column choices are saved per character; **Reset to defaults** restores a table's standard columns

## 3.51.1

- Game Data Browser → Monsters table now shows a **Relationship** column (between the name and Respawn) — your set Enemy/Neutral/Friend/… for each monster, resolved the same way the combat engine reads it, so you can see it without opening the record

## 3.51.0

- New `--profile` launch argument opens a named profile at startup; passing several names (`--profile "A","B","C"`) opens one instance per profile, so a shortcut or script can bring up multiple characters at once
- A profile name can be bare when unique, or `BBS/Name` when the same character exists on two BBSes; `--profile` overrides Auto-load-last and honors the profile's auto-connect
- An unresolved `--profile` name (typo, or a bare name on more than one BBS) shows the reason on the terminal and opens a blank profile instead of silently loading a different character
- Debug log filenames now include the process id so concurrent instances don't collide on the same-second log file

## 3.50.13

- MDB import that finds no game tables now fails cleanly instead of switching to an empty set (which blanked the map, monsters, and items); the error explains the likely cause — an Access-edited MDB needing Compact & Repair — and logs the catalog scan
- Importing after launch dismisses the startup splash so import progress and errors show on the terminal
- An MDB with more tables than expected is no longer flagged as an error (the extra tables are imported but unused)
- bug reports addressed: stock-20260905-155917

## 3.50.12

- Starter navigation loops & GOTO favourites now **update with the app**: they're embedded in the executable, and new ones added in a later release are added to your existing sets on launch — additively, and **never re-adding a loop or GOTO you deleted** (a per-set ledger tracks what's already been offered). Your own loops/favourites are untouched

## 3.50.11

- Built-in game-data seeds (monster/item overlays, messages, boss & quest defs) now **refresh on update** — they're embedded in the executable and re-synced into your data folder on launch, so shipped fixes (e.g. a monster's default relationship) reach existing installs instead of being frozen at whatever first-launch wrote. Your own overrides and per-set edits are untouched (they resolve above the seed); user-defined triggers are never overwritten

## 3.50.10

- Fixed the between-round caster spending a round on a buff/cure/debuff right after a big hit instead of healing: a combat round's damage lands a beat before the prompt that reports your new HP, so a tick fired straight off the damage could act on stale HP and burn the round's one cast on a buff while you were actually critical. It now holds non-heal casts until your real HP is confirmed (heals are never held) — so a round that chunks you low heals instead of buffing
- bug reports addressed: paradigm-20260904-214056

## 3.50.9

- Fixed the nightly-cleanup auto-logoff leaving you connected at the BBS menu instead of disconnecting: it now drops the carrier the moment the game confirms "Your character has been saved." rather than waiting to recognize a specific main-menu screen — so it disconnects cleanly on boards that nest the realm behind extra door/games menus (where the old "Enter the Realm" menu line never appears after you exit)
- bug reports addressed: stock-20260904-230111

## 3.50.8

- Fixed a stuck-ailment loop: when several message records share one ambiguous applied line (e.g. many blindness sources all print "You are blind."), curing the one that actually landed now clears every co-latched sibling too, instead of leaving the ailment flag (and an auto-cure spell re-cast every combat round forever) stuck
- Per-monster attack-spell overrides now fire every eligible round regardless of the Combat tab's Action Order (Alternate / Custom Round Cycle) setting, matching how a per-monster attack-command override already behaved — previously an override sat out every physical-phase round even with casts still available, silently falling back to a plain weapon swing
- bug reports addressed: paradigm-20260904-214452, paradigm-20260904-220509

## 3.50.6

- Monster Intel: fixed the Hits-You-% sim reading your AC **1 too high** — item AC is stored in tenths, and a projected AC ending in .5 (e.g. 61.5) was being rounded up to 62 instead of floored to the game's actual 61. Now matches Character Info's Projected AC / your in-game AC
- Monster override editor: widened the **Max casts** spinner so a two-digit cap is fully visible (was squished to just the arrows)

## 3.50.4

- Help guide: documented the clickable **End cast** link in the Spell Game Data view (chains to the follow-up spell, e.g. poison bolt → poison bite) — the one recent Game Data feature the guide hadn't caught up with
- Help guide: the monster **Override Pre-attack / Override Attack** description now matches the type-ahead spell picker (with Max casts + Mana floor), not the old text box

## 3.50.3

- Settings → Toolbar + Shortcuts: rebinding a key that another action already owns no longer blocks — it now **steals** the key. The dialog shows an amber "*X* is now unbound" warning and, on save, unbinds that action and moves the key to the one you're editing (its row drops to "unbound"). Macro and system-reserved collisions still block

## 3.50.2

- Monster Intel → Attacks: a monster's **spell attack** now shows its **computed damage**, not just the spell number — the linked spell's formula scaled to the monster's assigned cast level (e.g. spits acid at level 11 → 12–40). It's a **single cast** figure (the monster's own attack energy governs how often it fires, so the spell's player-side energy cost isn't folded in); the same damage shows on between-round spells. Pure-effect casts (poison/blind/hold) show no damage
- Fixed stale Help text that still described the removed per-attack damage/minute on the Attacks panel

## 3.50.1

- Monster Intel: replaced the damage-per-minute figures with a **mana-efficiency** read on the ranked attack spells — each spell now shows **damage per mana**, **rounds to kill**, and total **mana to kill** this monster, ranked most-efficient-first, so you can pick the cheapest kill for the mana. The incoming/outgoing "dmg/min" numbers are gone (melee lines now lead with rounds-to-kill + per-round damage)

## 3.50.0

- New: the client now notices its own Messages-catalogue gaps. A wire line that matches no existing spell/buff/debuff/proc record and no known line pattern is staged as a **candidate** (deduped by exact text, occurrence-counted) instead of silently falling through — a Warn row appears in the Program Log the first time it's seen, and double-clicking it opens the same editor the Incomplete Messages tab uses, pre-filled with the raw text, to turn it into a real record on the spot
- Each captured candidate is tagged with the **map and room** you were in when it was first seen — a **Seen In** locator so you can trace where an unattributed message came from
- New **Unrecognized Lines** tab in the Game Data Browser lists every staged candidate for batch review (with the **Seen In** map:room column) — search, multi-select, and dismiss (sticky: a dismissed line won't quietly resurface as "new" if it recurs, though it keeps counting occurrences)
- New **Capture unrecognized messages** diagnostic toggle (Program Log window), on by default; recognized confuse-fumble lines are no longer falsely staged as unrecognized
- Bug reports now include a pending-candidate count
- New **Simulate entry** test button (top-right of the Unrecognized Lines tab) feeds a synthetic unknown line through the capture flow so you can see it work; it, plus the Simulate Death / Simulate Chest test buttons, now share one **Simulate buttons** dropdown on the Program Log (was three separate checkboxes)
- Ailment **Effects flags** (Blinded / Confused / Poisoned / Movement-prevented) on every message are now re-derived from its linked spell's game-data ability codes — so a confuse/poison/blind/hold spell whose flag was missing (e.g. rose book confuse) is now marked correctly; both realm seeds are re-seeded once on update
- Spell Game Data view: a spell's **End cast** chain now shows as a clickable link to the cast spell (with its #id), e.g. poison bolt → poison bite
- Unrecognized Lines tab gains a **Likely source** column — the spells castable by monsters (placed / assigned / lair) in the room where the line was captured, so an unattributed line can be narrowed to a probable spell
- Spells tab filter now understands ailment keywords — type **poison / confuse / blind / hold** to list every spell that applies that effect (read from its ability codes, following the EndCast chain), not just spells with the word in their name
- Unrecognized Lines tab now has distinct **Dismiss** / **Remove** / **Export** actions: Dismiss freezes a line and the client ignores every future recurrence of it (no re-add, no re-count, no re-alert); Remove hard-deletes the row; Export writes all non-dismissed lines (with location + likely source) to a Desktop file
- Message editor's Links picker is spell-only now — a message always attributes to a Spells record (item on-use and monster abilities both resolve to a spell), so the Items/Monsters table options and the table dropdown are gone; just type the spell number
- Message editor auto-fills from the linked spell's record: when you add a spell number whose record already has message text, its empty slots fill in automatically, and any slot where the line you're committing differs surfaces an inline per-field picker (keep the record's value, or use the unrecognized line)

## 3.49.1

- Monster record's **Override Pre-attack / Override Attack** now mirror the Settings → Combat spell slots — aim a specific spell at a specific monster. Each override is a spell **picker** (type-ahead over your castable spells, commits the cast-code) with **Max casts** and **Min mana to cast** stacked beneath it, using the same controls as the Combat tab: Max casts is a spinner (blank = unlimited), Min mana to cast a spinner with the live %↔value label, read as % or absolute per the Combat tab's mana mode. Below the mana floor the override holds and the normal combat flow takes the round. Override Attack still accepts a raw verb (e.g. `bash`), sent verbatim with no gating. Compact two-column layout (narrower than before)

## 3.49.0

- Messages data rebuilt into realm-split **stock / paradigm** seeds (decoded from MegaMUD's messages.md, picked per game-data set) — the old single mixed-realm seed is retired
- Messages are **recognition-only** now: the Action + Response fields are gone (player responses live in Triggers), and the tab is renamed **Incomplete Messages**, always shown
- The **Incomplete Messages** tab doubles as a fill-from-game worklist: alongside orphan records (tied to no spell/item) it surfaces any spell-linked message still missing a required line — caster / target / witness / applied / wears-off, and the fumble line on a Confused record — naming the gaps in a **Missing** column, with a leading **Spell #** column showing the linked spell number
- Mark a line a spell genuinely lacks by typing **{null}**, **{void}**, or **{empty}** into it: it counts as filled (clearing the record from the Incomplete list) while the recognizer treats it as no line
- Both Messages seeds pre-fill `{null}` on the applied + wears-off slots of every **instant** spell — zero duration: attack/damage, heal, cure, dispel, life-drain, summon (629 paradigm / 537 stock records) — so they drop off the Incomplete worklist; a spell with **any duration** (a lasting effect — buffs like bless, and lasting debuffs like poison/confuse/hold/blind) keeps those slots, as do records already carrying an effect line or a condition flag. Duration, not energy cost, is the tell — a monster's Dur-0 damage breath and a per-round bolt are both instant, while a per-round bolt that *poisons* is not
- Message catalogues (spell + monster) now fall back to the **bundled seed** shipped with the app when the Global seed is missing, so recognition and the Messages tab never come up empty just because a seed failed to bootstrap; the per-set file and Global seed still win, so it never overrides your edits
- Program log now records each message-catalogue load on set load/swap — the set, realm, source (per-set file / Global seed / bundled seed) and record count — with a loud warning when a set loads **zero** message records
- **Stock Messages seed completed** from the authoritative stock-engine (V1.11p) spell-message database: the ~54 lines the seed was genuinely missing (incantation cast lines + buff onset/wear-off) are ingested, and every slot the engine confirms has **no** line is `{null}`-marked — stock **Incomplete drops 551 → 7** (only condition records still awaiting an in-game onset). The same sync is applied to **paradigm** for spells whose number **and** name match the Paradigm-1.9.1 MDB (**661 → 146**), recovering onset/wear-off lines like *frenzy*, *ice storm*, *hypnotic hands*, *chaos shield*
- Scrubbed corrupt binary message payloads (a handful of old-decode artifacts like `plague`/`sharp blade`/`power punch`) from both seeds
- Opening a spell-linked record from the **Incomplete Messages** tab now shows the read-only **Game Data** tab (spell facts + damage calculator), the same as opening it from the Spells tab — so you can fill a message with the spell in view
- Fixed `ember` (spell #210) in both seeds — it's a combat/damage spell, so its applied + wears-off are now `{null}` and the spurious *Diseased* flag (an artifact of the cure-disease removal list) is cleared
- Collapsed duplicate spell-message records in both seeds — where two records shared a spell number + name but carried complementary or differing lines (a decode artifact), they're merged into one (perspective slots resolve a line mis-copied from another perspective, buff onset/wear-off prefers the more specific wording). Stock −56, paradigm −75 records
- On first launch after this update, the Messages catalogue is **force-reseeded once** from the shipped seed: your older Global seed + any per-set message edits are backed up to sibling `.bak` files and replaced with the recurated catalogue, so every install lands on the new one-record-per-spell data. Re-apply any local wording afterward (the Incomplete Messages tab's Upload-edits workflow), or recover a line from the `.bak`
- New **Upload edits** button on the Incomplete Messages tab (far right of Add / Remove): exports every message record you've changed or added versus the shipped seed — keyed by spell / item number, each field shown as seed → new, plus a machine-readable JSON block — to a timestamped Markdown file on your Desktop, so curated lines can be folded back into the seed for that game type
- An item's **on-use / proc message now lives on its cast spell's record** (resolved via the item's CastsSp ability), shared by every item that casts that spell — edit it from any one of them and all update; the item record lists its cast spell(s) as a clickable **Casts** link showing the spell number, and the runtime proc recognizer resolves the same way. An item that casts nothing (a wield/remove trinket) keeps its own item-anchored message
- **weapon major bless** (paradigm spell #114) filled in: self line *"You raise your weapon into the air, summoning its power!"* with *"Your weapon is blessed!"* onset and *"The effects of the blessing wear off!"* wear-off; target + witness `{null}` (self-only)
- Consolidated per-item on-use message duplicates onto their cast spell's single record: exactly **one** message record per cast spell now — the shared spell record wins and the duplicate item-linked record is dropped (paradigm first adopts the item's corrected `{target}` wording where a clash was purely a bracketed-placeholder difference; ~38 `{spellname}`→`{target}` token / grammar variants auto-corrected; an item-specific perspective line is never pulled into the shared record; stock keeps its authoritative V1.11p spell-message-DB wording). A cast-less item's own wield/remove event (belt of might, midnight glare) stays anchored to the item — it isn't a spell message
- A weapon **combat-proc** spell (a `%Spell` / on-swing cast) that only deals damage — no ailment — now has its message record **deleted** outright (stock −27, paradigm −60): it only ever needs a message when it applies a lasting effect (poison / blind / hold / disease, which its duration marks — e.g. the darkwood staff's HoldPerson proc is kept). A bare command **on-use** cast (the nexus spear's spear-slam) keeps and needs its messages. Gated on the spell being not player-learnable, so no castable spell's record is removed
- Correlated the paradigm Messages seed against the latest Paramud MegaMUD export to back-fill buff onset / wear-off lines by spell name
- New **Confuse fumble** field on a Confused message: the line(s) that source emits on a fumble (defaults to *"You fumble in confusion!"*) — a fumbled move reverts on it, so fumble wordings live in game data instead of hardcoded (convulsions keeps its *convulse violently* / *look around stupidly* wordings)
- Message editor opens taller and its User Definitions tab scrolls, so the Confuse-fumble box + Effects flags no longer truncate
- New **Cast response** field on a message (sent when its spell is detected cast): a monster whose DeathSpell is a silent *…temp* spell now fires it on death — seeded `^M^M` (two carriage returns) to unstick the game engine those spells stall
- The ganghouse **guardians, elite guardians, and spellbreakers** now default to **Friend**, so auto-combat leaves the whole set alone
- Monster record: every spell a monster references — its **spell-attacks, per-hit, create, death, and between-rounds** spells — now links to its Spell record and shows the spell's number (`[#N]`); previously only between-rounds spells linked
- Removed the spurious *trap disarm* message records — trap-trigger lines wrongly flagged Last-action-failed, which fired a bogus combat re-swing when a trap went off
- Trimmed the Incomplete Messages catalogue: removed the standalone condition-detector records (held / blind / confused / poison / fumble / combat-end) from both seeds
- Paradigm Messages seed: back-filled the missing begin / wear-off lines on 8 buff/debuff spells (the *form of the …* animal spirits, yellow fungus, rosebush sleep, green beam, suffocating-fumes breath), and added 7 more that had no record at all (horrid wound, stone temple poison, stone regeneration, clay flask, nightfall, sunder armour, diffusive blast) — each tied to its Spell record — so those effects are recognized
- Paradigm Messages seed: pulled the cast / incantation lines ("*{source} makes a sweeping gesture!*") from an older Paradigm export into empty caster/target/witness slots (46 across 30 spell records) and added 6 spells that had none — each gated on the export's spell id **and** name agreeing with the Paradigm-1.9.1 MDB, so renumbered / renamed / junk rows are skipped
- Message **Effects** flags: the **Disabled (don't use)** checkbox is now honored — a disabled record is ignored wholesale (recognizes nothing, sets no flag), and the four effect bits no engine ever acted on (losing-HP, HP/mana regenerating, ends-combat) were retired from the editor + seeds
- **Attack prevented** flag now works too: while a line carrying it is active (stun / petrify / bind), combat holds all offensive output — weapon swings, attack spells, and debuffs — and resumes on the wear-off
- Message editor default size trimmed to match the smaller Effects box
- Alias editor: greyed placeholder examples in the Name + Expansion boxes showing how an alias is filled out
- Game Data record overrides (Monsters & Items): the Use-tier picker now offers **Installed defaults** — picking it *resets* the record (a confirm, then wipes your Character/BBS/Global edits for it back to the seed, so it returns to **Def**); the labels read in plain language (*only for this character / this BBS / for all characters*)
- Editing a record's values back to the installed defaults now auto-removes that tier's redundant override (the row shifts back toward **Def**) instead of writing a no-op override — fixes a Global edit appearing not to "stick" when a Character override was shadowing it (character → BBS → global → defaults priority, unchanged)
- Message editor: the duplicate-identity warning no longer blocks legitimate aliases — records with the same Name + lines but linked to a *different* spell/item (three separate 'disease' spells all read "You are diseased") are allowed; only a true duplicate sharing the same links is flagged
- Spell record: its Removes / Casts / Cast By / Summons / Negated-by / Learned-from references now show the target's record number (`[#N]`) beside the name, matching the Monster record
- Both Messages seeds (stock + paradigm): ailment flags — **Diseased / Poisoned / Blinded / Movement-prevented** — set on every spell that causes them, so the auto-cures and poison rest-gating recognize them. Disease is identified from the *cure disease* / *cure major disease* spells' explicit removal list (it has no engine effect code); poison / blind / hold-person from the causing spell's inflict ability code (Poison 19, BlindUser 107, HoldPerson 74 / Paralyze 75). Paradigm-custom spells with no message record yet were added as flagged placeholders (message text filled in as it's observed in-game). Also fixed a *him→his* typo in the *pain* spell's witness line
- Trigger seed trimmed of MegaMUD carryovers; monster-message seed stripped of retired death/combat lines

## 3.48.0

- Bosses tab: a per-boss **Grab All** checkbox (default off) that blindly grabs a boss's loot the instant it's available — a **monster** boss: `get` every item in its drop table when it dies; an **item** boss (a box, e.g. a bogwood box): `get` it on room entry. No room re-parse.
- The Grab All checkbox is hidden (a dash with a "cannot resolve" tooltip) for a boss whose name is neither a specific monster nor item (e.g. a touch-to-awaken mechanic like Iceforge)

## 3.47.0

- **Monster Intel** detail now shows an **Abilities & resistances** panel — the monster's elemental weakness/strength, spell immunity, magic-weapon requirement, damage/magic resist, undead / non-living, and other notable abilities
- Each of the monster's attacks now lists its **incoming damage/minute** against you, and the melee threat line shows a per-minute total
- Your **Physical attacks** matchup lines lead with your **damage/minute** to the monster (alongside rounds-to-kill), and each **ranked attack spell** shows its damage/minute too
- DPM averages a monster's output over 12 rounds (a round is 5s), honouring energy rollover so the fractional swing rate is counted

## 3.46.15

- Roomba (Workshop → Gang House): each labeled room now has a **Goto** button (left of Remove) that opens the map and walks you straight to that room

## 3.46.14

- Route **Details**: a "Color monsters by hit %" toggle tints monster names green→red by how likely they are to hit you (Monster Intel's Hits-You-%) instead of by alignment
- The green / yellow / red split is adjustable on a two-thumb slider (default green ≤ 15%, yellow ≤ 45%, red above); the toggle + split are saved per character
- Route Details flags a **see-hidden** monster with an 👁 eyeball on either side of its name
- Conversation input box now caps at the terminal's 254-character line limit, so the two match

## 3.46.11

- Paired ring/wrist gear swaps are now **realm-aware** (Paradigm evicts slot 1, Stock slot 2) and use `eq`, so re-equipping a set that keeps one member of a full pair no longer emits a needless `rem`
- Rest no longer **hangs at full HP** after a medi/pre-rest swap — the rest target caps at the live gear-swap-aware max instead of the stale stat screen
- Gear reliably **swaps back to Default** after a rest that completes the instant it starts (no more pathing in medi gear)
- **Disabling the rest engine** now drops the engage-to-clear override, so a drain/nuke no longer fires while Auto-Combat is off
- No more **double-attack** when a kill re-picks a same-species survivor mid cap-switch
- The room **AoE debuff** (isto) re-fires on a same-room respawn — the room tags reset once the room is genuinely cleared (you rest), while a mid-fight survivor still isn't re-debuffed
- bug reports addressed: paradigm-20260903-070438, paradigm-20260903-073107, paradigm-20260903-110346, paradigm-20260903-111227, paradigm-20260903-111522, paradigm-20260903-113054

## 3.46.5

- Equipment Manager: new per-character **"Don't swap to default upon entering combat"** checkbox (checked = the long-standing behavior)
- Unchecked, a fight that interrupts a rest is fought in your **Default** set — swap on combat entry, then back to the pre-rest set on room-clear if you haven't yet reached rest-max
- The 4-set list no longer stretches the column, making room for the new checkbox

## 3.46.4

- **Reset States** now re-anchors max HP/mana with the game's compact `health` command instead of the full `stat` screen — the same correction with far less terminal scroll
- Typing `health` yourself re-latches your max HP and pool ceilings too; the command works on **both realms**, and the readout parses HP plus your class's pool — **Mana**, **Kai**, or HP-only

## 3.46.3

- The route picker now handles a **mixed** route — one that crosses a survivable hazard (a river) **and** a hard gate past it (a keyed door you lack), like the walk to the Iceforge — instead of showing a single "walk to the gate and stop" card
- For such a route it offers **"Obtain a raft, then cross"** (when a counter can be sourced) or **"Walk to the hazard and stop"** (when it can't), plus **"Cross unprotected — take the damage"** — each stopping at the hard gate you clear yourself
- "Walk to the hazard and stop" walks only to the room just short of the hazard (the river's edge), so you can fetch a counter / clear the gate by hand from there rather than crossing blindly
- The "obtain" card's requirement line now names the **specific** counter it'll fetch and where — e.g. *"log raft (buy at Pier)"* — instead of the whole "log raft or wooden skiff or …" list; when several counters are buyable it picks the **cheapest**
- The route **Details…** window now includes the final destination room as an arrival step, so the plan shows where it lands, and its **title bar shows the ETA** to arrive via that route (e.g. *"Current route → The Iceforge (3/632) · ~6m 55s"*)

## 3.46.2

- A previewed walk-to whose only route crosses a hazard (a river / lava you lack a counter for) now **draws its route line** instead of a blank map — the preview falls back to the through-the-hazard route the walk would take
- The route picker now always offers a clearly-worded **"Cross unprotected — take the damage"** choice for a survivable-damage hazard (a river, heat) you have no counter for — and never for a lethal one (a drown / freeze death, a forced teleport), where a counter is the only safe way past
- Hazard severity (survivable damage vs grave) is decoded from the spell's effect chain, so the "cross unprotected" offer is gated on it
- Diagnostic logging added for the hazard-counter shop/give/drop resolver, so a missing "obtain, then cross" card is captured in the program log
- bug reports addressed: paradigm-20260902-222504, paradigm-20260902-222525

## 3.46.0

- New **Details…** button on the **CURRENT NAV** panel header — opens the current route's full step plan in a scrollable window, the same numbered "room < command" list the route picker shows, for whatever's executing (walk / loop / Auto-Lair) **or a previewed walk-to** armed from the search box
- The route picker's old *Show steps* flyout is replaced by a matching **Details…** button (bottom-left) — the same fuller window, browse the selected route before committing to it
- Each step's **room name is a link** — click it to flash the room on the map and centre there (the `@where` treatment)
- Each room lists its notable monsters (placed fixtures + lair spawners) as clickable record links, tinted by **alignment** — evil red, neutral cyan, good/lawful white (the game's own colouring)
- A step that needs a special item — a **hazard** room (a river crossing, lava, the desert heat…) or an **item-gated exit** (a cliff needing rope & grapple, a raft crossing…) — is flagged with ⚠ and names the item(s) required to cross it in dark yellow (and, for a hazard, the harmful spell), each linking its Game Data record

## 3.45.6

- On Paradigm, navigation now asks the game `rm` for your true room before it ever falls back to the blind reverse-walk recovery — and again as a last resort before the "Lost" dialog — so a client is only ever genuinely Lost when `rm` itself can't answer, instead of giving up while an authoritative position was one command away
- A `rm` that goes unanswered because a confusion fumble ate the command is re-asked until the confusion passes, rather than being treated as a real failure
- bug reports addressed: paradigm-20260902-223159

## 3.45.5

- Nav no longer routes non-bards through the barmaid's bard-only ask-transport — a `class N` gate on a greet teleport now keeps the edge for that class only and drops it for everyone else
- Greet teleports (ask-an-NPC transports) now verify they actually arrived and re-ask until they do — a class's skill roll on the transport can fail silently, and the walker recognises it didn't move rather than stalling or failing the walk
- bug reports addressed: issue #455

## 3.45.4

- Fixed the walker's point-to-point replan budget (a fallback the loop-runner's own recovery already hands off to) still failing a walk over a short burst of confusion fumbles — it now gets the same "don't charge the budget while confused" exemption already applied to the loop's recovery budget, so a genuinely blocked exit still fails cleanly but a confusion streak no longer stalls movement outright
- bug reports addressed: paradigm-20260902-173754

## 3.45.3

- Monster Intel: the Hits-You-% filter is now a **multi-select dropdown** with finer, **realm-aware** bands — Paradigm offers `2 / 5 / 10 / 15 / 20 / … / 100`, Stock drops the 2% / 5% bands (below its 8% hit floor) and starts at 8%, so no band is a dead no-op for your realm

## 3.45.2

- Monster Intel now considers **all** of a monster's physical attacks, not just its highest-accuracy one: the master list's Accuracy column lists every attack's accuracy, and **Hits You %** is now a use-chance-weighted blend of each attack's hit% — a truer "how often does it actually connect"
- Monster Intel detail pane: each physical attack line now shows its own **→ N% to hit you**, and the Melee threat summary uses the same weighted figure

## 3.45.0

- Monster Intel: new **Apply Debuffs** button (under Edit Attacks) — check your known enemy debuffs to fold them onto the selected monster in Your Matchup and see the fight against a softened target; stats can go negative (below-zero accuracy can't hit you, below-zero AC is trivially hit), and slowness thins the monster's attacks/round
- Monster Intel now models the monster's swings/round (energy ÷ attack-energy) — Your Matchup shows a Melee threat line with its attacks/round and rough damage/round, so slowness and the monster's real output are visible
- Monster Intel: the displayed attacks in Your Matchup are grouped — Physical attacks, then Spell attacks split into Single-target and AOE

## 3.44.25

- Navigation rail entries that are too long for a narrow panel now show their full text on hover — the status line, GOTO / loop / lair / favourite rows, the live step list, search results, folder names, and the exp-estimator rows
- The nav status line is now colour-coded: amber while movement is held for a reason (resting, held, confused, party wait, Auto-All off…) and red when a nav action fails or the tracker loses your position

## 3.44.23

- Recognize a third `convulsions` fumble wording ("You look around stupidly and do nothing!") as a movement refusal, so a move fumbled this way reverts cleanly instead of stranding the tracker
- Fixed the death dog's shriek confusion wear-off typo ("wear" → "wears") that stopped it matching real output, which could leave the Confused flag stuck until an unrelated confusion cleared it
- `form of the monkey` confusion now clears when the form wears off — the form buff itself carries the Confused state (set while in form, cleared when it drops), so it no longer relies on the per-action distraction fumble to keep it up
- Added condition-tracking coverage for status effects that previously had none: constriction, an alternate entangle wording, terror/madness, umbral chains, alternate wrathful-curse and black-curse (blindness) wordings, plague, an alternate runed-cape aura, an alternate sleep wording, poison bolt/cloud/flay/venom-spit onsets, and two combat-end trigger lines (Rakshasha, brain eater)

## 3.44.22

- Fixed a running loop stalling forever (then popping a false "Lost") when the connection drops mid-recovery — nothing previously told the loop or the recovery gate that a disconnect had happened, so a stuck backtrack/rm wait sat there until reconnect fed it an unrelated room render and misread it as the answer it was waiting for. A disconnect now stops the loop cleanly (no Lost dialog) and automatically resumes it on the first in-game prompt after reconnect
- Fixed the walker giving up a whole approach/walk after just one blocked-move retry — a tight single-retry budget couldn't tell a genuinely blocked exit from an unlucky run of confusion fumbles on the same direction, so it now hands off to the same rm-backed re-plan already used elsewhere instead of failing immediately
- Fixed that re-plan's own retry budget never actually accumulating — re-planning calls back into the walk-start path, which unconditionally zeroed the counter that was supposed to bound it, so a persistently blocked exit could have retried indefinitely instead of eventually failing cleanly
- Fixed a loop step confirming, mid-pause, to a room that's neither where it started nor where it was headed (a graph exit leading somewhere unexpected, or a name-ambiguous zone) — every existing resume guard checked "at target" or "at source" but none covered "at neither," so it silently fell through to blindly resending the stale step. Now forwarded to the recovery gate like the same shape already is in real time
- Fixed a loop permanently failing when convulsions/confusion fumbled several moves in a row on the same room — those bonks were charged against the same 3-attempt recovery budget a genuine desync uses, so a short unlucky run of fumbles (well under 10 seconds) burned it and stopped the loop for good. Repeated fumbles no longer count against the budget; a real block hit right after confusion clears still fails normally
- bug reports addressed: paradigm-20260901-191945, paradigm-20260901-201514, paradigm-20260902-072545, paradigm-20260902-113201

## 3.44.18

- **Reset States** now also re-equips your Default gear set and re-polls `stat` — so a stuck rest set is undone and a drifted max HP/mana re-latches to the real value
- Heal, flee (run) and emergency-hangup HP triggers now anchor to your **Default set's** max HP too (like rest), so a Pre-rest set that alters your pool doesn't shift them
- Area-debuff (e.g. ice storm) no longer fires twice in one fight: an AoE wave-kill that empties a pack no longer resets the once-per-room cap, so the debuff isn't re-cast at the same room's survivors
- A pre-attack debuff no longer stalls your attack ~3s when the round's spell slot is already spent by a self-buff — it now stands down and the attack fires immediately (the debuff re-offers next round)
- Area-debuff no longer fires at a monster you've just walked away from: a force-cleared fight now drops its stale combat target
- Chest Offload: the per-item **Drop** button now drops that item's whole held stack (matching Drop All) instead of doing nothing
- Rest no longer gets stuck forever after a max-HP/mana change: rest targets now anchor to your **Default gear set's** max and cap at your current gear's real max, so a Pre-rest set that alters your pool can't strand the rest. The Health-settings previews ratchet off the Default set too
- Conversation window font size now renders at its true point size (was ~25% small; same point→DIP fix as the terminal)
- Monster Intel's defense AC now includes your permanent race/class innate and completed-quest bonuses (a completed +1-AC quest no longer leaves the sim 1 AC short)
- bug reports addressed: paradigm-20260902-160110, paradigm-20260902-134633, paradigm-20260902-053911, paradigm-20260902-135211, paradigm-20260902-052036, paradigm-20260902-100509

## 3.44.9

- Navigation GOTO and Loops + Lairs folder lists no longer jump or drift when you expand a folder — the folder now opens in place with its contents right below it
- Fixes the erratic scrollbar on large lists (the thumb lurching tiny/huge as an expanded folder scrolled past): the lists now render as a flat, uniform-height virtualized list instead of a nested tree where an expanded folder became one giant item that wrecked the scroll estimate
- Applies to all four lists — the map rail's GOTO and Loops + Lairs, and both lists in the Navigation Management window

## 3.44.8

- Terminal font size is now a true **point** size — picking "16" matches MegaMUD's "16" glyph-for-glyph instead of rendering ~25% smaller ("zoomed out"); the setting was already labelled "in points" but never converted point → pixel before drawing
- Default terminal font size changed from 16 pt to **12 pt** (only affects characters that haven't picked a size of their own)
- Backscroll window now renders in your **terminal font** (family + size) instead of a fixed font, so history looks exactly like the live screen

## 3.44.5

- With **Auto-Combat off**, a monster blocking a needed rest (HP **or** mana below its *rest if below*, with HP still above *run if below*) is now fought to clear the room so you can recover — then it flees (break + run) if HP drops to *run if below* during the fight. Ends the "sit there and take damage" deadlock where the client would neither fight, rest, nor run
- bug reports addressed: paradigm-20260901-093301

## 3.44.4

- Confusion fumbles no longer strand the walker: **both** fumble lines — the generic `You fumble in confusion!` and `convulsions`' own `You convulse violently!` — now revert a move sent while confused instead of leaving a stale pending move that could poison recovery and strand a tier-3 backtrack indefinitely awaiting a landing that would never arrive
- Fixed a loop-runner reentrancy bug: the walker's own arrival-confirm could hand off into the loop's next step before that same room-tracker event finished reaching the loop runner's handler, which then misread the walker's already-consumed arrival as a bad landing and wrongly triggered a recovery cascade
- Fixed the walker resending a just-refused move on every pause/resume cycle with no retry cap — a move refused while paused now forces a re-plan instead of blindly retrying the same doomed direction forever
- Loop / walker recovery now leans on Paradigm's authoritative `rm` before trusting a "blocked at source" or mid-step-desync belief and rerouting from it — a name-ambiguous zone (many identically-named rooms) can leave that belief pointing at the wrong physical room, and `rm` corrects it instead of rerouting from the same wrong room until the retry budget burns out
- bug reports addressed: paradigm-20260901-080223, paradigm-20260901-090044, paradigm-20260901-091527, paradigm-20260901-100523

## 3.44.0

- New **Monster Aggro** calculator (Workshop → Calculators): predicts which party member a monster attacks, for up to 6 members; shows the **Paradigm** or **Stock** model automatically from the loaded game-data set's realm
- Paradigm: each member's score (150 base + Charm + party position + last-hitter) and their share of the monster's weighted target lottery
- Stock: type a monster **record number** to auto-fill Align / Follow% / guard, then see who it opens on (by alignment), each aggroed member's per-beat **target %** (the 50−5×hits spread), and the Follow% stickiness
- Openable from the terminal right-click menu or a toolbar button like any other calculator

## 3.43.10

- Mana-regen reroll (flux / nature tap): running out of mana mid-cycle now **pauses and resumes** after you meditate back up, spending the full reroll budget instead of quitting early at the mana floor
- Combat: a pre-attack debuff the server rejects with "You have already cast a spell this round!" (it collided with a buff recast or your own manual cast) now re-fires next round instead of leaving the monster falsely marked debuffed
- bug reports addressed: paradigm-20260901-114223, paradigm-20260901-123720, paradigm-20260901-140747

## 3.43.7

- Equipment sets: swapping the **first** ring/bracelet slot now sends only the `wear` (the game auto-evicts what's on slot 1) instead of a redundant `rem` + `wear`; only the **second** slot still rems first
- bug reports addressed: paradigm-20260901-130100

## 3.43.6

- Buff Watchdog targeting: when **solo**, the row shows only the **Self** box (the per-member + All columns are hidden); in a party it shows Self, a box per member, then the **All/None** master (renamed from "All")
- The **All/None** master is now **independent of Self** — unchecking it no longer unchecks Self (the reported bug); it selects/clears the party members only
- A member who **joins** is auto-blessed only when **All/None** is checked; with it off, only the members you explicitly ticked are targeted
- bug reports addressed: paradigm-20260901-103538

## 3.43.5

- Monster record: a summoner's **Between Rounds** summon spell now links to that spell's record, and each entry in the **Summons** list links to the summoned monster's record

## 3.43.4

- Terminal right-click menu: add direct links to any **Settings tab** — opens Settings straight to General / Combat / Health / Party / Statline / Auto-Lair / … instead of its last tab
- Terminal right-click menu: add direct links to the rest of the **Game Data** tables (Monsters / Items / Spells / Rooms / Shops / Classes / Races / Messages / …), not just Players / Macros / Triggers / Aliases

## 3.43.2

- Fixed the **`@profile`** remote command crashing the receiving client — the swap's terminal echo re-entered the emulator mid-parse; it's now deferred like the other in-pump notices
- `@profile` with **no argument** now reports the roster — the active profile plus the others on standby (e.g. `{Current: 1)Fire, On Standby: 2)Cold, 3)Lightning}`) — instead of just the active profile's spells

## 3.43.0

- New **casting spell profiles** (Settings → Combat): save and quick-swap named sets of the spell-combat slots (the six spell rows + their gates + mana mode + drain trigger); non-spell combat settings stay shared
- Numbered profile **chips** (active one gold) + a **name box** + ＋/✕; the profile editor is fully **staged** — switch, add, remove, and edit boxes freely and nothing applies until **Save/OK** (**Cancel** discards). Once applied, the active profile goes live next combat round
- Swap from the **Action → Combat Profiles** fly-out, or the new **`@profile <number|name>`** remote command (best-match names, gated by the Alter-settings permission)
- Two optional **toolbar buttons**: a **cycle** button showing `P#` (left-click next, right-click previous) and a **menu** button with a fly-out picker
- Every swap reports the live profile + its slots **by cast code** to the terminal (and to the requester, for `@profile`)
- Combat profiles are captured in the **bug report** (count, active, every profile's full config) and the **program log** (switch + combat-engage lines) so a "wrong spells" report shows which profile fought and how it was set up

## 3.42.6

- Clicking a monster's **lair** (or a room chip) in its Game Data record — and double-clicking a **Rooms**-tab row — now opens the map on that room and selects it, showing its details in **Room info**, instead of a separate popup
- **Room info** now shows the room's **illumination** (`Room Illu: <value> - <phrase>`) under the map/room number, and its **obvious exits** (click one to re-root the map on that neighbour)
- Room info's illumination gained a **`Your Illu:`** line — shown when you carry light (worn +illu gear, readied light, or a Buff Watchdog light spell), folding your light into the room's; the visibility phrase (or **"You can see."** once fully lit) sits on the line that matches your real visibility
- Clicking a **shop room's name** in Room info opens its shop stock popup, not the bare Rooms record
- Blacklisting a room **from the map** now keeps it drawn (still selected) until you click a **different** room, so you can confirm you hid the right one before it disappears
- The shop/room detail popup drops its blacklist buttons (blacklisting lives on the map's right-click menu)

## 3.42.1

- Fixed Monster Intel's **AC being inflated** — the defense simulator seeded its AC from the live `stat` Armour Class *plus* your configured buffs, but the game's Armour Class already includes whatever buffs were up when it was captured, so the buffs were counted twice (a 57-AC character read as 79). It now bases AC on worn gear + buffs the same way the Equipment Manager's Projected AC does, so the two agree
- bug reports addressed: paradigm-20260831-201306

## 3.42.0

- The **terminal right-click menu is now customizable** (Settings → Toolbar + Shortcuts, at the bottom) — the whole menu is yours to arrange, including the **Favorites / Recent destinations** GOTO walk fly-outs (move, rename, or remove them like anything else)
- Add any **menu command** (window opens, one-shots, utilities like Bug report / Program Log / Wire Inspector); auto-engine toggles are left out (they belong on the toolbar / Action menu)
- Add a **direct link to a Player Workshop tab** (opens the Workshop straight to Character Info / Equipment / Calculators / Bosses / Roomba / …)
- Add a **direct link to a calculator** — opens the Workshop on the Calculators tab with that calculator **expanded and centered** (Hit / Movement / Swing / Backstab / Mana Regen / Realm Rankings)
- Build your own **fly-out folders** — named submenus you fill with whatever items you want
- **Rename** any entry (or folder) to whatever you want while an entry still links to the same action; reorder, add separators, or Reset to the built-in menu
- **Import** a menu from another character or a shared `.json` file, and **Export** yours to share with friends
- Saved per character

## 3.41.0

- Monster Intel gains a **defense simulator** at the top: **AC** is now an editable field (seeded to your worn gear + configured buffs on open), alongside a **Shadow AC** checkbox, a **Prot Evil** field, and a raw **Vile Ward** field with an **alignment** picker (not evil 0% / outlaw-criminal 50% / villain-fiend 100%). Edit any of them and every monster's **Hits You %** recomputes live — a what-if for how safe a fight is with different defense. The evil-only wards (Prot Evil, Vile Ward) apply only versus evil monsters; Shadow is +10 vs all
- Monster Intel character bar adds **AC vs Selected Target** — the effective AC the selected monster's attack actually rolls against (base AC + Shadow, plus the wards that apply to that monster's alignment)
- Monster Intel gains a **Hide regen timers** checkbox — drops monsters that respawn on their own timer (bosses, lair leaders, other timed spawns), leaving only freely-farmable monsters
- Fixed Monster Intel's **EXP column undercounting multiplier monsters** — it read the raw base EXP and ignored the ExpMulti multiplier, so an aged earth dragon read 65,000 instead of its true 2,600,000 (now matches the Game Data Monsters tab; sorting uses the true value too)
- Monster Intel's **rounds-to-kill cap now filters** monsters over it out of the list (was: showing "&lt;cap&gt;+") — the table shows only fights you can finish within the cap; a monster you can't kill at all still shows "—"
- Fixed swings per round being over-counted for **every** character — the energy formula used `level × (CombatLVL + 2)` where the game uses `level × CombatLVL`, an extra `level × 2` in the divisor that inflated every swings / DPS / rounds-to-kill figure (Character Info, Calculators tab, Monster Intel). A L28 Paladin's bash read 4.5 where the game's `stat all` shows 3.572; normal read 9 vs the game's 7.143. Matched to MMUD-Explorer's `GetClassCombat` and confirmed against the live game to the decimal (accuracy already used the raw CombatLVL and was correct)
- Fixed physical swings per round capping at 5 on Paradigm — the cap should be **6** (it was a fixed constant, so a fast weapon was clipped a swing on Paradigm). Verified the full swing/energy math (Normal / Bash / Smash / martial-arts, both realms) against the MMUD-Explorer reference (incl. jumpkick 1900 Stock / 2800 Paradigm)

## 3.40.4

- Fixed the auto-equip spamming the same `wear` commands several times a second when a Default set and a Pre-rest set overlap the same slots — a re-apply now holds while the previous swap's wears are still awaiting confirmation, instead of re-sending the identical commands until the thrash guard trips
- Fixed a loop wedging forever when a move's room-confirmation got swallowed by an unrelated line (e.g. a debuff reapplying the same instant) — the stall watchdog is now armed on every move sent, not only around a pause/resume
- Fixed a self-buff spamming a reject/retry loop out of combat — the cast-blocked latch now clears on the same ~5.5s cadence as the once-per-round cast slot, instead of a too-short 3s that retried before the slot had refreshed
- bug reports addressed: paradigm-20260831-071637, paradigm-20260831-091353, paradigm-20260831-100557, paradigm-20260831-091839

## 3.40.0

- Monster Intel **Edit Attacks** picker (button top-right): check which of your attacks — every usable melee type *and* each obtained attack spell — appear in Your Matchup, and pick (radio) which one drives the **Est. Rounds to Kill** column, so you can ask "how fast if I nuke it?" vs "if I swing my weapon?"
- Your Matchup now lists your **melee attacks** (rounds to kill / hit% / dmg-per-hit vs the selected monster) alongside the ranked spells; both honor the picker's show/hide
- Rounds-to-kill for any melee type (Bash / Smash / Backstab / Martial Arts) reuses the same per-type combat math the Character Info sheet uses — no drift
- Hit Calculator: removed the "Hits me %" picker and "Show me the Monsters" button — the Monsters game-data tab's own filters cover the same ground
- Monster Intel top bar now shows plain **AC** (worn gear + configured buffs + Shadow) instead of "AC vs Evil" — the evil-only wards (Prot Evil, Vile Ward) no longer inflate the number against a neutral or good monster
- Editing the rounds-to-kill cap now re-applies to the list immediately, not just on reopen
- Rounds-to-kill cap spinner moved inline, to the right of the Hits-You-% checkboxes
- Filter-by-name box no longer resizes as the monster count changes; the count reserves room for 5 digits
- Removed the in-window Close button — the title-bar X closes it
- Double-click a monster row to open its full record in the Game Data Browser

## 3.39.0

- Game Data → Monsters filter panel reworked: grouped into labelled sections (Combat / Elemental defenses / Casting & immunity / Type & alignment / Loot & lairs) with friendlier labels + tooltips, an **Apply** and a **Reset** button, and the range boxes are plain text fields so you can type any value (including a negative resist to find vulnerabilities)
- Every numeric monster filter is now a **min/max range** (either bound optional), so you can bracket — HP 500–2000, or AC ≤ 20 to find easy kills — not just "at least N"
- Monster filtering absorbs Monster Intel's dimensions: per-element resists (Cold/Fire/Stone/Lightning/Water, signed so you can find vulnerabilities), spell-immunity level, magic-weapon requirement, monster Type, Undead / Animal / Non-living flags, "casts spells", and "drops an item"
- The search box and the filter panel are now clearly split: the box FINDS a monster within the list, the panel CURATES which monsters are in it
- Monster record Abilities now list one per line (easier to read), and the meaningless "Damage" ability code is no longer shown
- Clicking a monster filter range box selects its whole value, so you can overtype or clear it in one action

## 3.38.5

- Character Workshop → Calculators tab: fixed the outgoing weapon damage / DPS / rounds-to-kill silently undercounting **+MinDamage gear** (ability-1 "Damage" items — the flat low-end add) — it never fed that bonus into the melee-damage math
- The Calculators tab and Monster Intel's matchup now compute melee offense through one shared helper, so the two can't drift apart (Monster Intel already had this right)
- **Defense readouts now assume your configured buffs are up.** Monster Intel's Hits-You-% / AC-vs-Evil, the Equipment Manager's projected AC, and Character Info all fold in the AC (and DR) your configured self-buffs grant — computed once, identically, from the same shared calculator so the three never disagree
- Buff roster is "everything that lands on you" — self-only spells, whole-party buffs you keep on, and single-target buffs you cast on yourself — which also fixes the Equipment Manager previously ignoring whole-party AC buffs
- Character Info gains an **AC / DR breakdown** below Wealth: one line for what worn gear grants, one for what your buffs add on top

## 3.38.3

- Monster Intel refocused into a fast pre-fight check — "can I safely fight this right now?" The master list now shows **Name / HP / EXP / Accuracy / Hits You % / Est. Rounds to Kill**, dropping the broad reference view (still available on the Game Data Browser's Monsters tab)
- **Hits You %** — that monster's own physical attack's chance to land on you, given your live AC / Dodge and whichever ward applies (Prot Evil / Prot Good, plus the flat +10 Shadow AC bonus that applies against every attacker)
- **Est. Rounds to Kill** — projected rounds for your currently-equipped weapon's Normal attack to drop the monster (live accuracy / damage / swings / crit; reuses the Character Workshop Calculators tab's MonsterMatchupCalculator); shows "—" when unarmed or unable to out-damage it, and caps at a tunable ceiling (default 999, editable in the window) shown as `<cap>+` so a superboss doesn't project into the millions
- Replaced the single Safe threshold with a row of **Hits-You-% checkboxes** — six contiguous bands (2 / 5 / 10 / 20 / 40 / 40%+, covering 0-2, 3-5, 6-10, 11-20, 21-40, 41-100 with no gap or overlap); check any combination and a monster shows if it matches any checked band
- Character bar gains **AC vs Evil** — your Armour Class plus your worn Prot Evil, the combined defense an evil monster's attack actually rolls against
- A monster with no computable Hits You % (an NPC / caster-only record with no physical attack — trainer, quest-giver, etc.) is dropped from the list once a character is loaded, instead of showing blank
- Removed from the window (all still on the Game Data Browser's Monsters tab): the "In this room" context bar, the Overview grab-bag, the Elemental Defenses matrix, the Casts panel, Loot, Locations, the Automation overlay editor, and multi-select comparison — kept: Attacks, Your Matchup, and Your Observations

## 3.38.2

- Spell Book: the "Difficulty" column is renamed **Success %** — the number it shows is your chance to land the cast, so "Difficulty" read backwards; the header equation now reads "Success % = your Spellcasting + the spell's difficulty (capped at 98%, 100% for Kai)"
- Game Data → Items filter now matches the friendly column labels, so you can type `weapon`, `feet`, or `plate` to filter by item type / worn slot / weapon or armour type — not just the raw code (applies to every MDB tab's Filter… box)

## 3.38.0

- Spell Book gains a **Difficulty** column (between Mana and Effect): your real chance to land the cast — Spellcasting + the spell's difficulty, capped at 98% (100% for Kai) — or "—" when you're not a caster / stats aren't read yet
- Spell Game Data view overhauled: human-readable field labels (Required Level, Mana Cost, Difficulty, Resist Type, School, Cast Code, …) instead of raw column names
- Spell Game Data view no longer triple-lists the same affect — a level-scaling stat affect now shows one row with its real range ("AC Blur +5 → +12"), replacing the meaningless "0" row and the duplicate "Magnitude" row
- Spell DR now shown as the value actually gained (raw ÷ 10, e.g. "+1.0") everywhere it surfaces, not the raw store value ("+10")
- Spell Energy Cost now spells out its fire rate: 0 → "(between rounds)", otherwise "(up to N times per round)" where N = 1000 ÷ energy cost
- Damage spells now lead the Game Data tab with an interactive damage calculator: a Level picker (learned level → cap) recomputes min/max damage live, plus Magic-resist and elemental-resist pickers (where they apply) that show how a resistant target cuts the damage — replacing the old two contradictory damage numbers + scaling row
- Spell Book Difficulty header shows the equation ("Spellcasting N + spell difficulty"); the clipped Difficulty column header is fixed
- RemovesSpell entries collapse into one linked "Removes" row; display-only message-slot rows dropped

## 3.37.3

- Roomba gangpath announcements now include the start/finish date and time, with the sending client's own timezone (a short name like PST/MST/EST for the common North American zones, a numeric UTC offset otherwise) instead of a bare "starting"/"complete" line
- Sorting's completion announce now reports items sorted AND items inventoried — its recon and final scan already observe every room's floor the same way an Inventory-only run does, so a sort keeps the item-location log just as current
- `@roomba <item>` replies now include the last-scanned date/time (with timezone) of that item's freshest sighting, so you can tell a fresh location from a stale one

## 3.37.2

- A profile copied from another character now heals its stored character name from the `stat` screen: the app was only ever writing the in-game name on create/rename, so a copied profile kept the old owner's name and mis-identified "self" everywhere it mattered (corpse recovery, party self-detection, remote-command self-echo). The authoritative name from `stat` now updates the profile once, silently, the first time it differs
- Corpse recovery now matches your corpse against the live self-name rather than the stored profile name, so a stale profile name can't send it hunting the wrong corpse
- bug reports addressed: stock-20260828-104653

## 3.37.1

- Terminal no longer faux-bolds bright text: SGR "bold" (which MajorMUD uses for room names, hostile-monster names, etc.) is BRIGHT, not heavy — it now renders as a brighter colour at normal weight, matching MegaMUD and the MX437 bitmap default. On vector fonts (Courier New, Liberation Mono, JetBrains Mono) room names and monster names came out visibly heavier than the reference client; they now match. Applies to the main terminal and the Backscroll window

## 3.37.0

- `@where` reply → map flash: when you `@where` another MudPlay user and their client answers with its location, the Navigation map (if open) flashes that room green and centres on it for ~15 seconds, then drifts back to following you. `@where` several people and each answered square lights up at once, each fading on its own 15s timer; the map re-centres on the newest reply. Ignored while the map is closed
- Tightened the shared `@where`-reply parser to require the MudPlay `{…(map N, room M)…}` wrapper, so a human telepath merely mentioning a room in prose can't be read as a location reply (also hardens the party @where-probe recovery path)

## 3.36.9

- Fixed mana-regen rerolling never firing on Paradigm: a roll spell (mana flux / nature tap) confirms via a shared "mana regenerating" condition that couldn't be mapped back to the specific spell, so the reroll was keyed on a signal that never arrived — it sat on a bad (even negative) roll forever. The reroll now triggers off the cast itself, reads the fresh `abil 145` value, and rerolls / re-checks after each recast
- "Reroll below" now labeled "Reroll below abil 145" on Paradigm, with a tip noting the rolled value can be negative
- "Cast before resting for mana" reworked: the buff is now kept up (recast on expiry) only while you're actually resting for mana — through a combat interruption, until mana tops back up — then stops; unchecked still maintains it always
- Bug report gains a Mana-regen reroll section (roll signal, cycle state, last observed roll value)
- bug reports addressed: paradigm-20260830-110918

## 3.36.7

- Scale terminal output to fill the window: now scales width and height independently instead of one uniform zoom factor, so the grid fills the entire window on any aspect ratio with no gray bars top/bottom or left/right
- The zoom ceiling is now an absolute effective size (never renders past 32pt-equivalent, the largest size in the picker) instead of a flat 8x multiplier of whatever size you picked — a small chosen size no longer gets blown up to look identical to a large one; Font Size now visibly matters again. A very large window can leave a small unfilled edge for a small font rather than stretching past that ceiling
- Zoomed text now renders crisp and antialiased for any real font (JetBrains Mono, system fonts) instead of blowing up as blocky pixels — only the MX437 bitmap font keeps the blocky nearest-neighbour upscale, on purpose, to stay pixel-authentic
- Terminal font family/size now live-preview on the terminal canvas as you change them in Settings → General, instead of only applying after Save
- Room-title detection now keeps the bright-cyan line nearest "Obvious exits:" instead of the first one in the block, so an asynchronous bright-cyan player-ability line arriving just before the real title (or a palette that recolors spell text to the same cyan) no longer gets read as the room name and knocks the tracker off course
- Fixed a hazard route getting permanently stuck demanding a specific counter item (e.g. trollskin boots) even after the player equipped a different item (swamp boots) that protects against the exact same thing — the need now clears the moment ANY item from the hazard's counter group is carried, not just the one the route originally chose to obtain
- bug reports addressed: paradigm-20260829-154032, paradigm-20260829-203409

## 3.36.1

- Fixed lost gold in the room after a stash room: stash-room auto-collect was suppressed by reading the "current room" too early (a room's coin line is seen before the room is confirmed), so the next room's coin was mis-attributed to the stash room and left on the floor
- Stash rooms now collect coin that's visible on entry or dropped by a kill; only a pile that a `search` re-reveals (the coin just stashed) is left alone
- Same fix applied to auto-stash items
- bug reports addressed: paradigm-20260829-212158

## 3.36.0

- New **Monster Intel** window (View menu / toolbar) — a fast, searchable monster reference that for the first time surfaces a monster's **elemental resistances / vulnerabilities** (Cold/Fire/Stone/Lightning/Water) and its **spell-immunity / hit-magic requirements**, data the auto-combat engine has always computed internally but never showed. Detail panel: Overview, Elemental Defenses, Casts (what elements it can hit you with), Attacks, Loot, Locations (a quick "placed in N rooms / spawns in M lairs" count), and an Automation tab that opens the per-monster overlay editor in place
- **Character-centric**: a top character bar shows your live level / HP / mana (or Kai), your worn weapon's HitMagic, and your known attack-spell count — updating live as vitals tick or you swap gear / learn a spell; plus **Hittable** / **Castable** list filters that narrow the list to what your weapon can actually hit or a known spell can get past spell immunity
- **Your Matchup** (live, character-aware): whether your worn weapon is magical enough to hit the monster, a per-element incoming-threat line vs. your own gear's resists, and every attack spell you've learned ranked by effective damage against that specific monster — with a clear reason (spell immunity, full resist, undead-only / living-only targeting) instead of a silently-wrong number
- **Side-by-side comparison**: Ctrl/Shift-click 2+ monsters to swap the detail panel for a row of comparison cards
- **Context bar**: the current room's monster roster as clickable chips
- **Your Observations**: a per-character log of actual combat outcomes against a monster — landed-hit damage extent / average, hit rate, and confirmed "no effect" discoveries — kept visibly separate from the game-data facts and persisted per character; deliberately doesn't infer "resisted" from a low roll (no wire line distinguishes the two)
- New typed **`MonsterCatalog`** — the active game-data set's Monsters table parsed once into a shared model, the foundation Monster Intel reads from
- The list opens wider with a draggable, per-character-remembered splitter; every column is independently sortable; AC and DR are separate columns

## 3.35.4

- Fixed a navigation stall: a move refusal ("There is no exit in that direction!", a shut door, etc.) that resolved while a combat gate had the loop paused was silently dropped — the loop would resume by blindly re-sending the exact same already-refused move, get refused again, and then just sit there until an unrelated event nudged it back to life (observed stalls from several minutes to over an hour). The loop now recognizes this on resume and enters recovery (reroutes) immediately.
- Fixed a related stall: an ambiguous room observation that landed the tracker in Suspect while the loop was paused was also silently dropped — since the tracker can't re-arm Pending from Suspect, a refusal on the blind resend was ALSO dropped, stranding the loop with no way out. It now forwards this case to the recovery gate on resume, exactly like it does in real time.
- bug reports addressed: paradigm-20260829-084558, paradigm-20260829-104437, paradigm-20260829-111627

## 3.35.1

- Roomba: starting a sweep or an inventory scan now gangpaths the gang house that it's underway, and finishing announces completion with a count — items moved for a sweep, items inventoried for a scan
- Counts are true unit totals (a stacked pile counts as its full size, not as one operation) and only fire on a genuine finish, never on a manual stop or an interrupted sweep

## 3.35.0

- Unified buffing: **all** automated buffing — self bless, mana/HP regen, "when HP/MA full", room light, and party buffs — now lives in **one list in the Buff Watchdog** window, replacing the Settings → Spells self-bless pickers and the Party-window buff panel
- Each buff picks who it's cast on with checkboxes — yourself and/or party members; **"All"** is a select-all (you + every member, auto-adapting to the party) that clears the moment you untick any box
- Timer bars are grouped **by player** (your name, then each member) instead of a Self/Party split
- Buff Watchdog layout — config table above / below / left / right of the bars — is chosen on Settings → General, with a draggable splitter that stays put as you resize the window (the config pane keeps its size, the timer bars flex to fill)
- Buff timer bars now sit directly on the pane background — no sunken strip stretching behind the short bars, no full-width row dividers
- Buff Watchdog player sections use your real **in-game character name**, not the profile name
- A configured buff that isn't set to recast on anyone and has no live timer is no longer listed — only maintained or currently-up buffs show a bar
- A whole-party buff now shows a bar under **each member who was in the party when it was cast**; a member who swaps in afterwards reads **not up**, so you can see who's actually covered (recast stays driven by your own timer)
- Hand-casting a single-target buff at a party member (`gbls fuj`) now lights up **that member's** bar — the success line's full name is matched back to whoever you targeted, so a shorthand still resolves correctly
- Add-buff dialog carries per-slot conditions: only-when-HP/MA-full (fires at your rest-max, not literal full), only-when-dark for light spells, and — for a mana-regen roll spell — cast-before-resting plus the reroll threshold / max-rerolls
- Mana-regen rerolling reads its config from the buff slot (works on Paradigm via `abil 145`); the auto-light system reads the room-light spell from the buff list
- Your full buff plan is written to the program log on load / edit (and captured in the bug report) so a "buffs aren't working" report shows exactly how they're set up
- Existing self-bless / regen / light / party-buff configs are migrated into the new list automatically

## 3.34.0

- Party blessing overhaul: buff slots moved from Settings → Party into a live **Party Buffs** panel in the Party window — add/remove slots, pick a learned buff, set a per-slot recast timer
- Whole-party buffs get a single on/off; single-target buffs bless **all members** or a checklist of specific players (targeting replaces the old per-class checkboxes)
- Single-target casts now fire only for a member who is **both in your party and in the room** — never at someone who left, was uninvited, or wandered off; targets persist by name across parties dissolving and reforming
- Party Buffs panel is a compact table: **＋ Add buff** opens a picker (spell + recast timer), each slot has ✎ edit / ⨯ remove, targeting is chosen inline, it's styled to match the member list, and it's hidden entirely for a class with no party-buff spells
- Settings → Party keeps the *bless while resting / during combat* gates, plus a **Party Buffs panel position** option (Right / Below / Left)
- Party Buffs panel is now an aligned grid: edit/remove at the left, a `bless - 15s` label, an All/On toggle, and a checkbox column per party member (names as headers); whole-party buffs read "Party Wide" across the columns
- A given party buff is one slot — a spell already slotted drops out of the Add picker, so it can't be double-added (which was double-tracking its recast timer in the Buff Watchdog)
- Party Buffs can now be a **cast-on-use item** (e.g. a shimmering greatsword casting a party-wide bless): the picker offers whole-party cast items, auto-detected from the item's spell — a single-target item can't be aimed at a member, so only party-wide ones qualify
- Buff Watchdog now shows whole-party (and item) party buffs, not just single-target ones, and gives a single-target buff **one timer row per member** (each member is cast individually, so each tracks its own recast) instead of collapsing them into one
- Checking a member for a buff now queues the cast immediately (assume-uncast) instead of waiting for the next idle tick
- Party window: buff panel hidden for a class with no party buffs no longer leaves the window stuck at the panel-sized width; tighter member columns with centered, truncated names
- Fixed: the Party Buffs panel no longer appears for a class with no party-buff spells — a stray blank slot is pruned on load instead of forcing the panel open
- Fixed: the Game Data → Players list hid the wrong person when a profile was copied from another character — it now identifies "self" by the live `stat` name, not the stored profile name, so a copied profile no longer omits the real other player from your player records
- Fixed: single-target party buffs now target by **party membership** (a MajorMUD party is always in one room), not the room's `Also here:` list — which never lists the **leader you follow** (shown as "You are following …") and so silently blocked the leader's bless every round
- A member who's **hiding** (the cast returns "You do not see … here!") is now backed off — the Buff Watchdog shows **"hidden — can't target"** — and retried when you move or they reappear, instead of re-firing the failing cast every round
- Unticking a member you've already blessed no longer hides their Buff Watchdog timer — the running buff's countdown stays until it actually expires (unticking only stops future recasts)
- Death and disconnect now match the game: **your death** clears your self-buff timers, a **party member's death** clears the timers you hold on them (death wipes buffs); and when **you** disconnect, party members' timers keep counting down (they stayed online) while only your own self-buff timers reset on reconnect — instead of freezing/preserving everyone's
- Buff Watchdog: a **✕** on each live timer bar manually clears that buff timer (marks it off — a still-due buff recasts, a stale one just drops)
- The Party Buffs panel keeps its table layout when docked Below or Left (content pinned to its natural width instead of stretching across the window)
- bug reports addressed: stock-20260828-104653, stock-20260828-113206, stock-20260828-124347

## 3.33.0

- Equipment Manager: a gear slot holding an item your character can't wear (alignment / level / class) is flagged red with a ⚠ and skipped on swaps, instead of the engine repeatedly bonking the game with a wear it refuses
- Equipment Manager: when the game refuses a wear/wield ("You may not wear that item!" / "You may not use that weapon." — e.g. an alignment-drift EP-zap), the slot is blocked and a terminal notice tells you to adjust the set; change that slot to clear it
- Bug report: new "Equipment slot blocks" section listing any unwearable set slots

## 3.32.0

- Game Data menu: new **Modify avoid/stash rooms…** editor listing your avoid rooms and stash rooms together, tagged by type with map/room and name
- Quick-add a room by type + map/room number, remove selected rows (multi-select), Save to apply or Cancel to discard
- Navigation Management → Go To tab: each saved room now shows its map/room number after the name

## 3.31.3

- Combat: after a disconnect/reconnect mid-fight, the character resumes attacking instead of standing there taking hits — a between-round survival cast could leave an "attack owed" latch waiting on a *Combat Off* that was lost with the connection, so the stale target/latch is now cleared on disconnect (like it already is on death) and the reconnect's room-entry re-engages clean
- Combat: toggling **AutoCombat off then back on** mid-fight to un-stick a stalled fight now actually works — turning it back on re-evaluates the current room (it used to re-evaluate only on the off side), so the engine re-picks and resumes attacking the monster still in the room
- bug reports addressed: paradigm-20260827-203548, paradigm-20260827-203644

## 3.31.1

- Roomba: `@roomba <item>` now shows **each room's own quantity** next to its locator (e.g. `15/12 (3), 15/13 (2)`), not just the summed total — so a high total for a hidden item can be told apart as a genuinely scattered stash vs one room's count looking wrong. (The merge already takes the max of repeated searches rather than summing; this adds the per-room diagnostic and pins that merge behavior with tests)

## 3.31.0

- Item Finder: the trial-set panel is now **Gear Finder**, and **Find Best searches whatever the results grid currently shows** instead of the whole catalog — so "best AC in Leather" for a plate-capable class is finally possible by narrowing Armour Type first (leave the filters default and it searches everything, as before)
- Item Finder: Find Best's criterion dropdown gained many options (AC/DR combo, Dodge, Magic Resist, ShockShield, VileWard, backstab, the three martial-arts strikes, Thievery, and more), each with a matching results-grid column; a new **Effective AC vs Evil** criterion scores `AC + Prot-Evil` (Prot-Evil is a confirmed 1 AC/point vs evil monsters). VileWard is shown as the item's raw value — its AC scaling with the wearer's own evil isn't modelled
- Item Finder: a **search order** — chain several criteria (e.g. VileWard, then AC, then Spellcasting) via "+ Add to search order"; Find Best resolves them highest-priority-first, each pass only filling slots the earlier ones left unresolved
- Item Finder: a **Target weight** dropdown (None/Light/Medium/Heavy) caps Find Best's picks so the projected loadout's encumbrance stays within the chosen band, using the live character's carry capacity
- Item Finder: each slot dropdown option now shows its stat line on hover, not just the current pick

## 3.30.2

- Toolbar buttons no longer steal keyboard focus — after clicking one, the **spacebar** (and every keystroke) goes to the terminal as before, instead of re-toggling the button
- Window **hotkeys register on the first press** again — keyboard focus now sits on the terminal from launch, so a shortcut no longer needs a second press to take (a focus issue seen on Windows)

## 3.30.0

- Navigation: the **Choose a route** picker gains a **Show steps…** button — click a route, then Show steps to see the full start-to-finish command sequence it will execute, every **detour** included (a lever pulled in another room, a winch cranked, a door opened), each as `12/431 Tower < s` (the room you're in, then the command sent). A gate the route must **buy/ask/hunt** an item to pass shows as its own step at that gate. It's the same expansion the walker runs, so what you read is what it does

## 3.29.11

- Navigation: the top status line now says **why** an engine is held, folded right into the one line — e.g. *"Looping Ring - step 4 of 12 on lap 3 — resting (low HP)"* or *"Walking to (12/431) Tower — party asked to wait"* (the state chip already shows Fighting / Paused, so those aren't repeated on the line). A route that's **queued but not moving** names its hold (a common one: **auto-engines off (Auto-All)**), and every movement gate that used to show a raw internal name now reads in plain English
- Navigation: loop and Auto-Lair **failures now surface their reason** instead of going silent — a blocked loop names the door / winch / hidden exit + room, and an Auto-Lair whose approach keeps failing shows *"retrying: …"* rather than sitting on a mute "Approaching"
- Navigation: the **"Lost — couldn't recover"** dialog now names the last room the engine was sure of, so you have a concrete place to right-click **"I am here"**

## 3.29.9

- Windows: panel windows now snap **flush** to each other instead of leaving a small gap — the snap accounts for the invisible resize border Windows includes in a window's frame (Linux/macOS were already flush and are unchanged)
- Windows: minimizing everything with **Win+D** (show desktop) then restarting the client no longer scrambles where the extra panes re-open — a minimized window's bogus off-screen position is no longer saved over its real spot
- bug reports addressed: paradigm-20260827-062950, paradigm-20260827-081318

## 3.29.7

- Combat: hunting the same species room-to-room, the **area-debuff** slot now fires in every room again — it was silently skipped after the first, because the room's per-room "already debuffed" tags carried into the next identical room (every crab shares the same name), so a back-to-back populated loop never reset them. The per-room cast economy is now cleared on each move, so the AoE debuff opens each room exactly once as configured
- bug reports addressed: paradigm-20260827-082106

## 3.29.6

- Combat: an AoE that **wipes the whole room** no longer leaves a ~6s pause before the next action — when the round's kills account for every hostile the room still lists, the client drops the stale roster immediately so movement / loot / rest resume on the CR round-trip (~1s) instead of waiting out the post-combat idle-stall watchdog. A *partial* kill still waits (a survivor has to be confirmed gone before the walker moves on)
- bug reports addressed: paradigm-20260827-081208

## 3.29.5

- Combat (life-drain slot): the drain now **releases at the trigger** — it fires each round while HP is at/under the "Heal when ≤ HP" mark and hands the round straight back to your normal attack the instant HP recovers above it. The old hysteresis band pinned to 100% HP at a high trigger, so once engaged it drained you all the way to full (DTCH firing well above 80% HP)
- Combat (life-drain slot): the drain's **Max casts is a clean per-target cap** (resets when you switch targets) and the row is **uncapped by default**, so left blank it keeps healing you every round while you're hurt — a saved cap of 1 was making the drain fire once per target then fall through to the normal attack while still low (chose LBOL over VAMP)
- bug reports addressed: paradigm-20260827-153630, paradigm-20260827-101845

## 3.29.3

- Combat: when a spell draws "no effect" on the target, the switch to your **Alt Attack** now fires the **same round** instead of lagging ~a round behind the 500 ms burst guard
- Combat (dark rooms): a target that didn't follow you through no longer **freezes the fight** — the client drops the gone target and engages the attacker actually in the room with you, instead of sitting there only self-healing
- Buffs: a self-buff's recast timer is no longer dropped by an **unrelated** "already cast this round" rejection (e.g. from manually spam-healing a dying party member), which had made the buff recast over and over while it was still up
- bug reports addressed: paradigm-20260827-081223, paradigm-20260827-133337, paradigm-20260827-130111

## 3.29.0

- Navigation: **alignment-aware routing** — the good / evil `(Alignment: X to Y)` entrances are now honored. Routing is whole-party: the party routes **around** an entrance a member's alignment can't enter (the game would stop the party at that member); when a member's alignment isn't known yet it walks **up to** the gate and **halts** there rather than guessing
- Navigation: an alignment-gated-exit refusal (`Your current alignment prevents you from entering this exit.`) is now recognized, so a mis-planned move reverts cleanly instead of stranding the tracker
- Desert hazard: the auto waterskin counter no longer spends a charge when a sunstone wristband (or any full-immunity guard) is held or worn — it's a no-op, so it skips the `use`
- Party: a member `@wait`-held by another now spends the wait resting toward **full** HP/mana (instead of stopping at the rest-max floor and standing idle), ending when the wait releases
- Party recovery: after failing to reach a stranded follower twice, the leader **gives up** (sends `@forget`) instead of restarting a doomed recovery walk that keeps hijacking its own navigation
- bug reports addressed: paradigm-20260827-144553, paradigm-20260827-112011, paradigm-20260827-132906, paradigm-20260827-154819

## 3.28.35

- who list: the Players roster no longer stops short — an all-caps FIEND alignment row now parses (alignment matched case-insensitively), and a lone unreadable line is skipped instead of ending the whole list early
- Gear sets: swapping paired slots (both wrists / both fingers) now sends a single `rem` instead of two — the first `wear` evicts the first-slot item on its own, so only the second slot needs an explicit `rem` cleared ahead of its replacement
- @have now finds keys — it searches the key ring (the dump's own "You have the following keys:" list) alongside the pack and worn gear, so `@have black star key` answers "yes" instead of "no" when the key's on the ring
- Conversation: action / realm rows no longer leave a gap between the channel chip and the line (the empty speaker column is collapsed)
- Conversation: a realm / server line is coloured its chip's colour end-to-end instead of switching to white mid-sentence
- Remote commands: an @-command sent over say that draws a reply is now answered with a directed say (`>Name ...`) aimed back at the caller, on the same say channel it arrived on
- Conversation: directed says are logged with their target on both ends — the sender's window shows "You (to Name): ...", the recipient and any third party in the room show "Speaker (to Name): ..."
- bug reports addressed: paradigm-20260827-103227, paradigm-20260827-103409, paradigm-20260827-082305

## 3.28.28

- Pyramid solver: the timed floors (F1/F2) no longer fire movement faster than the server can process it — on Paradigm a hop is never faster than ~1s, so the old fixed 350 ms pace outran the server, flooded the type-ahead, and desynced the climb (usually failing on floor 1). Paradigm now paces each blind step at the character's real hop time (from the movement formula) plus a 10% lag buffer, the same rate the floor-1 timer preflight already estimates against; stock uses a flat 400 ms (its below-heavy hop is ~0.5–0.6 s). The computed pace is logged so it can be checked against a bug report
- bug reports addressed: paradigm-20260827-133835

## 3.28.27

- Navigation: winch gates now cross reliably — a gate opened by pulling a winch is pulled (and **re-pulled** while it "does not budge" — the pull is a strength roll), and the walker waits for the gate to turn fully open before stepping through instead of walking into a still-closed gate and stalling. Also handles the **cross-room** case, where the winch is in a different room than the gate it opens: the walk-to detour re-pulls the winch until it turns before walking on
- bug reports addressed: paradigm-20260827-113513

## 3.28.26

- Gear sets: the `wear`/`rem` commands during a swap now stream back-to-back with no delay (the 100 ms pacing is gone) — a full-loadout swap is near-instant, matching MegaMUD instead of feeling laggy
- Meditate/rest: a character held below its mana (or HP) rest floor in a room it just cleared no longer sits doing nothing — the idle-stall "room empty" force-clear used to leave a stale hostile latch that blocked the meditate/rest until a fresh room display cleared it (which an empty static room never sends), so it just passively regenerated; after the short reconfirm timeout it now meditates/rests (and gear-swaps) as intended
- Gear sets: finishing a rest no longer fires the Default swap twice — the in-room recovery-complete revert and the stand-up that follows were both swapping to Default (~1s apart); the redundant stand-up swap is now suppressed
- bug reports addressed: paradigm-20260827-082222, paradigm-20260827-082305, paradigm-20260827-125103

## 3.28.23

- Navigation map: a walk-to route line no longer draws a stray straight segment across the map after you take manual control — the route now only connects rooms that are actually adjacent on the map graph, so an off-route manual step can't leave a dangling line to a stale next step
- Navigation: `The gate is closed!` (and the `... in that direction` variant) is now recognized as a movement refusal just like a closed door — a winch/gate that opens a moment later no longer leaves the walker stalled thinking it already moved
- Navigation: after a forced boat disembark into a duplicate-named room the client now auto-issues a `rm` to re-locate (Paradigm realms), so the map no longer desyncs and strands the walker when the game moves you without a normal step
- Navigation: with Auto-Combat off, entering a room with a hostile no longer deadlocks the walker waiting for a fight that will never happen — the room search fires and pathing continues
- bug reports addressed: paradigm-20260827-074607, paradigm-20260827-081044, paradigm-20260827-113513

## 3.28.19

- Cash: "keep on hand" is now **Minimum cash to keep on hand (deposit)** — an amount plus a denomination dropdown, so you can keep e.g. 1 runic on hand; it applies to auto-**deposit** (banking)
- Cash: new **Only stash coin up to (stash)** dropdown — **Everything** stashes every coin (default), **Nothing** stashes items only (no coin), or pick a denomination to stash up to it and keep the higher coins in hand (e.g. Gold keeps platinum/runic); applies to **stashing** only
- Cash: new **Enable stashing as a follower** toggle — a party follower dragged through their marked stash rooms by the leader now stashes when it's on (off by default)

## 3.28.16

- Equipment Manager: a **Currently Equipped:** readout next to the Item Finder button shows the last gear set the client equipped this session (via Equip Now or an auto-fire trigger)
- Gear sets: the pacing between each `wear`/`rem` during a swap is now 100 ms (was 200 ms) **and holds that cadence under load** — the paced sender used to run at background priority and get starved by the terminal redraw during a swap, stretching a swap to ~2.5× and making it feel laggy
- Gear sets: a swap now removes the conflicting worn piece **first** in both directions — a readied two-handed weapon comes off before an off-hand item goes on, and a worn off-hand comes off before a two-hander is wielded — so neither wear is rejected and stranded to a later re-apply
- Gear sets: your Default set now auto-equips **only** when you've finished resting (recovered to rest-max, and only if you use pre-rest swap sets), when a loop or Auto-Lair run starts, or on death-pile recovery if that's enabled — it no longer flips back to Default mid-rest (a between-round cast or loot grab that briefly stood you up used to thrash Default↔pre-rest) and no longer swaps on combat entry (a fight interrupting a rest now keeps your pre-rest loadout until you've recovered)
- Gear sets: the Default swap after resting now finishes **before** you step out of the room — the loop holds in place while any gear set streams its wear/rem commands, so you no longer finish resting, walk into the next room, and only then swap to Default in the middle of a fight
- Rest: `rest` now goes out the instant a pre-rest gear swap finishes instead of after a multi-second gap
- Item buffs: a `#item` buff no longer fires before the client knows what you're wearing — on login *or* reconnect — so it never blindly equips the cast item over a readied two-handed weapon, fails, and tracks the buff as active anyway; it now waits until a fresh inventory has actually been read this session (not just any stale copy), then equips the two-hander out of the way correctly
- bug reports addressed: paradigm-20260826-132742, paradigm-20260826-140341, paradigm-20260826-142625, paradigm-20260826-142732, paradigm-20260826-144339, paradigm-20260826-150242, paradigm-20260826-150539

## 3.28.7

- Buffs: a buff's recast duration is now **always** resolved from game data (the spell's own duration formula), even when it has no caster message in the Messages data — bladed sphere (`blsh`) and any other message-less buff were falling back to a wrong 60-second timer, which also made them expire and re-cast constantly as the top bless slot
- Buffs: at login (and any time out of combat) the between-round cast loop now runs every round off the 1-second heartbeat, so configured buffs **queue up one-per-round in priority order** instead of trickling in ~30 s apart — the combat-round heartbeat that drives it only used to start once you were in a fight. It pauses while disconnected and resumes on reconnect (the buff recast timers already freeze/resume across a link-drop)
- Combat log: a new between-round line lists every spell currently **queued** for the round (self/party heals, cure, and buffs) in type-priority order — e.g. `{spells queued=mihe(1), curp(5), bles(6-1), prev(6-2)}` — where the number is the spell-type priority and, for buffs, the second number is the bless-slot; a buff joins the queue as soon as it's within its recast window
- bug reports addressed: paradigm-20260826-142652, paradigm-20260826-142928, paradigm-20260826-143143

## 3.28.4

- Roomba: sweeps now only visit rooms you tick **Actively Manage** on the Roomba tab — Start Sweep / Start Inventory no longer route across the whole label set. The tick is **per character** (the room labels stay shared per-BBS), so alts in **different gang houses on one BBS** each manage their own house. Rooms you add by hand default on for that character; rooms adopted from a `@roomba sync` default **off**, so Roomba never walks to another gang house (or one you lack the emblem for). Pressing Start with nothing checked shows a red "Select rooms to actively manage" prompt instead of doing nothing; the bug report now lists labeled / actively-managed / circuit room counts

## 3.28.3

- Roomba Master List: new **Export List…** button (right of the filter) saves the whole item log to a text file grouped by room — one header per map/room with its name, then that room's items alphabetically with quantity

## 3.28.2

- Item buffs: a `#item` buff that lives in the **off-hand** (a held tome, a warhorn) now works while you wield a **two-handed weapon** — the two-hander fills both hands, so the sequence now removes it first (`rem weapon → eq buff → use → rem buff → eq weapon`) instead of looping on a rejected `eq buff`

## 3.28.1

- Terminal responsiveness: disabled Nagle on the connection (`TCP_NODELAY`) so keystrokes echo back without the socket batching them — snappier input round-trip
- Terminal rendering: cell background/foreground brushes are now cached instead of re-allocated for every run on every repaint, cutting allocation churn during heavy server output
- Terminal rendering: the cursor blink no longer forces a full-screen repaint twice a second when there's no visible caret to blink (server-drawn forms, splash)

## 3.28.0

- Roomba: new `@roomba <item name>` remote command replies with one consolidated line per matching item — total quantity summed across every gang-house room it's currently tracked in, plus the room locators — instead of refusing to answer when a loose query (e.g. "head") matches a whole family of similarly-named items ("severed head of goru-nezar", "severed head of darksong"); gated by its own per-player **Query Roomba** permission
- Ground items: an item whose own name contains "and" (e.g. "rope and grapple") no longer gets mis-split into two bogus entries when parsing a room's floor survey — affects Roomba's item log, `@what`, and `@get-all` alike
- Roomba: every room floor Roomba observes during a scan now feeds a persistent BBS-tier item-location log backing `@roomba`, tracked per room (not collapsed to one "last seen" spot) so an item stocked in several rooms at once reports all of them; independent of the current sweep's own state
- Roomba: room labels, hidden-search settings, and the new item-location log all moved from per-character to **per-BBS** storage — every character on a BBS now shares one gang house instead of re-labeling rooms per character; existing per-character labels are migrated automatically the first time each BBS loads post-upgrade
- Roomba: new `@roomba sync` hands a client's whole item-location log to another MudPlay user in-game — grouped by room with one sweep-time per room and packed into a handful of **self-contained** chat lines, so it's a fraction of the size and a line the game's telepath flood-control drops costs only its own rooms instead of discarding the whole sync; merged straight in (newest wins silently), no import/export files or merge-review window
- Roomba: new **Start Inventory** mode — walks the same labeled circuit and feeds the item-location log exactly like a sweep's scan, but never dispatches a single get/drop; for logging a gang house without disturbing an existing manual sort
- Roomba: new **Master List** button — a sortable table (click any column header) of every item Roomba has seen, where, and its outside market (which shops buy/sell it and for how much at 50 charm), automatically excluding any shop that sits inside the gang house's own labeled rooms
- Networking: outbound writes are now serialized — two engine sends fired back-to-back (e.g. an `@roomba sync`'s rapid telepath replies) could previously race into the socket concurrently and interleave their bytes, splicing one line's data into another's command prefix; each write now completes before the next begins
- Roomba: `@roomba sync` hands over the **entire** logged sighting set (dropped the old 500-record cap), packed even tighter (a single-item sighting no longer spends a byte on its quantity)
- Roomba: `@roomba sync` now paces its telepaths ~800ms apart, and re-sends any the game drops with a rate-limit notice ("typing too quickly" / "too many messages sent") — so a big-house sync trickles out in the background instead of flooding the channel or stalling the responder's own combat/heal/movement
- Roomba: `@roomba sync` now also hands over the **labeled gang-house rooms** (their sort rules + catch-all), not just the item sightings — so a fresh receiver's Roomba tab fills with the same rooms and can sweep them; a room the receiver has already labeled itself is left untouched
- Roomba: dropped the separate "Enable @roomba responses" checkbox — answering `@roomba` / `@roomba sync` is now gated solely by the per-player **Query Roomba** permission (renamed from "Query item location"): a client answers a query or hands over its log only to a sender it has granted that permission, and a sender you haven't granted it gets a denial. Adopting a sync reply, in turn, only needs that *you asked* — a `@roombadata` line is merged only inside a short window opened by your own outbound `@roomba sync` (the reply arrives only because they've granted you, so having requested it is the whole gate); a stray sync line you never requested is ignored
- Roomba Master List: opens instantly even on a big synced log (each item's outside-market value is now priced only when its row scrolls into view, instead of pricing every item up front), gained a **filter box** (by item name, quantity, or seen-in map/room), and **double-clicking a row opens that item's record**
- Roomba: `@roomba sync` now ends with a `Sync Complete` marker line so the requester can see the whole reply landed; and a sync line arriving when you hadn't requested a sync is now logged (at debug) instead of vanishing silently
- Roomba tab: a **Roomba Data Timestamp** readout beside "Searches per room" shows the newest sighting in the item-location log (from a local sweep/inventory or an adopted `@roomba sync`), so you can tell at a glance how current the gang house's data is

## 3.27.10

- Combat: a pre-attack debuff no longer wastes a combat round — after the debuff fires (an AoE or single-target weakening spell on engage), the combat attack now goes out immediately behind it in the SAME round instead of waiting for the debuff's `*Combat Off*` a round later (the debuff and the attack are independent slots server-side). If the debuff kills the room, the queued attack re-validates and skips rather than casting at an empty room
- bug reports addressed: paradigm-20260825-103417

## 3.27.9

- Equipment: a pre-rest gear swap no longer thrashes rest — MudPlay holds the `rest` re-issue while the set's `wear`/`rem` commands stream (each stood the character up, so the rest engine was re-`rest`ing between every one), then rests once the swap finishes
- Equipment: the manual **Equip All** / `@equip-<set>` path now frees a paired finger/wrist slot before wearing the set's **second** ring/bracelet, so the swap converges instead of the game's `wear` trading with the ring you're keeping
- BBS: logging into the **wrong realm** is fixed — a BBS folder hand-duplicated to make a same-host sibling (e.g. "Paradigm PVE" copied from "Paradigm PVP") kept the original name inside its config, so its logon steps (and blacklist/leaderboard) resolved to the wrong BBS; the name is now reconciled to the folder on load, so the right realm-select step runs
- bug reports addressed: paradigm-20260825-103537, paradigm-20260825-102259

## 3.27.7

- Combat: fixed the character sometimes standing in a fight taking hits without ever attacking — an engage whose attack cast lost the round's cast slot to a between-round survival cast (a heal/buff sent moments earlier) left the engine's `_combatOff` latch stuck true, which permanently blocked the spell-mode retry heartbeat since only a successful cast used to clear it; it's now cleared unconditionally the moment the engine commits to engaging
- Combat: a locally blocked initial attack spell now seeds the five-second combat heartbeat on a fresh session where no prior combat line has anchored the cadence (`LastCombatTick` null) and the monster only shows non-generic armour-block wording such as "reaches out for you" — and marks its round as owed immediately, so a startup self-buff can't steal the deterministic retry round before the attack goes out
- CastingDirector: a self-buff/heal (e.g. `vlwa`) no longer gets spammed every few seconds after it's already landed — the server's "already cast this round" rejection names no spell, and an unrelated attack-spell cast losing the same round's slot was mistaken for the pending buff failing, dropping its just-armed timer; `CastCoordinator.CastFailed` now carries the cast code the rejection applies to, so shared callers tell their own failure from a collision
- Bug report: new **Combat off (stuck?)** field (Combat weapon state) — true alongside a live target means the fight is permanently stalled
- bug reports addressed: paradigm-20260824-215802, paradigm-20260824-233439, paradigm-20260824-235607

## 3.27.4

- Map: a trapped connection is drawn red only on the trapped **side** now — full red = trap both ways, half red (against the room whose exit is trapped) = a one-way trap — instead of the whole line, which falsely implied the return trip was trapped too
- Navigation: a walk-to whose shortest path crosses a trap now offers a **fewest-traps** alternate route in the picker (pre-selected) — it avoids every avoidable trap and crosses only the unavoidable ones, so it's offered whenever it beats the shortest route's trap count; both cards show their trap count, and the walker disarms any unavoidable trap en route
- Navigation: when a route must cross an unavoidable gate/hazard, it now takes the fewest-traps approach among the ways in, so a forced crossing no longer also eats a trap it could have skirted
- Hazards: a room-entry spell is only treated as a movement hazard when it actually **damages, kills, or forces movement** — benign room spells (a monster summon, an alignment shift, a flavor message, quest-item placement: blackwood forest, the area triggers, the class quest-item rooms) no longer gate or reroute travel, even when they carry a counter item
- bug reports addressed: paradigm-20260825-125954

## 3.27.0

- New feature: **realm-complete, combat-aware death recovery** — recovery now works on both realms: Paradigm recovers your `corpse` in one command; Stock `get`s your items loose off the floor (previously Stock recovered nothing)
- Recovering with a hostile present: engage first, grab the pile (which doesn't break combat), then pace the re-equip between rounds — weapon first, then armour heaviest-first — re-attacking after each burst; whatever's left goes on the instant the room clears
- Stock spillover: a deliberate recovery (Recover Now, or an auto-recover walk-to that ends in the death room) sweeps each exit and walks to collect items that overflowed into adjacent rooms — disarming traps in the way (both directions), skipping an exit whose trap it can't get through; an auto-recover walk that passes through a death room grabs your overflow from the rooms right before and after it in-stride, no detour. Manually stepping into a death room grabs the floor but never fires the sweep
- Stock: a deathpile down to only currency counts as fully recovered — coins recover as cash (never `get`-ed), so they no longer strand the pile at Partial
- Bug report: new **Re-equip pieces pending** field (shown mid-recovery)
- Party: dying — including an instant `suicide` (which skips the mortally-wounded drop) — now clears your party state (a follower is removed, a leader's party disbands), so `@join`/`@invite` stop replying "I'm following someone; denied." after a death
- bug reports addressed: stock-20260825-101612, stock-20260825-104351, stock-20260825-105851, stock-20260825-112233

## 3.26.0

- New feature: **window snapping** — MudPlay's panel windows (Conversation, Party, Buff Watchdog, Player Workshop, Navigation, Spell Book, Session Stats) snap flush to each other's edges as you drag them near, on every platform. Dragging the **main** window carries the whole snapped cluster with it; grab any other panel to pull it off freely. Toggle it in **Settings → General → "Snap windows together"** (on by default); child windows opened from within a panel don't snap

## 3.25.5

- Combat: disabling AutoCombat mid-fight, or dying, no longer strands the attack-spell cascade latched to a target that's no longer being fought — CastingDirector's round-owed gate runs before every category (heal, cure, bless, item-cast, party heal/bless, debuff), so a stale latch was silently blocking all of them until the next profile reload
- CastingDirector's buff-duration timers are now cleared on death — previously only cleared on profile load, so a dead-and-gone buff MudPlay still believed was active could suppress a legitimate recast
- Auto Bless now re-evaluates immediately when toggled on, matching Auto Heal/Rest — previously it just persisted the flag and could sit doing nothing until an unrelated event happened to trigger a check
- Bug report: new **Casting spell target** / **Spell attack owed** fields (Combat weapon state) and an **Active buff timers** list (Spell resolution), so a stale-latch recurrence is visible directly in a capture
- Fixed a prompt-in-chat poisoning bug: another player's own status line quoted inside a chat message (e.g. `Mindcrime gossips: [HP=671/KAI=40]:w`) could be mistaken for the local character's prompt, corrupting MaxHp and triggering a spurious healing/mana-drain spiral — the prompt scanner now only accepts a status line at a real wire boundary or immediately after a chained prompt, rejecting one quoted inside surrounding chat text
- bug reports addressed: paradigm-20260824-012300, paradigm-20260824-010304

## 3.25.3

- Conversation window: click a highlighted line again to unselect it (or press Escape to clear the whole selection), so a clicked row no longer stays highlighted until it scrolls off
- Conversation window: click-hold and drag across lines to select (or deselect) a run of them at once — the pressed line sets the direction, and the drag paints the rest
- Conversation window: copy now works on the whole line — select a line and press Ctrl+C, or right-click → Copy (multi-select copies every highlighted line in order); the message is a plain label again, so right-click Copy no longer copied nothing unless you'd first drag-selected text

## 3.25.0

- New feature: **boss-timer sync** — share respawn timers between clients over chat. On the Player Workshop → Bosses tab, **Sync Timers…** requests timers from other clients (`@timer sync` on gang / telepath / local); each responder answers with its timers compressed onto a couple of chat lines, and a merge table lets you pick, per boss, whether to keep yours or adopt a responder's — folding is always manual, so a stale timer can't silently overwrite yours
- Boss-timer sync matches on the boss itself (its monster), never on room pins (which are user-editable), and carries only the identity + raw kill time — everything derived is recomputed locally. Adopting a timer for a boss you don't currently track adds it back to your list (recovering a catalog boss you'd removed). Responding reuses the existing `@timer` permission and the standard reply-on-received-channel / channel-ignore rules
- Typing `@timer sync` by hand (a telepath or say request, not just the **Sync Timers…** button) now auto-opens the merge window so the responders' replies are collected and shown, instead of arriving with nothing listening
- Boss-timer sync now only prompts you on a real conflict: a timer for a boss you track but have no timer for is adopted automatically, one that matches what you hold is left alone, and the pick buttons appear only when someone's timer disagrees with one you already have (an untracked boss still asks, since adopting it adds it to your list)
- Boss-timer sync no longer tags requests with a random correlation code — `@timer sync` and the `@timerdata` replies are clean, since each reply already carries the responder's name and the merge table shows one column per responder
- Remote commands no longer treat your own public-channel echo as an incoming command: a gangpath'd `@timer sync` (or any `@`-command over gang) used to be read back from your own "You gangpath" echo — which the server tags with your character name, not "You" — and bounce a "command invalid or not allowed" reply at the whole gang; the engine now recognizes its own name and skips it
- Sending `@timer sync` over gang now auto-opens the merge window (previously only telepath / say did), so a gang broadcast collects its responses
- The sync merge list keeps a buffer below the last row, so a scrolled list always reveals its final entry instead of clipping it
- Timer-sync now logs the exchange to the program log: which timers were received from whom and over how many response lines, what was done with each set (adopted / already in sync / left for you to resolve), and — on the answering side — which timers were sent (the requester-side log had been silently disabled)
- bug reports addressed: stock-20260824-001454, stock-20260824-001714, stock-20260824-092811

## 3.24.1

- Combat: a capped single-target attack spell (e.g. `MaxCasts 1`) no longer fires past its cap against a fast caster — MaxCasts now counts directly off each observed cast-result line (grouping a multi-projectile spell's own damage lines into one cast) instead of RoundDamageTracker's 5s-ish round window, which could bundle more than one real cast into a single tally before it ever closed
- Combat: a confirmed cast now applies to MaxCasts and arms its cap-switch immediately, instead of waiting for the next combat heartbeat — a mob's own hit/miss line could fire that heartbeat before either of a spell's projectile lines arrived, so the confirmed cast sat un-applied until the round after the server had already auto-repeated the capped spell
- Combat: the cap-switch's built-in delay (added to avoid a corpse-cast) shortened from 750ms to 200ms — still enough to catch a trailing kill packet, without eating enough of the round for the server to auto-repeat the capped spell first
- bug reports addressed: paradigm-20260822-003106, paradigm-20260822-063043

## 3.24.0

- New feature: Roomba Mode — an automated gang-house item sorter. Right-click map rooms to label their destination rules, then run it from the new Player Workshop "GH Management" tab: it scans the circuit once, carries misfiled items to their labeled destination in the fewest trips, then scans once more to refresh each room. Built on the same loop engine every saved Loop runs on
- Roomba: one scan lap (the recon-laps picker is gone), a live per-room **Status** column (Scanning / Cleaning / Complete), double-click a room to see its current floor contents, and a **Roomba Log** window with the full move record + an end-of-run summary (rooms sorted, items sorted, and the explicit unmovable list)
- Roomba: the map right-click is now a single **Toggle: Roomba Room** (adds it, or removes it if already marked — no separate "clear"), labeled rooms show a **robot marker** on the map, the rule picker is titled "Set <map/room> <name> as Roomba Room", and the tab (renamed **Roomba**) gains an **Add Room** box to label a room by map/room number; the tab no longer forces the workshop window ultra-wide
- Roomba: a per-character **Search rooms for hidden items** toggle (off by default) — normally it sorts only the visible floor; tick it to also `sea` each room and sort what's hidden
- Roomba: a pickup for an item that's **gone by sort time** (`You don't see X here.`) is dropped from the queue and left in place, instead of being retried every lap forever
- Roomba: a refused **Start** (fewer than 2 labeled rooms, another engine running, no route) now says why on the GH Management tab instead of doing nothing; a finished sweep prints `[Ganghouse roomba complete]` and shows a moved/left/carried summary
- Roomba: a plainly-visible item in a room that also holds hidden loot is no longer re-searched before pickup (visible items are grabbed without a wasted `sea`)
- GH room labels support multiple rules per room (e.g. a "Chain Scale" room admitting both Chainmail and Scalemail), including equip-slot rules (Neck / Wrist / Off-Hand / etc.) for jewelry-style rooms that aren't classified by material or weapon type, and an optional catch-all room for anything matching no explicit rule
- Item name resolution now also exposes WeaponType / ArmourType / Worn subtype, letting a GH room label narrow past the top-level category (e.g. "Weapons > 1H Blunt") or match by equip slot alone
- Roomba Mode never sweeps up a gang-house guard emblem as clutter, and only ever acts on items found on a GH room floor during its own recon — never anything already in your pack
- Fixed Roomba losing the room title in very large wrapped floor lists, repeatedly falling into `rm` recovery, and attributing a newly-entered room's visible items to the room just left
- Roomba sorting tags items found only by recon search as `(hidden)` and re-searches only those sources before pickup; visible items are grabbed immediately with no post-recon search delay
- Roomba sorts in the fewest trips between rooms: it fills the pack toward your carry limit (batching several items bound for the same or nearby rooms) before delivering, picking the nearest source that still fits, then the nearest carried destination
- Roomba tracks every pickup and drop against each item's weight and plans on that ledger without re-reading inventory after each move — it trusts the game's `You took` / `You dropped` lines, only re-checking (`i`) on a `You cannot carry that much!` refusal and then re-planning
- Roomba splits an oversized item stack (a pile heavier than your whole working carry budget, e.g. 140 torches) across multiple trips instead of abandoning it — only a single item too heavy to carry at all is left in place (surfaced as *too heavy to carry*); Left-in-place entries now say why — no matching room, gone by sort time, or too heavy
- Roomba no longer stops after a no-progress lap or a fixed number of sorting laps; queued work stays live until every movable item is delivered (or the user stops the run)
- bug reports addressed: paradigm-20260816-172828, paradigm-20260816-175656, paradigm-20260816-191039, paradigm-20260816-193418, paradigm-20260821-135158

## 3.23.0

- New **Sprint Mode** toolbar toggle (running-figure icon) — a transient "just get me there" movement mode: while on, movement never pauses to rest/heal-wait (configured heal spells still cast), and **Auto-Combat / Get-Items / Search / Get-Cash are forced off** and restored when it ends. It **turns itself off** (restoring those engines) when a go-to walk arrives, a loop begins looping (arriving at the loop start after a walk-to, or wrapping into the next lap), or an auto-lair is about to enter the next lair; manually re-enabling any of those four engines ends it too
- The **EXP** button is no longer on the default toolbar (still available to add via the toolbar editor)
- Combat settings: fixed the **Debuff (single target)**, **Normal attack spell**, and **Alternate attack spell** cast-cap tooltips claiming "casts per room" when the engine has always enforced them per-target (a fresh mob gets its own allowance) — misled players into thinking the cap wasn't being honored when many mobs died in quick succession
- bug reports addressed: paradigm-20260820-164102

## 3.22.35

- Auto-deposit no longer strands the walker at a bank: a bank lobby prints its currency-conversion table behind a blank line in the room display, which room-name recovery read as the end of the block — so the client saw the room as "The currency conversion rates are:", the map stayed on the street outside, and neither the `dep` nor the loop resume fired
- Room-name recovery now reaches back across an in-display blank line for the bright-cyan name, and the line buffer it scans is deeper — it was exactly the length of a bank arrival, so one floor item or a second occupant evicted the name outright

## 3.22.34

- `@inv` now reports the **entire carried pack** — no more `(and N more items)` truncation; a long inventory splits across numbered replies (`carrying (1/2): …`)
- Party **HELD** status now clears everywhere: a member's `.@held on`/`.@held off` broadcast toggles the chip on every client like the other ailments (previously held announced once and never cleared party-wide)
- **Reset States** now clears every party member's ailment chips, not just your own
- **Auto-search** now searches each room you enter **exactly once** — no redundant re-searches, no rooms skipped; it clears cleanly on death and holds for a room you're transiting with queued moves, so the engine feels responsive again instead of "slow"
- Combat: a capped attack spell (e.g. **LBOL** at `MaxCasts 1`) no longer fires a **second time** when a between-round heal/buff interrupts its round — the interrupted round is tallied before the resume re-decides, so the cascade advances to the alternate
- Combat: spell choice now checks a spell's **real mana cost**, not just the reserve floor — an attack/drain spell you can't actually afford is skipped instead of chosen
- Party heal now fires the **instant** a member's HP drops below the threshold, not a full round late
- Coin auto-collect is suppressed in your **stash room** while looping, so a stash run doesn't re-grab what it just deposited
- **Learned spells** no longer lost on upgrade when the profile loads before the game-data set is active — the obtained set is seeded by name and re-resolves once the set loads
- bug reports addressed: paradigm-20260820-153957, paradigm-20260820-122200, paradigm-20260820-153540, paradigm-20260820-130600, paradigm-20260820-090736, paradigm-20260820-090254, paradigm-20260820-080408, paradigm-20260820-063541, paradigm-20260820-082741, paradigm-20260820-122341, paradigm-20260820-055720, paradigm-20260820-055007

## 3.22.22

- Fixed meditate never re-engaging after something (a self-bless, etc.) interrupted it in place — the auto-rest engine's confirm/interrupt tracking only recognized the "resting" position, never "meditating", so the latch got stuck and blocked every further re-send until the next room move

## 3.22.21

- Fixed max HP/mana drifting stale when equipping/removing gear that grants a flat pool bonus (e.g. severed head of Goru-Nezar's +50 mana) — the health engine's rest and "pool is full" checks now track the change immediately instead of waiting on a manual stat-screen check

## 3.22.20

- Item-cast buffs (e.g. `#emerald-tipped crozier`) now free a `Worn`-bucketed off-hand blocker (a charm/skull the game's `i` text doesn't label `Off-Hand`) before wielding a two-handed cast item, and re-equip it after — previously the whole equip/use/restore sequence silently failed every recast
- bug reports addressed: paradigm-20260819-234712

## 3.22.19

- Navigation: the search-box dropdown now **groups results by source** — saved GOTO locations first, then boss-table targets, then rooms — instead of interleaving them by relevance
- Navigation: **door bashing is now rest-aware and uncapped** — a bashable door is bashed until it opens (no fixed attempt cap), pausing to rest to your rest-max whenever HP dips to the rest trigger; the old "Max bash attempts" setting is removed (picking keeps its cap)
- Combat: the **"clear hostiles when sneak broken by see-hidden monster"** toggle now force-clears the room with **Auto-Combat on or off** (previously combat-off only)

## 3.22.16

- Remote: `@exp` now reads `4,500,000 EXP to level, making 1.1m/hr ~4h 10m to level.` — it leads with the **exp still needed to level**, abbreviates the rate (exact under 100k, `853k` in the hundred-thousands, `1.1m`/`30m` in the millions), and keeps the time-to-level
- Time-to-level formatting (the `@exp` reply and the status-bar TNL) now shows **plain minutes under 90m** (`89m`, not `1h 29m`) and **rolls up to days past 25h** (`1d 1h 0m`)

## 3.22.15

- Bug report: new **Room combat assessment** section — the engine's live engageability verdict for every monster in the current room (Magical level, spell-immunity, each weapon's hit-magic, and the **CanAct / StuckOnMana / Unkillable** call with its reason), so a "won't attack this monster" report is self-diagnosing without combat logging being on
- Bug report: new **Spell resolution** section — every configured combat/heal/cure/bless slot resolved to its **Spell number, name, learned flag, ReqLevel, EnergyCost, and mana cost**, so a mis-cast or "spell looks blocked" report shows the bad value at a glance
- Bug report: new **Monster overrides** section — per-monster attack command / attack spell / pre-attack spell (with counts), relationship, priority, and flags you've customized, tagged with the tier each comes from
- Bug report: new **Item overrides** section — per-item loot-automation flags (collect / discard / buy / sell / stash / keep-minimum, etc.) you've customized, tagged with the owning tier

## 3.22.11

- Remote: `@have <item>` now reports the **true carried quantity** — a stack of 25 counts as 25, not 1 (it was counting inventory *entries*, and a stack is one entry) — and the reply reads `yes - Nx 'item'` instead of `yes - Nx matching 'item'`

## 3.22.10

- Combat: fixed the **attack-spell level lookup clobbered by duplicate short cast-codes** — a monster/item-triggered spell sharing a player spell's short command (e.g. `disr`) could silently overwrite its ReqLevel with an unrelated one, making the real spell look blocked by a monster's spell immunity when it would actually land; the player's own learnable spell now wins the lookup over any same-code duplicate
- bug reports addressed: paradigm-20260819-195419

## 3.22.9

- Combat: attack-spell **MaxCasts are now counted once per real combat round** (off the round timer) instead of per damage-line tick — so a spell no longer switches to its alternate before it fires, or blows past its cast cap (the recurring miscount reports)
- Combat: the cap-switch to the alternate attack now fires **exactly once** — the deferred switch is idempotent, so an alternate like magic-missile can't double-fire after the primary caps or after a between-round buff
- Healing: the **major heal now takes precedence over the minor heal below its threshold** (self and party) — minor no longer keeps firing while you fall through the major band; if the major heal is unaffordable it falls back to the configured minor, and both respect the HP triggers + the "heal if above" mana floors
- Navigation: the **pass-through stash now hides your coins in the actual stash room**, not the next one — the stash fires before the loop steps out
- Navigation: **auto-collect is suppressed in a stash room while looping** — a search there no longer re-exposes and re-grabs the pile you just stashed
- bug reports addressed: paradigm-20260819-120938, paradigm-20260819-121003, paradigm-20260819-121247, paradigm-20260819-121516, paradigm-20260819-142147, paradigm-20260819-054200

## 3.22.3

- Navigation: the **Room Info** panel now mirrors the map tooltip — monsters are shown in three labelled groups, **Placed** / **Assigned** / **Lair**, instead of one flat tagged list, with the lair's **Max Regen** line beneath the Lair group

## 3.22.2

- Game Data: an item that sits on a room's floor now shows a **"Placed in"** section on its record — a clickable link to each room that holds it, with **Queue Walking here →**; room-only items (like the bogwood box) previously showed no source at all
- Navigation: the Room Info panel **and the map hover tooltip** now list a room's statically-**placed** floor items, not just ones its `roomitem` command scatters — so an item sitting in a room (like the bogwood box at 14/10415) shows up when you hover / go there
- Navigation: the room tooltip / Room Info panel now split monsters into **Placed** (a boss / NPC fixture), **Assigned** (roams / rarely spawns there), and **Lair** (a consistent lair spawner) instead of one lumped "Also Here" line — a monster can appear under more than one, showing the distinction at a glance; the lair's **Max Regen** now sits directly beneath the Lair line

## 3.22.0

- Navigation: the walker now routes through two special exits it couldn't before — an **item-use teleport** (an item whose use transports you, e.g. `use potion of levitation` to reach the far side) and a **room-command reveal** (a hidden exit opened by typing a room command, e.g. `clear rubble`) — so quest routes gated on them, like the trek to the Necromancer at 9/1431, now plan and walk on their own instead of failing with "No path"
- Navigation: a route blocked **only** because you lack a required action-exit item now fails with a named **"a required item to go obtain (…)"** message that names the item, instead of a bare "No path"; these quest items are never auto-fetched
- Navigation: fixed a latent case where an item-gated command teleport (an emblem / chime that ports you past a locked door) dropped its inventory check — it no longer routes you through as if you held the item
- bug reports addressed: paradigm-20260818-061428

## 3.21.11

- Reconnect: after an unexpected drop, first profile load, or a cleanup relog, the client now **enters the realm even if your logon steps don't cleanly reach the game** — the realm-entry command fires the moment the entry menu appears, so a mis-authored or holdover nav step no longer strands you at the menu (it still won't auto-enter right after a deliberate `@hangup` / hang-up-on-low-HP / when-naked, by design)
- BBS settings: the logon-steps editor now says to add **only log-in steps, never a log-out/quit step** — a MegaMUD-holdover "log off? (Y/N)" step never matches on login and stalls the sequence
- bug reports addressed: paradigm-20260818-142340

## 3.21.10

- Combat: when you hand-attack a **passive neutral** (one the engine normally leaves alone), the auto-combat engine now **takes over and keeps killing it** — hitting a neutral turns it hostile, so the engine treats that instance like an enemy until it dies instead of stopping the moment you engaged it; the walker also holds in the room until it's dead
- bug reports addressed: paradigm-20260818-081214

## 3.21.9

- Navigation: position recovery in same-named mazes now replays your move chain from the room the chain **started** at (not the newest confirmed room), so after fast manual movement outruns the tracker it re-derives where you are instead of aborting the replay and going Lost

## 3.21.8

- Combat: debuff casting reworked — the AoE debuff now casts **once** and "tags" the mobs present, re-firing (up to its per-room cap) only when a **new** mob enters/is summoned rather than every round; and the single-target debuff now correctly takes over whenever the AoE isn't covering the room (Auto-Nuke off, unconfigured, or the room below its minimum-enemy count), fixing a case where a configured AoE debuff with Auto-Nuke off left the single-target debuff never firing
- Recovery: auto-rest no longer gets stuck off after a fight ends in an empty room — a post-combat "wait for the room to re-confirm" hold could sit forever when the room stays empty and you don't move (an empty room never re-announces its contents), leaving you below your HP/mana rest threshold yet never resting; the hold now releases on a short timeout once nothing has re-asserted a hostile
- Combat: a room/AoE attack spell now drops to single-target the same round the room thins below its minimum-enemy count, even when a lone survivor keeps the fight going — previously it kept re-casting the AoE at the last mob (which the server auto-repeats) until a `*Combat Off*` landed or you pressed Enter, because the room roster only re-parsed on the trailing Off
- Navigation: Auto-Search no longer stalls the walker with a per-room settle pause when nothing is set to collect what it reveals — with Auto-Get Items / Auto-Get Cash off and no path-item hunt active, it releases the walker the moment the `sea` goes out instead of idling ~⅓ second in every room, so travelling with Auto-Search on is markedly faster
- Combat: a capped attack spell no longer fires an extra round against a lone monster — the engine's cap-switch to the alternate was landing one round late when a solo fight's first round arrived quickly (under ~4s), so e.g. LBOL set to cast **1** fired twice before switching to MMIS; the per-round tally now counts a solo fight's first round instead of mistaking it for a multi-mob premature tick
- Combat: a hand-cast attack/drain spell that draws "no effect" (e.g. probing an immune elemental with `dtch`) no longer marks the engine's **own** last auto-cast spell immune — a manual probe used to wrongly drop the auto-attack cascade to melee instead of trying the next attack spell
- Combat: a hand-cast enemy debuff (a monster-targeting spell such as `vuln`) no longer arms a phantom self-buff recast timer or shows up as a bogus self-buff in the Buff Watchdog
- Game Data: an item's "bought / sold" list now shows **every** room a shop operates from — a shop that runs from several rooms (e.g. the silverbark canoe's Boat Launch, at both Arlysia City Docks and the Pier) previously surfaced only its first room
- bug reports addressed: paradigm-20260818-055820, paradigm-20260818-055955, paradigm-20260818-080337, paradigm-20260818-060742, paradigm-20260818-052120, paradigm-20260818-050950, paradigm-20260818-092532, paradigm-20260817-205819

## 3.21.0

- Navigation: the walker now **solves nested action-gated exits** — a lever whose alcove is itself behind another action-gated door — by opening each inner door first (walk in, pull, return) before crossing, so routes through multi-level lever vaults (e.g. Paradigm's 6/861 tomb → 6/924) complete on their own; fully generic off game data, no per-area code (Asylum + Pyramid stay the only bespoke solvers)
- Navigation: only a very deep (4+ level) or cyclic nest, or a genuinely unroutable one, still fails — now cleanly at plan time ("route needs an action-gated exit the walker can't auto-solve") instead of the old misleading "not supported on loop circuits" block
- Navigation: the walker and loop engines log their remote-action detour and special-exit dispatch decisions on the debug side, so a blocked or nested walk is diagnosable from the program log
- Navigation: the blue walk-to route line (and its "steps to arrive" ETA) now draws the **full planned path** including go-act-return lever detours, instead of collapsing each out-and-back into a straight line that redrew segment-by-segment as the walker looped out and back
- bug reports addressed: paradigm-20260817-233052, paradigm-20260818-000725

## 3.20.10

- Navigation: the walker no longer plans a route through a hidden, action-gated exit it can't actually open — some game-data exports annotate a fork/lever passage's opener on only one side (e.g. Paradigm 9/1050's West exit), leaving the reciprocal exit with no action data. The router now routes **around** such an un-openable exit (or fails cleanly with "no route") instead of sending a doomed move that the server refuses and stranding the walker
- bug reports addressed: paradigm-20260817-125209

## 3.20.9

- Combat: the mana-regen roll-spell **reroll** now runs through the same between-round priority pass as every other 0-energy cast — it competes by your Settings → Spells priority (a due heal/cure wins) and spends the one-cast-per-round slot, instead of firing straight to the wire and bypassing both
- Spell records now list **Negated by** — the items that cancel a spell while carried (the inverse of the item side's *Negates*), shown in the Game Data Browser Spells record and the Room Info room-spell dialog
- Spell records: the **Summons / Casts / Casted By / Negated by** (plus Learned From, Requires/Avoided carrying) record references are now clickable blue links that open the monster / spell / item record
- Remote commands: an @-word matching no command is now ignored silently — a stray "@because" in gang chat no longer draws an "invalid command" reply; the warn-on-invalid setting now governs only recognized-but-denied commands
- Combat: single-target debuff spells now actually fire — they were wrongly gated by Auto-Nuke (single-target debuff is now gated by **Auto-Combat**, the AoE debuff by **Auto-Nuke**); the debuff-cast path was also brought up to parity with the attack cascade — a corpse-cast guard (won't debuff a just-killed target) and the one-between-round-cast-per-round slot (a pre-attack debuff no longer draws a second cast → "already cast this round")
- Combat: a debuff slot now rejects a mis-configured spell — it must be a 0-energy between-round spell with slot-appropriate targeting (single-target vs AoE); enforced at cast time (program-log warning) and flagged live in Settings → Combat
- Reconnect: richer login-automation diagnostics — the log names each step matched and the prompt the next step awaits, and when the automator stalls (e.g. a carrier-lost relog whose final menu differs from a fresh login) names the exact step + prompt that never arrived, so a capture shows why auto-entry didn't fire
- bug reports addressed: paradigm-20260817-135739

## 3.20.3

- Auto-rest: after poison wears off, the client now goes back to resting when still below the rest-HP floor — a rest sent while poisoned never took (poison blocks it) and left a stale "resting" latch that wrongly suppressed the re-rest, so the character stood there regenerating slowly instead of resting
- Combat: an AoE that wipes a room in one round (several exp lines at once — e.g. a hand-cast fireball) no longer corpse-casts a single-target spell at a "survivor" the kills hadn't cleared yet; the engine now re-parses the room with a carriage return and re-picks from what's actually left
- Spell book: learned spells now survive a game-data set swap — the obtained set is keyed by spell name instead of the set's row numbers, so switching sets (which renumbers rows) no longer blanks every configured spell to "unlearned" until you re-poll `spells` or reload the profile; the Buff Watchdog's learned flags stay correct across a swap
- bug reports addressed: paradigm-20260817-092945, paradigm-20260817-105650, paradigm-20260817-114209

## 3.20.0

- New **Buff Watchdog** window (View menu, after Party): lists every buff you have configured — self-bless slots, HP/MA-regen, when-full, `#item`-cast, and party-bless slots — each with a live timer bar and a marker showing where its recast window opens, so you can see at a glance which buffs are up, which are due, and which aren't up at all
- Combat buffing: the between-round spell coordinator (heals / buffs / debuffs / item buffs) now casts at most ONE per combat round, matching the game's one-between-round-cast-per-round rule — fixes a self-buff (e.g. mageshield) re-casting every round during a fight and spamming "already cast this round"
- Combat buffing: a buff's recast timer is now cleared only by its OWN wear-off line — spells that merely share an "applied" message (the five "you feel protected" shields) can no longer clear each other's timers
- Combat buffing: program logging for the buff manager — timer armed (duration + recast-in), confirmed active, worn off, and dropped when a cast didn't fire — so a log read explains what it's doing and why
- Combat buffing: buff recast timers now measure the buff's REAL remaining seconds (server spell rounds run slightly long, ~3.04s not 3.0s), so a "recast within N seconds" slot fires at N seconds left instead of ~1-2 seconds early
- Buff tracking: a manually-cast buff is now caught — armed by the 4-letter cast code you typed (like an engine cast), so the Buff Watchdog and recast engine track hand-casts
- Buff tracking: Paradigm's `stat` "You feel X! (Ns)" status readout is ignored — it no longer gets mistaken for a fresh cast (which falsely marked buffs active on login and then suppressed the real cast's confirm)
- Buff tracking: any disconnect now freezes the buff timers (display included) and reconnecting resumes them with the same remaining, instead of clearing and recasting from full; switching characters or a gap longer than the buff could last starts fresh with no buffs assumed
- Buff Watchdog: taller, full-width timer bars with a larger label — a light-green outline over a flat darker-green fill (name left-aligned inside, remaining time after it); the fill and recast marker stretch to the bar's real width so the outline bounds exactly the actual bar (no dead space at the ends)
- Party buffs: the party-buff slots are cast only while you're actually in a party — solo, none of them fire (your self-buff slots still do)
- Party buffs: a party-wide buff that supersedes a self-buff (RemovesSpell — e.g. chant removes bless) now suppresses that self-cast while in a party, and the Buff Watchdog shows the self-buff "covered by" the party buff instead of a timer
- Game Data Browser: a message claimed by a spell in the set no longer appears on the Messages tab (you edit it by double-clicking the spell) — no more seeing the same record listed twice; an orphan-linked message whose spell isn't in the set stays listed
- Messages seed: pruned inert MegaMUD carry-over entries the engine never reads — every `monster entry` and `trap disarm` record (monster arrivals are recognized directly off the wire) and the standalone "you are shockshielded" shockshield record (the spell-linked shockshield is kept); further pruning tracked in #349
- bug reports addressed: paradigm-20260816-101702, paradigm-20260816-222917, paradigm-20260816-232454

## 3.19.4

- Navigation: the Warped Asylum teleport-maze solver now stops the per-room position-checking once it lands in a solvable room — the initial landing still relocalizes to confirm the room, but from there the unhindered route to the goal is driven straight through with no `look`-sweep (stock) or `rm` (Paradigm) spam per step

## 3.19.3

- Combat: **room-aware monster identification** — an observed monster name is now resolved against the monsters the current room actually places or summons here (its NPC + lair members + Summoned-By spawns + the monsters those summon) before any global name match, so a homonym pins to the variant in THIS room and per-monster overrides (spell overrides, relationship, Kill-on-sight) land on the right record
- Combat: the program log now traces each room occupant at **Combat** severity — the detection (name → resolved record number), its relationship + Kill-on-sight, and the engage/skip decision — so a log read explains exactly why the engine did (or didn't) attack something
- Combat: a friendly / neutral NPC whose name the classifier couldn't pin to its monster record (e.g. a greet-only "old man" quest-giver) is no longer attacked on sight — such records also resolve to their Monsters-table row by name so their Relationship / Kill-on-sight setting is honoured, and the engagement gate never proactively attacks a monster it can't identify (fixes a regression from the v3.15.0 neutral kill-on-sight work)

## 3.19.0

- Navigation: new **ROOM INFO** rail section — left-click any room on the map to list clickable links to everything attached to it: the room itself (its name links to the room record), each monster (lair / summoned / placed), each floor item, the shop, and the cast-on-enter room spell. A monster or room-spell link opens its full record dialog, the shop opens the room-detail popup (its stock menu), and the room / item links open the record in the Game Data Browser. Left-clicking never forces the panel open — expand it when you like and it shows the last room you clicked
- New room→floor-item index (`roomitem` placements) backing the floor-item links; monster and spell records can now be opened by number from anywhere (shared MonsterRecordDialogService / SpellRecordDialogService)
- Game Data Browser: double-clicking a **Shops** row opens the room-detail popup for the shop's room directly (was: a hop to the Rooms tab); a shop that spans several rooms opens on the first and lists the others as clickable siblings in the popup's title

## 3.18.18

- Quest guides: a single-quoted `'command'` in a step is now a clickable green link — clicking it types that command at the game exactly as if you'd entered it in the terminal (macro/alias expansion included), alongside the existing clickable `(map/room)` walk links
- Quest eligibility: alignment quests no longer show as doable for the wrong alignment — three Evil / Neutral / Good checkboxes at the top of the Quest Status tab (saved per character, off by default) declare which alignment chain(s) you're on, and alignment-gated quests only appear as available when their box is ticked
- Quest eligibility: the Quest editor's "Restrict to classes" control is a checkable class dropdown for the genuinely class-locked quests the crawler can't detect on its own (Magebane, Tarl)
- Quest journal: quests this character can't complete (wrong class/race/alignment, or a class restriction) are now hidden by default — tick "Show in quest journal" in the editor to keep one visible (saved per character); they never appear in the login availability dump regardless

## 3.18.16

- Startup: the three biggest game-data tables (Rooms / Monsters / Items) are now parsed on a background thread as the app launches, ahead of the auto-loaded profile's game-data set switch — trimming a chunk of the cold-start delay before the client can react to combat on reconnect (bigger sets benefit most)
- Game-data import: long textblock memos (those big enough to span more than one database page) no longer lose their first two characters — the Jet multi-page "long value" memo reader used a header 4 bytes too large, so e.g. a class-restricted quest's `class 1` directive imported as `ass 1` and never resolved to the class name (visible in a monster's Greet keyword effects). **Re-import your MDB(s) to correct already-imported data.**
- Game-data import: re-importing over the currently-active set now re-ingests the fresh tables immediately, instead of showing the old data until you switch to another set and back
- bug reports addressed: paradigm-20260816-075942

## 3.18.13

- Monster record: the Greet textblock now surfaces each keyword the block responds to as a chip right on the tab; click a keyword to fly out the effects it triggers — so a monster with dozens of keywords (e.g. The Grey Lord) stays compact instead of blowing the pane out
- Monster record: long attack names (e.g. "claws you with its plague-ridden claws") now wrap in full instead of being clipped in the Mob's Attacks list
- Monster record: the Name / Relationship / Override fields sit closer to their labels (labels right-aligned, columns tightened) and the whole editable panel is packed tighter vertically — less dead space between labels, headers, and boxes

## 3.18.12

- Item-cast buffing no longer double-sends the re-equip: when a buff item (e.g. a warhorn in the off-hand) is used and the swap breaks a rest, auto-equip now stands off the borrowed slot while the item-cast's own restore runs, instead of also firing a redundant `wear` the game rejects
- Caster no longer fires the alternate attack spell at a mob the capping cast just killed: when a max-casts-1 nuke lands its own killing blow, the cascade switch waits a short beat for the kill's death/exp to register, then re-checks the target is still alive — so `mmis` stops corpse-casting at "You don't see X here!"
- Attack spell with a max-casts of 1 no longer swaps to the alternate before it ever fires in a multi-monster room: the other monsters' swings were tripping the round counter early, so the normal spell got skipped ("LBOL → MMIS without firing LBOL"); the count is now anchored to real rounds
- After a self-buff cast mid-combat coincides with a kill in a multi-mob room, the caster re-attacks the surviving mob immediately instead of standing idle a round until it gets swung at
- bug reports addressed: paradigm-20260815-130733, paradigm-20260815-201731, paradigm-20260815-202241, paradigm-20260815-202319

## 3.18.8

- Spell pickers (Combat tab + Spells tab) now strike through and dim spells your character hasn't learned, and outline a slot red when it points at an unlearned spell — a guard against configuring a spell you can't actually cast (the value is still saved; the red outline is just a warning)
- Bless-slot cast-on-use item entries are flagged the same way, but only when you aren't carrying/wearing the item that provides them
- Recognize ParaMud's "You add <spell> to your spellbook!" so the learned-spell guard updates the instant you learn a spell from a teaching item
- Spell Book (F2): double-click a spell to open the record of the item — or trainer NPC — that teaches it
- Spell Book: the Lvl column now shows the level YOUR class can actually learn each spell — a spell gated higher by its trainer (e.g. a Paladin's divine disfavour at 50, not the spell's base 19) reads correctly and stays hidden until you can learn it
- Spell Book: the selected row's Code/Lvl/Mana cells stay readable instead of washing out on the highlight

## 3.18.5

- Caster combat: the per-round attack-spell cascade switch is deferred past the killing blow's server line burst, so the alternate spell (e.g. `lbol`→`mmis`) or weapon fallback no longer fires at the just-killed mob ("You don't see X here!") and the surviving mob engages cleanly
- Caster combat: MaxCasts now counts real rounds, not damage-line ticks — a multi-hit attack spell + the mob's counter-swing no longer trip the cascade a round early (e.g. `hamm` set to 2 swapping after 1 cast)
- bug reports addressed: paradigm-20260815-120544, paradigm-20260815-120934, paradigm-20260815-135756, paradigm-20260815-130957

## 3.18.1

- Combat diagnostics: the caster-side per-round spell re-announce (the cascade/MaxCasts switch, e.g. `lbol`→`mmis`) now logs the switch with its timing relative to the last attack / exp / death — to pin a corpse-cast where the killing blow's damage line fires the re-announce ahead of the death being processed (caster-side only; physical is passive). Reports paradigm-20260815-135756 / -135853 under investigation

## 3.18.0

- New: quest-availability announcements — `[<quest> Quest is Now Available]` prints to the terminal the moment you train past a quest's minimum level (a multi-level jump announces every quest whose gate you crossed), plus a one-time dump of everything you can now start at login. Only lists quests your class/race can do and that you haven't already completed. Toggle **Announce available quests** at the top of the Player Workshop → Quest Status tab (per character, on by default)

## 3.17.4

- Player Workshop → Bosses: new **Last Killed** column (between Timer and Notes) showing when each boss's timer was last set — by a Mark / Now button, a back-dated Mark, or an auto-detected kill
- Bosses tab now opens sorted by the 100% timer (running timers on top), so a fresh open shows what's active instead of a name-ordered list that looks empty

## 3.17.3

- Fixed: after auto-training + allocating CP, the loop/auto-lair could resume but then stand idle indefinitely — when the trainer-menu exit prompt was missed, the CP-form keyboard hold wasn't released, so the resumed engine's first move was silently dropped (the walker drew the route but never stepped). The CP-replay grace-timeout now forces the keyboard release before resuming
- bug reports addressed: paradigm-20260815-072308, paradigm-20260815-072819

## 3.17.2

- Wire Inspector: thorns/ShockShield reflect lines ("The armour spikes stab <monster> for N damage!") are now labelled **Reflect** instead of "Monster Hit (other)" — recognized generically by colour (a reflect is white, a real incoming hit is red) so it works for any item wording (armour spikes, collar spikes, …)

## 3.17.1

- Fixed: in a room with more than one monster, the engine no longer pauses and fires an attack at the just-killed monster ("Your command had no effect.") before switching to the survivor — the exp-inferred kill now drops the dead mob from the room roster immediately, so the next attack targets a living monster
- bug reports addressed: paradigm-20260815-081045, paradigm-20260815-081201

## 3.17.0

- Monster flavor adjectives (large / nasty / huge / …) are now one **editable per-set vocabulary** instead of per-monster data — new **Flavor Prefixes** section in the Game Data Browser lets a custom realm add or remove the words it uses; the room classifier strips a leading word in that list to resolve "large giant rat" → "giant rat"
- Per-monster `FlavorPrefixes` retired — removed from every monster record + the Monster editor's Flavor Prefixes box; the shared vocabulary fully replaces it (`MonsterMessageRecord` is now just name + link)
- The unknown-entity "add as flavor prefix" action and the missing-flavor log-row double-click now add the word to the active set's vocabulary (both were previously stubs / opened the record)

## 3.16.0

- Per-monster combat message data retired — hit / miss / dodge / armor-block are recognized generically from line colour + wording, and a death from the experience line, so the Monster editor no longer has a Combat Messages section and no one has to hand-enter a monster's messages (crucial for custom games with tens of thousands of monsters)
- Monster deaths are now recognized purely from `You gain N experience.` + `*Combat Off*` (our own targeting names the mob); the per-monster death-line matcher was removed
- `MonsterMessageRecord` shrank to name + flavor-prefix data (the 8 unused hit/miss/dodge/block fields and the death-line field are gone)

## 3.15.2

- Combat engine no longer casts the round's alternate attack spell at a just-killed monster — a kill is now recognized on the `You gain N experience.` line (which arrives before the kill's `*Combat Off*`) instead of waiting for the `*Combat Off*`, so `lbol`→`mmis` no longer fires `mmis` at the corpse ("You don't see X here!"). Generic — works for any monster, no per-monster death message needed
- Room monster names resolve their flavor adjectives (large / nasty / huge / …) from one shared vocabulary, so "large giant rat" is recognized even when the giant-rat record doesn't list "large" — a custom game needs no per-monster prefix data for the standard adjectives (canonical names like "huge basilisk" still match themselves)
- bug reports addressed: paradigm-20260814-230258

## 3.15.0

- Combat engine now recognizes monster hits / misses / dodges / armor-blocks **generically from line colour + wording** (no per-monster data), for both you and party members — surfaced live in the Wire Inspector's new **Classified** view
- Wire Inspector gains **Raw / Stripped / Classified** toggle checkboxes (Raw + Classified on by default); the Classified pane tags each combat line with how the engine read it (e.g. `[Combat: Monster Miss (you)]`) and marks recognized monster deaths with `[Monster Death: <name>]` (an unrecognized death shows as inferred-from-exp)
- Bug reports attach the last 750 lines of the Raw / Classified wire when those panes are on — on by default, so combat-recognition issues arrive with the exact wire without extra steps
- Neutral monsters get a **Kill on sight** checkbox (Monster edit dialog): engage a chosen neutral while leaving other passive neutrals safe to rest among — the engine rests/meditates between kills (only when below the rest trigger) instead of being forced to clear the room
- Rest is no longer sent mid-fight when the idle-stall watchdog optimistically clears combat — it waits for a room re-display to re-confirm the room is empty first
- bug reports addressed: paradigm-20260814-225055

## 3.14.5

- Auto-engine **base modes** (Settings → General) now actually take effect on **profile load** — the live toolbar settles to your base-mode checkboxes each time you load a character, instead of coming up in whatever transient state the last session ended in
- Legacy characters (from before the base/live split) adopt their current live modes as their base on first load, so nothing changes for them until they edit the checkboxes
- bug reports addressed: paradigm-20260814-173438

## 3.14.4

- Auto-All (kill switch) OFF now freezes **every** movement engine — a walk / loop / auto-lair, or a right-click Queue-walk-to, plans but holds until Auto-All is restored (previously a queued walk-to would run with Auto-All off)
- Manually hand-casting a combat spell whose cast-code is shared with other spells (e.g. `vamp` — vampiric touch plus monster vampiric-* variants) is now correctly recognized as your attack for the round, so the engine no longer re-announces its own attack spell over it
- Drain spell now has hysteresis: once it engages a target it keeps draining until HP recovers a margin above the trigger, instead of flip-flopping drain↔normal every round when a heal lands you right at the trigger
- Combat-diagnostics log now traces the drain gate (HP vs trigger/release, target eligibility, mana) each dispatch, for troubleshooting
- Combat tab: the drain trigger label now reads "Heal when ≤ HP"
- Gear-set apply no longer thrashes on paired finger/wrist slots — a set that swaps one ring/bracelet of a pair now frees the odd worn one first so the new one lands on the empty slot instead of trading places forever (a safety guard also halts a set that keeps re-applying)
- bug reports addressed: paradigm-20260814-165045, paradigm-20260814-210019, paradigm-20260814-210613, paradigm-20260814-215046

## 3.14.0

- Conversation window now captures **actions / emotes** (the socials from your board's `action list` — hug / wave / smile / tickle / …): the ones you perform, the ones aimed at you, and the ones you witness in the room
- They show under the **say** chip (room-local, like say) with the message text in **green** — the board's own colour for them
- Detected by colour + shape (own "You <verb>…"; others' only from a **player actually in your room**), so the also-green obvious-exits line and room enter/exit + party-follow movement are never mistaken for an emote
- Combat tab: separators now bracket the Drain spell settings (above and below), setting the group off from the alternate attack spell and the Display section

## 3.13.0

- New Combat-tab **Drain spell** slot: a mage life-steal spell (e.g. vamp / dtch / nebo) that casts in place of the round's attack once HP drops to its trigger %, healing you off the damage, then reverts to the normal pick when HP recovers or mana falls below its floor — an emergency heal that also attacks (per-target Max casts + Min mana, like the other single-target slots)
- Drains only fire on **living, non-undead** targets (a life-drain can't affect NonLiving / Undead); against an ineligible mob the engine falls back to the normal attack cascade, with the game's "no effect" reply as a backstop
- **"Drains override AOE"** toggle: by default the drain yields to the room AoE (multi-attack) when there are enough enemies to be rooming; check it to let the drain pre-empt the AoE too

## 3.12.5

- Startup splash: settled mud now paints as flat background fills instead of per-cell block glyphs, so the whole-lens mud floods (cover / slide / rain / geyser burial) stop throttling the frame rate — the heaviest scenes render far cheaper
- Seagulls scene: the perch wires are drawn as a background strip rather than a full-width row of `━` glyphs, cutting the bulk of that scene's per-frame glyph cost
- New splash scene: a detailed chocobo sprints across a scrolling grassy plain, faceplants into a mud puddle, and gets left behind as the view wipes off
- Mud-geyser scene: the jet now erupts from the top of the mound (narrow at the peak, fanning wider as it climbs) instead of looking rooted at the ground floor
- Goblin-sink scene: the pool now wipes away from the edges inward, closing over where he sank, instead of clearing from the centre out
- Mud-pie scene: the throwing arm now stays in frame and is covered by the growing pie/splat instead of blinking out the instant it releases

## 3.12.0

- Typing a movement command yourself (a direction, or a `go path`-style text exit) while a walk / loop / auto-lair is running now **pauses navigation** — a user pause you resume with Start, so the automation never fights a hand-driven step (`l <dir>` peeks don't count)
- Hand-typing an attack mid-fight — a **combat spell** (any energy-costing attack, vs a 0-energy heal/buff) or a **physical attack** (`a`/`aa`/`bash`/`smash`/`bs`/…) — now counts as a **user override**: the engine holds its own auto-attack for that round instead of re-sending it over yours, and resumes on the next round. A hand-cast heal/buff still lets it resume attacking right away
- Map right-click **Favorites** flyout now lists favourited loops (green, start on click) and auto-lairs (amber), matching the terminal menu — a favourited loop was only showing in the terminal one before
- Fixed a wedge where combat force-clearing via the idle-stall watchdog (a mob wandered off mid-fight with cash/loot on the ground) left the deferred pickup stranded on the Acquisition gate — the walker sat "looting" forever; the force-clear now flushes the deferred cash/item collect
- bug reports addressed: paradigm-20260814-131551, paradigm-20260814-135601, paradigm-20260814-135715

## 3.11.9

- Chest Offload: per-shop **Sell** button relabelled **Sell All**; each item row gets its own **Sell** button (sells the picked quantity) and its **Drop** now drops the *leftover* you're not selling (held − picked)
- Chest Offload: the list now reconciles against the game's own `You sold …` / `You dropped …` confirmations — a row shrinks (and clears at zero) only when the sale/drop actually lands, so a refused sale or blocked drop leaves your per-item pickings and ⇄ shop moves untouched
- Chest Offload: program-log trail through the whole flow (open, coin attribution, sell/drop sent, sold/dropped reconciled) for future diagnosis
- New **Simulate Chest button** toggle in the Program Log window (off by default, session-only) reveals a test button that seeds random containers to exercise the window without real chests

## 3.11.6

- Navigation: moving and then peeking (`l <dir>`) in quick succession no longer loses your spot — the look's preview no longer eats the move's confirming room display, so the tracker stays synced instead of drifting into Suspect
- bug reports addressed: paradigm-20260813-201720

## 3.11.5

- Combat: an attack spell set to **Max casts = 1** now fires exactly once per target before cascading to the next slot — the switch is announced on the round the cap is reached instead of one round late, so the server no longer auto-repeats the capped spell one extra time (VAMP was firing twice)
- Monsters game-data table: every stat threshold filter is now **at least (≥)** — filter for HP ≥ N, AC ≥ N, Damage ≥ N, and so on, so stacking Exp ≥ with HP ≥ narrows the results instead of appearing to do nothing
- bug reports addressed: paradigm-20260814-061340, paradigm-20260814-103219

## 3.11.3

- Help Topics readability: the recurring field labels (**Default:**, **What it does:**, **Important notes:**, …) now render in an accent colour so the field name is scannable at a glance, and the "⚠️ not currently functional" notes render in a tinted callout box instead of blending into the prose
- Split the longest guide paragraphs into shorter blocks at natural boundaries (Chest Offload, the Monsters filter sidebar, navigation obstacles, remote-command permissions, the combat spell cascade, and others) — no content changed, purely for scannability
- Thanks to @AzMarathon for the contribution

## 3.11.2

- Exp/Hr estimator now walks the loop's real room order over a simulated hour with a per-mob respawn clock keyed to each kill, instead of assuming every lair fires once per lap. So a **line (out-and-back) loop** — where you re-cross just-cleared lairs on the return, wasting combat ticks in empty rooms — is estimated correctly lower, matching real yields; a saturated ring still reports its full rate. Fixes loops (e.g. dense diamond-mine lines) reading ~15% high
- The 720-kills/hr tick cap is now treated as a ceiling a loop only reaches if its geometry keeps a mob engaged every tick, not a figure most loops hit
- Clarified the estimator's **Seconds per room** input: it's your effective per-room pace *while looping and fighting* (move + round-trip + attack + tick ≈ 1.2–1.4s even at 1.0 movespeed), not your raw walk speed — setting it to raw movespeed made tight backtracking loops read high
- bug reports addressed: paradigm-20260814-012556

## 3.11.1

- Transaction history: each row has a **Keep** checkbox, and **Clear history** now leaves the checked entries behind (in memory and on disk) — so you can prune a full ledger without losing the rows that matter

## 3.11.0

- Blocked walk-to messages now name the obstacle: which room the door is in, the direction, and what it takes to pass (the key and/or the picklocks/strength) — e.g. "a locked door south from 10/218 (Frozen Cavern) — needs the glass key, or 61 picklocks/strength" — instead of a bare "a locked door you can't open". Requirements are per-direction, so a door's far side (which may differ) is never confused for the way you're heading
- Blocked walk-to reasons are now written to the program log (Info), not just the top-bar chip
- New **"run to the blocked room anyway"** option: when the only route to a destination is fully blocked but you can still reach the obstacle, the route picker offers to walk as far as possible and stop at the block so you can clear it by hand
- Room tooltips show **"any"** for doors anyone can bash or pick (a bare door, or "[any picklocks/strength]"), instead of showing nothing

## 3.10.3

- Bosses tab: sorting by **Boss** or **Respawn** now uses the same active/idle grouping the timer columns do — cleanup spawns first, then bosses with a running timer, then idle ones — ordered by name / respawn length within each group
- Bosses tab: the early-window columns are relabelled **-5% / -10% / -20%** (how far before 100% the boss can spawn), matching how they're described
- Bosses tab: widened the **100%** column so the `(NN%)` progress no longer clips

## 3.10.0

- New **Chest Offload** window (Player Workshop → Bosses → **Chest Offload…**): open the boss chests you're carrying, then vendor the loot shop-by-shop
- On open it snapshots your carried inventory and lists the containers you hold; opening one shows every new item, grouped into the fewest shops with a charm picker
- **Coin gained** is measured per open (coins before vs after that chest, so selling loot never inflates it) and listed by denomination, most-valuable first (runic/plat/gold/silver/copper)
- Per item: an adjustable sell quantity, its sell value, and a **Drop** button; per shop: a running total, a clickable header (with the shop's map/room and the steps to walk there from where you are) that queues a walk there, a **Sell** and a **Drop All** button (sell/drop fire realm-batched commands)
- Per item, a **⇄** button opens a popup to move that item to another shop that buys it — each alternate lists its name, map/room, and current walking distance (nearest first), with **Change** / **Cancel** — for when the assigned shop is an expensive trip
- A **Total to sell** figure sums everything selected across all shops at the current charm
- Shops are ordered into a short nearest-first trip using the real walker routing (avoid rooms, usable teleport gates, item/hazard/boat gates)

## 3.9.16

- Monster table **Biggest Lair** / **Avg Lair Size** now read each spawn room's lair `(Max N)` cap — matching the record's "Spawns In" list — instead of the Lairs table's group-level `Mobs` count, which overstated the biggest lair
- Monster table **Acc** column is blank for spell-only monsters (no physical attack) instead of showing a spell id
- Renamed the **Monster Matchup** calculator to **Hit Calculator**
- Hit Calculator: a **"hits me %"** picker + **"Show me the Monsters"** button opens the Monsters game-data tab filtered to monsters accurate enough to hit you at least that often, given your AC + dodge (the monster table's Acc filter is now "at least")

## 3.9.12

- Navigation GOTO right-click menu: the destructive "Remove from favourites" is now labelled "Delete this Go To", and a new "Add to / Remove from favourites" toggle stars a Go To for the terminal Favorites flyout without deleting it
- Filtering the GOTO or loop lists by "favourite" / "favorite" (or any 3+ character part of the word) now also surfaces your favourited Go Tos and loops

## 3.9.10

- Monsters game-data table: expanded column set for browsing/filtering monster stats — Rgn, Exp (actual earned = base × multiplier), HP, AC/DR, Dodge, MR, Acc (Maj/Mx), Damage, Exp/(Dmg+HP), Lair Exp, # Lairs, Avg Lair Size, Biggest Lair, Mag, Undead
- Dodge and Mag (hitmag level) decoded from monster ability data; Exp/(Dmg+HP) is an exp-per-effort efficiency score
- New filter sidebar, resizable via a drag handle: one threshold per stat (HP ≤, Exp ≥, AC ≤, DR ≤, Dodge ≤, MR ≤, Acc ≤, Damage ≤, Mag ≤, Lair Exp ≥, # Lairs ≥, Rgn ≤), an Undead-only checkbox, and an Alignment dropdown — thousands-grouped values, all stacking with the text filter
- Filters apply on an explicit **Apply filter** button (with **Clear filters** beside it); a ticker's outline shows amber while edited/pending and green once applied

## 3.9.9

- Monster table (Game Data → Monsters): four new columns — **Lair Exp** (per-monster `AvgLairExp`), **# Lairs** (total lair rooms the monster spawns in, summed across its lair groups), **Mobs/Lair** (mob-count range across those groups), and **Script** (`ScriptValue`) — all previously-ignored MDB data

## 3.9.8

- Monster record (Game Data → Monsters): each "Spawns In" room now shows that room's lair size — e.g. `1/2122 (lair: 2)`

## 3.9.7

- Player Workshop → Character Info: equipped, carried, and key-ring items are now clickable links to their Game Data item record — a stacked item's count prefix ("3 piece of amber") is stripped for the lookup; a name the dump truncated stays plain text
- Room-detail popup: the "Also here" monsters now show their game-data record number — e.g. `chest(#69)`

## 3.9.5

- Item record (Game Data → Items): a **Charm** picker (default 50) re-prices the bought/sold buy/sell figures live, so you can compare charm levels (e.g. a higher-charm party member selling) — the "@Ncha" prefix is gone since charm now lives in the picker
- Item record: each bought/sold shop gains a **Queue Walking here →** link that arms a walk to that shop (like typing it in the nav search box); **Dropped by** monsters are now clickable links to their records
- Room-detail popup for a shop gains the same live Charm picker (replaces the static "prices at 50 charm")

## 3.9.2

- Game Data → Monsters → Override Attack: reopening the dialog now shows the cast-code you typed (e.g. "agon") instead of the internal Spell.Number it resolved to
- Override Attack now activates from the spell (number or cast-code) alone — Max is an optional per-room cast cap (blank = unlimited), no longer required to arm the override, which previously left it silently falling back to the global attack spell
- bug reports addressed: paradigm-20260813-131658, paradigm-20260813-132647

## 3.9.0

- Navigation now routes out of sealed rooms via an NPC ask-transport exit — a room whose only egress is asking a resident NPC to port you elsewhere (the Floating Citadel's Grey Lord → Town Square) is no longer a dead-end; the walker sends the `ask <npc> <keyword>` itself. Only ungated transports are used
- Turning auto-combat off mid-fight now resumes movement immediately instead of stalling until a manual room redisplay (a deferred-cash/get-items/search hold was left stranded)
- "Do not rest in this room" no longer suppresses resting for the rest of the loop — the rest gate re-arms when the loop steps out of the flagged room
- Manually casting a spell mid-combat can no longer make the attack spell burst — the resume is rate-limited to once per round for hand-typed casts (engine survival casts are unaffected)
- Navigation room tooltip now lists each monster with its game-data record number (e.g. `Dark Goblin Archer(#48)`)
- Map exit stubs now flag a command-required exit — a `go path`-style named exit — in the magenta "Action required" colour, alongside levers and ask-doors
- Terminal right-click menu adds a "Recent destinations" flyout (the last 10 GOTO targets, click to walk there)
- Navigation map room right-click menu adds Favorites and Recent-destinations walk-to sub-lists at the top, styled to match the terminal flyout (numbered, goto-blue)
- Nav room right-click "Add to favorites" renamed "Save as Go To" (it saves the room to your Go To list)
- Shift+right-click a map room whose only jump is unambiguous (up-only, down-only, or a single teleport) follows it immediately instead of opening the menu
- Spell Book now updates from `sp` as well as the full `spells` — the padding-aligned spell-list column header is matched regardless of its column spacing (a realm whose header was padded differently previously aborted the parse and left the book stale)
- A spell-list parse miss can no longer wipe the Spell Book, and the parse now logs its header + obtained count so a future "spellbook didn't update" report is diagnosable from the log
- bug reports addressed: paradigm-20260813-122226, paradigm-20260813-121114, paradigm-20260813-131020, paradigm-20260813-141450

## 3.8.51

- Auto-train now returns to the loop after training instead of stalling with the route drawn and nothing on the wire (the trainer-menu keyboard hold was still up when the resume step fired, so the move got dropped)
- Engine send-gate now re-drives a walk step that was dropped while the gate was held, as a general backstop against the same class of stall
- Loops/Auto-Lairs tree: expanding a folder now scrolls it into view instead of opening off-screen below the fold
- Selecting a room via the nav search box or loading a Go-to destination no longer slows a running loop (the per-step route preview was recomputing every step during loops/auto-lair)
- Terminal now accepts paste (Ctrl+V / Shift+Insert); multi-line pastes send as sequential commands
- Monster Matchup: changing the selected attack no longer resizes the Character Workshop window
- Status-bar TNL now uses the same banked-aware estimate as Session Stats' "time to next level", so the two no longer de-sync
- Combat diagnostics now log the cast-interrupt resume path (cast armed → *Combat Off* in the resume window → weapon/spell resume fired or why not), to expose mid-fight re-engage stalls
- bug reports addressed: paradigm-20260813-063517, paradigm-20260813-090629, paradigm-20260813-100939, paradigm-20260813-102748, paradigm-20260813-125617

## 3.8.43

- Game Data → Monsters → Override Attack: typing a spell's cast-code (e.g. "turn") now auto-resolves to its Number and lands on the mana-gated, cascading spell rung — same as typing the number directly, instead of silently becoming an ungated raw command
- Combat no longer stalls at 0 mana: a mana-costing action (a spell cascade, or a forced attack-command that's really a spell cast-code) stands down for the physical weapon at 0 mana — the server silently no-ops such casts, so re-sending them just left the player getting hit until a regen tick. A free command verb (bash/kick) still fires, and backstab is preserved; resumes automatically once mana recovers
- Fixed a self-sustaining cast-spam loop where a between-round-cast resume kept re-triggering off its own resulting *Combat Off*, firing dozens of casts from one interrupt — now fires at most once per interrupt
- bug reports addressed: paradigm-20260813-064159, paradigm-20260813-070249, paradigm-20260813-081016

## 3.8.40

- Monster HP lookup now reads the record placed/summoned in your current room, so a display name shared across zones (an orc lieutenant in the barracks vs the slums) shows the right monster's HP instead of the first same-named game-data match
- Per-monster spell overrides now match that same room-aware record, so an override set on one zone's monster (a graveyard zombie) no longer bleeds onto a same-named monster elsewhere (a tunnels zombie)

## 3.8.39

- Filter/search boxes across the app now show a ✕ clear button on the right while they hold text (click to clear)
- Navigation rail right-click: loops and Auto-Lair setups now offer Edit… and Add/Remove from favourites, matching the goto menu (favourited loops/lairs join the terminal Favorites flyout)
- Character Info attack table: new Swings column showing swings/round per attack type (Attack, Bash, Smash, Backstab, Punch/Kick/Jumpkick), computed from your stats + weapon via the same energy-budget model the Calculators tab uses
- Item Finder: new Negates column listing the spells an item cancels while worn, plus a Negates dropdown in the stat filters (populated with every spell any item negates; `(none)` = off) to narrow to items that negate a chosen spell
- Item record: flag-style properties (LoyalItem, Del@Maint, QuestItem, NotSellable, …) now read "Yes" instead of a misleading "0", and the never-drop (Not Droppable) / delete-on-death columns are now surfaced
- Status bar: connection indicator is now just the coloured dot (green/yellow/red), with the state text moved to its hover tooltip — freeing room on the bar
- Status bar: the exp/hr slot now appends "- TNL: <time>" (estimated time to next level at the current rate)
- Monster look: the HP estimate slot is relabelled "TGT HP:" and also prints a yellow "[<name> remaining Hitpoints: <est>]" line to the terminal; a new Settings → Other "Show monster HP lookup" checkbox (default on) gates both
- Auto-get MaxToGet cap no longer overshoots: a stacked pack count ("50 orc-head") is now read at its true quantity after an inventory refresh, so collection stops at the limit instead of topping up past it
- bug reports addressed: paradigm-20260812-235342

## 3.8.30

- Transaction history: the stash tint now fills the whole entry edge-to-edge (consecutive stashes read as one gold band, no gaps), and the timestamp / type / room-location text is brighter for readability
- After the last monster in a room dies, the room re-displays once instead of twice — the item and cash collect engines now share one post-kill re-render
- Fixed a doubled attack command after the first kill in a room: a matched death line no longer lets the same kill's exp/*Combat Off* re-drop and re-attack the freshly-picked next target
- Navigation goto flyout: "Clear destination" now closes the flyout, like picking a recent destination already does
- bug reports addressed: paradigm-20260812-215306, paradigm-20260812-215511

## 3.8.26

- Transaction history: stash entries are tinted faint gold (the map's stash-marker colour) to stand out from bank deposits
- Double-clicking a transaction opens the Navigation map centred on the room where that deposit/stash happened

## 3.8.24

- On Paradigm, the loot engines now batch multiple copies into one counted action (`get 5 piece of amber`, `hide 35 orc-head`, `drop/sell/buy N <item>`) instead of one command per copy; Stock still sends one at a time. Reply parsing handles the count-prefixed confirmations both ways
- Stashing items now lowers the encumbrance estimate immediately (a `hide` leaves the pack like a `drop`) — including Paradigm's counted batch form (`You hid 35 orc-head.`) — so cash/item collection no longer skips a pickup thinking you're still Heavy right after a stash when you actually have room
- Auto-get no longer re-sends `get` for the same floor items when a room re-renders (Cash re-grabbing ground coin, the post-kill re-look, the combat-clear redisplay) — four ground orc-heads no longer become eight-plus gets; dedup keys on the `You took <item>` pickup confirmation, so a genuinely fresh drop still collects
- Looting resumes movement the instant pickups are confirmed (`You took <item>` / `You picked up <coin>`) instead of waiting out a fixed timer — the settle window is now only a fallback for a get that never confirms
- bug reports addressed: paradigm-20260812-182429, paradigm-20260812-201631

## 3.8.20

- Help window: a failed/missing guide asset now logs a warning instead of silently opening an empty compendium, so a "Help is empty" report has a program-log trail
- Fixed a stale comment on the Help menu's composition describing the "Help topics…" item as a disabled placeholder — it's a live command

## 3.8.19

- Combat attack spells no longer double-fire the normal + alternate: `MaxCasts` is now counted per *fired* round instead of at announce, so a `MaxCasts=1` normal spell actually takes its round before the cascade can hand to the alternate — fixing "normal fires then immediately the alternate," the alternate cast at a target the normal just killed ("You don't see X here!"), and a fresh mob opening on the alternate. A kill now fully drops the target and resets the cascade so the next mob reconsiders the normal spell first
- Stashing currency now names coins by their full two-word noun (`hide 50 gold crown`) like get/drop already do, instead of the bare denomination that MajorMUD binds to a same-named item
- bug reports addressed: paradigm-20260812-200128

## 3.8.17

- `@path` remote command now names the last loop or auto-lair the player ran when they're stopped/idle (instead of just "not moving") — so if a party member dies and halts, you can see which circuit they were on and help them resume without guessing
- New `@death` remote command reports unrecovered deaths from the recovery log — bare `@death` gives the most recent one (when, status, room, lives left), `@death all` lists them all — so you can help a dead party member recover; gated by a new "Query deaths" permission per player in Game Data → Players

## 3.8.15

- Map legend is now draggable — position it anywhere on the map; the spot is remembered install-wide, and its backdrop is more opaque so it stays readable over map features. Toggling it off and back on re-clamps it into the currently-visible map, so a position left off-screen by a shrunk window snaps back

## 3.8.14

- Backscroll window: added a right-click **Copy** / **Select all** menu, and fixed both Ctrl+C and copy to reliably put the selection on the clipboard as plain text — the transcript now handles Ctrl+C itself (and is focused on open) and the write stays on the UI thread, instead of silently failing and leaving a stale image, or not coming across

## 3.8.13

- Help window: clearing the search box after picking a filtered subsection now keeps that topic selected and visible in the tree (the branch re-opens to it) instead of collapsing and burying the selection

## 3.8.12

- Toggling an avoid room that isn't on your running loop's path no longer disturbs the loop — it keeps circling instead of restarting into a stalled approach (avoiding an unrelated room used to Stop+Start the loop, reset session stats, and re-broadcast @reset every toggle); a loop whose path an avoid does block re-plans around it while keeping the same session
- A GOTO/walk-here whose only route is walled off by your own avoid now says "only route is blocked by user set avoid in room (map/room)" instead of a bare "no path"; auto-deposit and auto-train log the blocking avoid room and skip cleanly instead of stalling
- Route planning treats a key-only locked door as impassable without its key — the router no longer assumes a strength bash can open a door that only opens with a key, and surfaces the key requirement in the route picker
- Reconnecting after an involuntary server drop (carrier lost / no response) auto-enters the game again: a stale suppress-entry flag left by an earlier deliberate hangup no longer leaks across the drop and strand you at the main menu
- Auto-bless (self and party) is now controlled by the Auto-Bless toggle and nothing else — decoupled from both Auto-Combat and Auto-Rest/Heal, so turning either off no longer stops blessing (fixes a stuck InCombat that silenced it, and the survival loop no longer bails on the Auto-Rest/Heal master)
- Bless "while resting" now means a *triggered* recovery rest (HP/MA fell below rest-if-below) — idle/standing resting always buffs; and both the "while resting" and "during combat" checkboxes are now opt-in overrides, off by default (self and party alike)
- Startup splash redraws only the cells that change each frame (header/background drawn once), trimming per-frame render work
- Help compendium filled out: a comprehensive Remote @-command reference (every command, its arguments, the permission model), plus the Party window, Action menu, Program Log, status-bar readouts, and the loop exp/hr estimator now documented; Program Log Debug/Combat tooltips corrected to "on by default"
- bug reports addressed: paradigm-20260812-111920, paradigm-20260812-074651, paradigm-20260812-150324, paradigm-20260812-160212, paradigm-20260812-160829

## 3.8.4

- Combat now fires a configured area/single-target debuff BEFORE the attack on engage (it used to land a round late): the debuff goes out first, then the attack re-announces on its *Combat Off* — while still deferring to a higher-priority survival cast per the Spells + Ailments spell-type priority
- Door-open no longer hangs the walker when a bash/pick/open draws no recognised response (e.g. in the prompt churn right after a training detour): a per-command watchdog treats the silence as a miss — retrying to the attempt cap, then failing over — so the walker replans instead of stalling
- bug reports addressed: paradigm-20260812-052003, paradigm-20260812-050055

## 3.8.2

- Fixed the combat engine spamming its attack spell (e.g. `hamm`) many times a second until MaxCastsPerRoom capped it: its own announce was mistaken for a hand-typed cast, arming an immediate re-attack on the *Combat Off* the announce itself always causes — a self-sustaining recast loop. Engine-issued casts now ride a raw send that skips that observer.
- bug reports addressed: paradigm-20260812-084956, paradigm-20260812-085251

## 3.8.1

- Filled in the Help compendium: added Getting Started, The Interface, Combat, Navigation & Looping, Party Play, Healing & Spells, Cash & Items, Player Workshop, Automation, Game Data, Conversation, Tools & Diagnostics, and Troubleshooting sections alongside the Settings Menu reference — concise explanations of how the client and its features actually work
- The interactive windows are written as step-by-step how-to's — the Navigation window, Player Workshop, the macro/alias/trigger editors, the Game Data Browser, the Conversation window, the Spell Book, and the Backscroll / Session Stats / Wire Inspector tools: how to open each, its menus and buttons, and the workflow to drive it

## 3.8.0

- New Help window (Help → Help topics): a searchable, tree-organized help browser — table of contents on the left, rendered help on the right — that ships with a full "Settings Menu" reference explaining what every setting does, how it works, and when to change it (the first of a growing compendium)
- The search box filters the table of contents live by both topic title and body text; the content pane renders headings, bold/italic, inline code, bullet lists, and tables

## 3.7.3

- Fixed saving Settings → General resetting the "Disable hangups" toolbar toggle back off: that tab rebuilds the General settings from scratch on Save and wasn't carrying that flag, so saving it (even to change an unrelated setting) wiped the toggle — now preserved

## 3.7.2

- Fixed a lost carrier taking up to ~13 minutes to be noticed when it dropped mid-combat: the TCP keepalive meant to catch it resets on every send, so a client actively firing commands into a vanished server fell back to the kernel's retransmit timeout — a TCP_USER_TIMEOUT now caps dead-connection detection (to the no-response window, or ~60s when unset) so the auto-reconnect fires promptly
- The per-BBS "No-response (s)" default is now 20s (was disabled), so a fresh setup catches a dropped carrier in ~50s out of the box instead of relying on the OS default
- bug reports addressed: paradigm-20260811-210821

## 3.7.0

- Auto-engine toolbar toggles now snap back to your per-character base modes at the first start of a loop or auto-lair, and on profile load — so you can flip engines off to travel to a circuit (e.g. combat off to sprint 500 rooms to a loop) and settle into it with your defaults restored, badges and all
- Settings → General's engine checkboxes (renamed "Auto-Engines base modes") now define those base defaults, decoupled from the live toolbar: flipping a toolbar toggle no longer changes them, and they set the engine positions on profile load
- The snap-to-base fires once per run, not on later laps of the same loop; Auto-Train is excluded (it's not a toolbar engine)

## 3.6.2

- Captured transcripts — bug reports, death logs, and the Backscroll window — now stamp every line with the instant it was actually written, both the still-on-screen rows and the scrolled-off history, so the whole transcript stays in chronological order and lines up against the program log by the clock
- Previously the on-screen lines came through blank (reports) or all shared one window-open time (Backscroll), and scrolled-off lines were stamped when they left the screen rather than when they arrived — which ran the timestamps out of order at the boundary

## 3.6.1

- Fixed a mid-fight self-buff (e.g. armr / mshi) wasting a whole combat round: after the buff dropped *Combat Off*, the spell re-attack was held back by the 500ms recast burst-guard and slid to the next tick, so the monster got a free swing before the character resumed attacking; the interrupt-resume now re-attacks immediately
- bug reports addressed: paradigm-20260811-203111

## 3.6.0

- Navigation line colours and thickness are now customizable in Settings → General — the go-to, loop, preview, loop-builder, and Auto-Lair route lines each get a colour picker and a thickness stepper (per-line Reset, plus a "Restore Defaults" for all of them); the current look is the default, saves install-wide, and the map repaints live on Apply

## 3.5.23

- Fixed the alternating action orders (Alternate Spell/Physical, Alternate Physical/Spell, and Custom round cycle) flipping their attack/spell phase mid-round instead of once per real round — a monster's counter-swing line landing a beat after the player's own could each independently trip the engine's round-boundary signal, so a fight could switch from a physical swing straight to a spell cast (or back) within the same round instead of waiting for the next one
- Fixed a deadlock where a room with more hostiles than Combat → Max Monsters allowed left the character standing defenseless: CombatManager correctly declined to engage, but CombatStateTracker (which owns the walker's movement gate) didn't know about that window and held the walker there anyway — combat refusing to fight AND the walker unable to leave, absorbing hits from every monster in the room with no recourse
- The Min/Max Monsters window now only applies while a walker / loop / auto-lair is actively moving you through a room — it's meant to stop you from stopping to fight mid-route, not to leave you standing undefended when you're simply idle (freshly logged in, nothing queued) and a hostile room is the only thing there. Idle now fights back regardless of room population
- bug reports addressed: paradigm-20260811-130439, paradigm-20260811-133600, paradigm-20260811-134903

## 3.5.22

- As a party follower, the map now stays located through an identical same-named corridor (e.g. a run of "Slum Street") instead of discarding each leader-follow arrival as a stray re-look, desyncing, and needing repeated manual `rm`s — a follower's drag arrives instantly, which the map used to mistake for a passive redisplay
- bug reports addressed: paradigm-20260811-122610

## 3.5.21

- An attack-spell build no longer gets stuck healing/buffing forever and never attacking — a survival cast can't fire again until the attack spell it interrupted has gone back out (a fixed attack / heal-or-buff alternation, not a heal-until-HP-is-comfortable loop)
- A survival heal winning the round's single cast slot no longer permanently wedges combat out of retrying — no more sitting idle after a mid-fight heal until manual input
- After auto-lighting a dark room the client now redisplays it (a bare CR) so a monster standing there unseen is engaged, instead of relying on it to swing first and walking past a passive one
- Corpse-recovery auto-equip wields a held weapon with `eq` instead of `hold` (which only carried it in hand, never wielding it)
- `@party go <text-exit>` (e.g. `go hole`) keeps its `go` verb when relayed to followers — only a real cardinal direction is sent as the bare token
- Settings → Cash bank/stash picker updates live when a stash room is marked or unmarked on the map, instead of only after reopening Settings
- Bug report now captures more history — 750 lines of scrollback and 750 program-log entries (was 500 / 250)
- Combat re-engages the next monster right after a kill instead of re-attacking the corpse and stalling a round — the kill is inferred from the exp gain on its `*Combat Off*` (each realm's custom per-monster death messages can't be matched), gated so a mid-fight heal (or party share-exp) isn't misread as a kill
- Room-wide combat spells (multi-attack, area debuff) are now cast bare — `blad` / `stnk`, never `blad <mob>` (the targeted form the server rejected)
- Combat keeps its target and round-cycle / attack-spell progress across a mid-fight heal / bless / buff instead of restarting as a brand-new fight — no more "confused which attack to use" after an interrupt
- Rooms several monsters enter at once now nuke the whole group on the first action instead of committing to a single-target cast and rooming a beat late — combat briefly waits for the arrivals + room re-display to settle
- A room-wide attack spell no longer undercounts a monster whose number the client hasn't resolved, so a full room isn't held below its multi-attack threshold
- Coins a post-combat `search` surfaces are now collected instead of skipped as "already handled this room visit"
- Fixed the loop sitting forever after a `go path` step into a same-named room — the arrival now confirms the move instead of being mistaken for a passive re-look of the room just left
- bug reports addressed: paradigm-20260811-063936, paradigm-20260811-065736, paradigm-20260811-090358, paradigm-20260811-094533, paradigm-20260811-063728, paradigm-20260811-104042, paradigm-20260811-081053, paradigm-20260811-081654, paradigm-20260811-103708, paradigm-20260811-135433, paradigm-20260811-092255, paradigm-20260811-122253, paradigm-20260811-080136, paradigm-20260811-102544, paradigm-20260811-102843, paradigm-20260811-104012, paradigm-20260811-105620

## 3.5.1

- Startup animation preference is now install-wide — saved to the default profile and read at startup regardless of which character auto-loads, so turning it off stays off across relaunches and profile loads
- Fixed the animation briefly flashing when a named profile loads

## 3.5.0

- The route picker for a hazard you can't cross yet now offers an "Obtain, then cross" route — it grabs a counter off the current room's floor, or buys / asks / hunts one en route (e.g. the ice-cavern rope & grapple), naming where — instead of only "carry, buy, or use a counter yourself"
- Picking it fetches the counter even when the item isn't flagged auto-obtain (the explicit choice is the consent); a "cross unprotected — take the damage" option and Cancel remain

## 3.4.3

- Walking to an unreachable or gated room no longer hangs silently in "Walking" — a watchdog now surfaces the reason, naming the specific barrier (e.g. missing key, or "1/1420 (Marble Passage) needs level 40+"), or plans from your last confirmed room when an in-flight move never settles
- Room hazards whose spell stores its check in MinBase/MaxBase are now detected — the ice-cavern rope & grapple, plus ~40 other areas the client was silently missing — so the route picker offers the protection (or warns of the damage route) instead of routing you through unprotected
- bug reports addressed: paradigm-20260810-201953, paradigm-20260810-202239

## 3.4.1

- New Combat action order: "Custom round cycle" — spend N rounds attacking physically, then M rounds casting spells, repeating for as long as both are set; a round count of 0 means that phase runs for the rest of the fight (e.g. physical for 2 rounds, then spells till death)
- The cycle can open on either phase (physical or spell) via a "start on spell" toggle

## 3.4.0

- The "default profile" (loaded when no character is chosen) is now a real profile saved in the Global folder: edit it, hit Save, and your changes — e.g. turning the splash off — persist and load on every startup
- File → Save As copies it into a named character, so new profiles start from your defaults instead of the installed ones
- File → Save (on the default profile) writes it back to the Global folder rather than prompting for a name

## 3.3.5

- Unchecking "Show the mud-throwing startup animation" and hitting Apply now stops a splash that's already on screen, instead of only taking effect at the next launch
- The splash frame timer runs at background priority so the attract animation yields to input and session rendering instead of lagging the client while it plays
- Removed the leftover unused "Mud Now." splash scene

## 3.3.4

- Loop building now allows the same room twice in a row (map-click loop mode and the create-loop editor) — a zero-length "stay put" step that runs another command in place (e.g. two barmaid steps: hand in pies, then convert the coin)
- Program Log has a "Simulate Death button" toggle that reveals the Death Recovery tab's test button; off by default (and reset off each launch), so a normal session never shows it
- Settings → General now has a Navigation-tooltip font + size picker under the terminal font, defaulting to the map room-tooltip's current look

## 3.3.1

- Stat collection now arms on the `stat` abbreviations too (`st` / `sta`), not just the full word — the Player Workshop updates however you spell it
- bug reports addressed: paradigm-20260810-093510

## 3.3.0

- The startup splash is now a rotating collection of animated ANSI scenes — a random one plays each loop, drawn from a shuffle-bag so every scene shows once before any repeats, swapping seamlessly on a clear lens
- Scenes: the original mud-throw plus a monster truck, mountain mudslide, mud pie, pig wallow, mud geyser, mud rain, windshield wiper, swamp monster, sinking goblin, and the "Mud!" seagulls
- Settings → General "show startup animation" still gates all of them (the title/byline header stays either way)

## 3.2.6

- `@loop <name>` matches a saved loop by a close-enough 1-of-1 name — every typed word, any order (e.g. `@loop godfrey bank` starts "Bank of Godfrey Loop")
- `@goto <name>` resolves a saved GOTO location by name (takes precedence over a raw room name), and as a last resort a boss name → the boss's closest listed room (stops one room short for StopBefore bosses)
- `@goto` coordinate destinations accept a full map/room with space, comma, or slash separators; a bare room number is rejected (the same number is a different room on each map)
- The Navigation search box and `@goto` no longer match monster lairs — both resolve places only: rooms, saved GOTO locations, and boss names from the boss table

## 3.2.3

- App data now lives directly in the MudPlay app folder (e.g. `~/.local/share/MudPlay/`) instead of a nested `Data/` subfolder
- First launch after updating automatically lifts your existing data up and removes the empty `Data/` folder

## 3.2.2

- Per-slot "recast within N seconds of expiry" picker on every self-bless slot (Spells tab) and every party-bless slot (Party tab)
- Still defaults to 15s; set a slot to 0 to hold its recast until the buff actually expires (a wear-off message or the tracked timer running out)

## 3.2.1

- Two new Combat "Action order" modes: alternate the round's action every round — "spell, then physical" and "physical, then spell"
- On its off phase each mode falls back to the other action type (no castable spell → swing; weapon can't hit → cast) so the round never stalls

## 3.2.0

- New Help → About window: program name + version, a clickable link to the repo, a tab per bundled license (MudPlay, Avalonia, JetDatabaseReader, and the bundled fonts — MIT / SIL OFL 1.1 / CC BY-SA 4.0, shown verbatim), and a thank-you to the MajorMUD community and the tools it built (MegaMUD, Nightmare Redux, MajorMUD Explorer)
- New animated startup splash on the terminal — a figure hurls mud at the "lens", it splats and slides slowly off, revealing the "MudPlay" / "Created By Fujin" header, then loops; toggle it in Settings → General (the title/byline stay either way); never written to the backscroll log
- Updating from a 2.x build now carries your data over: profiles, BBS folders, settings, and imported game data migrate from the old FujinTerm folder into MudPlay on first launch (non-destructive, one-time) — fixes profiles appearing missing after the 3.0 rename

## 3.0.0

- Officially named the program MudPlay

## 2.39.6

- "All auto off" now also parks navigation: engaging it suspends any in-flight walk / loop / auto-lair right where it is, and toggling it back on resumes exactly that — a manual pause or stop you make in between is respected, and it's idle-safe (nothing to resume when nothing was running)
- Equipment Manager and Item Finder trial gear slots now list in the in-game "look" order — worn slots top-to-bottom (Head → Feet → Worn), then Off-Hand / Weapon at the bottom, with the alternates mirroring that pairing right after

## 2.39.4

- Death now clears the client's condition tracker, so a knockdown / held ("flat on your back") state whose in-game recovery line never arrived can't survive the death and leave navigation stuck "Paused by: Held" while the character is free to move
- Combat now falls back to your alternate attack command when a spell used as your attack command draws "no effect" (e.g. priest `harm` vs an acid slime immune to it) — previously only attack *spells* fell back, so a spell in the command slot kept firing uselessly
- Attack-spell cascade now swaps primary → alternate spell (e.g. `harm` → `hamm`) on the same round the primary is found immune, instead of idling a round until the next tick — the weapon fallback was already instant, only the spell fallback lagged
- Game Data → monster "Override Attack Spell" is now "Override Attack" and accepts either a spell number or a plain command/cast-code (`attack`, `bash`, `harm`): a typed command now saves (it was silently dropped before) and is forced against that monster over the normal combat flow
- bug reports addressed: paradigm-20260809-114444, paradigm-20260809-131642, paradigm-20260809-162350

## 2.39.0

- Keep typing at the terminal while other windows are open: keystrokes typed with a settings/editor window focused now fall through to the terminal, so you can keep sending commands without clicking back — unless you're editing a text field in that window, or the key is one the window needs (Tab, Escape, menu shortcuts)
- Forwarded keys run the terminal's real input path (macros, local line editing, command history, escape-sequence mapping), identical to typing directly in the terminal
- New Settings → General toggle "Keep typing directed at the terminal when other windows are open" (on by default); turn it off for classic focus behaviour
- End Game Trainer quest defs refreshed: base level 65, "Episode" relabeled "Part", map/room references normalized to a slash and bracketed so they all render as clickable walk-to links, rewritten advice for each part, a condensed sphere guide + reworked level gate (paradigm 75+/stock 66+) in Part 5, and per-realm trainer notes on the Part 4 halls
- Quest defs now follow the tier model cleanly: the bundled seed builds the read-only Global copy (re-synced on launch, reseeded if missing), and your quest edits are stored at the BBS tier (`Data/BBS/{bbs}/quests.json`) and win over the Global seed — so shipped guide updates reach you without deleting data files, and your edits belong to the board you play (was a per-game-data-set overlay before)

## 2.38.0

- Party stats probe: the first time you party with a player each day, the client asks them `@level` and `@version` and records their exact level + client version onto their player record (shown in Game Data → Players); `@health` still fires on every join for live vitals. New Party setting "probe party members' level & version on the first party of the day" (on by default)
- `@version` replies (e.g. `{MudPlay 2.38.0}`, `{MegaMud 1.03u}`) are now captured and stored per player; the player edit dialog shows Version + Last partied
- Level display now reconciles exact vs. title: a recorded exact level wins, unless the player's title band has climbed above it (they trained since we last asked) — then the title range is shown until we re-learn an exact at or above the band's floor
- Route level-gating now treats a recorded level as fresh for the current day (was a fixed 24h window), and re-learns it via the once-a-day probe or any manual `@level`; the old leader-only roster-change level poll is retired
- Peer `@level` replies from other MudPlay clients (brace-wrapped) now record correctly

## 2.37.0

- Item Finder: new trial-gearset panel (toggle at the top-right of the results, hidden by default) to plan a loadout — one dropdown per slot listing the currently-filtered items, plus a Hold lock per slot
- "Import from live" copies your worn set into the trial slots; "Clear" empties them
- "Find Best" clears every non-held slot then fills it with the best equippable item for a chosen stat (Armour Class, damage, HP, mana, each +stat, resists, …), honouring the finder's class / alignment / level filters — find-best one stat, Hold the keepers, find-best another, and fill up
- Quick "filter by name" box at the top of the results, and hovering a trial slot shows the placed item's stats
- The panel projects the trial set's worn-item stats (the same readout as the Equipment Manager) and its encumbrance — exact weight and None/Light/Medium/Heavy — over your current
- Drag the divider between the trial slots and the stats readout to rebalance them (so the readout stays visible when the window isn't maximized); the split is remembered per profile
- Right-click a result row → "Trial-Equip this Item" drops it into its slot
- Double-clicking a result now opens that item's record dialog directly instead of jumping to the Game Data Browser
- Find Best "Max/Min Damage" now counts the +damage gear bonus too (not just a weapon's base damage), so it fills damage-bonus armour/jewellery slots, not only the weapon
- A trial slot's hover tooltip now shows a weapon's base damage, swing speed and any proc-cast (e.g. "Casts (85%/swing): mana flare — Dmg 240-350"), not just its worn-stat bonuses
- AC Blur is now shown as its own stat everywhere — trial tooltip, projected-stats readout, a new results column and a Find Best filter — instead of being mislabeled as flat Armour Class (blur AC scales inversely with encumbrance, so it isn't the same thing)
- bug reports addressed: paradigm-20260808-203733

## 2.36.0

- Main window title now shows the running version — `MudPlay v<x.y.z> — <profile> — <BBS>`
- New Mana Regen calculator (Calculators tab): plan level / stat / gear against mana-regen tick breakpoints for a mage, priest or druid — a natural-tick readout, a tick-vs-level breakpoint chart (capped at each stat's racial trained max), and a roll-spell slider that shows the tick any roll lands so you can find the breakpoints; the class dropdown is limited to those three archetypes, the driving stat follows the class (mage INT, priest WIL, druid INT/WIL average), and priests pick between their two roll spells (serenity / profane link)
- Loops no longer freeze forever when combat interrupts a move mid-step: a stall watchdog now detects the never-confirmed move and re-establishes position (Paradigm `rm` resync / stock footprint backtrack) so the loop resumes instead of standing still
- Item-cast buff swap now handles an off-hand buff item (e.g. engraved warhorn) correctly — it restores the off-hand shield instead of the weapon, and when the buff item was left equipped from a prior session it puts the right gear back from your equipment set instead of stranding it
- bug reports addressed: paradigm-20260807-133143, paradigm-20260808-161554, paradigm-20260808-161643

## 2.35.3

- Map "Spells: by name" filter no longer tints a spell room near-grey — the palette dropped its neutral swatch, so spell rooms stay visible against normal rooms (was invisible in the icy mountains)
- Program Log now defaults Debug + Combat diagnostics ON, so a fresh character's bug report already carries the decision trail (on-disk log collection and hop-timing stay off)
- Fixed a crash on killing a boss (e.g. the mad wizard) when two client instances share one data folder: the boss-timer write no longer races on a shared temp file
- Atomic JSON saves now use a unique temp file per write and ride out a concurrent replace, so two instances persisting the same realm-wide file can't collide
- Boss-timer persistence failures are now logged instead of crashing the client mid-combat
- bug reports addressed: Crash-20260806-233028, Crash-20260807-060547

## 2.35.0

- Auto-light now treats a configured room-light spell as light coverage — its illu (individual + roomillu) counts toward the visibility total, so gear + spell that already cover no longer trigger item buying
- Auto-light auto-casts the configured room-light spell on entering a dark room when no carried light covers: buff realms light instantly; light-ball realms cast then ready the generated ball
- Auto-light preferred-light dropdown no longer lists shop-unsold lights (drops realm-generated light balls); new "only use my room-light spell (no items)" option never provisions items

## 2.34.0

- Exp/Hr estimator now counts monster-summoning room spells: rooms whose entry spell rolls extra monsters (e.g. Paradigm's crypt summons) add their expected exp to the estimate instead of being ignored — an averaged roll per visit plus a bonus roll on quick kills, with a new "Room summons" breakdown line
- bug reports addressed: paradigm-20260806-030133

## 2.33.1

- Item-cast buff swap now restores the item's actual slot: an off-hand buff (e.g. engraved warhorn) puts the off-hand shield back instead of re-equipping the weapon; works for any worn slot, not just weapon/off-hand
- bug reports addressed: paradigm-20260806-015831

## 2.33.0

- Auto-train and Auto-train-stats are now independent toggles — auto-level without auto-spending CP, or auto-apply the plan on a manual/@train without auto-levelling
- Player Workshop → CP Allocation: new "Apply this level" button applies a selected row's stats at the trainer you're standing at — but only when its CP fully lines up; it confirms via `stat` and clears the row only on a verified success
- Auto-train / Auto-train-stats now toggle from the CP Allocation tab too, in sync with Settings → Auto-Trainer; the old Auto-Train toolbar button, menu item and keybind are removed
- Settings → Auto-Trainer: new "Do not train above level" ceiling — auto-train reaches that level then stops (no accidental over-levelling)
- Navigation map: trainer rooms now show a triple up-chevron "level up here" marker — every trainer for the active game-data set
- Navigation Management is now one shared window from both the toolbar Start button and the map's Navigation Management button (re-focused, never a second copy) — Start opens it on the Go To tab, the map button on Loops
- Toolbar Start no longer greys out while a loop/goto is running; pressing it (click or Alt+V) opens Manage so you can switch destination by hitting Run on a different favourite / loop, and it stays depressed while any movement engine is in progress

## 2.32.0

- Navigation map: boss rooms from the Bosses table now show a gold crown; a boss flagged "stop before entering" gets a red halt ring around its crown
- Navigation map: the Spells overlay chip now cycles mono → by name → off — "by name" colours each room-spell room by which spell it carries, so clustered but different room spells (e.g. Swamp of Tharollok's spawners vs the swamp-poison) read apart; hover a room for its spell name. Saved per character
- Manage Bosses dialog: widened so all columns are visible without horizontal scrolling
- Manage Bosses dialog: "Add boss" now scrolls to and starts editing the new row instead of appending it out of sight at the bottom

## 2.31.4

- Navigation: your position is now saved as it actually is when you close — reopening lands you where you left off instead of at your last manual `rm`, even after grinding through same-named rooms (e.g. Paradigm's Graveyard) where moves confirm by prediction
- bug reports addressed: paradigm-20260805-224603

## 2.31.3

- Combat: the percentage mana reserve now matches the mana number shown in Settings — an 82% reserve on a 66 max means 54 mana casts (not 55), so the spell no longer swaps to physical at the exact value you set as castable
- bug reports addressed: paradigm-20260805-224742

## 2.31.2

- Combat: swapping an attack spell to physical on the round it kills the target no longer strands — a "Your command had no effect." reply now clears spell mode too, so the client re-observes instead of re-casting at the corpse
- Combat: fixed a doubled physical swing when a between-round self-bless landed just before a spell kill (the survivor's fresh swing was re-fired on top of itself)
- bug reports addressed: paradigm-20260805-220759

## 2.31.1

- Combat: once an attack spell stops for a monster — its MaxCasts rounds are spent, or mana falls below the per-cast reserve — the client now commits to the weapon for the rest of that monster instead of flipping back to the spell the moment a mana tick lifts it above the reserve again
- bug reports addressed: paradigm-20260805-130847

## 2.31.0

- Combat spell "Min mana per cast" now shows its live equivalent beside each slot — the mana amount in Percentage mode, the % in Value mode (mirrors the Health tab)
- Percentage mode now caps at 100%: Combat Min-mana-per-cast and the Health tab's HP / MA thresholds can no longer be set above 100% (existing over-100 values snap down when you switch to Percentage)
- Settings tickers are whole numbers only — spell max-casts, min-enemies, min-mana, room monster counts, and Health thresholds no longer show trailing decimals

## 2.30.3

- Spell combat now mirrors physical combat: an attack spell is announced once and the server auto-repeats it each round, so the client no longer re-casts every round. Fixes the "double cast" and the cast at the monster that just died ("You don't see X here!")
- Attack spells now engage a fresh monster instantly instead of waiting for it to swing at you first
- Combat switches action correctly when it must: MaxCasts elapsed (per-target for single-target spells, per-room for AoE), out of mana or immune (cascade to the alternate spell / weapon), or a room thinned below the AoE minimum-enemies threshold
- bug reports addressed: paradigm-20260805-105305, paradigm-20260805-105735, paradigm-20260805-105800

## 2.30.0

- Terminal right-click menu gains a **Favorites** flyout — star up to 10 Go To destinations and walk there in one click without opening Navigation
- Star a favourite from the Edit favourite dialog (checkbox, max 10); starred entries show a ★ in the Go To list
- Bosses tab now shows the **Notes** column (from Manage Bosses) to the right of the Timer column — read-only, resize to read a long one
- New **Exp** toolbar button sends the in-game `exp` command (add it via Settings → Toolbar; included by default on fresh profiles)
- Player Workshop window now fits its width to the active tab on each tab switch (wide tabs like Bosses get the room they need, narrow tabs shrink back); height matches the Equipment tab so long lists (Quest, Bosses) scroll instead of ballooning the window — stays freely resizable afterward
- Fixed the walker stalling after training on Paradigm: the reused "Char. Creation" stat box lingered on screen and kept re-arming character-mode input, holding movement so it advanced only one room per manual `rm`. Character-mode input now arms only when the box first appears, not while it lingers
- Fixed a mage re-casting its attack spell at the monster it just killed: the spell's own damage line fired an extra combat round-tick that slipped a second cast through, landing on the corpse. Combat spells now cast once per round (like a weapon swing), so the echo can't re-fire
- Bug report now lists only your starred favourites instead of the entire Go To list, so it stays small
- bug reports addressed: paradigm-20260805-095320, paradigm-20260805-095546, paradigm-20260805-095653

## 2.29.0

- New **Bosses** tab in the Player Workshop: the per-realm boss catalog (240 bosses) with respawn timers read from live game data, so they stay correct across game versions
- Live per-window countdowns: a 100% guaranteed-respawn column plus the realm's earlier spawn windows — Paradigm's 5 / 10 / 20%-off points in their own columns, collapsing to Stock's single 87.5% column — each counting down and blanking once that window has passed; sortable by boss, respawn, and each timer (cleanup spawns first, then counting timers, then unset / expired — in either direction) and filterable by boss, room, or respawn
- Per-row **Mark** (set / back-date a kill time via a date-time dialog), **Reset** (stamp the kill at now), and **Clear** (drop the timer); timers also auto-start on a detected kill, persist across restart, and are shared per realm
- "Respawns @ Cleanup" bosses read a colour-coded **DEAD** (red) / **ALIVE** (green) state instead of a countdown — DEAD once marked, flipping back to ALIVE at the BBS's nightly cleanup time (new per-BBS setting in Settings → BBS + display; default 21:00 in your computer's own time zone, auto-detected, with a dropdown to override)
- **Manage Bosses** dialog to add / edit / remove entries — name, rooms, respawn type, realm flags, a manual respawn-hours override for bosses game data can't resolve a timer for, and a "show in table" toggle to hide an entry from the tab (still tracked), and a free-text notes field — with its own filter; **Import / Export** share a realm's table as a JSON file. "Stop before" toggles inline in the table (walk-to halts one room short of a flagged boss room)
- New `@timer` remote command reports the boss timers being tracked, one reply line per boss (name, time to full, next window, e.g. "full 2h14m, next -20% 1h47m"): no argument lists them all, `@timer <name>` filters by name substring, and a boss you aren't holding replies "expired"; gated by its own "Query boss timers" player permission (grant it per-player in Game Data → Players)
- Walk-to now honours per-boss "stop before": a walk (map click / GOTO / @goto / recovery) to a flagged boss room halts one room short instead of stepping in and triggering the spawn — loops and Auto-Lair are unaffected
- Gang-channel messages now use the correct `bg` speak verb instead of `gang`, so remote-command replies, level-up announces, and party `@heal` broadcasts actually reach the gang
- Fixed a double movement send while looping through same-named corridors: a post-combat re-look of the current room, echoing back while a step was still in flight, was mistaken for arrival at the identically-named next room — phantom-advancing the loop and firing the next step before you'd actually moved; the tracker now recognises that too-fast same-room redisplay as a re-look and waits for the real arrival
- bug reports addressed: paradigm-20260804-200154, paradigm-20260804-211645, paradigm-20260804-221124, paradigm-20260804-221137, paradigm-20260804-221148, paradigm-20260804-225836, paradigm-20260804-225939

## 2.28.0

- Cash collection now decides once per room visit at an encumbrance gate (with collect-after-combat and/or drop-smaller-for-larger): coins are collected/traded a single time instead of re-running on every post-combat room re-display — no more flood of get/drop commands, no coin shed on redundant swaps, and the collect can no longer fire after the loop has stepped out of the room (which was failing the get and stalling the loop, or missing the pile entirely)
- Cash + Items settings: the Bank/stash picker gains a "Do not auto-deposit" option — pick it to disarm auto-deposit, and it's the default when no bank/stash is set
- Exp Estimator: the ✕ remove button in the clicked-rooms list is no longer hidden under the scrollbar when the list scrolls (same fix applied to the Loop Builder's room list)
- bug reports addressed: paradigm-20260804-143020, paradigm-20260804-143150, paradigm-20260804-143321

## 2.27.2

- Fixed a flood of get/drop/look commands when collecting cash after combat at an encumbrance gate: instead of replaying every coin drop seen mid-fight (which double-counted each kill's drop against the room's running ground total and re-queued on every re-render), the client now re-displays the room once combat clears and collects from the actual ground contents — one pass
- Reconnecting mid-loop no longer leaves the walker sitting idle until you type `rm`: a drop that stranded the cash/item post-combat collect hold is now released on the first in-game prompt after reconnect, so the loop resumes on its own
- bug reports addressed: paradigm-20260803-215518, paradigm-20260803-215605, paradigm-20260803-230756

## 2.27.0

- Conversation window header state persists per character: the seven channel filter checkboxes (Gossip / Say / Telepath / Gang / Broadcast / Yell / Server) and the auto-scroll toggle now survive closing and reopening the window, and reload with the character profile (saved on change, restored on profile load)

## 2.26.0

- Exp/Hr Estimator now accounts for monsters that summon more monsters on death (e.g. the Zombie Pen's stitched zombies): a lair's exp folds in the whole summon tree, so its yield reflects reality instead of the base monster's face value
- The summons cost combat time too — single-target counts every monster the spawn becomes; AoE/"rooming" adds one clear pass per summon tier — so the estimate rises but stays tempered by the extra kills. Affected lairs show a "summons" tag
- Respects the engine's 20-monster room cap: summons that would overflow a room aren't counted, so a big fan-out isn't scored as if every summon spawned
- bug reports addressed: paradigm-20260803-164838

## 2.25.0

- Loop waypoints gain a "Do not rest in this room" checkbox (in the waypoint action editor): when a running loop is in that room and HP/MA drop below your "rest if below" gates, it advances to the next room instead of resting — for rooms too dangerous to sit still in
- Only that exact room is protected; the moment the loop steps out (into a path room or an unmarked waypoint), resting resumes normally. Loops only (walk-to / auto-lair are unaffected); marked waypoints show a ⛔ badge

## 2.24.0

- Right-clicking a map room with an up and/or down exit now offers "Go Up → …" / "Go Down → …" menu items that jump the map view to the room on that floor (view-only, mirroring "Use Teleport" — your character doesn't move)

## 2.23.0

- Exp/Hr Estimator now handles bosses (a monster with game-limit 1 or a regen of an hour+), whether in a lair OR placed in a room: it's pulled out of the lair/fixture handling and added once as `boss exp ÷ regen-hours` — so a 15-hour crowned spider adds ~80k/hr instead of inflating every room every lap, and a placed 3-hour juggernaut adds ~433k/hr instead of its full value every pass
- A boss that can appear in any room of a multi-room lair (or a placed boss) is counted once for the whole loop, not per room; a new "Bosses" line in the breakdown shows each one's contribution
- Monster exp now reads `EXP × ExpMulti` (the boss multiplier) instead of raw `EXP`, so a ×20 boss no longer shows 1/20th its value
- bug reports addressed: paradigm-20260803-035136, paradigm-20260803-094657

## 2.22.0

- Auto-recover deathpiles now uses the correct Stock mechanic: on entering the death room it reads the "You notice" survey and, if your `corpse of <given-name>` is there, sends one `recover corpse <name>` — instead of blindly spamming `get <item>` for every pile item
- If the corpse isn't in the room (looted/decayed), the pile is marked Missing (new grey status) and nothing is sent — no more repeated "You don't see X here." spam
- Recovery completes on the `You have recovered the corpse of <name>.` line; an over-encumbered partial recovery correctly stays Partial (retried on re-entry) rather than being marked recovered
- Own corpse recovered without a password even with corpse passwords set; the given name only is used
- Bug report now records the auto-recover/auto-equip toggles + the latest deathpile's status

## 2.21.0

- Navigation Management window: added filter boxes above the Loops & Auto-Lairs and Go To trees (debounced, flat + virtualized while filtering) to quickly find an entry
- Folders in both Manage tabs now start collapsed, so switching tabs is snappy instead of laggy with large seeded lists

## 2.20.0

- Navigation filters (Go To / Loops / Auto-Lairs) no longer lag with large seeded lists: filtering is debounced, and while filtering the matches show as a flat, virtualized list (only visible rows render) instead of force-expanding every folder
- Each filtered list scrolls within a bounded height; the unfiltered view keeps the folder tree

## 2.19.2

- Character-creation stat box now flips to direct-input mode on entry, so the arrow keys move between stat fields instead of cycling the given/family names (detects the box on-screen, incl. ParaMUD's abbreviated "Char. Creation" title)
- Items bought during character creation (before the first inventory dump) now register, so "Equip all" sees them instead of an empty pack
- Bug report now records whether direct-input mode is active
- bug reports addressed: paradigm-20260802-164301, paradigm-20260802-164843

## 2.19.0

- BBS Settings → Retry behaviour: new "Infinite retries w/ 3 second pause" checkbox that retries reconnects forever at a fixed 3-second pause
- When enabled it overrides (and greys out) the Max redials + Redial pause tickers; the "Reconnect when" triggers are unaffected
- Bug report now records the active BBS's retry config (infinite/redial counts + which reconnect triggers are armed)

## 2.18.0

- Importing a new MajorMUD MDB now seeds the fresh game-data set with base navigation loops + GOTO favourites for its realm (stock or Paradigm, picked from the MDB's Legit field), so a newly-imported realm arrives pre-populated instead of empty
- The seed is additive (never overwrites a loop or drops a favourite you already have) and once-only per set — re-importing, or deleting a seeded loop/favourite, never re-adds it
- Seed bundles ship in the app's Defaults folder (`Defaults/nav-seed/{stock,paradigm}/`): 164 loops + 697 favourites for stock, 594 loops + 1,502 favourites for Paradigm

## 2.17.0

- Navigation gains an Exp/Hr Estimator (its own collapsible in the map's right rail): press Start estimating, click rooms on the map to build a throwaway loop, and the estimated experience-per-hour plus a per-lair breakdown surface right there in the panel — then Save it as a real loop or Discard it
- The estimate is built on the game's 5-second combat tick (720 kills/hour ceiling): movement between lairs rides the downtime, so a short hop is free and only a genuinely long stretch (5+ empty rooms) costs a combat round. It solves for the loop's steady lap time as a fixed point — each lair fires min(1, lap ÷ respawn) of the laps — so a dense loop with free travel lands at the 720/hr cap and a spread-out one lands lower; the per-lair readout shows how early ("early by Ns") each lair is hit. NPC-placed fixtures (e.g. the 1/1765 slime beast) respawn instantly; pool exp is the expected value across the lair's monster list. The real-world multiplier is the haircut from that ceiling to live conditions (~0.9)
- Loading a loop into the estimator centres the map on its first room; the Save / Stop Estimating / Load / Clear buttons sit at the top of the panel; the per-lair list is labelled by map/room and reserves room for its scrollbar so it never covers the figures
- Tunable per your character: movement speed (seconds per step), an "I'm Rooming" toggle for area vs single-target combat, rounds to kill a mob, and the real-world multiplier
- Locked out while a loop is being built (both consume map clicks as waypoints); available again once the loop is running. "Save as loop" opens a system dialog to rename and choose the location (defaults to the active set's Loops folder — saving there makes it a runnable loop); "Load loop…" browses for a saved .loop file to analyse
- A live estimator session (route, tunables, estimate, and per-lair fires/misses) is captured in the bug report, so a "the exp/hr looks wrong" report is diagnosable

## 2.16.0

- Go To favourites management is back as a dedicated tab in the Navigation Management window: create / rename / delete folders (buttons, not just right-click), Add a favourite by room-name search or map/room number, drag favourites between folders, and per-favourite Walk / full Edit (name + map + room, in the tab and the rail's ✎) / Move-to-folder (pick from a list) / Delete. The GOTO collapsible also gains a filter box, and adding a favourite from the map now auto-expands the pane so it's actually visible (it previously read as a no-op). GOTO folders in the rail start collapsed, matching the Loops/Lairs section
- Go To favourites are now stored per game-data set (shared by every character on that realm) rather than per-character — the same model as loops and lairs; add or edit a favourite once and it's there for every character on that set
- Filtering the Go To or Loops/Lairs collapsible now auto-expands folders that hold a match, so a nested match shows immediately instead of behind a collapsed folder — and clearing the filter restores your folders' expand state
- Backscroll window mouse-wheel now scrolls a configurable number of lines per notch (default 5, was 1) — set it in Settings → BBS + Display, right below Scrollback, saved per-BBS
- A party follower coming out of the train-stats screen is no longer left unable to rejoin: entering that screen breaks up the party server-side, so the follower now clears its own stale "following" state — and even if it lingers, an invite / @join from the leader you think you're following is now honored (a leader never re-invites a current follower) instead of rejected as "already following"
- A party member's exact level from an `@level` reply is now recorded even when the reply lands after the query window closes (a slow telepath round-trip) — so a narrow level gate (e.g. a room admitting only level 10) no longer stays blocked on the coarse title-derived level band when the member is actually the right level
- bug reports addressed: stock-20260801-002423, stock-20260801-041531, stock-20260801-043107

## 2.14.0

- Emergency low-HP hangup now closes the connection itself after sending the realm exit command, instead of waiting on the server to drop it — a stuck or slow drop can no longer leave a mortally-wounded character sitting connected
- Loop builder: clicking a step in the CURRENT NAV build list now opens the Waypoint action editor to attach a command to that step (same as editing a saved loop), instead of deleting it — deletion moved to the roomier ✕ box, and the ↑ / ↓ / ✕ boxes are larger. Steps with a command show a ⚙ marker
- A hostile that spawns/appears in your room while a loop is running no longer gets left behind: the abandoned-combat halt now covers loops and auto-lair (not just point-to-point walks), and holds a short settle so a monster following you out re-asserts combat and gets fought instead of out-walked
- Restoring a client from the taskbar with the map (or another window) open now brings the main window up too, instead of surfacing only the child window and leaving the main minimized
- A follower coming out of the trainer stats screen no longer wrongly re-invites its party leader (which tangled the auto-rejoin) — only the leader reforms the party after a trainer trip; a follower waits for the leader's invite and auto-joins
- Dying no longer lets a stale destination re-drive you back into the room you died in: death now does a clean stop of every movement engine (walk-to, loop, auto-lair) and clears every retained destination — the same as hitting Stop — with no lingering halt, so your own manual or remote navigation afterward runs normally
- bug reports addressed: stock-20260731-010401, stock-20260731-015726, stock-20260731-082602

## 2.12.0

- Game Data → Items "Dropped By" now lists each monster's drop rate, e.g. "Prismatic Dragon(10%)"
- Route picker shows an approximate ETA per route (steps + lair-fight time), matching the live walk status
- Map room tooltips surface locked-door pick/bash requirements (e.g. "Door: 50 picklocks/strength")
- Map room tooltips surface the Dwarven Mines "mine ore" gather commands
- Map room tooltips surface paid room-command costs (gambling, healer/summon buys, passage fares, the jail bribe-guard)
- Navigation lair highlight gains a combined heat+count mode, and the chosen mode is now saved per character
- Double-clicking a death in the Player Workshop death log opens the map centered on that death's map/room
- Lower native memory growth on long sessions: the terminal/backscroll renderer caches the bold typeface instead of reallocating it per run per frame, and on Linux/glibc malloc arenas are capped at startup to hold down the native RSS floor
- Auto-combat no longer stalls on a monster it can't hurt: with both weapons ineffective and no attack spell castable, it moves to the next hostile or room instead of standing there getting beaten — a mana shortage is retried once MA regenerates, a true dead-end logs "cannot attack <monster>"
- Physical-first combat now fully exhausts the weapon (forcing the alternate swap) before falling back to spells
- Fixed a stale teleport route-preview lingering after a re-route, and a mid-walk replan dropping the "walk it, no teleport" choice
- On "your weapon has no effect", auto-combat now force-swaps to the alternate weapon (or falls back to a spell) and retries instead of stalling
- Killing a summon-on-death monster now rechecks the room before the walker steps on, so a fresh summon isn't dragged into the next room
- Fixed WalkTo failing to route out of some rooms (e.g. ganghouse 15/945) whose CMD was misread as a teleport
- Auto-collect no longer fires doomed coin `get`s at 100% encumbrance — the hard weight cap now always applies, not only when a "skip if makes …" flag is set
- Auto-deposit no longer wedges: a bank reroute that returns without dropping wealth below the threshold now re-arms instead of looping forever, and logs why it's holding
- Equipment manager no longer auto-applies a gear set while the Auto-All kill-switch is engaged (manual "Apply Now" / "Equip All" / @equip still work)
- No-mana classes (warriors/ninjas) no longer break combat and run when you type `exp` — a latent MaxMana on the stat/exp screen is no longer applied as a live mana pool, so the Health tab's mana/kai settings (run/rest below mana) stay inert for a character with no mana
- Killing the last monster no longer triggers a flee: when the killing blow drops HP into flee territory but empties the room, the client now stays and rests instead of running from nothing (and a fresh monster entering while you're still low re-triggers the flee)
- Auto-search now holds the walker in a cleared room long enough to search it in place, instead of a zero-dwell loop stepping out before the search fires
- Auto-sneak now re-establishes sneak before leaving a room it just cleared of hostiles — the fight spends your sneak, and the client no longer treats the stale state as still-sneaking
- Old Mother Woodard (monster #545) now defaults to Friend on stock realms (she was missing from the stock overlay seed, so auto-combat treated her as an enemy); Paradigm already had her as Friend
- Picklock doors now open and the walk continues: the live "You successfully unlocked the door." / "You open the door." wording is now recognized, so a picked door no longer strands the walker waiting to send `open`
- Resting now starts the instant a room clears of hostiles instead of stalling several seconds — when a fresh monster interrupts a rest, the out-of-combat transition no longer sees a stale "hostile present" and re-sends `rest` immediately
- Combat no longer walks off mid-fight: on realms whose melee prints no damage number or gets armour-deflected, the mob's per-round swings now register as combat activity, so the idle-stall watchdog stops mistaking an active fight for a stuck-gate empty room and abandoning it
- Auto-collect no longer grabs cash on room entry before combat starts: with "collect after combat" on, a room whose "Also here" hostiles reveal a beat after the floor-cash line now holds the collect until the room is cleared, instead of firing a `get` into a fight
- Party reconnect: when a member re-enters the realm and you haven't moved, the client now sends a carriage return to re-observe the room and auto-invites them if they're standing there — only falling back to the `@where` round-trip if they re-entered elsewhere
- After death, the client sends a carriage return to re-observe the graveyard if the respawn room hasn't shown up on its own, so your position is re-established promptly instead of sitting "lost" until you move
- Death log detail now shows why a recovery is still "Partial" — the pile items that weren't seen picked up — instead of leaving the status unexplained
- `@equip-all` now triggers the "Equip All" action (applies your Default gear set), instead of hunting for a gear set literally named "all"
- "Get All" now works even when its floor cache is stale (e.g. loot dropped mid-combat): an empty cache re-surveys the room and grabs on the fresh survey, instead of reporting nothing on the ground
- A disconnect now suspends the party `par` poll and @health telepaths until you're back in the realm, so they no longer fire into the BBS login menu and derail re-entry
- bug reports addressed: paradigm-20260729-194421, paradigm-20260729-210839, paradigm-20260729-211336, paradigm-20260729-221044, paradigm-20260730-124104, paradigm-20260730-125716, stock-20260730-130949, stock-20260730-150957, stock-20260730-151145, stock-20260730-160706, paradigm-20260730-163244, stock-20260730-163044, stock-20260730-182812, stock-20260730-184622, stock-20260730-190736, stock-20260730-193107, stock-20260730-193610, stock-20260730-194053, stock-20260730-214157, stock-20260730-214959, stock-20260730-215247, stock-20260731-004105

## 2.11.0

- Navigation can now climb the Great Pyramid puzzle: walking to a pyramid room drives the party leader up all five floors (push-blocks, sphinx keywords, timed/chaos/door/footpath floors) to the top room, stopping there for the player to finish
- Pyramid climb pre-flights the floor-1 timer against the leader's encumbrance/speed and refuses a run that would scatter; a mid-climb scatter halts and reports
- Pyramid climb waits out combat and undead-priest holds on the paced floors (3–5), forces the golden lion key to the leader, and paces floor 4 slower for reaction time
- Pyramid floating key now defaults to enemy so party auto-combat clears it for its golden lion key
- Game-data messages carrying a Response now auto-send it (desert heat → "use water"); removed the no-op waterskin message
- Settings → Other gains master on/off toggles for the Great Pyramid climb solver and the asylum (random-teleport maze) solver, both default on
- Fixed a word-wrapped inventory "keys" line stranding "key" onto the last carried item (e.g. "3 waterskin key" instead of "large iron key")
- bug reports addressed: paradigm-20260729-165133

## 2.10.0

- Game Data → Items filter now recognizes flag keywords — type "collect" (or discard / open / buy / sell / stash) to show only items with that auto-flag set, hiding the rest
- Player Workshop → Quest Status gains a quest-name search box (far left of the "Edit Quests…" row) to narrow the quest list as you type

## 2.9.0

- Toolbar auto-combat icon is now a sword and auto-nuke a fireball
- Picking a recent destination from the Navigation "Go to…" history closes the flyout immediately instead of lingering until you click elsewhere
- A confusion wear-off now clears every source of confusion at once, so a spell's wear-off also releases the co-latched "you fumble in confusion" state — navigation no longer stays stuck "confused" after the confuse ends
- Redundant levers that open the same gate (identical command, no explicit action count) are pulled once en route instead of both
- Desert-heat rooms gated by the `failspell` buff directive are now recognized as hazards, so the walker raises the waterskin buff (`use waterskin`) before crossing instead of walking in unprotected — and carrying a sunstone wristband (full desert immunity) clears the route with no waterskin needed
- bug reports addressed: paradigm-20260728-173036, paradigm-20260728-180730, paradigm-20260728-180815, paradigm-20260728-201619

## 2.8.0

- New File-menu "Auto-load last profile on startup" toggle: when on, launch reopens the profile you loaded last instead of a blank draft (falls back to blank if that profile was since deleted); off by default, preserving the current blank-draft start

## 2.7.1

- Auto-search now waits until a room is clear of hostiles before searching, instead of firing a `sea` mid-combat where it was lost; it then holds briefly so revealed items are collected before the loop sneaks and moves on (empty rooms still search on entry)
- bug reports addressed: paradigm-20260727-185836

## 2.7.0

- Walking to a loop's start now shows the full walk-to readout (step X of Y, remaining, ~ETA) instead of a bare "Walking to … then looping …", switching to the loop's step/lap state once it starts cycling

## 2.6.0

- Web links (http / https) in the Conversation window are now clickable — a click opens the URL in your OS default browser; surrounding text stays selectable and trailing sentence punctuation isn't swallowed
- Conversation gossip channel chip shortened from "GOSS" to "GOS"

## 2.5.0

- Navigation overlay toggles (lairs / shops / spells / legend) collapse into one "Overlays ▾" flyout to reclaim toolbar room
- Lairs overlay gains a "count" mode that labels each lair room with its max monster spawn (a 3-spawn room shows a 3), cycling Uniform → Heat → Count → Off
- Search box now arms a "Go to…" button on a resolved match (Enter or single result), and clicking it drops a per-character history of your last 10 destinations
- Loops / Auto-Lairs list gains a filter box above the folders that live-narrows loops and lairs as you type
- Room search is more forgiving (whitespace/punctuation-insensitive, any-order word tokens), ranks literal word matches ahead of buried substrings ("aged" surfaces aged titan before Ravaged Farm), and now finds unique "max 1" monsters like aged titan
- Right-click menu no longer goes stale after deleting a room's favorite from the GOTO list — it now tracks external favorite / avoid / stash changes, so "Remove from favorites" stops mistakenly re-adding

## 2.4.0

- New "Unobtainable" table in the Game Data Browser lists the Items the game marks out of play (In Game = 0 — "bow of silver", placeholders, duplicate test rows) that the Item Finder skips, so they're inspectable instead of just hidden
- New "Quest Flags" table shows every quest-flag reference in the set's TBInfo — the flag, whether a block grants / gates / advances / clears it, and the NPC / room / spell that reaches it (resolved via the block's Called-From provenance)
- Both are computed live from the loaded game-data set, so they appear on every set without re-importing

## 2.3.0

- New "HP/MA History" graph in Session Stats: a per-loop-step range bar (HP red, mana cyan) showing the min/max your vitals hit at each step, with an average trend line threaded through so you can read your HP trajectory around the circuit at a glance
- Each step's range + average accumulate across laps; records only while a loop is stepping and resets at each loop start; toggle it from the Session Stats context menu like the kills/hr and exp/hr graphs
- Shows 15 steps at a time with a slider to pan a longer loop from step 1 to the tail; an in-graph readout names the centred step, and dragging the slider drops a cursor line onto it so you know exactly which step you're viewing
- The graph's vertical axis auto-floors 15 points below your lowest value (top stays 100%) to spread the plot, and the legend names each series' lowest % seen
- Session Stats window now sizes its height to its visible content, so showing/hiding graphs and sections no longer leaves a gap or needs a manual resize

## 2.2.0

- New @inv remote command reports the carried pack plus key ring — the inventory another player can't see by looking (worn/wielded gear and a readied light, which they can see, are excluded); gated by the Query inventory permission
- Inventory parse no longer registers a phantom "nothing" item from the "You are carrying nothing." dump line (it had leaked into @have / @drop-all)

## 2.1.0

- Character Workshop death list gains a "How did I Die?" button: each recorded death captures its backscroll to a per-character log, so a death that scrolls off the live buffer overnight stays reviewable
- @status reply overhauled — reports current activity and sub-state (idle / walking / looping / auto-lair, plus fighting / fleeing / resting), the room name with map/room numbers, walk ETA (steps left, or a countdown to the destination port when sailing), and active ailments

## 2.0.0

- Loop mode no longer walks past a hostile that leaps into an apparently-empty room: a combat line arriving while the room view shows no target now holds the walker for a beat so the mob reveals and the fight engages, instead of firing the next move mid-combat (the lit-room twin of 1.99.1's dark-room fix)
- Loop mode no longer bails off a freshly-engaged monster a beat before it dies: the "exp + Combat Off" fallback death no longer misfires on a prior kill's still-recent experience when a thrown-weapon Combat Off cycles mid-fight (a swarm of identical-exp mobs kept the last kill's exp inside the window), which had dropped the live target and walked a room early even though the mob hadn't died yet
- bug reports addressed: paradigm-20260723-205235, paradigm-20260723-213657, paradigm-20260723-230838, paradigm-20260723-231046, paradigm-20260723-231759

## 1.100.0

- Walk-to route picker now offers walk-vs-teleport: when a route could teleport but a walking route also exists, you choose — walk the safe long way, or take the much shorter teleport (which can drop you somewhere lethal, a call only your character can make), mirroring the existing acquire-item-vs-detour choice
- A blocked walk-to now names the obstacle on the route the character would actually take — a gate key or required item you must fetch — instead of a shorter level-gated backdoor it was never going to use
- Walk-to route ETA now shows in the Navigation window header ("~Nm Ss to arrive"), not just the program log
- Walk-to now auto-collects a free gate item en route when a giver hands it over on a single fail-proof command (an NPC keyword ask or a room command): the walk detours to the nearest giver, asks, collects, and resumes — no buying or hunting, and preferred over both when it applies
- Route picker names such a giver as "(ask <giver>)", taking precedence over the "(buy at …)" / "(dropped by …)" tails
- Walk-to whose only route is locked behind a door key (or an item you didn't flag for auto-fetch) now surfaces the picker naming that gate, then walks to the door and halts for you to clear it — instead of silently walking a route that dead-ends at the lock
- Post-kill loot re-survey sends a bare Enter instead of `look`, re-rendering ground drops without the room-description text
- bug reports addressed: paradigm-20260723-151900, paradigm-20260723-162143, paradigm-20260723-180918

## 1.99.2

- Party @level probe no longer telepaths members who are only invited: an invited-not-joined row is excluded from the level roster, bounds estimate, and stale-warm scan, and the probe re-fires the moment they accept and join
- bug reports addressed: paradigm-20260722-183942

## 1.99.1

- Dark-room movement no longer double-steps past lairs or drags monsters onward: combat's "where am I" CR refreshes (and the idle-stall resync CR) are suppressed while we can't see, so a blind refresh can't false-confirm the loop's in-flight step and collapse the dark-room settle window
- bug reports addressed: paradigm-20260722-233052

## 1.99.0

- Background memory hygiene: after a game-data set loads, the client compacts the large-object-heap fragmentation left by the JSON import (~125MB reclaimed), then periodically returns free native pages to the OS so a days-long loop-mode session no longer holds a working set far above its live heap
- Timed to stay unnoticed — the one stop-the-world compaction piggybacks on world-load, and the periodic native trim never suspends the UI or competes with a live combat round

## 1.98.0

- Last-known encumbrance now persists per character (saved on profile write, restored on load), so a fresh session starts with the real carry-weight bracket instead of Unknown
- Travel-cost estimates and hop-timing calibration tag the correct bracket from session start rather than waiting on the connect-time `i` — which never fires on a manual login or a hangup-suppressed relog

## 1.97.0

- Dark-room hunt diagnostics: the settle-gate log now reports whether each window ended on a revealed pursuer (with the reveal-lag in ms) or expired empty, so a capture shows the true reveal-lag distribution and the per-room cost of an empty dark room
- Combat idle-stall watchdog log now names how long the gate was held, how long it sat idle, and what last counted as activity — distinguishing a post-kill idle release from an unmatched-attack-line pattern gap

## 1.96.2

- "leave party" typed mid-loop no longer stalls a dark walk: the client stops misreading the phrase as a text-exit move that jammed the room-tracker's pending queue after a single step
- bug reports addressed: paradigm-20260722-111523

## 1.96.1

- Dark-room roster no longer accumulates: each dark advance resets the occupant list (keeping only the mob we're actively fighting), so pursuit arrivals stop piling into hundreds of phantoms that blocked engagement and stalled the loop 30s a room
- bug reports addressed: paradigm-20260722-104504

## 1.96.0

- New Session Stats → Players Seen window: logs every player spotted (also-here match, walk-in, or a failed sneak you notice) with timestamp, where (room name + map/room), who, and total times seen
- Players Seen data is per-character and persists on the profile; a Clear history button wipes it
- Transaction history "Time" column is now "Timestamp" and shows the date too (ddMMMyy HH:mm:ss)
- Quest seed: Phoenix Feather guide adds an optional "buy rafts for you + party members" step before `use potion`
- Dark-room hunting now settles a short beat after each move so monsters that reveal on entry get engaged, instead of the loop racing past the fight and double-firing moves
- bug reports addressed: paradigm-20260722-024841, paradigm-20260722-024915

## 1.95.0

- New default keybinds: Alt+H connect/disconnect, Alt+M navigation, Alt+V/B/N movement start/pause/stop, Alt+L backscroll, Alt+S capture, Alt+C conversation; F1 workshop, F2 spell book, F3 game data, F4 program log, F5 wire inspector (profile + quit shortcuts unchanged)
- Party, Session Stats, and Settings have no default shortcut now — F3 opens the Game Data Browser and the function keys are reserved for the editor/browser windows; all three stay on the toolbar/menu and a chord can be assigned in Settings → Shortcuts
- New default toolbar: connect, disable hangups | navigation, movement start/pause/stop | party, backscroll | all-auto plus auto combat/nuke/heal-rest/bless/get-items/get-cash/sneak
- Default auto engines now boot on: combat, nuke, heal/rest, bless, get-items, get-cash, sneak (light/hide/search default off)
- Existing profiles are migrated to the new keybinds + toolbar layout on next load; their auto-mode settings are left untouched
- Game Data Browser hotkey (F3) now toggles the window closed on re-press, matching every other panel
- "Manage" window renamed to "Navigation Management"; double-clicking a loop / Auto-Lair now runs it (was edit)
- Navigation Management rows reordered to Run · Load · Edit · Delete, and Auto-Lair setups gain Run / Load actions (were rail-only)

## 1.94.0

- Item Finder reorders columns to the item kind it's showing: an all-armour view leads slot, name, type, level, enc, ac, dr; an all-weapon view leads name, type, level, str, dmg, swings, hit magic, enc
- Item Finder hides the Slot column in an all-weapon view (every weapon shares the Weapon slot)
- Item Finder's Swings (W. Spd) column now shows the weapon's raw speed alongside the modelled swing count, e.g. "2.3 (30)"
- Navigation window reopens in the collapse state you left it — fixes the side-panel toggle resetting to expanded and clamping the saved (narrower) window size back to the expanded minimum

## 1.93.0

- Dark-room auto-combat now follows a party leader: a "moves to attack <monster>" announce injects that monster so we engage the same round instead of idling until it swings at us
- On Paradigm, an @where sent while our position is unknown now fires `rm` to re-fix our location from the game, then replies with the real room instead of "Location unknown"
- Realm Rankings no longer prunes the board when you view a smaller list: the table merges the most-recent reading per hero, so a "top 10" of a captured "top 100" refreshes the leaders without dropping ranks 11+
- A view is only treated as a cap when a numbered request comes back short (asked top 100, got 10 = capped at 10); choosing to display fewer retains the rest
- The widest real board is pinned in capture history so a run of small views can't evict it
- Reconnect auto-rejoin now fires @comeback on the first in-game prompt instead of the first room display, so a dark room can't defer it into a spurious @comeback when a light later reveals the room
- bug reports addressed: paradigm-20260721-162758, paradigm-20260721-192342, paradigm-20260721-194551, paradigm-20260721-203734

## 1.91.0

- Auto-Lair travel cost gains a realm-aware "Automatic" mode, now the default: ParaMUD runs the game's movement-speed formula against live carry weight + worn quickness; stock realms use the measured encumbrance hop-time table
- Stock encumbrance hop times reseeded to measured two-band timings — ~0.7 s (None/Light/Medium), ~1.7 s (Heavy/Encumbered)
- Movement Speed calculator is realm-gated: ParaMUD keeps the interactive solver, stock shows a static two-band findings card
- Walk-to status now reads "step X of Y, N steps / ~Ts to arrive" — remaining-route ETA surfaced in the navigation label and program log
- ETA sums the per-hop travel estimate and, when auto-combat is on, a 5 s/monster dwell for every lair room crossed
- Bug report captures the active travel-cost model and its per-hop estimate

## 1.90.0

- New "Realm Rankings" calculator in the Workshop Calculators tab: captures the realm's `top N` heroes off the terminal and adds a derived XP/HR column
- Captures are stored per-BBS, so every character on the same board feeds and reads one shared history
- Purely player-driven — run `top <N>` in-game (or press "Parse Toplist") and the block is snapshotted passively; no auto-polling
- A re-capture with no experience or roster change is discarded, so the history keeps only captures that move the needle
- XP/HR is measured against the most recent prior capture that actually changed for that hero — an idle reading is skipped and the rate reaches further back
- Each XP/HR carries a trend arrow: green ▲ when the grind sped up versus the previous interval, red ▼ when it slowed
- Each rank shows its movement since the last capture — green (+N) climbing toward #1, red (-N) sliding down
- Rate is figured by first name (last names change, first names don't); a class change or an experience drop is flagged as a likely reroll in the program log
- List-cap aware: a departed name is only flagged as gone when the board is complete or its last-known exp cleared the shown cutoff, so an overtake at the bottom of a capped board isn't mistaken for a reroll
- History is capped at the 5 most recent captures; the oldest fall off
- Table columns are sortable largest-first (one click puts the top scores on top, a re-click flips it) and auto-size to their widest value with centered headers, in the in-game color scheme (green Rank/Experience, gold ranks, cyan names, magenta class, grey guild) on a black background
- Class Filter dropdown narrows the table to a single class off the loaded game data; "No Filter" (the default) shows every hero
- Sea-captain docks now surface a right-click "Use Teleport" item to their arrival port, matching the map's teleport glyph
- bug reports addressed: stock-20260720-230037

## 1.89.1

- Auto-collect now grabs an entire stacked ground pile: a survey count ("You notice 5 piece of amber here") sends one `get` per unit instead of one item per room re-display
- The MaxToGet cap and encumbrance ceiling still apply per unit, so a stack is taken only up to the cap or carry limit
- A stacked item whose name starts with a denomination word ("2 gold key") is no longer mistaken for coin: the item table settles the cash-vs-item call, so it's looted instead of skipped as cash
- bug reports addressed: paradigm-20260720-153216

## 1.89.0

- Navigation can now route through sea-captain boats: a walk whose goal is cheaper (or only) reachable by a `secure passage` sailing walks to the dock, sails, then walks from the arrival port
- Boat sailings are discovered from each realm's room-command data (never hardcoded), gated on every party member's level and copper fare
- The sail is one party-split step (same relay as a chime teleport); the voyage fails out if the captain refuses boarding an under-level, too-poor, or un-attuned member
- A sea-captain dock now shows the teleport glyph on the map — a `secure passage` is a delayed teleport to a distant shore
- A boat that's the only crossing is no longer hidden behind a bare "no path" when a member can't cover its level or fare: the walker plans it anyway and warns the captain may leave a member behind
- The sail is timed from its transit-spell rounds; while sailing, the Navigation top bar reads "Sailing the high seas, reaching <place> in mm:ss" and reverts to normal walk status once you land

## 1.88.0

- Party-impassable level-gate routing is now always-on (the opt-in Settings → Other checkbox is gone); a following party still routes around a `(Level: MIN to MAX)` gate it can't clear rather than stranding a member
- A member's exact level (from `@level`) is now timestamped; readings older than 24h are treated as stale
- When a planned walk actually crosses a level gate, `@level` is re-probed for any unknown or stale member (route-scoped + debounced, mirroring the toll `@wealth` warm)
- Bug report now lists each party member's level estimate (exact + age, or title band) and the folded party level window

## 1.87.0

- Settings → Cash + Items "Keep on hand" is now a single raw wealth value (copper farthings) instead of five per-currency fields
- Depositing sends the excess as `dep <copper>`; stashing decomposes it into lowest-denomination-first `hide N <coin>` commands, leaving the fewest coins on hand
- Settings → Health: HP and Mana / Kai thresholds stack vertically so the tab no longer opens with a horizontal scrollbar
- Settings → Health: pre/post-rest command boxes are left-aligned at a sensible width instead of stretched to the pane's right edge

## 1.86.0

- Settings → General "Default task" enabled: pick Begin looping / Begin Auto-Lair to auto-start a saved loop or lair on game entry (Do nothing keeps today's idle behaviour)
- Startup task routes to the nearest waypoint first, just like Run in the Navigation window; starts even with all auto-engines off
- On a reconnect where you had a party, the startup task waits your "if leading, wait" window first so the party can reform
- Loop / Auto-Lair pickers list the active game-data set's saved names and keep a saved reference even if it isn't in the current set

## 1.85.0

- Settings → General: Auto-Train now listed in the "Auto-Engines enabled on start" section (mirrors the Auto-Trainer tab's master toggle)
- Settings → General: Auto-Train added to the "Re-enable on reconnect" section

## 1.84.0

- Settings → Talk: new "Look back when a player looks at us" toggle — mirrors a `look` back when the game shows "&lt;name&gt; is looking at you." (skips self, includes party)
- Settings → Talk: new "Look at players to learn/update their inventories" toggle — looks at each non-party player who walks into the room (skips self and party)
- Both default off, sit next to "Greet players when first met"
- Settings → Talk: removed two redundant help-text captions (master kill-switch, @party disable)
- Action menu "Auto Search" toggle now enabled and wired to the live engine (was stuck disabled with a stale tooltip); separator above Auto Train removed

## 1.83.0

- Navigation window gains a collapse/expand toggle beside the search box (▶ collapse the panels / ◀ bring them back)
- Collapsing hides the search box, Selected-Room readout, action buttons, the display-toggle chips (Lairs/Shops/Spells/Legend), and the whole right-hand nav rail, and lowers the window's minimum width and height so the map can be dragged smaller

## 1.82.0

- Navigation map button bar shows "Current room" and "Selected Room" map/room readouts side by side between the Legend and Save chips
- Lairs chip is now a three-stage toggle: uniform colour → respawn heat-map → off
- Heat mode colours each lair by its 30-second respawn bucket — 30s red, stepping through the spectrum to 5min purple, longer lairs fading toward black (the game's slowest lair)

## 1.81.0

- Terminal font picker now lists every monospace font installed on the system, below the two bundled faces
- Proportional fonts filtered out (Latin advance-width probe), so a picked font can't mangle the fixed cell grid
- System fonts persist as their bare family name; a system copy of a bundled face is de-duplicated from the list
- Font catalogue is pre-built off the UI thread at startup, so opening Settings no longer stalls on the font scan

## 1.80.0

- Path-item auto-obtain simplified to one per-item toggle — the separate buy / drop-source / party-provision sub-checkboxes are gone, folded into a single "auto-obtain for path"
- Party path-item provisioning now acquires a per-person quota (enough for every member), not just one, redistributing from members who already carry spares
- Path-item shop router withdraws from the bank before buying when cash on hand is short but the bank covers it
- Route picker gains a "send it" card to walk a gated route without acquiring; a sole item/ticket-gated route now surfaces in the picker instead of silently aborting
- Desert/drown hazard buff now also re-raised reactively: the game's own lapse prompt (the desert "you suffer in the heat... you need water, soon!") fires one `use waterskin` when the predictive timer drifted and the buff dropped early
- A lapse prompt with no swig confirmation — out of charges/waterskins — halts the walk instead of marching deeper into a hazard it can no longer counter
- Lapse-damage spell is derived from the checkspell chain (desert spell 712), so the re-raise keys on the active set's message record, not hardcoded realm text
- Bug report's room-hazard line now shows the derived lapse spell (whether the reactive re-raise can arm)

## 1.79.0

- Hazard rooms countered by a `use`-cast buff (desert heat, drowning) now raise the buff mid-walk — `use`s the source item on approach, re-`use`ing when its duration lapses so a long crossing spends the fewest charges
- A route blocked only by a survivable hazard is now offered in the route picker (with a "buy at <shop>" tail when the counter is buyable) instead of aborting with "a room hazard you can't survive"
- Route picker also previews a "dropped by <monster>" tail when a gate item no shop sells is flagged to source from a reachable monster drop
- Bug report shows the current room's checkspell hazard, its buff-source item, and whether one is carried
- bug reports addressed: stock-20260719-020228

## 1.78.0

- Route picker no longer walks on click — clicking a route selects it and previews its line on the map
- A Go button (bottom of the picker) walks the selected route; disabled until one is chosen
- Cancel / X closes without walking and clears the preview

## 1.77.0

- Location recovery rebuilt: when genuinely lost it reverse-walks the exact steps since the last known room while growing a multi-room footprint, matched against the map until a single room survives, then re-confirms there and reroutes
- Lit rooms are look-swept in place first — peeking every exit to fingerprint the neighbours breaks name-ambiguous twins (e.g. Darkwood Forest) without taking a step
- Dark rooms skip the useless look-sweep and dead-reckon position from the moves that actually executed
- Recovery clears the room of hostiles before look-sweeping (lit) / waits out a combat tick before dead-reckoning (dark)

## 1.76.5

- Navigation recovery now trusts a Confirmed room tracker: a loop/walk mismatch in a name-ambiguous area (e.g. Darkwood Forest) re-anchors to the known room and reroutes instead of a doomed backtrack that popped a false "Lost" dialog
- bug reports addressed: stock-20260718-155138

## 1.76.4

- A poisoned party member (the `P` flag in par) no longer gets silently demoted to midrank — a force-frontranked leader now keeps Frontrank while poisoned
- bug reports addressed: stock-20260718-145855, stock-20260718-150350

## 1.76.3

- Party window now shows your OWN poison / blindness / disease chip, not just other members' (matches par + "You feel ill.")
- A member who joins after you missed the "started to follow you" line no longer stays stuck "Invited" — a joined par row clears the invite
- Fixes a below-threshold party member never being auto-healed when they were wrongly still flagged invited
- bug reports addressed: stock-20260718-140246, stock-20260718-141002, stock-20260718-141109

## 1.76.0

- Equipment Manager gains a "Projected AC" line above the item-only Armour Class row — item AC folded with race/class innate bonuses, completed-quest rewards, configured AC self-buff spells, and the shadow property (+10, once)
- Prot-Evil rides its own "vs evil" line (1 AC/point, evil-only); VileWard noted as present in the hover tooltip (magnitude scales with the wearer's evil)
- Spell Book no longer lists weapon combat procs (%Spell) or on-kill gear (CastOnKill%) as command-cast spell sources — only genuine "on use" cast items appear
- Spell Book cast items now show the cast spell's effect inline (e.g. "(AC +10)") and render unlimited-use items as "Unlimited" instead of "-1 uses"
- Terminal right-click menu gains "Open Party" and "Open Spell Book" quick-opens

## 1.75.0

- Auto-train master toggle now on the toolbar, Action menu, and hotkey-assignable — mirrors the Settings → Auto-Trainer "Auto-train" checkbox
- Toggling it off from the toolbar/menu also clears the "Auto-train CP" cascade; the CP plan and per-trainer list stay in the settings tab
- Typing several commands separated by `;` (or `^M`) in the terminal or conversation window now sends each as its own line — same multi-step split as macros
- "Hop timing" toggle moved from Settings → Other to the Program Log window, next to "Auto-collect logs"
- Hop-timing log line now shows the carry-weight encumbrance the workshop records — weight, percent, and bracket (e.g. `240/2880 Light [8%]`)
- Navigation window's collapsible sections now start collapsed on open

## 1.74.0

- Monster Matchup gains an attack-type dropdown — Attack / Bash / Smash plus the Mystic strikes (Punch / Kick / Jumpkick), filtered to what the class can do, driving hit% / damage / swings / DPS
- Monster Matchup player-side values no longer snap back to your live gear/stats — they seed from equipment on profile load and on the Reset buttons, and otherwise stay wherever you set them
- Monster Matchup expander now starts collapsed
- Item Finder numeric columns sort highest-first on the first click (positives before negatives)

## 1.73.0

- Item Finder weapon-type filter gains an "(All weapons)" option — show every weapon, hide armour
- Item Finder slot filter gains an "(All slots)" option — show every non-weapon item, hide weapons
- Hit-magic now reads blank on armour/jewellery rows; the stat only matters on weapons

## 1.72.0

- Navigation can now reach a destination inside a random-teleport maze (e.g. the Warped Asylum), where every room shares a name so normal tracking gives up
- The maze is detected structurally — a one-way cast mouth whose interior random-teleports on every step — with no hardcoded room numbers
- After each teleport the walker relocalizes by peeking neighbours with `look <dir>` and matching a unique exit signature, then routes to the goal, re-teleporting ("reshuffling") when the goal is only reachable through another teleport
- Runs on every realm — on stock the look-sweep is the only tool, while on Paradigm the solver relocalizes with `rm` (an authoritative position query whose room numbers stay distinct even though every asylum room shares a name) and never looks at all: every teleport landing and every plain step re-locates by `rm`, which also pinpoints the dead-end Padded Cells the look-sweep can't disambiguate
- Paradigm's asylum pull-lever escape is treated as a one-way pocket dimension so the maze detects and routes there the same as on stock
- On stock, after each teleport the solver forces a `look` to read the landing's exits — in brief mode (the default) a room shows only its name on entry, so relocalization was keying off the room just left and desyncing at the entrance
- On Paradigm the solver waits out the teleport's own room redisplay before sending a single `rm`, and advances only on the authoritative `Location:` reply — never on a same-second move-confirm — so move+`rm` pairs no longer pile up and desync the walker into non-existent exits; a dropped reply is re-sent rather than falling back to a look
- The solver now drives the final plain route to the goal itself (ungated, like a reshuffle step) instead of handing off to the walker, so it no longer stalls on a stuck combat gate mid-maze
- Arrival at a dead-end goal room (e.g. the old man's padded cell, whose signature can't be uniquely matched) is recognized by room name on stock, or directly by `rm` on Paradigm, so the solver stops there instead of blind-reshuffling back out
- When a landing has several reshuffle exits, the solver now picks the one whose teleport spell is likeliest to land somewhere useful — each cast exit fires a different spell with a different landing pool, so it favours the pool with the most rooms it can both relocalize in and route to the goal from, instead of walking the first exit into a dead-end pool and spiralling
- bug reports addressed: paradigm-20260717-094620, paradigm-20260717-094702, paradigm-20260717-100919, paradigm-20260717-100956, paradigm-20260717-102748, paradigm-20260717-103010, paradigm-20260717-111518, paradigm-20260717-111721, paradigm-20260717-115451, paradigm-20260717-150827, paradigm-20260717-151121, paradigm-20260717-152718

## 1.71.5

- Navigation now reaches Morukai from the overworld tree base for both invited and un-invited characters: the quest-gated `go portal` is crossed as a last-resort "gateway" and the walker re-plans from wherever the cast lands (the fixed chamber when invited, the Caves of Chaos when not)
- Routing inside the Morukai cluster no longer loops down through the random portal — a deterministic path is always preferred and the gateway is taken only when no cardinal route to the goal exists
- bug reports addressed: paradigm-20260717-062940, paradigm-20260717-063059, paradigm-20260717-063236, paradigm-20260717-070404, paradigm-20260717-073104

## 1.71.0

- Navigation now recognizes a "guard door" — a pick/bash-proof door opened only by asking a stationed monster the right password (e.g. the grove shadow guard's `ask guard morukai` raising the west gate to Morukai's chamber) — and routes across it via ask-then-move instead of discarding the route
- Guard doors are gated on an untrackable quest ability, so the walker issues the ask and reacts to whether the door actually opens; every greet topic that opens the same door is offered as an alternative command

## 1.70.0

- Auto-get now re-surveys the room after a kill whose monster could drop an item you auto-collect, so a ground drop is picked up instead of left behind
- Auto-get never grabs a ground item that would exceed your carrying capacity; the "Cash" tab is renamed "Cash + Items" and adds optional Light/Medium/Heavy item weight gates, separate from the coin gates
- Encumbrance-bracket math shared between the coin and item collect engines

## 1.69.0

- Trainer room detail now lists the per-level training cost across the trainer's whole level band, priced at that trainer's own markup
- Workshop level-projection table's train-cost column now shows raw copper without thousands separators (pastes straight into the game); the exp columns stay comma-grouped
- Settings → Other adds a "Hide items when discarding" toggle — auto-discard then offloads each excess flagged item with `hide <item>` instead of `drop <item>`, and these engine hides stay out of the Transaction ledger (manual and stash-room hides still record)
- Game Data Rooms filter accepts a `map,room` coordinate (`1,1`) — comma, slash, or space all jump straight to that one room
- Item detail's bought/sold shops are now clickable — each jumps the Game Data browser to the host room's Rooms-tab record
- Item detail surfaces two more acquisition paths: `Found in` lists the chests an item drops from (with per-open odds), and `Given by` lists the monsters/rooms that hand it over via a textblock award — turn-in, purchase, or quest reward — each a clickable jump to that record
- Character Info tab moves Quest Bonuses beneath the attack accuracy/damage box, freeing the right column for the full inventory readout
- Quest Status cards now show the completion experience a quest awards on its own reward line (guide-only — it doesn't feed the Character Info bonuses)
- Weapon-flap fix: a combat-entry gear-set trigger now defers the weapon/off-hand to the combat engine while it holds a per-monster alternate-weapon override, so the Default set can't re-wear the normal weapon over the swap mid-fight
- Fallback-death fix: a kill with no per-monster death line (exp + `*Combat Off*`) is now attributed to the current target and dropped from the room roster — the survivor is re-engaged at once, ending the re-swing at the corpse and the post-kill idle stall
- `@stop` now stacks a pause on top of combat exactly like the Pause button — a route paused mid-fight stays paused after the fight clears instead of walking on (and `@rego` lifts only that user pause)
- Search-bar walk-to now rebounds to auto-following the player once the browse window lapses, matching how a pan-drag rebounds
- Crossing an up/down no longer rebuilds/refocuses the map while you're panning or numpad-browsing — the re-root defers until browsing ends
- Picking a new walk-to destination while manually paused now lifts the pause and walks there, instead of changing the destination but staying frozen
- Walker now disarms a known-trapped exit directly instead of searching it first — the exit hint already proved the trap, so the confirming `search` is skipped
- A between-round buff/heal cast that lands after the death→re-observe already re-swung now resumes the weapon on its `*Combat Off*` instead of idling a full round
- A monster that walks in under a name the game data doesn't recognize (a colour-stripped arrival like "dragon serpent") is now auto-attacked instead of stopping the walker on a mob it never engages
- Renaming the currently-running loop via Save-current now updates the navigation header at once, instead of holding the old (often loop-builder-generated) name until the next lap
- Quest seed: Phoenix Feather guide reordered (`ask morukai orfeo` moved up to follow `ask orfeo morukai`) and the missing `ask morukai return` step added before `use potion`
- Crawled quest guides (those with no hand-written seed) now auto-draft in the seed's own style: step rooms render as clickable `(map/room)` links, the player command is backtick-wrapped, a monster-sourced grant reads `kill <monster> (<drop>)` and a bare grant `obtain <item>`, and the noisy `flag(order)` prefix is dropped
- A crawled kill step now links to the room the quest places its target in (the room's NPC field), falling back to the monster's summon room — or, when it's summoned by another NPC, that summoner's room
- A crawled quest's pure flag-advance steps (an alignment ladder's automatic value ticks, story textblocks the player never directly triggers) are now dropped from the auto-draft instead of listed as an opaque "Step 31" — the guide shows only the followable actions
- A crawled dialogue step now recovers the `ask <npc> <keyword>` that reaches it — walking the textblock dispatch chain up to the NPC whose keyword branches into the step — and links that NPC's room, so a multi-NPC quest (Mandos etc.) drafts its full ask-by-ask flow instead of one bare line
- A crawled step's prerequisite / turn-in item now trails `, from <source>` naming where to get it — the chest that drops it, the NPC that hands it over (with a room link), or the room CMD reward — and a required item the step also turns in is listed once, not twice
- bug reports addressed: paradigm-20260716-095547, paradigm-20260716-095716, paradigm-20260716-101002, paradigm-20260716-123358, paradigm-20260716-124255, paradigm-20260716-124409

## 1.67.7

- A weapon's magic-hit level now sums both magic abilities (Magical + HitMagic), matching the character sheet — an inherently magical weapon (a "shimmering" longsword carrying only the Magical ability) is no longer misread as un-magical
- Fixes the walker stalling "un-actionable" against a monster its magical weapon could actually hit, and the spurious auto-swap to an alternate weapon
- Door-key possession check now strips the count prefix on key-ring entries ("2 black serpent key"), so a key held in multiples is recognized as carried instead of triggering a spurious floor "get" before "use"
- bug reports addressed: paradigm-20260715-235300, paradigm-20260715-222258

## 1.67.5

- Root-cause fix for the stuck "Fighting" chip: after a fallback death empties a room, an empty room re-displays with no "Also here:" line so the classifier fired no observation — the combat gate hung forever, re-displaying the empty room on a loop
- The idle-stall watchdog now auto-recovers in a single step: once the gate has been held ~6s with no combat activity it sends one resync probe and force-clears the stuck gate in the same beat (no manual Reset States needed)
- Watchdog moved onto the 1s heartbeat instead of the coarse 5s combat tick, cutting total auto-recovery from ~10-15s down to ~6s
- Optimistic clear self-heals: if a monster actually lingered, its re-displayed "Also here:" re-asserts the gate a beat later
- Reset States still force-clears combat state too, as a manual escape hatch
- bug reports addressed: paradigm-20260716-011443

## 1.67.4

- A "look &lt;player&gt;" no longer arms room-peek suppression — only a "look &lt;direction&gt;" does, since only that renders an adjacent room
- Fixes the post-teleport movement stall: after a party-splitting "go hole", the trap-delegation race-probe (`look <member>` on re-join) was eating the walker's next-step room confirmation, freezing the walk until a manual room re-display
- Party-splitting-teleport reform now suppresses the trap race-probe look entirely — no member looks during that evolution
- Reform adds a fixed 2s settle then a single room re-display, a backstop that reforms a member who teleported in ahead of us and whose arrival we never witnessed
- bug reports addressed: paradigm-20260716-005420

## 1.67.3

- Kills detected only by the fallback path (exp + *Combat Off*, used when the monster's death line isn't in the active dataset) now force an immediate room re-display instead of stalling ~5s for the next combat tick
- Fixes the post-kill freeze and the wasted first swing at an already-dead mob before the surviving monster is engaged
- The "par polling delays re-attack" symptom was the same ~5s stall coinciding with the 5s party-poll cadence — resolved by the above; the party poller is unchanged
- bug reports addressed: paradigm-20260716-003144, paradigm-20260716-003531, paradigm-20260715-223821

## 1.67.0

- Outgoing telepath chip now reads "TELE→" (arrow trailing) so it mirrors the incoming "←TELE" and the two directions are distinguishable at a glance
- Realm-event chip and filter are now a red "SERVER" chip / "Server" checkbox, matching Paradigm's server PvP notices

## 1.66.9

- A flee-if-below trigger of 0 now disables fleeing on that pool instead of firing at 0 — a caster with "run if below mana" set to 0 no longer bolts off the loop path the moment mana bottoms out, which had relocated the character and then failed the lap to Idle
- bug reports addressed: paradigm-20260715-183717

## 1.66.8

- Idle-stall watchdog re-checks a quietly-cleared room after 6s instead of 12s — when combat-end goes unrecognized (room cleared, no further combat lines), the walker forces the resync re-display a round sooner, wasting 1 round instead of 2

## 1.66.7

- Loop no longer fires a phantom attack at an already-cleared room after a heal — a kill's *Combat Off* landing the same round as a between-round cast (mihe) is no longer misread as the cast's interrupt, so the resume can't re-attack a corpse from a roster the kill's re-display hasn't cleared yet
- bug reports addressed: paradigm-20260715-181944

## 1.66.6

- Loop no longer moves a room or two then fails out to Idle — a kill's forced room re-display and the gate-resume no longer both advance the same step (which had sent the next move from the stale room and failed the lap)
- bug reports addressed: paradigm-20260715-174119

## 1.66.5

- Party @wait arriving as combat ends no longer leaks the loop's next move past the wait — the walker holds formation
- Combat gate no longer hangs the walker "fighting" an empty room after a final kill that skipped the room refresh; a watchdog forces a re-display to resync
- Party heals skip a re-invited member that hasn't reported vitals yet, so a relogged ally no longer draws spam-heals at a phantom 0% HP
- Between-round cast (e.g. mihe) whose resync dropped the target now re-attacks the same round instead of idling one
- bug reports addressed: paradigm-20260715-162125, paradigm-20260715-162423, paradigm-20260715-162916, paradigm-20260715-163553, paradigm-20260715-163947

## 1.66.0

- Cast-teleport pocket areas (the Warped Asylum and its kin) no longer overdraw the map that houses them — the one-way cast entrance shows as a spell-wall bar on the cell divider plus a directional arrow, and the pocket lays out in full only when you're standing inside it
- Cast-on-walk exits (a spell fires as you move) are marked with a short perpendicular wall glyph in the spell colour, drawn between the two rooms
- Navigation no longer routes through random-teleport exits — their landing is unpredictable, so the walker prefers a deterministic route and only crosses cast exits with a fixed destination
- Trap disarm now advances past a successful search when the walker triggered it — direction matching normalizes both the game's reply and the walker's long-form direction, so a found trap ("You found a trap to the southeast!") no longer stalls in search and never disarms
- Trap-disarm capability is now inferred from the character's race and class via game data — when the Traps value hasn't been captured yet (freshly loaded profile, or a new character), a class/race that grants the Traps skill still lets the walker self-disarm instead of walking through the trapped exit
- Bug report captures the parsed Traps stat and whether disarm capability was inferred from class/race, alongside canDisarm
- bug reports addressed: paradigm-20260715-131801, paradigm-20260715-132150

## 1.65.0

- Auto-combat re-issues its last attack when a swing fumbles under confusion, so a confused character keeps fighting instead of silently losing attacks until manually re-sent
- Guard-aware retargeting: when a monster is shielded by guards ("<guard> moves to protect <target>"), combat re-attacks the intended priority as each guard falls instead of stalling once the last guard dies
- Conversation and transaction history reload from the persisted session logs on reconnect, so prior-session chat and ledger entries reappear instead of starting empty
- Up/down searchable hidden exits now retry and reveal correctly — the vertical search-miss line ("nothing different above/below you") is recognized like the cardinal form, so up/down searches no longer stall the walker
- Backscroll search / Find Next now walks newest → oldest (bottom to top), matching the window's orientation, instead of oldest → newest
- `walk to` now routes through single-destination CMD teleports (`go hole` / cast-teleport hops) — modeled as routable map edges, level-gated like any exit, and drawn as a gap into the portal room then out its far side rather than a line across the hop
- Blocked-route message now names the item(s) you're missing when every route depends on one you don't carry, instead of a bare "a required item you're missing"
- Navigation window header reorganized — engine badge / activity chip / status text share the top row with the search box pinned to its top-right corner, and the display-toggle + action chips drop to their own row
- "Collect after combat finished" now defers currency the same as items — ground / corpse / notice cash is queued while the room still holds hostiles and collected on room-clear, instead of picking up between kills
- Party-splitting teleports that fully disband the party (`go hole`) now reform on the far side — the deferred re-invite survives the disband and fires on each member's plain "walks in from nowhere" arrival, so the walker holds for the reform instead of leaving without the party
- Navigation rail's Loops + Auto-Lairs folders now start collapsed instead of expanded — the compact rail opens tidy each time, and any folder you expand stays open across refreshes
- Collect-after-combat re-surveys with a bare `look` when another player is seen grabbing deferred ground cash — the stale per-pile counts are refreshed before the post-combat flush, so it collects what's actually there instead of firing rejected gets ("You don't see 7 gold crown here.")
- Party-split teleport (`go hole`) reform now waits for a member's through-the-hole "from nowhere" arrival before re-inviting — a cardinal follow-in the staging room no longer fires the invite early ("You don't see <name> here."), so the group reforms on the far side
- The `train stats` / character-creation form now blanket-blocks background automation — while the form owns the keyboard, a single engine-send hold silences every engine (par HP poll, @health nag, the @heal-driven poll, combat, casting, auto-get, chat replies) so nothing can leak into the form's first field (Family Name / last name); only the user's manual input and the auto-trainer's own CP allocation reach the form. Fixes a stray `par\r` overwriting the character's last name on realms whose cursor-positioned stat box never shows the "Point Cost Chart" marker
- bug reports addressed: paradigm-20260714-093614, paradigm-20260714-115526, paradigm-20260714-121106, paradigm-20260714-163356, paradigm-20260714-164946, paradigm-20260714-231638, paradigm-20260715-002959, paradigm-20260715-092858

## 1.64.0

- Party-wealth probe now logs each member's reply as it arrives — the interpreted copper value (or "wealth unknown") alongside the verbatim reply — so a program-log read confirms every member's response was parsed correctly, not just the final replied/known tally

## 1.63.0

- Bug reports now capture the navigation engines in a dedicated section — the point-to-point walk engine (live target, step progress, next direction, and the last stop/failure reason), the door / hidden-exit / trap obstacle handlers mid-request, and the path-item shop/hunt detour state with outstanding route-item needs

## 1.62.0

- Transaction history now records where each offload happened — a bank deposit notes which bank (room name + map/room), and a stash notes which room hid the loot, shown as a muted second line under the entry and appended to the persisted transactions log

## 1.61.0

- New **Reset States** action (Action menu, terminal right-click, and a bindable/toolbar-promotable shortcut) — clears my own stuck ailments, party-wait signals, and the movement holds they drive, returning me to an idle, unafflicted state
- Fixes a phantom "waiting — confused" nav pause: a confusion wear-off now clears every effect that shares the generic "You are confused!" line, so a monster confusion carrying its own specific wear-off no longer strands the flag (and the nav hold) active
- bug reports addressed: paradigm-20260714-101922

## 1.60.0

- Transaction history now records manual bank deposits and stashes, not just the app's automated ones — a hand-typed `dep`, `hide <coin>`, or `hide <item>` shows up in the ledger like any auto action, sourced from the server's own confirmation echo
- Each deposited denomination and each hidden coin/item lands as its own chronological ledger row
- Log pane gains an "Auto-collect logs" checkbox (default off) — the program, memory, and combat-trace files are only written to Data/Logs while it's on, so a normal session leaves nothing on disk; persisted per-character
- Conversation window now opens scrolled flush to the newest message instead of stopping short of the bottom
- A multi-word monster with no flavour prefix (e.g. a lair boss) is classified off the Monsters table instead of landing as Unknown in the room roster
- A party member on a different client whose @wealth reply lacks our copper tally is now understood — coin phrases like "26 platinum pieces, 4792 gold crowns" fold to a copper value for the toll-gate check
- A lever-raised gate that renders as "gate" rather than "door" (e.g. "open gate north") now registers its live open/closed state, so the walker skips the door FSM on an already-raised gate instead of stalling
- A guardroom tooltip now names the gate its lever controls (e.g. "pull lever → Inner Gate (1/1331) north exit"), so a remote lever room no longer looks inert
- bug reports addressed: paradigm-20260714-085920, paradigm-20260714-090507, paradigm-20260714-091000, paradigm-20260714-091244

## 1.59.0

- Lever-opened doors are now walkable: a plain/locked door that a lever in another room lifts (annotated with action cells) is promoted to a lever exit, so the walker detours to pull the levers instead of routing around or bonking the closed door
- A hidden exit whose unlock action needs a held item (e.g. "hold up amber talisman") is now treated as an item gate — the walker routes around it or plans to fetch the item when it isn't in hand, and the room tooltip names the required item
- Our own confusion now pauses navigation locally: a confused leader or solo player holds their walk / loop / auto-lair (and lights the self chip) until it clears — the leader/solo analogue of the @wait a confused follower telepaths; honours the Ignore Confusion setting
- A knockdown now pauses navigation instead of hammering the server: while held ("flat on your back") the walker holds and resumes on "You get back on your feet.", and the flat-on-your-back refusal is recognised so an in-flight move can't strand the tracker
- Long chat messages that wrap across terminal lines are stitched back into one logical line, so the Conversation window captures the whole message instead of just the first row
- Corrected Chancellor Annora's quest-step room in the seed data (1/3333 → 1/1333) so the alignment/quest walkthroughs point at her real location
- bug reports addressed: paradigm-20260713-233737, paradigm-20260714-002413, paradigm-20260714-001001

## 1.58.0

- A key-locked door is now recognised as passable when the required key is on your key ring (not just loose in your pack) — the walker no longer falls back to the pick-only alternative and false-blocks a route you hold the key for
- A blocked walk names the actual obstacle — a locked door, a missing item, a level window, a toll, a class hall, or a room hazard — instead of always reporting "level, toll, or class"
- A toll no longer routes the party around it just because a follower's wealth is unread: unknown followers are @wealth-probed and the toll blocks only when someone is confirmed short
- bug reports addressed: paradigm-20260713-223929

## 1.57.0

- Auto-buff is now suppressed in rooms whose cast-on-enter spell strips buffs (RemovesSpell / DispellMagic) — no more burning mana re-casting a blessing the room tears straight back off every tick (e.g. the Crypt's "negate magic" halls)
- Party window tags the self row by the parsed in-game character name instead of the profile label, so a profile named differently from the character no longer spawns a phantom party entry or whispers yourself
- Auto-lair recognises a room clear and advances to the next lair instead of stalling after the first — a self-supersede stop was misread as an external move and re-armed the same walk ~1×/sec
- A door opened by levers/actions in other rooms is now pulled at the right time: the walk detours through the action rooms first (anchored at the approach room nearest them) before checking the door, instead of walking to the closed door first and wasting the trip
- Follower @wait/@ok no longer flap — @ok is held until both HP and MA reach the full rest ceiling, decoupled from the movement floor that releases at trigger+1
- A directed say ("Name says (to you) …") is now captured in the Conversation window's say channel (and a directed @-command still routes) instead of being dropped
- @reset from an active party member is accepted without an AlterSettings grant — it's a party-rhythm coordination signal, not a settings change
- A mid-send socket drop (e.g. the party poller ticking after a disconnect) no longer crashes the app with an unobserved task exception
- Navigation rail reserves a bottom buffer so the last loop / Auto-Lair row can't read as cut off under the Manage footer when scrolled
- bug reports addressed: paradigm-20260713-105825, paradigm-20260713-173953, paradigm-20260713-195552, paradigm-20260713-220904, paradigm-20260713-222201, paradigm-20260713-222618, paradigm-20260713-225011

## 1.56.0

- Clicking a saved GOTO favourite now stages it as the queued destination (map pans, route preview draws, Run arms) instead of immediately walking there — hit Run to go or the X to cancel, same as picking a room from the search box
- Staging a favourite no longer stops a running loop / auto-lair on its own; that only happens when you commit with Run
- All three user walk-to paths — map right-click, search box, favourites — now run through the same engine: committing a search-box or favourite destination with Run offers the free-vs-shortcut route picker when a shorter gated route exists, just like the map right-click already did
- When a shortcut needs a carry/ticket item the walk will auto-buy, the route picker now names the shop it will detour to (e.g. "a raft (buy at General Store)")
- Loop circuits now search-and-reveal a hidden exit mid-lap instead of failing out when a leg crosses one
- A monster that breaks off and flees on its own ("scuttles out to the west!") now clears the fighting chip and combat gate, like a dragged-out mob already did
- Stop now wipes any auto-lair markers off the map (was only cleared by re-toggling lair mode)
- A keyed door whose key is lying on the room floor is now grabbed (`get <key>`) before the `use`, instead of blindly trying to use a key not in inventory
- bug reports addressed: paradigm-20260713-174151, paradigm-20260713-193205, paradigm-20260713-174024, paradigm-20260713-195905

## 1.55.0

- Game-data catalogues (Messages, Monster Messages) now reload in one shot — a set switch rebuilds each subscriber's index once instead of once per record (~1100× at startup), so startup and set switches settle faster
- Map layout cache is now bounded to 32 most-recent origins (LRU), so a realm-touring session can't grow it without limit
- Memory log gained committed / gen2-size / LOH-size / LOH-frag / POH columns so a future capture can tell a managed-heap leak apart from GC working-set ratcheting

## 1.54.0

- Conversation window and Transaction history now persist to rolling per-character logs under Data/Logs (`<char>.<bbs>.talk.log` / `.transactions.log`), surviving restarts and the in-memory line cap
- Clear chatlog and the Transaction-history Clear button also wipe their log file
- Settings → Talk: Log conversations / Log transactions toggles and a shared line-limit picker (default 2000)
- Removed the Conversation window's Export chatlog menu item — the always-on log replaces it
- Settings → Talk: Conversation window font and size pickers, with the current row font/size tagged `{default}`
- Settings → Talk: per-channel accent and message-text colour overrides for the seven Conversation channels, picked with a visual colour picker (no hex code needed), with per-slot Reset to the theme default
- Selecting a recently-used profile no longer strands the File menu flyout at the window's old position — the profile load (and its window reposition) is deferred until the menu closes
- CP earn math no longer over-pays at decade tops (level 10 counted 15 CP instead of 10, level 20 counted 20 instead of 15) — the allocation plan can no longer offer a stat point the level's CP can't actually afford
- Auto-train now applies the CP plan on Paradigm's cursor-drawn stat box — the replay fires off the `train stats` command signal instead of the marker row that never scrolls there
- A train run whose trainer screen never opens keeps the CP plan rows instead of clearing them
- Auto-cast (bless / heal / cure) is held while the train-stats screen owns the keyboard, so a spell can't type its letters into the character-name field
- bug reports addressed: paradigm-20260713-104450

## 1.53.0

- Memory footprint is now sampled once a minute to its own Data/Logs/{ts}-memory.log (working set, private, managed heap, GC heap, fragmentation, collection counts) — kept out of the program log
- Session Stats per-hour rates (kills, exp, currency) now measure over a rolling window capped at 4 hours, so an all-night loop reports its recent pace instead of the whole night blended — the kill/exp histories are trimmed to that window so they no longer grow unbounded
- Party window disposes its view-model on close, releasing its subscriptions to the app-lifetime party state

## 1.52.0

- Navigation loop / Auto-Lair and GOTO favourite rows hug the rail edge — reclaimed the tree's fixed left chevron gutter
- Nav loop / Auto-Lair Run buttons no longer sit under the overlay scrollbar (right inset added to the trees)
- Character Info encumbrance shows the carry-load percent beside the bracket word; the label is shortened to "Enc"
- Punch / Kick / Jumpkick combat rows show only for classes that innately grant the strike (Mystic), not any character with a trained Martial Arts skill
- Navigation no longer stalls on "The door was not locked." mid-breach — the door is taken as unlocked and opened regardless of which verb (bash / pick / use-key) was in flight
- Spell Book cast-on-use items show each item's level requirement and are ordered by it, lowest first
- Bless-slot dropdown now lists the class's unlimited-use cast-on-use items (as `#item` tokens showing the cast spell, level, and mana), gated to items usable at your level — pick one to auto-schedule its `use` buff

## 1.51.0

- Item Finder surfaces more per-item stats — attribute (+STR/INT/…), min & max damage, spell-damage, resists, and skills (stealth / picklocks / traps / …), plus carry weight and light — as filterable columns
- Level Projection tab adds a per-level "Train (copper)" column showing the cheapest eligible trainer's fee to reach each level
- Character sheet shows the encumbrance bracket word (None / Light / Medium / Heavy / Encumbered) beside the carry weight
- Equipment Manager's bonus panel refreshes the instant an item is picked from a slot's dropdown, not only on blur
- Backscroll window ends at the live screen — on open it appends the current on-screen rows after the scrolled-off history
- A room monster with an unrecorded flavor prefix ("vicious kobold") is now recognized via the Monsters table so auto-combat engages it; the log flags the missing prefix and its double-click opens the monster's record
- Auto-train on Paradigm (level-less "train to the next level" wording) now applies the CP allocation plan and trains stats instead of resuming early
- A door that shuts in your path ("The door to the <dir> just closed.") reverts the pending move so the next attempt routes through door handling instead of bonking the closed door
- Player workshop drops the duplicate coins/wealth block from the bottom Inventory box (already shown under character stats)
- Currency get/drop commands name the coin in full (silver noble, gold crown, copper farthing, platinum piece, runic coin) so a bare "drop 1 silver" can't ditch a like-named item instead of the coins
- bug reports addressed: paradigm-20260713-025755, paradigm-20260713-033207

## 1.50.0

- Health "Run if below" mana threshold now triggers a flee — out-of-mana casters run, auto-resuming only once both HP and mana recover
- Turning auto-combat off mid-fight sends a "break" before releasing the walker, when "Break combat if running" is checked
- Custom board disconnect line now logs under the conversation window's realm category, not just the party roster
- Navigation loop / auto-lair scrollbar no longer covers the per-row Run button

## 1.49.0

- Item Finder gains an Attack-type picker (Attack / Bash / Smash / Punch / Kick / Jumpkick); the Swings column recomputes per type — Bash halves, Smash locks to one — and the martial-arts strikes add a bare-handed attack row
- Item Finder Slot dropdown drops its redundant Weapon entry (the Weapon-type filter already isolates weapons) and now sits below Armour type
- Item Finder hides worn-but-limited-use items (lights, potions, containers, signs, keys) that only matched a slot by coincidence — only real armour and weapons remain
- Item Finder wrist / finger slot labels drop the "(1)" position tag that carried no meaning there
- Equipment Bonuses' Hit Magic now reflects only weapon-granted hit magic, matching its per-item contribution list

## 1.48.0

- Game Data monster records now show each dropped item as a clickable chip that jumps to the item's record in the Items tab
- Settings → General gains a terminal font-family + font-size picker (per-character); MX437 and size 16 are marked {default}
- Terminal font size relocated from the per-BBS Display tab to the per-character General tab, so the font choice follows the character
- Default item seed curated: only a hand-picked list auto-collects (with per-item caps) or auto-discards — every other item is left unmarked
- Chests/containers and Leo's steel key auto-collect by default; junk gems (azurite, agate, moonstone, …) auto-discard
- Auto-collect honours each item's Max-to-get cap, counting key-ring keys, instead of grabbing every copy in a room
- Existing cannot-be-taken and loyal-item flags preserved; stale auto-buy / auto-sell / auto-stash defaults cleared
- Dead "Auto-find" checkbox removed from the item editor
- A door that shuts mid-combat no longer traps the walker/loop bonking a "closed door" — the refusal now re-opens it
- bug reports addressed: paradigm-20260712-234614, paradigm-20260713-000204

## 1.45.1

- Renaming a BBS now moves its whole folder — nested character profiles, saved logon-nav steps, and passwords survive instead of being wiped and recreated empty
- The rename re-keys each character's per-BBS credentials, so logon-menu nav and password lookup keep working under the new name
- Recent-profiles list and the "import logon steps from another character" picker now follow the renamed BBS instead of showing the vanished old name
- bug reports addressed: paradigm-20260712-231015

## 1.45.0

- Conversation window logs paradigm's server PvP announcements (any "Server PvP Message: …" line, e.g. "X just killed Y!") as a red SERVER entry under the Realm filter; realm-gated so only paradigm realms surface it
- CURRENT NAV's walking action line now reads "Walking to (map/room) - Name on step X of Y, remaining Z" instead of just the destination
- Main status bar's walk-to readout no longer trims the destination — the room-name slot sizes to its content so `C/D/Steps` always fits

## 1.44.0

- Auto-light equips a carried light one room ahead — stepping toward a room the map knows is dark lights it before the move, so it renders on arrival instead of a blind step or two later
- One-room lookahead only, so a light's burn timer isn't spent early; the reactive can't-see path still covers unmapped rooms
- Main status bar shows a walk-to readout while travelling — `C: map/room  D: map/room  Steps: <remaining> - <exp/hr>`; a loop keeps this readout while approaching its start and only switches to the lap counter once it begins cycling
- CURRENT NAV lists the walk-to steps and the loop's own steps together while approaching, then collapses to just the loop steps once the walk-to finishes
- CURRENT NAV's description line moved up next to the "Navigation" title as a plain-English action line — "Walking to (map/room) - Name then looping <loop>" while approaching, "Looping <loop> - step X of Y on lap Z" while cycling
- A monster dragged out by fleeing players ("<name> exits the room to …") now clears the fight — combat state, the fighting chip, and the paused walker all resume instead of hanging while the client swings at empty air
- bug reports addressed: paradigm-20260712-211917, paradigm-20260712-220516

## 1.43.0

- Session Stats abbreviates cash denominations in the compact total / per-hour / stashed cells — platinum→plat, silver→silv, copper→copp; the itemised tooltip keeps the full words
- `lo <dir>` / `loo <dir>` are now recognised as look-direction peeks (like `l` / `look`), so glancing into an adjacent room no longer walks the tracker onto the peeked room
- bug reports addressed: paradigm-20260712-202202

## 1.42.0

- Settings → Toolbar + Shortcuts now lists the File-menu actions (New / Open / Save / Save As / Quit) so their keybinds are editable
- Keybind-only rows show no icon and can't be added to the toolbar — only actions with a toolbar button can be promoted
- Bug report captures every built-in keybinding, flagging any that differ from the default
- Auto-deposit no longer bails out at the bank: a mid-walk route re-plan on the way there stopped aborting the reroute, so it deposits and returns to the loop as intended
- bug reports addressed: paradigm-20260712-185119

## 1.41.1

- Faster loop step-off after a cleared room — the loot settle window drops from 600 ms to 400 ms
- Navigation routes around a door the character can't pick or bash (a Bandit Keep front door needs far more strength than any build can reach), so a loop approach takes a traversable alternate entrance instead of walking into a door it can only bonk on
- bug reports addressed: paradigm-20260712-172326

## 1.41.0

- On Paradigm, a suspected position mismatch now asks the game where you are (`rm`) and re-anchors to the authoritative `Location: map,room` instead of dropping straight to the heuristic backtrack / "Lost" dialog
- The navigation engine pauses during the `rm` round-trip so the reply reports a stationary room, then re-plans from the confirmed position
- Heuristic backtrack recovery stays the fallback — used when the realm isn't Paradigm, the reply times out, or the reported room isn't in the map graph
- Bug report captures the resync state (awaiting-rm flag, request in flight, last resolved room)
- Auto-deposit fires again after a reroute torn down by an external stop — the guard re-arms instead of staying latched and looping past the deposit threshold forever
- Manually stopping a loop cancels any in-flight auto-deposit reroute, so a freshly built loop isn't yanked back toward the old route
- Carried wealth drops immediately after an auto-deposit, so a following toll gate isn't attempted on a stale pre-deposit balance
- Navigation toolbar's resume button now enables whenever the engine is paused, matching the Run entry in the navigation menu
- Shorter settle wait after a room is cleared and its loot collected, tightening the pause before the loop steps to the next room
- A fizzled self-buff no longer counts as active for its full duration — the recast timer clears on the failure so the buff re-attempts each round and holds near-100% uptime
- Auto-light torch-shop detour no longer tears itself down when it supersedes the in-progress walk — it reaches the shop, buys, and resumes the route instead of re-detouring forever
- A hand-typed `rm` on Paradigm now re-anchors the position tracker to the reported room, not only an engine-requested resync
- bug reports addressed: paradigm-20260712-154401, paradigm-20260712-155542, paradigm-20260712-155734, paradigm-20260712-160302, paradigm-20260712-160504, paradigm-20260712-162342, paradigm-20260712-164535, paradigm-20260712-165407, paradigm-20260712-170203

## 1.40.4

- Movement refusals ending in `!` (Paradigm's "There is no exit in that direction!") now clear the pending move instead of stranding the walker
- Auto-deposit re-reads holdings at the bank before depositing, so an unobserved en-route toll no longer makes it try to bank a stale pre-toll amount and bank nothing
- A player failing a sneak into your room ("You notice X sneaking in…") is no longer mis-tagged as a monster that jams the combat gate and freezes the loop
- Conversation channel-filter toggles now repopulate in one pass instead of shuddering through the whole history line by line
- bug reports addressed: paradigm-20260712-101344, paradigm-20260712-105506, paradigm-20260712-114119, paradigm-20260712-144258

## 1.40.0

- Fixed a freeze when a walk-to was queued during a loop whose auto-deposit route crossed a dark area — the reroute no longer lets two controllers drive one walker
- Auto-deposit bank runs that return through the dark now chain an errand: origin → bank → light shop → origin → resume loop, buying only the light the route needs
- The dark return leg falls through to a plain return without light when auto-light is off or no reachable shop stocks the needed light
- Bug report captures the auto-deposit reroute status

## 1.39.0

- Backscroll window now draws only the rows in view — drag-selecting and scrolling stay smooth on a deep history instead of bogging down
- Program log is teed to a rolling on-disk file (Data/Logs/{timestamp}-program.log) so a hard hang or kill leaves a post-mortem trail the in-memory ring can't
- `train stats` now switches to character-mode input the moment the command is sent, so arrow keys drive the full-screen stat box on realms whose menu marker arrives too late (Paradigm) — no longer captured by history recall
- Conversation window: auto-scroll now pins to the true bottom, the search box no longer stretches its height, and it moved above the auto-scroll checkbox so the filter row can wrap freely as the window narrows
- Spells & Ailments tab gains "Bless self while resting" / "Bless self during combat" toggles — a solo hunting loop that's rarely idle can now recast its own buffs during rest or combat instead of being starved between fights
- bug reports addressed: paradigm-20260711-235738, paradigm-20260712-093615, paradigm-20260712-100737

## 1.37.0

- Auto-deposit bank runs no longer reset session statistics on the way back to a loop — the reset fires only on a genuine first start
- Transaction history is user-owned — only its own Clear button (or connect / character switch) clears it, never a loop start or party @reset
- Transaction History window gains a Clear button
- Auto-deposit no longer wedges for the session when a bank run can't complete — an aborted reroute re-arms the gate and retries (throttled so an unreachable bank can't thrash the engine)
- bug reports addressed: paradigm-20260711-235419

## 1.36.0

- Loops now open a closed door mid-circuit — bash / pick / key it like the walker does — instead of idling on it
- Combat resumes right after a between-round heal fired the instant the fight engaged, instead of missing a round
- A fleeing player dragging the engaged mob out of the room now clears the combat gate, so the walker stops swinging at empty air
- Auto-light lights only rooms we can't see and puts the light away on entering one we can — no more over-lighting a lit town
- A burned-out light re-readies a same-named carried spare instead of leaving the player stuck blind
- bug reports addressed: paradigm-20260711-152210, paradigm-20260711-152453, paradigm-20260711-175844, paradigm-20260711-180449, paradigm-20260711-181619

## 1.35.9

- Loop no longer stalls when a room refuses entry mid-combat — sends break, waits, then retries the move
- Walker holds for combat in a dark room instead of stepping through while a mob is still engaging
- Dark-corridor drift re-anchors on a uniquely-named lit room reached through a door instead of losing position
- Route planner won't buy a ferry skiff just to shave a single step off a free path
- Who-list parses rows with freeform guild names, so the players table no longer truncates on Paradigm
- Auto-light readies a carried light the moment a dark room is seen, even off a loop or a manual step
- A readied light burning out re-readies a carried spare instead of trusting the stale inventory
- Map no longer snaps back to the player mid-browse while panning another floor
- Club seed no longer carries an auto-collect flag
- bug reports addressed: paradigm-20260711-140923, paradigm-20260711-141409, paradigm-20260711-141605, paradigm-20260711-141644, paradigm-20260711-145959, paradigm-20260711-150847, paradigm-20260711-151442, paradigm-20260711-154537, paradigm-20260711-154840

## 1.35.0

- Backscroll now shows a frozen snapshot of scrollback history from the moment it opens instead of live-appending, so it no longer lags while following a fast party leader
- New output keeps recording in the background; close and reopen to catch up with nothing missed
- The "Go to live" button is now "Jump to end" — scrolls to the newest captured row
- Last history line clears the status bar and multi-line drag-select is snappier
- bug reports addressed: stock-20260711-090329

## 1.34.15

- Character Info's Inventory box now shows the coins line and a keys list, parsed from the pack readout
- Discard currency drops are re-audited after banking, buying, or selling so stale held-cash flags clear
- Combat's "attack last" now fires only after every party melee and cast announce, under the Follow-target priority
- A "no effect" result no longer forces a manual Resume — the engine wait auto-clears
- Toolbar and nav pause controls read only the user-override tier, never engine-owned waits
- Walk-to now shows a Save→Pause chip so a queued route is visible before it starts
- A @wait-held, un-poisoned leader rests to use the downtime, and a follower mirrors the leader's rest unless it's poisoned
- Movement while blinded dead-reckons position through the room graph, re-anchoring when sight returns
- Curable-ailment on/off say pairs clear their chip authoritatively, and a @status reply pulls a fresh chip resync
- Party-window health/mana bars now align across rows regardless of which status chips a row shows
- bug reports addressed: stock-20260711-083241, stock-20260711-083306, stock-20260711-083614, stock-20260711-083759, stock-20260711-084637, stock-20260711-090022, stock-20260711-091137

## 1.34.7

- Walker no longer strands at a bashable/pickable door mid-route — a sub-FSM step is no longer double-driven into a duplicate, stray-verb door request
- Duplicate per-direction door requests are dropped instead of stacking behind a live one
- Combat resyncs the room immediately when a kill's death line can't be pinned to a roster mob, instead of stalling ~5s until the next swing no-ops
- Nav tooltips now list standalone room actions ("pull drawer", etc.) under Room commands for rooms with no multi-action exit
- A non-followed party member's attack announce no longer drives a duplicate re-fire under a Follow-target priority
- Between-round self-heal now resumes the attack in the same round instead of waiting a full round for a follow announce that never comes
- bug reports addressed: stock-20260710-221533, stock-20260710-221612, stock-20260710-221703, stock-20260710-221836, stock-20260710-222050, stock-20260710-222610

## 1.34.1

- Party re-invite after a chime/CMD teleport now waits until each member materializes, so no one is left behind by a "you don't see them here" invite
- bug reports addressed: stock-20260710-221344

## 1.34.0

- Navigation routes around item-gated exits and hazard rooms it can't safely cross, instead of walking into them
- Room-entry hazards (damage/drown spells, raft crossings) are recognized off the game data; a room is avoided unless a counter item is carried
- User-initiated walks with a shorter gated shortcut now pop a free-vs-direct route picker listing what each route needs
- Cross-room multi-action exits (act in one room to open an exit in another) are planned and executed in step order
- Choosing the direct route provisions its missing gate/hazard items through the existing acquire pipeline

## 1.33.0

- Combat priority is now a simple "Spells first / Physical first" dropdown, replacing the reorderable priority list
- Backstab and debuffs no longer sit in the reorder list — the backstab opener always leads when enabled, debuffs queue alongside buffs/heals
- Physical first falls back to the attack-spell cascade when no configured weapon can damage the target (magical creature), instead of swinging uselessly

## 1.32.0

- Items flagged CannotBeTaken are never auto-collected, even with AutoCollect set
- Containers flagged AutoOpen now auto-`open` once when picked up, then re-read the pack with a single `i` even when several arrive at once
- Monsters flagged DontBackstab are skipped as the backstab opener — a non-flagged target is preferred, and the room still clears via a normal opener when all are flagged
- Per-monster override attack / pre-attack spells now substitute for the global Combat-tab choice for that species, bypassing the immunity/level/resist gates while keeping mana and cast-count limits
- Removed the redundant NotHostile monster flag (alignment + guard flags already cover it)

## 1.31.0

- Merchant shops in the room-detail popup now show a stock table: item, max, restock, and buy/sell prices
- Training rooms in the room-detail popup now show the class and level band they train
- The item dialog decodes a chest's loot table — each possible drop with its % chance, plus the min/max items an open yields
- Chest drop names are clickable, jumping the Game Data browser to that item; the % column aligns with a separator beside the name
- Double-clicking another item row now swaps the open item menu to that item instead of stacking a second window
- Item dialog's Name/Use fields sit left with the pane splitter defaulting to their right edge

## 1.30.0

- Clicking an obvious exit in a Game Data room-detail popup now walks the popup to that neighbouring room
- An already-open Navigation map follows the exit click; a closed map is left closed instead of being forced open

## 1.29.0

- A BBS that renames the runic coin (e.g. "quatloos") is now honored everywhere: coin parsing, get/drop/hide/give commands, wealth math, and every wealth display
- Cash pickup, auto-deposit, stash, @share, and the Session Stats / Player Workshop coin readouts no longer break on a renamed-runic realm

## 1.28.0

- New Settings → General toggle scales the terminal font to fill the window, keeping the fixed cell grid
- Scaling is capped so a maximised window enlarges the text reasonably instead of absurdly
- Off by default: the grid keeps its configured font size and sits centred in a larger window

## 1.27.0

- Window positions now restore when you switch character profiles, instead of staying where they were
- A window whose saved monitor is gone, or that would open off-screen, re-anchors next to the main window
- Windows still visible on a connected second monitor keep reopening there

## 1.26.1

- Walker now halts instead of walking deeper when an in-flight move carries it out of a room with a hostile it had just engaged
- A movement step can no longer slip onto the wire in the instant between combat engaging and the walk pausing
- bug reports addressed: stock-20260710-002816

## 1.26.0

- Backscroll drag-select now spans multiple rows and Ctrl+C copies the exact character range across lines
- Timestamps moved to an aligned gutter, kept out of the copied text
- Backscroll opens parked just above the live line on the newest scrollback instead of jumping to the tail
- Transcript renders with the terminal's aliased VGA font — no colour fringing on glyph edges
- Fixes a crash when opening the Backscroll window
- bug reports addressed: Crash-20260710-021530

## 1.25.0

- Auto-discard drops flagged items down to their keep floor whenever inventory changes — clears chest dumps and unwanted auto-collected loot
- Auto-buy restocks flagged items at a shop `list` up to their Max-to-get cap, honoring live stock and reading affordability off the live result
- Auto-sell offloads flagged items at a shop `list` down to their keep floor, one `sell` per copy
- All three engines are driven by the item-edit dialog's Auto-buy / Auto-sell / Auto-discard flags and gated by the existing Auto-get items master toggle — no new toggles
- Auto-buy / Auto-sell are greyed for LIGHT items (Auto-light owns those); first ticking Auto-buy seeds a Max-to-get of 10

## 1.24.0

- Session Statistics shows time-to-level, honoring banked levels — "N levels gained · HH:MM:SS until level X" at the session's exp/hour rate
- Game Data monster Greet rows are click-through — the popup decodes the textblock chain like MegaMUD, listing each keyword the monster responds to and the effects it fires (Cast, Item give/take, Ability, Class/Race gate, AddExp, Learn/Checkspell, Summon, Random branches, Cost/Givecoins, Teleport, Remote Action, Testskill)
- Game Data monster record spawn/placed/summoned room lists are now clickable chips — click a map/room to open that room's detail popup
- The room-detail popup (Rooms-table double-click or a monster room chip) is now interactive — click the room title or any exit to open/centre the Navigation map on that room, click a monster name to jump to its Game Data record, and Add/Remove the room from the blacklist inline
- Modify Room Blacklist editor columns (Map, Room, Name, Can't reach) are click-to-sort, ascending/descending; a "Toggle can't reach" button inverts the flag on every highlighted row at once

## 1.23.19

- Dropped/dragged ally stays a heal target — the client keeps polling their health and name-heals them through a re-invite instead of abandoning them
- Auto-combat re-engages after the leader announces an attack instead of sitting idle
- Party-leader target priority + attack-last now hits the leader's target, not the first monster in the room
- No redundant re-attack when we're already on the leader's chosen target
- `Your command had no effect.` drops the vanished target and re-evaluates instead of stalling until a manual room redisplay
- Loop advances in a cleared room without a manual room redisplay
- Selecting a room and pressing Run seamlessly swaps modes (walk-to ↔ loop ↔ auto-lair) and starts immediately
- Starting a loop resets the session statistics and `@reset`s the party
- Hand-typed hidden-exit moves like `move wall` re-anchor navigation position
- Cleanup now exits and disconnects every party member — none left behind
- After cleanup, the leader reforms the party (waiting up to the wait period) and resumes the loop, instead of stalling until a manual re-invite
- Follow works after training — a trained follower is re-invited as they re-enter the realm, no manual re-invite/re-join
- Mystic kai shows `K` in the party menu instead of `M`
- Equipment Manager no longer carries loot toggles or a synthetic Inventory row; the item-edit dialog is the sole editor of auto-collect/stash/discard flags
- Bug reports capture resolved effective settings; the program log now records settings changes and engine commands
- bug reports addressed: stock-20260708-212146, stock-20260708-212316, stock-20260708-212647, stock-20260708-212732, stock-20260708-212931, stock-20260708-213015, stock-20260708-213610, stock-20260708-231716, stock-20260708-231759, stock-20260709-001417, stock-20260709-001547, stock-20260709-001623, stock-20260709-005001, stock-20260709-094623, stock-20260709-094822

## 1.23.4

- Leader crossing a chime teleport no longer re-fires the teleport or spams `@join` at members who already rejoined — the walker waits for the destination room to confirm before it treats the step as done
- The reformed party's walk continues on arrival instead of freezing at "waiting for invitee to join"
- Stopping a walk mid-reform now clears the party-invite hold, so you can start walking elsewhere without being pinned by a stuck gate
- bug reports addressed: stock-20260708-171842

## 1.23.3

- `@party <command>` now relays any command to the whole party (the party-bound analogue of `@do`), not just a fixed verb whitelist — so `@party use chime` / `@party ring chime` / `@party .hi` actually fire on followers
- Chime-teleport party reform now works end-to-end: followers relay-teleport with the leader, so the leader's re-invite reaches every member instead of stranding the ones who never crossed
- `@party` refuses only `set suicide` and `reroll`; every other command passes through
- bug reports addressed: stock-20260708-163726, stock-20260708-163814, stock-20260708-163926

## 1.23.0

- Navigation re-latches a name-unique room through a closed door: a swung-shut door dropping an exit from the display no longer freezes position until a manual reposition
- Auto-sneak re-fires after a silently lost sneak attempt, instead of stranding stealth for the rest of the run
- "Ring chime"-style CMD teleports are now walkable — navigation routes and crosses them like any other exit
- A party leader crossing a chime teleport relays the whole party through, then re-invites and waits in place for them to reform
- bug reports addressed: stock-20260707-205936, stock-20260708-075501, stock-20260707-235341, stock-20260708-000851

## 1.22.0

- Followers auto-rejoin their party after an unexpected disconnect: on re-entering the game they telepath @comeback to the leader they were following, who then owns the pickup (our room key attached when the map position is confirmed)
- The followed leader is remembered across a client crash but forgotten on a clean quit or deliberate leave, so only an unexpected drop rearms the rejoin
- Leaders also recover a dropped member on their own: when the member re-enters, the leader probes @where and walks out to collect them
- New Settings → Party "return distance" (default 30 rooms) caps how far a leader walks to recover; a farther-off member is declined and told why
- A leader who backfilled the party to its 6-member cap while a member was gone declines the return and tells them why
- @forget is now bidirectional: either side drops the other from the party and clears the rejoin memory; the leader uses it to decline a recovery
- Remembering a former leader overrides the per-player "join if invited" flag, so their re-invite is auto-accepted on reconnect
- bug reports addressed: stock-20260707-210828

## 1.21.0

- Leading party now holds in place when a follower drops connection, instead of sprinting off without them
- Hold lasts the "If leading, wait only" window, then resumes; the returning member re-parties in place if they reconnect first
- Settings → BBS gains an optional board disconnect line (literal `{name}`/`*` syntax) for boards whose logoff wording isn't the built-in one
- Player game-data table gains an optional account-name override, so a board that logs off by account name still maps the drop to the right party member
- bug reports addressed: stock-20260707-210828

## 1.20.4

- A monster that pursues us into the next room is now fought instead of dragged: its walk-in arrival no longer gets wiped on the room change, so the walker holds and we stop to kill it
- The pursuer-keep is suppressed while fleeing, so a monster that chases us mid-flee doesn't turn us around to fight — we keep running
- bug reports addressed: stock-20260708-000606

## 1.20.3

- Attack-last re-fire opens with `bs <target>` when the surprise round is still armed, instead of firing the normal attack (`pu`) and wasting the backstab — the re-fire still lands us last in line, just with the opener
- Kill re-pick no longer double-swings: the interrupt-resume stands down when a fresh attack just went out, so the surviving mob isn't attacked twice in the same round
- Utilize-shadowrest toggle is now hidden on realms without the ability (stock), showing only where the active game data ships a ShadowRest class
- bug reports addressed: stock-20260707-203503, stock-20260708-074641

## 1.20.0

- Backstab surprise round is now tracked to resolution: the first swing after `bs` is read for the `surprise` tell, so a landed vs failed opener is detected reliably
- Attack-order re-fire is held while a backstab is pending, so a party attack announcement can't fire a follow-up `pu` that clobbers the surprise round
- "Run if BS fails" now works: a detected backstab failure flees via the normal break-before-flee escape (previously the setting did nothing)
- Hidden characters now open with `bs` when a monster walks in: hide is tracked optimistically (its success isn't self-observable) and the surprise resolver confirms or flees
- A fresh in-place hide re-arms the surprise round, so a hidden character can backstab each monster that wanders in after a kill
- Auto-hide is now suppressed while in a party, so a member can't hide itself out of reach of party heals and buffs
- ShadowRest (Paradigm): solo, stealthed classes with the ability can now rest through a monster in the room — combat stands down while recovering, then re-opens with a backstab at rest-max
- New Settings → Health → Resting Options → "Utilize shadowrest" toggle (the category was renamed from "Meditation")
- bug reports addressed: stock-20260708-074756, stock-20260708-074918, stock-20260708-075121

## 1.19.4

- Backstab re-opens on every confirmed room change, so hand-walking (not just the walk-to/loop engines) re-arms the surprise round instead of falling back to a normal attack after the session's first backstab
- bug reports addressed: stock-20260707-235708

## 1.19.3

- Attack-last now sends one re-fire per round instead of one per party member — a round's burst of party attack announcements on our target coalesces into a single attack command, landing after the last announce so we stay last without spamming the wire
- bug reports addressed: stock-20260708-000134, stock-20260708-000419

## 1.19.1

- Backstab fires only on a room's true opening round — after the first action (including a cast-interrupt re-attack or a target re-pick) it falls back to the normal attack priority instead of re-sending `bs` into a fight already underway
- bug reports addressed: stock-20260707-235548

## 1.19.0

- Auto-flee now walks the real graph path instead of repeating one direction into a wall — backward retraces the reverse trail toward the run's start, forward keeps heading along the planned route
- Flee distance default lowered from 3 rooms to 2
- Auto-attack swaps to the alternate weapon on the first "no effect" against a monster — the No-effect threshold picker is gone (swinging the same weapon can't turn a no-effect into a hit)
- bug reports addressed: stock-20260707-205136

## 1.18.7

- Fixed walker crash when backtracking a room that had no active path
- Combat round counter now closes each round on the 5-second heartbeat instead of lagging a line behind
- Stuck "fighting" chip after walking into a new room clears — a stale walk-in no longer carries past the move
- Walk-to route overlay trims to the current room mid-combat instead of waiting for the whole room to clear
- Flipping a currency from Collect to Discard now drops the already-carried balance, not just fresh pickups
- Starting a manual run while auto-looping hands off to walk-to cleanly, without the destination chip flickering
- Examining a monster no longer misreads its name as the room name, so position stays in sync
- bug reports addressed: Crash-20260707-210804, stock-20260707-203425, stock-20260707-203928, stock-20260707-204056, stock-20260707-205556

## 1.18.0

- Item Game Data now prices each shop the item is bought/sold at — a line under every shop shows `@<charm>cha BUY: … SELL: …` for the character's charm (or retail 50 when unknown), branched to the active realm's stock/paradigm formula
- Weight moved into the right-hand info pane; the redundant read-only Body location / Item type / Price fields dropped from the left edit pane
- Double-clicking an Item Finder row opens the Game Data Browser at that item's record

## 1.17.4

- No more speculative `eq` on logon — the weapon-swap fast path waits for the first inventory dump instead of drawing "You do not have X left unequipped." for gear that's already worn
- Trainer-menu exit now re-invites a follower stuck at [Invited] after the leader trains, instead of treating the hot invite slot as a live member
- Self-casting bless no longer spams the program log with a buff line per matching catalogue record — one game line collapses to a single applied entry

## 1.17.1

- Status-bar location chip now shows the short map/room number instead of the room name, so exp/hr no longer gets pushed behind an ellipsis by a long name

## 1.17.0

- Item Finder auto-hides stat columns with no values in the current filtered view — narrow to a slot and the irrelevant Dmg/Swings/Hit Magic/etc. columns drop away
- Slot and Name columns always stay; hidden columns return the moment a matching item brings them back

## 1.16.3

- Status-bar location chip's xp/hr now ticks live instead of freezing at the rate captured when you last moved
- Main window opens shorter — trimmed the dead space between the terminal and the toolbar/status bar on first launch
- Darkwood Forest map now draws its whole area — the half hidden behind a same-plane go-path from room 1/1403 is no longer suppressed

## 1.16.0

- Turning off Auto-Heal/Rest now releases a held rest gate at once — a queued walk-to resumes instead of the character sitting idle resting
- Look-target HP readout now floats centered between the room name and the combat ticks instead of jammed against them
- Item Finder now opens pre-filtered to the current character's class, level, and alignment — widen back to (Any) to browse everything
- Character Info's equipped list now aligns every slot flag — (Hands) (Back) (Legs) — in a shared column instead of trailing each name at a ragged offset

## 1.15.0

- Dark rooms now tracked — walking into a room too dark to show its name/exits advances the map by move inference instead of stalling the marker
- Auto-combat engages a monster revealed only by its dark-cyan attack line, even when no "Also here:" line ever lists it
- Dark-room target retracted on "Your command had no effect." so combat stops swinging at a mob that died or fled unseen

## 1.14.1

- DataGrid column headers no longer truncate anywhere — short labels like "Str" render in full instead of clipping to an ellipsis (Item Finder, Game Data browser, Spell Book, Spell Coverage, and the rest)

## 1.14.0

- Logon menu-nav editor can import another character's steps instead of retyping a shared front-end per character
- Import lists every saved character (same-BBS candidates first), copies steps only — usernames / passwords never travel

## 1.13.0

- Item Finder hides items the realm never puts in play (sysop-only / unimplemented / duplicate rows like "bow of silver"), showing only obtainable gear
- Item Finder weapon-type filter adds "(All 1H weapons)" / "(All 2H weapons)" alongside the specific blunt/sharp types
- Item Finder weapons show the avg swings/round over 10 rounds for the live character, sortable like the other columns

## 1.12.0

- Looking at a monster shows its estimated HP range on the status bar — a coarse wound band applied to the monster's max HP, so a fast-regen boss's HP gate is readable at a glance
- Map draws a one-way arrow on connectors with no return exit (class-hall entrances, drop-only passages)
- Map keeps cross-level text portals (go-portal / manhole) off the plane instead of pulling a far floor's rooms onto it, de-cluttering ~4300 rooms
- Map holds a 15-second browse window after a pan / zoom / floor-crawl before snapping back to the player, and re-centres correctly when crossing an up/down exit instead of holding a stale room
- Class-gated exits are parsed, labelled in the room tooltip (e.g. "Druid only"), and dropped from walk-to routes for the wrong class
- Level-gated exits block a walk-to route when your level falls outside the exit's window
- Status-bar room slot now shows the session exp/hour rate alongside the room name
- Party `@wealth` is only probed when a toll is actually on the walk-to / loop route, not on an off-path toll the map search happened to touch
- Looking into an exit no longer fires get / equip / attack against the peeked room — automation waits until you actually walk in
- Auto-combat now engages on a real walk-in that follows a look-direction peek
- Equip-all wears stacked / doubled-up gear instead of stopping after the first item
- Auto-combat-off mid-round releases the walker and clears the in-combat gate so movement resumes
- Hand-casting a spell mid-fight re-attacks a still-alive target immediately instead of idling until the next round
- Rest-if-below now actually sends `rest` when it triggers
- A loop no longer hangs for minutes when a party @wait pause/resume lands mid-step — the in-flight move isn't re-sent, and arriving at the target advances even if the tracker's queue is momentarily out of sync
- Learned spells persist across sessions — Spell Book checkmarks survive a relog instead of blanking until the next `spells` / `pow` poll
- Spell Book cast-on-use list shows only the class's own items, not every universal wand / scroll
- Backscroll copy survives a broken DBus clipboard instead of crashing the client
- A benign background DBus service-missing fault (clipboard / portal on desktops without it) no longer drops a bogus crash report on the Desktop

## 1.11.0

- A fatal crash now drops a `Crash-<timestamp>.md` on the Desktop carrying the exception plus the live client state (scrollback / log / engine), so a lost session is recoverable after the fact
- Auto-equip / combat weapon-swap only issues wear/eq for gear still in your pack — a post-death empty inventory no longer floods "You do not have X left unequipped." each round
- Negative HP is parsed, so a mortally-wounded drop is recognised — engines stop firing commands into a downed body and the low-HP hangup no longer misses a plunge straight into the negatives
- A dropped ally is aided back up even by a non-healer — the rescue no longer requires a party-heal loadout (a name-heal top-up still needs one)
- A downed member answers an @join / @invite with why it can't — mortally wounded, and who (if anyone) is dragging it — instead of silently bouncing the command
- Low-HP auto-hangup only fires with a hostile in the room and re-arms once the danger passes — reconnecting into a clear room no longer loops through hang up → reconnect

## 1.10.0

- Navigation map marks each un-recovered death with a skull; it clears once the deathpile is fully recovered
- Any death — including miracle-save deaths — halts the loop / walk-to / Auto-Lair in the graveyard instead of rerouting straight back out
- Dying clears the room's monsters, so combat no longer re-attacks a phantom target after a party member walks into the graveyard
- Death detail's "Equipped at death" column renamed "Equipment Lost"
- Deathpile now lists the coins on hand at death, each denomination by its own count (100 gold crowns / 1 platinum piece), under "Inventory lost"
- Follower map stops drifting to "suspect" — a follower's `par` poll no longer misreads "You are following <leader>." as the room name
- Auto-deposit no-ops when the Bank dropdown has no valid pick — a stale/orphaned bank key no longer detours to a phantom bank or probes party `@wealth` for a toll
- Bank picker placeholder now reads "(Banks from game data and Stash rooms)"

## 1.9.1

- Party followers stay located on the map — leader-driven drags now feed the room tracker instead of dropping it to "lost"

## 1.9.0

- Session Stats gets a compact top bar for Reset session + Transaction history
- Each collapsible section has its own Reset button
- Resetting Time Analysis restarts the per-hour rates while keeping the running totals

## 1.8.0

- Backscroll window draws a "live" divider marking where logged history ends and the live tail begins
- Engine-sent telepaths (party @-command probes / nags) now show their message in the Conversation window instead of a blank line
- `@`-command replies sent via say now use the period precursor instead of the literal word "say"

## 1.7.0

- Equip All / @equip-<set> fill empty slots from carried gear when a set is empty or its items are missing
- Loose gear is level / class / alignment checked before it's worn
- Duplicate-named pieces are rejected; fingers and wrists take two distinct items each

## 1.6.0

- Help-menu websites now editable under Settings → Toolbar + Shortcuts
- Per-row add / remove / rename / reorder controls, with Reset to default
- MajorMUD Facebook Group added to the default link set
- BBS website field moved out of Settings → BBS into the same editor
- Per-BBS toggle to show or hide the BBS site in the Help menu

## 1.5.11

- Party-wide toll gate checkbox removed, now always on
- Navigation engine verifies the party's cash before using a toll en-route

## 1.5.10

- Party-wide toll affordability gate for path planning (Settings → Other toggle)
- Navigator routes around a `(Toll: N)` exit any party member can't afford
- Wealth demand-polled via `@wealth` only while a candidate route crosses a toll

## 1.5.9

- Passive room redisplay during a pending move no longer misread as a refusal
- Running loop no longer derails into "lost" from a combat re-print of the current room

## 1.5.8

- Walk-to no longer stalls "walking but not moving" after crossing into a new area
- Engine's echoed move matched by a consume-once claim, independent of map-re-root timing

## 1.5.7

- Walk-to routes around a `(Toll: N)` exit it can't afford instead of stalling on the refusal
- Reports when every route is blocked by a level or toll requirement

## 1.5.6

- Party healer rescues a dropped ally — holds movement, aids, heals by name, re-invites
- Handles a dropped leader whose disconnect already wiped the party

## 1.5.5

- Background engines fall silent while you're mortally wounded (emergency hangup still fires)
- Self-drop clears stale party / following state; rejoin requires a real re-invite

## 1.5.4

- Party-buff duration + recast timing now logged on the always-on Info channel

## 1.5.3

- Death-floor estimate now sharpens from any HP reading survived below the current floor

## 1.5.2

- Miracle-save death ("due to a miracle, you have been saved") now captured by death recovery

## 1.5.1

- Emergency low-HP hangup no longer auto-reconnects straight back into the danger it fled

## 1.5.0

- Session Stats currency reads as coin denominations, not a raw copper count
- Exp/hr + kills/hr graphs carry the current rate as a header label
- Rate graphs plot a session-lifetime average that matches the table stat
- Navigation top-bar path label shows step progress + lap number while looping
- Main-window looping chip trimmed to state, lap, and XP/hr
- Loop lap counter now advances past lap 1
- Multi-class ability quests show each class's own required unlock level

## 1.4.10

- "Hang up if below" HP threshold now accepts negatives down to the death floor (#107)
- Works in both Percentage and Value mode; 0 is a live trigger, not a disable

## 1.4.9

- Auto-caster no longer double-casts the same self-heal in one round
- Self-buff no longer double-casts and drains kai below the spell's cost
- Health tab HP / MA percentage-vs-value choice now honoured by the spell engine

## 1.4.8

- Navigation recovery no longer crashes the client on a terminal route failure
- Standing still in an ambiguous area no longer loses your map marker on its own
- `go path` through a same-name area no longer gets the tracker lost

## 1.4.7

- Session Stats currency now captures real looted coins, not just synthetic fixtures

## 1.4.6

- Session Stats panels share one width; rate graphs widened and made taller
- Player Statistics rows re-columned so numbers align with the other sections

## 1.4.5

- Per-room "Can't reach" flag drops dev / orphan rooms from position resolution
- Position recalls correctly after a restart deep in a same-named area
- A loop's "Run" walks to the entry and starts running in a single click
- A refused loop step auto-recovers and continues instead of dropping to idle
- Debug-channel tracing added for replay-recovery and unreachable-room drops

## 1.4.4

- Follow-up attack fires for a party member who shows a family name
- Login no longer walks the tracker off the real room via the `E` entry command
- Saving a running loop no longer falsely prompts "you changed the loop"
- Navigation chip no longer claims "looping and moving" while stopped

## 1.4.3

- Per-BBS "Player dies at (HP)" setting (Settings → BBS → Realm mechanics, seeded -25)
- Death floor auto-refines from observed slow deaths (toggle, default on)
- Emergency low-HP hangup now fires through the whole bleeding-out window to the floor
- A death halts every movement engine and holds you in the graveyard until you resume
- Leading + a member dies: their phantom `[Invited]` slot is cleared so the loop continues

## 1.4.1

- Navigation top bar shows why movement is holding (Moving / Fighting / Waiting / Paused)
- An inbound party `@wait` now holds our movement, releasing on `@ok` or the leader timer
- Your own held / entangled status now shows on the chip

## 1.4.0

- Mystic party member with kai `[K:N%]` no longer dropped + re-added each `par` poll
- Drained caster's mana/kai bar drops to 0 instead of freezing at its last reading
- `@health` no longer fires the instant an invite goes out, before the invitee joins
- Auto-walker no longer stalls after crossing a text exit (`go path`, `go manhole`)
- Loop-path overlay survives closing and reopening the Navigation window mid-loop
- Session Stats added to the terminal right-click menu
- Settings "Spells" tab renamed "Spells + Ailments"

## 1.3.0

- Attack spells skip a target that resists their element ≥ 100%
- `GAME_MECHANICS.md`: elemental resist recorded as signed (negative = vulnerability)
- Game Data browser shows undead monsters stored as `255` correctly

## 1.2.3

- `GAME_MECHANICS.md`: damage-type resistance split into elemental / Magic Resist / poison
- Spell-targeting monster-type taxonomy recorded (living / undead / animal tags)

## 1.2.2

- `GAME_MECHANICS.md`: three attack-spell no-damage modes documented (level gate / targeting / resist)
- Weapon-swap message corrected to the single "You are now holding X." line
- Attack-spell binary immunity vs percentage resistance recorded

## 1.2.0

- Enabled backstab loadout arms itself in the auto-walker's pre-move sequence
- Equipment Manager is now the sole actuator for gear, diffing against the live worn set
- Bug report reads the live worn weapon / off-hand instead of a stale shadow

## 1.1.1

- Bug report stamps app version + Debug / Combat diagnostics state
- New Party and Live-engine-state sections (roster, `@join` nag, weapon-swap shadow)
- Movement section reports suspect-strike count + last observed exit sets
- Scrollback lines timestamped for alignment against wire I/O

## 1.1.0

- Redundant hidden-exit search after a manual `sea` already uncovered the exit
- `@poisoned` / `@blind` / `@confused` / `@diseased` / `@held` sync no longer bounce "invalid command"
- Toggling an ignore-ailment setting mid-poison now releases the standing `@wait`
- Self-targeted party heals no longer include the family name
- Backscroll window no longer freezes opening a ~10k-line transcript
- `@join` nag no longer cancelled by an unrelated automated telepath
- Combat no longer re-equips an already-worn weapon on the first round

## 1.0.0

- Initial release — faithful CP437 / VT100 Telnet client for MajorMUD
- MegaMUD-style automation: combat, party, navigation, healing, spells, workshop, scripting
- Game-data import, 4-tier settings hierarchy, modeless dockable windows
