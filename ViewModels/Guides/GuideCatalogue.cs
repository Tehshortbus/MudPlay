using A = MudPlay.ViewModels.Guides.GuideActions;
using MudPlay.Models.Profile;
using MudPlay.ViewModels.CharacterWorkshop;
using T = MudPlay.ViewModels.Guides.GuideTargets;

namespace MudPlay.ViewModels.Guides;

// Every Visual Guide, in the order Help → Visual Guides lists them (grouped by
// Area). A guide is data: steps of checklist lines, each worded from the real UI
// labels. Do lines tick on their GuideActions key; Note lines explain and move on
// with Next. TargetName rings a named control on the main window. Adding a guide
// is adding an entry here — the picker and the step card need nothing new.
internal static class GuideCatalogue
{
    public const string SetupId = "setup";

    private const string GettingStarted = "Getting started";
    private const string Navigation = "Navigation";
    private const string Automation = "Automation";
    private const string Character = "Character & game data";
    private const string Settings = "Settings & help";

    private static GuideLine Do(string text, string key, params string[] targets) => new(text, key, Targets: targets);
    private static GuideLine Note(string text, params string[] targets) => new(text, Targets: targets);
    private static GuideStep Step(string title, string? target, params GuideLine[] lines) => new(title, lines, target);

    // The Loop mode / Lair mode / Save / Go chips show only with the side panels out.
    private const string ChipRowHidden = "No chips above the map? Click ◀ at the top right (Expand the side panels)";

    private static GuideStep OpenNavigation() =>
        Step("Open Navigation", "ViewMenu", Do("View → Navigation", A.NavigationOpened, T.NavigationMenu));

    private static GuideStep OpenWorkshop() =>
        Step("Open the Player Workshop", "ViewMenu", Do("View → Player Workshop", A.WorkshopOpened, T.WorkshopMenu));

    private static readonly string MyEquipmentTab = T.WorkshopTab(CharacterWorkshopViewModel.EquipmentGroupId);
    private static readonly string EquipmentManagerTab = T.WorkshopTab(EquipmentSectionViewModel.SectionId);
    private static readonly string CombatSection = T.SettingsSection("combat");

