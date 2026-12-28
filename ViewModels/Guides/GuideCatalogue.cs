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

    // A Settings page: open it from the View menu, and save it with OK or Apply.
    private static GuideStep OpenSettingsPage(string title, string id, string shownKey) =>
        Step($"Open Settings → {title}", "ViewMenu", Do($"View → Settings… → {title}", shownKey, T.SettingsMenu, T.SettingsSection(id)));

    private static GuideStep SaveSettings(params GuideLine[] notes) =>
        new("Save", notes.Append(Do("Click OK (or Apply)", A.SettingsApplied, T.SettingsOkButton, T.SettingsApplyButton)).ToList());

    private static readonly string GeneralSection = T.SettingsSection("general");
    private static readonly string RecordKeepingTab = T.WorkshopTab(CharacterWorkshopViewModel.RecordsGroupId);
    private static readonly string QuestStatusTab = T.WorkshopTab(QuestSectionViewModel.SectionId);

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
        new GuideDefinition("avoidrooms", Navigation, "Avoid rooms",
            "Keep walks out of a room, from the map or by typing it in, and let them back in.", new[]
            {
                OpenNavigation(),
                Step("Avoid a room on the map", null,
                    Do("Right-click a room on the map → Toggle: Avoid this room", A.RoomAvoided, T.NavMap),
                    Note("The map marks it with a red X; walks, loops and Auto-Lair treat it as a wall")),
                Step("Or type it in", null,
                    Do("Open AVOID / STASH ROOMS on the right and click Avoid / stash rooms…", A.AvoidRoomsEditorShown, T.NavAvoidRooms, T.NavAvoidRoomsButton),
                    Note("Pick Avoid Room, type the map and room, and click Add", T.AvoidEditorAddButton),
                    Note("Source says who put each avoid there: Manual, or the chip that holds it"),
                    Do("Click Save", A.AvoidRoomsSaved, T.AvoidEditorSaveButton),
                    Note("Game Data → Modify avoid rooms… opens the same list")),
                Step("Clear it", null,
                    Do("Right-click the room → Toggle: Avoid this room again", A.RoomUnavoided, T.NavMap),
                    Note("Or select its row in Avoid / stash rooms…, Remove, then Save"),
                    Note("A room a chip put there warns you first: removing it takes the chip off")),
                Step("Whole sets at once", null,
                    Do("Click a chip in AVOID / STASH ROOMS (Silvermere toll gate, Black Wasteland…) to put its rooms on", A.AvoidSetToggled, T.NavAvoidRooms),
                    Note("A chip that's on is red; click it again to take its rooms off, hover it for the rooms"),
                    Note("Make your own with the Make an avoid chip guide")),
            }),
        new GuideDefinition("avoidsets", Navigation, "Make an avoid chip",
            "Save a set of rooms as a chip that avoids them all with one click.", new[]
            {
                OpenNavigation(),
                Step("Open the set editor", null,
                    Do("Open AVOID / STASH ROOMS on the right and click Create / edit sets…", A.AvoidSetEditorShown, T.NavAvoidRooms, T.NavAvoidSetsButton),
                    Note("The sets are on the left: click one to load and change it, or New set to start one", T.AvoidSetNewButton)),
                Step("Pick its rooms", null,
                    Note("Keep Click rooms on the Navigation map ticked", T.AvoidSetPickOnMapBox),
                    Do("Click rooms on the Navigation map, or type a map and room and click Add", A.AvoidSetRoomAdded, T.NavMap, T.AvoidSetAddButton),
                    Note("Click a room in the set again, or ✕ on its row, to take it out")),
                Step("Name and save it", null,
                    Note("Type the set's name", T.AvoidSetNameBox),
                    Do("Click Save set — its chip appears in AVOID / STASH ROOMS", A.AvoidSetSaved, T.AvoidSetSaveButton)),
                Step("Use it", null,
                    Do("Click the chip to put its rooms on (again to take them off)", A.AvoidSetToggled, T.NavAvoidRooms),
                    Note("Right-click a chip → Edit this set… or Delete this set"),
                    Note("Every character has the same chips; the built-in ones can be changed or deleted, and Restore built-in sets brings them back")),
            }),
        new GuideDefinition("stashrooms", Navigation, "Stash rooms",
            "Mark where your excess coin and auto-stash items are hidden, and unmark it.", new[]
            {
                OpenNavigation(),
                Step("Mark a stash room", null,
                    Do("Right-click a room on the map → Toggle: Stash room", A.StashRoomMarked, T.NavMap),
                    Note("Or in AVOID / STASH ROOMS → Avoid / stash rooms…, pick Stash Room, type the map and room, Add, then Save", T.NavAvoidRoomsButton),
                    Note("Passing through it, the client stashes your excess coin and auto-stash items")),
                Step("Use it", null,
                    Note("Right-click it → Transfer Stash to Bank carries the pile to a bank you pick")),
                Step("Clear it", null,
                    Do("Right-click it → Toggle: Stash room again", A.StashRoomCleared, T.NavMap),
                    Note("Or select its row in Avoid / stash rooms…, Remove, then Save", T.NavAvoidRoomsButton)),
            }),
        new GuideDefinition("navmanage", Navigation, "Navigation Management",
            "Rename, edit, delete and import loops and Auto-Lair setups; organise Go To rooms in folders.", new[]
            {
                OpenNavigation(),
                Step("Open it", null,
                    Do("Click Navigation Management at the bottom of the right rail", A.NavigationManagementOpened, T.NavManagementButton)),
                Step("Loops & Auto-Lairs", null,
                    Note("Every saved loop and Auto-Lair setup, by folder: rename, edit, delete or move them"),
                    Note("New Loop builds one off the map by typing rooms; while it's open, left-clicking map rooms adds them"),
                    Note("Import .mp turns a MegaMUD loop file into a loop (see Import MegaMUD loops)")),
                Step("Go To", null,
                    Note("Your saved Go To rooms: make folders, add a room by name or map/room, rename and remove"),
                    Note("They show in the GOTO rail, where a click queues the walk")),
            }),
        new GuideDefinition("estimator", Navigation, "Estimate a loop's exp/hour",
            "Sketch a circuit on the map and see its exp per hour before you walk it.", new[]
            {
                OpenNavigation(),
                Step("Start estimating", null,
                    Do("Open EXP/HR ESTIMATOR on the right and click Start estimating", A.EstimatorStarted, T.NavEstimatorPanel, T.NavEstimateButton),
                    Note("It's locked while a loop is being built: save or run that first")),
                Step("Sketch the circuit", null,
                    Do("Click two or more rooms on the map, in the order you'd walk them", A.EstimatorHasTwoRooms, T.NavMap),
                    Note("Alt+click takes a room back out; drag a numbered chip onto another room to move it"),
                    Note("The exp/hr figure updates as you add rooms; a ring reads higher than an out-and-back over the same lairs")),
                Step("Tune the assumptions", null,
                    Note("⚙ Estimate Settings: I'm Rooming (the whole room at once) and Rounds to kill a mob", T.NavEstimateSettingsButton),
                    Note("Seconds per room is your time per room while fighting, about 1.2–1.4, not your bare walk speed"),
                    Note("Real-world multiplier (0.9–0.95 for attentive play) discounts what the model can't see")),
                Step("Use it", null,
                    Note("Room summons lists the summoning rooms on the circuit and what they add"),
                    Note("Load loop… pulls a saved loop in to compare; Clear rooms starts over"),
                    Note("Save as loop keeps the sketch; Stop Estimating leaves without saving"),
                    Note("Start simulating plays your own character on it: see the Simulator guide")),
            }),
        new GuideDefinition("simulator", Navigation, "Exp/hr: simulate a loop and rank hunting areas",
            "Play your character around a loop on paper, check it against your real play, and find where to hunt.", new[]
            {
                OpenNavigation(),
                Step("Open the Simulator", null,
                    Do("Open EXP/HR ESTIMATOR on the right and click Start simulating", A.SimulatorOpened, T.NavSimulatorButton),
                    Note("Type stat once after logging in so it knows your level, pools and gear")),
                Step("Simulate a loop", null,
                    Note("Pick a saved loop (or the sketch on the map) and run it: exp/hr, kills/hr, rests and deaths"),
                    Note("Runs and Hours per run set how much play each answer averages over")),
                Step("Check it against your own play", null,
                    Note("Check against my play compares the loops you ran an hour or more with what the simulator says"),
                    Note("It reads your program logs: turn on Program Log (F4) → Auto-collect logs and play first")),
                Step("Rank hunting areas", null,
                    Note("Rank areas at level builds a lair tour for every area you can reach and ranks them, safe ones first"),
                    Note("Your own saved loops are ranked beside them, marked ★; Cancel stops a long ranking")),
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

        new GuideDefinition("autotrain", Automation, "Auto-Train",
            "Plan where your CP goes, and let MudPlay walk to a trainer and train as you level.", new[]
            {
                OpenWorkshop(),
                Step("Plan your CP", null,
                    Do("Click the Auto-Train tab — CP Allocation", A.CpAllocationShown,
                        T.WorkshopTab(CharacterWorkshopViewModel.AutoTrainGroupId), T.WorkshopTab(CpAllocationSectionViewModel.SectionId)),
                    Note("Click Add level for each level you'll train", T.AddLevelButton),
                    Note("Type each row's STR, INT, WIL, AGL, HEA and CHM points — CP Left counts down as you type"),
                    Note("Remove row takes the top or bottom row off; Reset clears the plan")),
                Step("Turn it on", null,
                    Note("Tick Auto-train (level up at trainers): during a loop or Auto-Lair it walks to a trainer and trains", T.AutoTrainBox),
                    Note("Auto-train stats (apply CP plan) spends your CP by the plan; Auto-train party trains with your party"),
                    Note("Train now goes to train at once; Apply this level trains the picked row where you stand", T.TrainNowButton),
                    Note("Solo, it trains only while a loop or Auto-Lair runs")),
                OpenSettingsPage("Auto-Trainer", "autotrainer", A.AutoTrainerSectionShown),
                Step("When and where", null,
                    Note("Train once this many levels are stacked: wait for that many before the trip"),
                    Note("Do not train above level: a cap; 0 means none"),
                    Note("WHICH TRAINER: Closest trainer or Cheapest trainer (lowest markup)"),
                    Note("WHEN SHORT ON CASH: fetch the fee from your stash rooms, a bank, or keep looping"),
                    Note("The Trainers tab: untick Use? to skip a trainer")),
                SaveSettings(),
            }),
        new GuideDefinition("autolight", Automation, "Auto-Light",
            "Keep a light ready for the dark rooms on your route.", new[]
            {
                Step("Turn it on", "ViewMenu",
                    Note("View → Settings… → General", T.SettingsMenu, GeneralSection),
                    Note("Tick Auto-Light under Auto-Engines base modes", T.AutoLightBox),
                    Note("While playing, Action → Auto Light turns it on and off")),
                Step("Pick the light", null,
                    Do("Click Auto-Light in the list", A.AutoLightSectionShown, T.SettingsSection("autolight")),
                    Note("Preferred light: Automatic (per route), Only use my room-light spell (no items), or a light to buy", T.PreferredLightBox),
                    Note("Carry (hours): burn time to keep stocked; 0 buys none"),
                    Note("Reorder at (min left): restock at a shop when the lit light gets this low; 0 turns it off")),
                SaveSettings(
                    Note("Lighting with a spell? Add it in View → Buff Watchdog, cast on yourself, with Only when the room is dark ticked")),
            }),
        new GuideDefinition("health", Automation, "Resting, healing and running",
            "When to rest, when to heal, and when to run or hang up.", new[]
            {
                Step("Turn it on", "ViewMenu",
                    Note("View → Settings… → General", T.SettingsMenu, GeneralSection),
                    Note("Tick Auto-Heal and Auto-Rest", T.AutoHealBox, T.AutoRestBox),
                    Note("While playing, Action → Auto Rest / Heal turns both on and off")),
                Step("Set the thresholds", null,
                    Do("Click Health + Healing in the list", A.HealthSectionShown, T.SettingsSection("health")),
                    Note("Percentage or Value: whether the numbers are a share of your maximum or points"),
                    Note("Rest if below: rest after a fight at or below this; Rest max: stand up again at this"),
                    Note("The Mana / Kai group has the same for your mana")),
                Step("Running and hanging up", null,
                    Note("Run if below: run during a walk, loop or Auto-Lair when HP drops this low; 0 turns it off"),
                    Note("Hang up if below: the last resort, with a hostile in the room"),
                    Note("Go backwards if running and Break combat before running are on Settings → Combat"),
                    Note("Heal spells and their lines are on the Healing tab, the same as View → Party & Healing → Healing (see its own guide)")),
                SaveSettings(),
            }),
        new GuideDefinition("cash", Automation, "Coins, banking and items",
            "Pick up coins and items, bank your wealth, and sell or stash loot.", new[]
            {
                Step("Turn it on", "ViewMenu",
                    Note("View → Settings… → General", T.SettingsMenu, GeneralSection),
                    Note("Tick Auto-Get Items and Auto-Get Cash", T.AutoGetItemsBox, T.AutoGetCashBox)),
                Step("Coins and the bank", null,
                    Do("Click Cash + Items in the list", A.CashSectionShown, T.SettingsSection("cash")),
                    Note("Per-currency policy: Collect, Ignore or Discard each coin"),
                    Note("Auto-deposit if wealth exceeds / if coins exceed: a bank trip once either is crossed; 0 is off"),
                    Note("Bank: where deposits go — nothing is deposited until it's set", T.BankBox),
                    Note("Minimum cash to keep on hand: what stays in your pocket after a deposit")),
                SaveSettings(),
                Step("Each item's rules", null,
                    Note("Game Data → Open Browser… → Items, then double-click an item"),
                    Note("Auto-collect picks it up on walks and loops; Max to get caps how many"),
                    Note("Auto-sell sells it at a shop that buys it; Auto-stash hides it in a stash room; Auto-discard drops it"),
                    Note("Stash rooms: right-click a room on the Navigation map → Toggle: Stash room")),
            }),
        new GuideDefinition("party", Automation, "Party play",
            "Your rank, and waiting for members.", new[]
            {
                OpenSettingsPage("Party", "party", A.PartySectionShown),
                Step("Your place", null,
                    Note("Rank: Front, Mid or Back — sent when you join as a follower"),
                    Note("Healing the party is set in View → Party & Healing: the Party & Healing guide walks through it")),
                Step("Waiting and leading", null,
                    Note("Wait if members are below: hold the party's movement while anyone's HP is this low; 0 turns it off"),
                    Note("If leading, wait only (s): how long any party wait lasts"),
                    Note("Options: Ignore @wait when leading, Use @panic while leading, Ignore @panics, Re-invite lost party members"),
                    Note("Party buffs go in View → Buff Watchdog")),
                SaveSettings(),
            }),
        new GuideDefinition("partyhealing", Automation, "Party & Healing: set up and use",
            "Set your heals, the party's, click healing and the cures, then heal from the party frames.", new[]
            {
                Step("Open Party & Healing", "ViewMenu",
                    Do("View → Party & Healing", A.PartyHealingOpened, T.PartyHealingMenu)),
                Step("Show the setup", null,
                    Do("Click the Healing tab (or Both, for the setup beside the frames)", A.PartyHealingTabShown, T.PartyHealingTabs),
                    Note("The Healing tab grows the window to fit, up to twice the Party tab's height, then scrolls")),
                Step("Pick the combat profile", null,
                    Note("Each chip is a combat profile: click one to switch to it — its healing goes live and shows here", T.HealingProfileChips),
                    Note("In profile, on a group: kept per combat profile; unticked, every profile shares one copy"),
                    Note("Cures and @heal requests are the character's own, whatever the profile")),
                Step("Healing yourself", null,
                    Do("Type a Minor heal spell (its code or name) and pick it", A.PartyHealingEdited, T.MinorHealBox),
                    Note("Each heal casts when your HP is under its number; Emergency goes ahead of everything", T.SelfHealingSection),
                    Note("HP lines as % or HP values: the grey text shows what each number means in the other unit"),
                    Note("Mana floor: resting heals wait while your mana is at or under it; combat heals have none"),
                    Note("A box outlined red holds a spell you haven't learned, or one only others can take")),
                Step("Heals over time for you", null,
                    Do("Type a Minor heal over time spell (its code or name) and pick it", A.PartyHealingEdited, T.MinorHotBox),
                    Note("It goes ahead of the Minor heal under its own Below line, then waits out its cooldown", T.SelfHotRows),
                    Note("Below: in your HP unit; until you change it, it follows the Minor (or Major) heal's line"),
                    Do("Type a Cooldown: m:ss or seconds, 0 for no wait", A.PartyHealingEdited, T.MinorHotCooldownBox),
                    Note("The cooldown starts once the cast is seen to land; empty is the spell's duration, shown greyed"),
                    Note("Major heal over time works the same for the major band, and covers the minor band while it runs"),
                    Note("Emergency is always a direct heal, never a heal over time")),
                Step("Healing the party", null,
                    Note("Single target / Party Healing direct heals for the minor and major lines", T.PartyHealingSection),
                    Note("Minor / Major heal a member below: the member's HP % each heal casts under"),
                    Note("Party Healing when this many are under: when the party heal replaces the single one"),
                    Note("@heal requests: the channel you ask on, and whether to answer players outside the party")),
                Step("Heals over time for the party", null,
                    Note("A Minor and a Major row for one member and for the whole party, ahead of the direct heals", T.PartyHotRows),
                    Note("Below: the member HP % it casts under; until you change it, the band's member line"),
                    Note("Cooldown: m:ss or seconds from when it lands; one member's runs for that member only"),
                    Note("Party Healing goes first once enough members are under its line, and ahead of your own heal over time"),
                    Note("A Minor one is never cast where it would strip a running Major one")),
                Step("See why a heal went out", "ToolsMenu",
                    Do("Tools → Program Log… (F4)", A.ProgramLogOpened, T.ProgramLogMenu),
                    Note("Each heal writes a heal decision: line, its HP against every line and where each heal over time stood"),
                    Note("A heal held back for another says so once; a bug report lists the cooldowns still running")),
                Step("Frame Click Healing", null,
                    Note("Left click / Right click: the spell a click on a member's frame casts on them next", T.LeftClickBox),
                    Note("Blank: that click does nothing", T.FrameClickSection)),
                Step("Cures", null,
                    Note("Cure holds, poison, disease, major disease and blindness: you first, then party members", T.CuresSection),
                    Note("After combat waits for the fight to end; major disease uses Cure disease's box"),
                    Note("The Ignore boxes and the between-round order stay in Settings → Spells + Ailments")),
                Step("The same setup in Settings", "ViewMenu",
                    Do("View → Settings… → Health + Healing", A.HealthSectionShown, T.SettingsMenu, T.SettingsSection("health")),
                    Note("The same healing, under the rest and run lines, saved with OK or Apply instead of as you edit"),
                    Note("Handy for a new combat profile: add it with the chips there and set its healing before you save"),
                    Note("Each place shows what the other saved; once you change something there, OK keeps what you see")),
                Step("Read the frames", null,
                    Do("Click the Party tab", A.PartyHealingTabShown, T.PartyHealingTabs),
                    Note("Each frame: name, class and level over the HP bar, mana under it (violet for a mystic's kai)", T.PartyFrames),
                    Note("The lines: minor and major heal, emergency on your own row, and the wait line when you lead"),
                    Note("A hit flashes the HP lost and shows the amount for a moment"),
                    Note("☰ picks what the frames show: rank chips, class and level, numbers, mana bars, HP colours, each ailment chip", T.PartyFrameMenuButton)),
                Step("Heal by clicking", null,
                    Note("Left- or right-click a frame: that click's spell on them is the next between-round cast", T.PartyFrames),
                    Note("Click a HELD / PSN / DIS / BLD chip to cure that member next; hover a chip to see what it casts"),
                    Note("Party · Minor / Major in the header queue the whole-party heal", T.PartyHealChips),
                    Note("Only your own emergency heal goes first; the same click again takes it back, and it lapses after 30 s")),
                Step("Try it (optional)", null,
                    Note("Program Log → Simulate buttons → tick Simulate party button"),
                    Note("Click Simulate: made-up hits, heals and ailments play each round, with stand-ins when you're solo", T.PartySimulateButton),
                    Note("Nothing is sent or saved; click End simulation to stop"),
                    Note("Settings → Display → Party & Healing appearance sets the font and every colour")),
            }),
        new GuideDefinition("spells", Automation, "Ailment handling",
            "What MudPlay does when you or a member is held, poisoned, diseased or blinded.", new[]
            {
                OpenSettingsPage("Spells + Ailments", "spells", A.SpellsSectionShown),
                Step("Ailments", null,
                    Note("The cure spells are set in View → Party & Healing → Healing → Cures"),
                    Note("Ignore poison / blindness / confusion / diseased: no @wait or announcement for it")),
                SaveSettings(
                    Note("Attack spells are on Settings → Combat (Spell combat); buffs in View → Buff Watchdog")),
            }),
        new GuideDefinition("teleports", Navigation, "Teleports on automatic walks",
            "Choose which teleports bank, sell, training and other automatic trips may use.", new[]
            {
                OpenSettingsPage("Teleports", "teleports", A.TeleportsSectionShown),
                Step("Allow teleports", null,
                    Note("Each line is a teleport from your game data; ⇄ marks one that runs both ways"),
                    Note("Tick the ones automatic walks may use — none are, until you tick them"),
                    Note("Filter narrows the list; Allow all and Allow none tick or clear what it shows"),
                    Note("Walks you start yourself aren't limited by this list")),
                SaveSettings(),
            }),
        new GuideDefinition("roomspells", Navigation, "Rooms that hurt",
            "Room spells that damage you, and whether they stop you resting there.", new[]
            {
                OpenSettingsPage("Room Spell Config", MudPlay.ViewModels.Settings.PeriodicDamageRoomSpellsSectionViewModel.SectionId, A.RoomSpellsSectionShown),
                Step("Set them up", null,
                    Note("Wear the item that negates a room's spell before stepping in: on by default"),
                    Note("BARS RESTING ticked: no rest or meditate starts in a room with that spell; MudPlay rests next door"),
                    Note("Click a spell to list its rooms below; a room link shows it on the map"),
                    Note("Reset to defaults puts the ticks back")),
                SaveSettings(),
            }),
        new GuideDefinition("sounds", Settings, "Sounds",
            "Play a sound when something happens.", new[]
            {
                OpenSettingsPage("Sounds", "sounds", A.SoundsSectionShown),
                Step("Pick the sounds", null,
                    Note("Sounds enabled and Master volume act on every sound"),
                    Note("Tick a moment to give it a sound — none is ticked to start"),
                    Note("Choose a built-in tone or Custom file… (Browse… picks the file), and set its own volume"),
                    Note("▶ plays it as set")),
                SaveSettings(),
            }),
        new GuideDefinition("talk", Automation, "Talk: chat and @-command safety",
            "Who may steer your character with @-commands, what they're told when refused, and chat logging.", new[]
            {
                OpenSettingsPage("Talk", "talk", A.TalkSectionShown),
                Step("Remote commands", null,
                    Note("Disallow all remote control commands ignores every @-command from anyone"),
                    Note("Disallow @party commands stops party members steering you with @party attack, @party rest…"),
                    Note("Disallow @commands from telepaths, gangpaths, say or broadcast shuts those channels"),
                    Note("Warn sender on invalid / denied remote command, and the Failure message they're sent"),
                    Note("Who may use which @-command is set per player: see the Player permissions guide")),
                Step("Meeting players and the chat log", null,
                    Note("Greet players when first met; Look back when a player looks at us"),
                    Note("Log conversations / Log transactions keep chat and trades in files"),
                    Note("Emoji, custom emotes, and the Conversation window's font are here too; View → Conversation shows the chat")),
                SaveSettings(),
            }),
        new GuideDefinition("othersettings", Automation, "Traps, doors and other walking options",
            "Disarming traps with your party, picking doors, searching hidden exits, and Run and Sprint stops.", new[]
            {
                OpenSettingsPage("Other", "other", A.OtherSectionShown),
                Step("Traps and doors", null,
                    Note("Utilize self or party members to disarm traps: walks disarm a trapped exit, or ask a party member with @trap"),
                    Note("@trap max disarms caps the tries; Door max pick and Pick locks instead of bashing set how doors are opened"),
                    Note("Hidden exit max searches caps searching for a hidden way")),
                Step("Safety and walking", null,
                    Note("Block @suicide commands when lives ≤ protects a character near its last life"),
                    Note("Stop auto-sneaking while a carried item leaves under … % chance to sneak"),
                    Note("Auto-request @comeback when left behind; Only auto-invite while navigation is running"),
                    Note("Stopping a Run turns Auto-Combat back on; Stopping a Sprint ends Sprint Mode"),
                    Note("Global client settings below: the maze and pyramid solvers and how long the map holds a browsed view")),
                SaveSettings(),
            }),
        new GuideDefinition("pvp", Automation, "PvP",
            "What to do when an enemy player shows up or a player attacks you.", new[]
            {
                Step("Turn PvP on for the realm", "ViewMenu",
                    Note("View → Settings… → BBS + Status Bar", T.SettingsMenu, T.SettingsSection("bbs")),
                    Note("Tick PvP is enabled on this realm — until then nothing on the PvP tab is acted on", T.PvpEnabledBox)),
                Step("Choose the response", null,
                    Do("Click PvP in the list", A.PvpSectionShown, T.SettingsSection("pvp")),
                    Note("ACTION: Hang up immediately, Flee then hang up, Flee (come back later), Attack, or Chase and attack"),
                    Note("FLEEING: Flee to a GOTO favourite, or No. of rooms to flee back along your route"),
                    Note("Notify gang members, Re-connect after PvP, and PVP SPELLS are below")),
                SaveSettings(
                    Note("Mark players as Enemy in View → Players")),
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
                    Note("A profile keeps the Combat and Health tabs' setup, some of Spells, and the healing in Party & Healing"),
                    Note("Action → Combat Profiles switches between them", T.CombatProfilesMenu)),
            }),
        new GuideDefinition("gearfinder", Character, "Gear Finder: find your best loadout",
            "Let MudPlay pick the gear that scores best for what you want, within the weight you can carry.", new[]
            {
                OpenWorkshop(),
                Step("Open the Gear Finder", null,
                    Do("Click the My Equipment tab, then Item Finder", A.ItemFinderShown, MyEquipmentTab, T.WorkshopTab(ItemFinderViewModel.SectionId)),
                    Note("Click Gear Finder ▸ to open the planning panel beside the table", T.GearFinderButton)),
                Step("Start from what you wear", null,
                    Note("Import from live fills the trial slots with your worn gear; Clear empties them"),
                    Note("Right-click a row → Trial-Equip this Item puts it in its slot")),
                Step("Who swings at what", null,
                    Note("Configure Estimates sets your level and stats, and a target: pick a monster to fill its AC, resist and dodge"),
                    Note("Attack type picks Attack, Bash, Smash, Backstab or a martial-arts strike")),
                Step("Find the best", null,
                    Note("Find Best searches only what the table shows: narrow it first (Armour Type Leather, Slot, Backstab-capable only…)"),
                    Note("Pick a criterion: Armour Class, Effective AC vs Evil, Backstabbing, Damage / Round, any stat"),
                    Note("Target weight keeps the loadout Light, Medium or Heavy"),
                    Do("Click + Add to search order to stack criteria, then Find Best", A.GearFinderRun, T.GearFinderAddButton, T.FindBestButton),
                    Note("Hold a slot to keep its pick through the next Find Best")),
                Step("Read it and wear it", null,
                    Note("Trial damage: hit chance, damage per hit and per round for the attack type"),
                    Note("Missing? colours each slot: green you wear it, red you don't, yellow nothing picked"),
                    Note("Put the pieces on yourself, then save them as a gear set in Equipment Manager")),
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

        new GuideDefinition("questrun", Character, "Run a quest automatically",
            "Preview what a run of a quest would do, then start it.", new[]
            {
                OpenWorkshop(),
                Step("Pick a quest", null,
                    Do("Click the Quest Status tab", A.QuestStatusShown, QuestStatusTab),
                    Note("Available lists what you can take on now"),
                    Note("Pick the alignment paths you're on with the Good / Neutral / Evil path chips"),
                    Note("Click a quest's card to see it in full on the right")),
                Step("Preview the run", null,
                    Do("Click Auto-run Solo… on the quest", A.QuestPreviewed, T.QuestAutoRunButton),
                    Note("The strip above lists what it hands in, where it will pause, and its next actions"),
                    Note("A step with more than one way: tick the way to take, or it pauses there and asks")),
                Step("Run it", null,
                    Do("Click Start", A.QuestRunStarted, T.QuestRunStartButton),
                    Note("Current action shows what it's doing; Pause, Resume and Stop control it"),
                    Note("Kill steps need Auto-Combat on; it won't start while a loop, Auto-Lair or walk runs")),
            }),
        new GuideDefinition("tasks", Character, "Daily and weekly tasks",
            "Anomaly's repeatable tasks: find one and let MudPlay do it.", new[]
            {
                OpenWorkshop(),
                Step("Find a task", null,
                    Do("Click the Quest Status tab", A.QuestStatusShown, QuestStatusTab),
                    Note("Click the Daily or Weekly chip — they show on Anomaly's game data only"),
                    Note("A ✕ task has no slot left until the reset: you can read it, not run it"),
                    Note("All givers lists every giver's tasks, not only your level's")),
                Step("Run it", null,
                    Do("Click Auto-run Solo on the task", A.TaskRunStarted, T.TaskAutoRunButton),
                    Note("It walks to the giver, takes the task, does its goals in order and turns it in"),
                    Note("⌖ walks you to the giver yourself")),
            }),
        new GuideDefinition("bosses", Character, "Boss timers",
            "Time boss kills so you know when each is back.", new[]
            {
                OpenWorkshop(),
                Step("Open Bosses", null,
                    Do("Click Record Keeping, then Bosses", A.BossesShown, RecordKeepingTab, T.WorkshopTab(BossesSectionViewModel.SectionId))),
                Step("Time a kill", null,
                    Do("Click Now on a boss you just killed (Mark sets another time)", A.BossTimerMarked, T.BossNowButton, T.BossMarkButton),
                    Note("The 100% column counts down to its return; the early columns show when it may be back sooner")),
                Step("Each boss's settings", null,
                    Note("Stop before halts automation one room short of the boss"),
                    Note("Grab All picks up its whole drop table when it dies")),
                Step("Share and manage", null,
                    Note("Sync Timers… asks other players' clients for their timers — they must allow @timer", T.SyncTimersButton),
                    Note("Manage Bosses… adds, edits and removes bosses", T.ManageBossesButton)),
            }),
        new GuideDefinition("deathrecovery", Character, "Getting your deathpile back",
            "Recover the items you dropped when you died.", new[]
            {
                OpenWorkshop(),
                Step("Set it up", null,
                    Do("Click the Death Recovery tab", A.DeathRecoveryShown, T.WorkshopTab(DeathSectionViewModel.SectionId)),
                    Note("Tick Auto-Recover Deathpiles to pick your pile up when you're back in the room", T.AutoRecoverBox),
                    Note("Auto-Equip After Recovery wears your gear again as it comes back")),
                Step("Recover a death", null,
                    Note("Click a death in the list"),
                    Note("Recover Now walks to the room and picks the pile up", T.RecoverNowButton),
                    Note("How did I Die? replays what happened; Mark Recovered for one you got back yourself")),
            }),
        new GuideDefinition("chestoffload", Character, "Selling a boss chest",
            "Open a chest you carry and sell just what came out of it.", new[]
            {
                OpenWorkshop(),
                Step("Open the chest", null,
                    Do("Click Record Keeping, then Chest Offload", A.ChestOffloadShown, RecordKeepingTab, T.WorkshopTab(ChestOffloadViewModel.SectionId)),
                    Note("Under Containers you're holding, click the container to open it — Auto-All must be on"),
                    Note("The list shows only what that open added, grouped into the fewest shops")),
                Step("Sell it", null,
                    Note("Sell Tour walks to each shop and sells", T.SellTourButton),
                    Note("Or per shop: Sell All or Drop All; per item: Sell, Drop, or ⇄ another shop")),
            }),
        new GuideDefinition("charinfo", Character, "Character sheet, calculators and level projection",
            "Read your stats and what each one gives, and see your character level by level ahead.", new[]
            {
                OpenWorkshop(),
                Step("Character Info", null,
                    Do("Click the Character Info tab", A.CharacterInfoShown, T.WorkshopTab(CharacterInfoSectionViewModel.SectionId)),
                    Note("Your stats, skills, HP and mana regen, and the charges left on items you carry"),
                    Note("Click a base stat's name (Strength, Intellect…) for Stat Breakpoints: where each point starts to pay")),
                Step("Calculators", null,
                    Note("The Calculators tab works out what a change would do before you make it", T.WorkshopTab(CalculatorsSectionViewModel.SectionId))),
                Step("Level Projection", null,
                    Do("Click the Level Projection tab", A.LevelProjectionShown, T.WorkshopTab(LevelProjectionSectionViewModel.SectionId)),
                    Note("Pick a from–to level range (and any race / class) for exp, training cost, HP and mana at each level"),
                    Note("It follows your CP Allocation plan, so planned stat raises show as accuracy, dodge, damage and more")),
            }),
        new GuideDefinition("realmrankings", Character, "Realm rankings",
            "The realm's top list with each player's exp per hour and rank changes.", new[]
            {
                OpenWorkshop(),
                Step("Open Realm Rankings", null,
                    Do("Click Record Keeping, then Realm Rankings", A.RealmRankingsShown, RecordKeepingTab, T.WorkshopTab(RealmRankingsSectionViewModel.SectionId))),
                Step("Read it", null,
                    Note("Parse Toplist sends top N and captures the list"),
                    Note("XP/HR is worked out between captures; the rank columns show who moved"),
                    Note("Reroll suspects since the capture before are flagged")),
            }),
        new GuideDefinition("sessionstats", Character, "Session stats and round totals",
            "Exp and kills per hour, where your time went, and each combat round's damage.", new[]
            {
                Step("Session Stats", "ViewMenu",
                    Do("View → Session Stats", A.SessionStatsOpened, T.SessionStatsMenu),
                    Note("Kills/hour and Exp/hour graphs, HP/MA per loop step, Player Statistics, Time Analysis and Session Statistics"),
                    Note("Hover a Time Analysis category for what counts towards it")),
                Step("Combat Round Meter", "ViewMenu",
                    Do("View → Combat Round Meter", A.RoundTotalsOpened, T.RoundTotalsMenu),
                    Note("The fight in progress as bars: each combatant's total, share and damage per round"),
                    Note("▼ picks a past encounter; hover a bar for its attacks, or the Unknown bar for its lines"),
                    Note("☰ picks the rows, damage done or taken and which fights to keep"),
                    Note("☰ → Terminal round table: whether each round prints in the terminal, its rows, stacking and cap"),
                    Note("Settings → Combat → Display has the same two sets of options; each shows a change made in the other")),
                Step("Keep a record", null,
                    Note("Program Log (F4) → Log session statistics writes these to a file every few minutes"),
                    Note("Either window can go on a toolbar button or a hotkey: Settings → Toolbar + Shortcuts")),
            }),
        new GuideDefinition("roomba", Character, "Roomba: sort a gang house",
            "Keep each kind of item in its own gang-house room.", new[]
            {
                OpenNavigation(),
                Step("Mark the Roomba rooms", null,
                    Do("Right-click a gang-house room on the map → Toggle: Roomba Room, give it its sort rules and click OK", A.RoombaRoomMarked, T.NavMap),
                    Note("The room gets a small robot marker; mark each room that holds a kind of item"),
                    Note("Right-click a marked room → Toggle: Roomba Room again clears it, rules and all")),
                OpenWorkshop(),
                Step("Check the rooms", null,
                    Do("Click Record Keeping, then Roomba", A.RoombaShown, RecordKeepingTab, T.WorkshopTab(GhManagementSectionViewModel.SectionId)),
                    Note("Or type a room's map/room and click Add Room", T.RoombaAddRoomButton),
                    Note("Tick Actively Manage on at least two rooms")),
                Step("Sort", null,
                    Note("Start Sweep visits the rooms and moves misplaced items", T.RoombaStartSweepButton),
                    Note("Start Inventory only scans and logs"),
                    Note("Roomba Log shows the whole run; Stop and Resume control it")),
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
        new GuideDefinition("display", Settings, "Display: theme and colours",
            "Pick the window theme, the terminal's colours, the map's route lines and the chat channel colours.", new[]
            {
                OpenSettingsPage("Display", "display", A.DisplaySectionShown),
                Step("Colours", null,
                    Note("Application theme: Dark, Light, or Custom — click a swatch to set each colour yourself"),
                    Note("Terminal colours: palettes made for colour-blind and low-vision play"),
                    Note("Navigation line appearance: the colour and thickness of each route line on the map"),
                    Note("Channel colors: each Conversation channel's accent and text (this character's)")),
                SaveSettings(),
            }),
        new GuideDefinition("statline", Settings, "Statline",
            "Build the prompt the game shows, which MudPlay also reads your HP and mana from.", new[]
            {
                OpenSettingsPage("Statline", "statline", A.StatlineSectionShown),
                Step("Build it", null,
                    Note("Current Statline previews how the prompt will look"),
                    Note("Pick tokens from Customize and click Add; Default goes back to full"),
                    Note("It must keep current HP (%h), current mana (%m) and the resting flag (%r) — numbers can't touch")),
                SaveSettings(
                    Note("Saved while connected, MudPlay sends set statline at once, and puts it back on each connect if the game lost it")),
            }),
        new GuideDefinition("toolbar", Settings, "Toolbar buttons and keyboard shortcuts",
            "Choose the toolbar's buttons and where it sits, and rebind any shortcut.", new[]
            {
                OpenSettingsPage("Toolbar + Shortcuts", "toolbar", A.ToolbarSectionShown),
                Step("The toolbar", null,
                    Note("Show toolbar and Toolbar position (Top, Bottom, Left, Right)"),
                    Note("Add to toolbar moves an action from the Shortcuts pool on; Remove takes it off; Move up / down reorder"),
                    Note("Add separator divides groups; Reset Toolbar to Default puts the standard layout back")),
                Step("Shortcuts", null,
                    Note("Select an action and click Change keybind… to press its new keys — it applies at once"),
                    Note("Reset Keybinds to Default; Import toolbar + Keybinds copies another character's"),
                    Note("The Help menu's website links are edited here too")),
                SaveSettings(),
            }),
        new GuideDefinition("programlog", Settings, "Program Log and Wire Inspector",
            "See what the client's engines did, and exactly what the game sent.", new[]
            {
                Step("Program Log", "ToolsMenu",
                    Do("Tools → Program Log… (F4)", A.ProgramLogOpened, T.ProgramLogMenu),
                    Note("Tick INF / WRN / ERR to filter; Search finds a source or text; Auto-scroll follows the newest"),
                    Note("Debug and Combat turn the detailed traces on for the whole client"),
                    Note("Auto-collect logs writes the session's files to the Logs folder (the Simulator's check reads them)")),
                Step("Wire Inspector", "ToolsMenu",
                    Do("Tools → Wire Inspector… (F5)", A.WireInspectorOpened, T.WireInspectorMenu),
                    Note("Raw shows control codes, Stripped the plain text, Classified how the combat engine read each line"),
                    Note("A bug report attaches what these show: see Send a bug report")),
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