    public static IReadOnlyList<GuideDefinition> Build(GuideProbes p) => new[]
    {
        Setup(p),

        // ----- Navigation -------------------------------------------------
        new GuideDefinition("loop", Navigation, "Build, save and run a loop",
            "Click a circuit of rooms on the map, save it as a loop, and run it.", new[]
            {
                OpenNavigation(),
                Step("Build the loop", null,
                    Note(ChipRowHidden),
                    Note("Click the Loop mode chip above the map — it reads Building", T.LoopModeChip),
                    Do("Left-click each room of the circuit on the map, in order — two or more", A.LoopHasTwoRooms, T.NavMap),
                    Note("Alt+click takes a room back out; the list's ↑ ↓ ✕ tidy it", T.LoopRoomList)),
                Step("Save it", null,
                    Note("Click Save on the chip row — Create Loop opens", T.SaveChip),
                    Note("Give it a Name (it starts as Loop and the time)", T.LoopNameBox),
                    Do("Click Save", A.LoopSaved, T.LoopSaveButton)),
                Step("Run it", null,
                    Note("Saved loops are listed under LOOPS + AUTO-LAIRS on the left"),
                    Do("Click Go on the loop's row", A.LoopStarted, T.LoopGoButton),
                    Note("Not standing on the loop? MudPlay walks you to it first")),
                Step("Pause or stop", null,
                    Note("While the loop runs, the Go chip reads Pause", T.GoChip),
                    Note("The Loop chip reads Stop — click it to end the loop", T.LoopModeChip)),
            }),
        new GuideDefinition("autolair", Navigation, "Run Auto-Lair",
            "Mark lair rooms on the map and let Auto-Lair circle them.", new[]
            {
                OpenNavigation(),
                Step("Mark the lairs", null,
                    Note(ChipRowHidden),
                    Note("Click the Lair mode chip above the map", T.LairModeChip),
                    Do("Left-click each lair room to mark it — at least two", A.TwoLairsMarked, T.NavMap),
                    Note("Marked lairs list under CURRENT NAV: ✎ sets a lair's own timer, ✕ unmarks it")),
                Step("Save the setup (optional)", null,
                    Note("Click Save on the chip row — Create Auto-Lair Setup opens", T.SaveChip),
                    Note("★ Set as favorite puts it in the terminal's right-click Favorites", T.LairFavoriteBox),
                    Do("Name it, then click Save", A.LairSetupSaved, T.LairNameBox, T.LairSaveButton)),
                Step("Start it", null,
                    Do("Click Go on the chip row, or Go on the setup's row", A.AutoLairStarted, T.GoChip, T.LairSetupGoButton),
                    Note("It needs two marked lairs and a known room; the Program Log says why if it won't start")),
                Step("Pause or stop", null,
                    Note("While it runs, the Go chip reads Pause", T.GoChip),
                    Note("The Lair chip reads Stop — click it to end the run", T.LairModeChip)),
            }),
        new GuideDefinition("walkto", Navigation, "Walk to a room",
            "Pick a destination and let MudPlay walk the route.", new[]
            {
                OpenNavigation(),
                Step("Pick where to go", null,
                    Do("Type in Search rooms, lairs, loops… and click the room", A.DestinationQueued, T.NavSearchBox),
                    Note("Or Ctrl+click a room on the map, or click a Go To in the GOTO rail")),
                Step("Walk", null,
                    Do("Click Go on the chip row", A.WalkStarted, T.GoChip),
                    Note("More than one way there? Choose a route asks which to take")),
                Step("Quicker ways", null,
                    Note("Right-click a room on the map → Walk here walks at once"),
                    Note("Right-click a room → Save as Go To keeps it in the GOTO rail"),
                    Note("The terminal's right-click Favorites and Recent destinations walk there too")),
            }),
        new GuideDefinition("loopsettings", Navigation, "Loop settings",
            "Whole-loop options, and per-room commands, delays, rest and attack rules.", new[]
            {
                OpenNavigation(),
                Step("Whole-loop settings", null,
                    Note("Build or run a loop, then click ⚙ Entire Loop Settings ⚙ above its room list", T.LoopSettingsButton),
                    Note("Only attack in lair rooms — walk through the rest"),
                    Note("Wait to enter lairs until I can debuff — then pick Wait for spells, Block spells or Wait for priority buff spells"),
                    Note("A saved loop has the same boxes in Edit Loop (right-click it on the rail → Edit…)")),
                Step("One room's settings", null,
                    Note("Click a room's row in the loop's list — Waypoint action opens", T.LoopRoomList),
                    Note("Command: what to send on arrival — chain with ; or ^M", T.WaypointCommandBox),
                    Note("Delay: minutes (m) and seconds (s) to wait; 0 moves on once the command is answered", T.WaypointDelay),
                    Note("Do not rest in this room · Do not attack in this room · Rest up here (HP) · Rest up here (mana)"),
                    Do("Click Save", A.WaypointActionSaved, T.WaypointSaveButton)),
                Step("Where they're kept", null,
                    Note("While building, room settings are saved with the loop"),
                    Note("On a running saved loop they apply at once and save to the loop"),
                    Note("Edit Loop's table has them as columns: Command, Delay (min / s), No rest, No atk, Rest HP, Rest MA")),
            }),
        new GuideDefinition("mpimport", Navigation, "Import MegaMUD loops",
            "Turn a MegaMUD .mp loop file into a MudPlay loop.", new[]
            {
                Step("Pick the file", "GameDataMenu",
                    Do("Game Data → Import loops (MegaMUD .mp)…", A.MpImportStarted, T.ImportMpMenu),
                    Note("Or Navigation Management → Loops & Auto-Lairs → Import .mp"),
                    Note("Choose the .mp file — the import review window opens")),
                Step("Review the steps", null,
                    Note("Left: what the file says. Right: the MudPlay loop it becomes"),
                    Note("Each line pairs a MegaMUD step with its MudPlay room; ✗ marks one that couldn't be followed"),
                    Note("Type a map/room into Set room to fix a step; ✕ leaves one out, + adds one", T.MpSetRoomBox),
                    Note("Verify loop in MudPlay checks the result walks; Display on map draws both", T.MpVerifyButton)),
                Step("Accept", null,
                    Note("Check the Loop name", T.MpLoopNameBox),
                    Do("Click Accept to save the loop (Reject drops it)", A.MpImportAccepted, T.MpAcceptButton)),
            }),

        // ----- Automation -------------------------------------------------
        new GuideDefinition("macros", Automation, "Macros",
            "Bind a key to commands you send often.", new[]
            {
                Step("Open Macros", "ViewMenu",
                    Do("View → Macros — the Game Data Browser opens on Macros", A.MacrosShown, T.MacrosMenu)),
                Step("Add a macro", null,
                    Note("Click Add", T.GameDataAddButton),
                    Note("Click Capture, then press the key or key chord", T.MacroCaptureButton),
                    Note("Type the Command — split steps with ^M or ;", T.MacroCommandBox),
                    Do("Click Save", A.MacroAdded, T.MacroSaveButton)),
                Step("Use it", null,
                    Note("Press the key in the terminal to send the command"),
                    Note("Double-click a macro to change it; Remove deletes the selected one", T.GameDataRows, T.GameDataRemoveButton),
                    Note("Macros belong to the loaded character")),
            }),
        new GuideDefinition("aliases", Automation, "Aliases",
            "Short words that expand into longer commands.", new[]
            {
                Step("Open Aliases", "ViewMenu",
                    Do("View → Aliases — the Game Data Browser opens on Aliases", A.AliasesShown, T.AliasesMenu)),
                Step("Add an alias", null,
                    Note("Click Add", T.GameDataAddButton),
                    Note("Name: the word you'll type, no spaces (e.g. ws)", T.AliasNameBox),
                    Note("Expansion: what it sends instead", T.AliasExpansionBox),
                    Do("Click Save", A.AliasAdded, T.AliasSaveButton)),
                Step("Use it", null,
                    Note("Type the alias at the start of a line, in the terminal or the Conversation input"),
                    Note("Double-click an alias to change it; Remove deletes it", T.GameDataRows, T.GameDataRemoveButton)),
            }),
        new GuideDefinition("triggers", Automation, "Triggers",
            "Answer a line from the game automatically.", new[]
            {
                Step("Open Triggers", "ViewMenu",
                    Do("View → Triggers — the Game Data Browser opens on Triggers", A.TriggersShown, T.TriggersMenu)),
                Step("Add a trigger", null,
                    Note("Click Add, and give it a Name", T.GameDataAddButton, T.TriggerNameBox),
                    Note("Scope: Game messages, a chat channel, or System log", T.TriggerScopeBox),
                    Note("Match type Literal or Regex, then the Pattern to watch for", T.TriggerMatchTypeBox, T.TriggerPatternBox),
                    Note("Response: what to send when it matches; a Sound is under Optional", T.TriggerResponseBox),
                    Do("Click Save", A.TriggerAdded, T.TriggerSaveButton)),
                Step("Patterns", null,
                    Note("Help → Help topics → Writing a match pattern covers wildcards and captures"),
                    Note("Untick Enabled to park a trigger without deleting it", T.TriggerEnabledBox)),
            }),
        new GuideDefinition("events", Automation, "Scheduled events",
            "Do something at logon, at a time, every so often, or when a condition holds.", new[]
            {
                Step("Open Events", "ViewMenu",
                    Do("View → Events — Settings opens on Events", A.EventsShown, T.EventsMenu)),
                Step("Add an event", null,
                    Note("Click New… — New Event opens", T.EventNewButton),
                    Note("WHEN: Logon, Logoff, Re-log, At time, Every, Boss, or When with conditions", T.EventWhenSection),
                    Note("DO: Walk to, Start loop, Auto-lair, Command, and more", T.EventDoSection),
                    Note("STOP AFTER and THEN decide how a run ends"),
                    Do("Click Save", A.EventAdded, T.EventSaveButton)),
                Step("Manage them", null,
                    Note("Events save straight away — no need for OK"),
                    Note("Modify… and Remove act on the selected event; Disable all events pauses them all")),
            }),

        // ----- Character & game data ------------------------------------
        new GuideDefinition("monsterintel", Character, "Monster Intel",
            "Check whether you can safely fight a monster right now.", new[]
            {
                Step("Open Monster Intel", "ViewMenu",
                    Do("View → Monster Intel", A.MonsterIntelOpened, T.MonsterIntelMenu)),
                Step("Find the monster", null,
                    Do("Type in Filter by name…", A.MonsterFiltered, T.MonsterFilterBox),
                    Note("Hide regen timers and Hide 0 exp trim the list"),
                    Do("Click a monster", A.MonsterSelected, T.MonsterGrid)),
                Step("Read the matchup", null,
                    Note("Hits You % and Est. Rounds to Kill in the list are the quick answer"),
                    Note("Your Matchup: incoming threat, then your physical and spell attacks"),
                    Note("Abilities & resistances, Your Observations and Attacks fill in the rest")),
                Step("Ask what-if", null,
                    Note("The character bar's Defense (what-if) row: change AC, Shadow AC or the wards"),
                    Note("Hits You % recomputes at once — nothing changes in the game")),
            }),
        new GuideDefinition("workshop", Character, "Player Workshop tour",
            "What each Player Workshop tab is for.", new[]
            {
                OpenWorkshop(),
                Step("Your character", null,
                    Note("Character Info: the live stat sheet and combat numbers"),
                    Note("Death Recovery: your deathpile and getting it back"),
                    Note("Auto-Train: CP Allocation plans your points; Level Projection shows each level's growth")),
                Step("Gear and quests", null,
                    Note("Quest Status: your quest checklist and its bonuses"),
                    Note("My Equipment: Equipment Manager holds your gear sets; Item Finder searches every item", MyEquipmentTab),
                    Note("Calculators: combat what-if tools")),
                Step("Record Keeping", null,
                    Note("Bosses: the boss list and respawn timers"),
                    Note("Chest Offload: chest loot grouped by shop"),
                    Note("Roomba: gang-house room sort rules"),
                    Note("Realm Rankings: the realm's top experience list")),
            }),
        new GuideDefinition("itemfinder", Character, "Item Finder",
            "Search every equippable item and plan a loadout.", new[]
            {
                OpenWorkshop(),
                Step("Open Item Finder", null,
                    Do("Click the My Equipment tab, then Item Finder", A.ItemFinderShown,
                        MyEquipmentTab, T.WorkshopTab(ItemFinderViewModel.SectionId))),
                Step("Search", null,
                    Note("Left panel: Character, Slot & type and Filter by stats; Reset filters clears them", T.ItemFinderResetButton),
                    Note("Filter by name… narrows the list; Showing … of … items counts it", T.ItemFinderNameBox),
                    Note("Click a column header to sort; double-click a row for the item's full record")),
                Step("Plan a loadout", null,
                    Note("Right-click an item → Trial-Equip this Item"),
                    Note("Gear Finder ▸ opens the planning panel", T.GearFinderButton),
                    Do("Click + Add to search order, then Find Best", A.GearFinderRun, T.GearFinderAddButton, T.FindBestButton),
                    Note("Projected stats shows what the trial set would give you")),
            }),
        new GuideDefinition("gamedata", Character, "Game Data Browser",
            "Look up any monster, item, spell, room or shop from your imported game data.", new[]
            {
                Step("Open the browser", "GameDataMenu",
                    Do("Game Data → Open Browser…", A.GameDataBrowserOpened, T.OpenBrowserMenu)),
                Step("Pick a table", null,
                    Do("Click a table under Imported tables — Monsters, Items, Spells, Rooms…", A.BrowserSectionPicked, T.GameDataTableList),
                    Note("The Search… box above the list finds a table by name", T.GameDataSearchBox)),
                Step("Filter it", null,
                    Do("Type in Filter… (Enter) and press Enter", A.BrowserFiltered, T.GameDataFilterBox),
                    Note("Columns ▾ picks which columns show", T.GameDataColumnsButton)),
                Step("Go further", null,
                    Note("Players, Macros, Triggers and Aliases are editors in the same list"),
                    Note("Help → Help topics → Overriding a record explains changing a record")),
            }),
        new GuideDefinition("permissions", Character, "Player permissions",
            "Choose what other players may ask your client to do with @-commands.", new[]
            {
                Step("Open Players", "ViewMenu",
                    Do("View → Players — the Game Data Browser opens on Players", A.PlayersShown, T.PlayersMenu)),
                Step("Pick the player", null,
                    Note("Players you've seen are listed; Add adds one by Given name", T.GameDataAddButton),
                    Note("Double-click a player to open them", T.GameDataRows)),
                Step("Set permissions", null,
                    Note("Allowed Remote Control: tick what they may do — Query health/status, Move player, Execute commands, …", T.PlayerPermissionBoxes),
                    Note("All ticks every box", T.PlayerAllButton),
                    Do("Click Save", A.PlayerPermissionsSaved, T.PlayerSaveButton)),
                Step("How it's used", null,
                    Note("They send @-commands over chat, and your client answers or obeys"),
                    Note("Help → Help topics → Remote @-commands lists each command and its permission"),
                    Note("Batch edit sets the same permissions on several players at once", T.BatchEditButton)),
            }),
        new GuideDefinition("buffs", Character, "Buff Watchdog",
            "Keep your blesses and party buffs up automatically.", new[]
            {
                Step("Open the Buff Watchdog", "ViewMenu",
                    Do("View → Buff Watchdog", A.BuffWatchdogOpened, T.BuffWatchdogMenu)),
                Step("Add a buff", null,
                    Note("Nothing to add? Click Read my spell list (or type sp in the game)", T.ReadSpellListButton),
                    Note("Click ＋ Add buff, pick the Buff and its Recast (s)", T.AddBuffButton),
                    Do("Click OK", A.BuffAdded, T.AddBuffOkButton),
                    Note("Add all blesses adds every bless you know at once", T.AddAllBlessesButton)),
                Step("Watch it work", null,
                    Note("Each row gets a timer bar while the buff is up"),
                    Note("Self and All/None pick who each buff is cast on")),
            }),
        new GuideDefinition("gear", Character, "Gear sets and combat profiles",
            "Save gear loadouts and whole combat setups, and swap between them.", new[]
            {
                OpenWorkshop(),
                Step("Gear sets", null,
                    Do("Click the My Equipment tab — Equipment Manager", A.EquipmentManagerShown, MyEquipmentTab, EquipmentManagerTab),
                    Note("Sets: Default, Backstab, Pre-rest HP, Pre-rest Mana, While Moving, Bossing"),
                    Do("Pick a set and click Update from live, or choose an item per slot", A.GearSetEdited,
                        T.UpdateFromLiveButton, T.SlotItemBox),
                    Note("Action → Equip ▸ wears a set; Equip Now wears the one shown", T.EquipMenu, T.EquipNowButton)),
                Step("Combat profiles", "ViewMenu",
                    Do("View → Settings… → Combat", A.CombatSectionShown, T.SettingsMenu, CombatSection),
                    Note("Combat profile: + adds a profile, ✕ removes the active one, Profile name renames it",
                        T.CombatProfileAddButton, T.CombatProfileNameBox),
                    Note("A profile keeps the Combat and Health tabs' setup, and some of Spells and Party"),
                    Note("Action → Combat Profiles switches between them", T.CombatProfilesMenu)),
            }),
        new GuideDefinition("backstabgear", Character, "Backstab gear, then back to fighting gear",
            "Wear your backstab gear for the opening stab, and your fighting weapon once it fails.", new[]
            {
                OpenWorkshop(),
                Step("Your fighting gear: the Default set", null,
                    Do("Click the My Equipment tab — Equipment Manager", A.EquipmentManagerShown, MyEquipmentTab, EquipmentManagerTab),
                    Do("Click Default in the set list", A.DefaultSetPicked, T.GearSet(EquipTriggerType.Default)),
                    Note("Wear your fighting weapon and armour in the game"),
                    Do("Click Update from live, or choose an item per slot", A.DefaultSetEdited, T.UpdateFromLiveButton, T.SlotItemBox),
                    Note("Its Weapon is the one your normal attacks swing — what you go back to")),
                Step("Your backstab gear: the Backstab set", null,
                    Do("Click Backstab in the set list", A.BackstabSetPicked, T.GearSet(EquipTriggerType.Backstab)),
                    Note("Wear your backstab weapon and gear in the game"),
                    Do("Click Update from live, or choose an item per slot", A.BackstabSetEdited, T.UpdateFromLiveButton, T.SlotItemBox),
                    Do("Click Enable so MudPlay may wear it — left off, backstabs use the Default weapon", A.BackstabSetEnabled, T.EnableSetButton)),
                Step("Turn backstab on", "ViewMenu",
                    Do("View → Settings… → Combat", A.CombatSectionShown, T.SettingsMenu, CombatSection),
                    Do("Tick Do BS attacks", A.BackstabTurnedOn, T.DoBackstabBox),
                    Do("Click OK (or Apply)", A.SettingsApplied, T.SettingsOkButton, T.SettingsApplyButton)),
                Step("Sneak in", "ActionMenu",
                    Note("A backstab needs a sneak: tick Action → Auto Sneak", T.AutoSneakMenu),
                    Note("Your character needs some Stealth to sneak")),
                Step("What happens in a fight", null,
                    Note("Before each sneak, the Backstab set's weapon and armour go on"),
                    Note("You open on the monster with a backstab in that gear"),
                    Note("It missed or didn't kill? Your next attack puts the Default set's weapon back in your hand first"),
                    Note("Armour the Backstab set covers stays on while Do BS attacks is ticked"),
                    Note("Rather leave than fight after a failed stab? Tick Run if BS fails in Settings → Combat", T.RunIfBsFailsBox)),
            }),

        // ----- Settings & help --------------------------------------------
        new GuideDefinition("settings", Settings, "The Settings window",
            "Find your way around Settings: sections, search, and saving.", new[]
            {
                Step("Open Settings", "ViewMenu",
                    Do("View → Settings…", A.SettingsOpened, T.SettingsMenu)),
                Step("Sections", null,
                    Do("Pick a section from the list on the left", A.SettingsSectionPicked, T.SettingsSectionList),
                    Note("Each section's banner says where it's kept: Character profile settings, BBS settings or Global client settings")),
                Step("Search", null,
                    Do("Type in Search settings…", A.SettingsSearched, T.SettingsSearchBox),
                    Note("Matching sections and labels are highlighted — nothing is hidden")),
                Step("Save or throw away", null,
                    Do("Change something, then click Apply (stays open) or OK (saves and closes)", A.SettingsApplied,
                        T.SettingsApplyButton, T.SettingsOkButton),
                    Note("Cancel, or the window's X, throws unsaved changes away"),
                    Note("Pressing the Settings shortcut again while it's in front saves, like OK")),
            }),
        new GuideDefinition("bugreport", Settings, "Send a bug report",
            "Capture what the client was doing so a problem can be fixed.", new[]
            {
                Step("Write the report", "BugReportMenu",
                    Note("Do it right after the problem, while it's still fresh"),
                    Note("Click Bug Report on the menu bar (or right-click the terminal → Bug report…)", T.BugReportMenu),
                    Do("Describe what went wrong, then click Write report", A.BugReportWritten,
                        T.BugReportDescription, T.BugReportWriteButton)),
                Step("Send it", null,
                    Note("The report file is saved on your Desktop"),
                    Note("Help → Report an issue… opens the issue page — attach the file there", T.ReportIssueMenu)),
            }),
    };

    // The first-run setup tour: only the steps still missing, then Connect.
    private static GuideDefinition Setup(GuideProbes p)
    {
        GuideLine Action(string text, string key, params string[] targets) => new(text, key, Targets: targets);
        return new GuideDefinition(SetupId, GettingStarted, "First-time setup",
            "Add a BBS and a character, import game data, and connect.", new[]
            {
                new GuideStep("Add a BBS", new[]
                {
                    Action("File → Profile Management", A.ProfileManagement, T.ProfileManagementMenu),
                    Action("Click Add (under BBSes)", A.AddBbs, T.AddBbsButton),
                    Action("Enter the host/IP + port", A.BbsHostPort, T.BbsHostPort),
                    Action("Click OK", A.BbsSaved, T.SettingsOkButton),
                }, "FileMenu", p.HasBbs, Include: () => !p.HasBbs()),

                // Added on the unnamed default profile, the character is loaded and
                // Profile Management closes (ProfileManagerViewModel.AddProfileAsync).
                // The step ends there, not at the add: a new player used to go on
                // playing the unnamed profile, with that window left open over the
                // main one (user, 2026-10-14).
                new GuideStep("Add a character", new[]
                {
                    Action("File → Profile Management", A.ProfileManagement, T.ProfileManagementMenu),
                    Action("Click Add (under Characters)", A.AddCharacter, T.AddCharacterButton),
                    // Ticked by the load, not the click: a step whose lines are all
                    // ticked is done, and this one is done when the character is loaded.
                    new GuideLine("Name it, then Save (it's loaded, and Profile Management closes)",
                        A.CharacterAdded, p.CharacterLoaded, new[] { T.NameSaveButton }),
                }, "FileMenu", () => p.HasCharacter() && p.CharacterLoaded(), Include: () => !p.HasCharacter()),

                new GuideStep("Import game data", new[]
                {
                    Action("Game Data → Import .mdb", A.ImportMdb, T.ImportMdbMenu),
                    Action("Pick your MajorMUD .mdb file", A.GameDataImported),
                }, "GameDataMenu", p.HasGameData, Include: () => !p.HasGameData()),

                new GuideStep("Connect", new[]
                {
                    new GuideLine("File → Connect (Alt+H) to enter the game", Probe: p.IsConnected, Targets: new[] { T.ConnectMenu }),
                }, "FileMenu", p.IsConnected),
            }, Resumable: false);
    }
}
