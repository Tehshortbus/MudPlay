using System.Collections.Frozen;

namespace MudPlay.Services;

// Central registry of every action that can appear on the main window toolbar.
// Maps each stable ActionId string (e.g. "ToggleConnection") to its display
// label, icon resource key (looked up via StaticResource on
// Themes/Icons.axaml), tooltip, optional shortcut hint, and the
// MainWindowViewModel command name to bind against.
//
// Both the Settings → Toolbar + Shortcuts editor and the live MainWindow.axaml
// dynamic toolbar read from this catalogue, so adding a new toolbar action is a one-line
// entry plus a glyph in the icons theme — the editor surfaces it automatically
// and the rendered toolbar resolves it through the same lookup.
public static class ToolbarItemCatalogue
{
    // One catalogue entry. ActionId is the stable identifier persisted on the
    // user's profile; CommandName is the MainWindowViewModel property the button
    // binds to (Avalonia resolves {Binding {CommandName}} via the DataContext).
    //
    // SubActions makes the button a split button: the narrow ▾ beside it picks WHICH of
    // these related actions the button runs (e.g. Drop All's unworn / everything / coins
    // / keys, or which gear set Equip wears) — picking one also runs it once — and the
    // button's own click runs the picked one from then on. The first is the default.
    public sealed record Entry(
        string ActionId,
        string Label,
        string IconResourceKey,
        string CommandName,
        string? Tooltip = null,
        string? ShortcutHint = null,
        IReadOnlyList<SubAction>? SubActions = null);

    // One entry in a split button's ▾ menu: its label and the MainWindowViewModel
    // command it runs.
    // Parameter is passed to CommandName's command (e.g. the gear-set keyword for
    // EquipSetCommand). Key is the stable id the character's pick is saved under.
    public sealed record SubAction(string Label, string CommandName, string? Tooltip = null, string? Parameter = null)
    {
        public string Key => Parameter is null ? CommandName : $"{CommandName}:{Parameter}";
    }

    private static readonly Entry[] _entries =
    {
        new("ToggleConnection",   "Connect / Disconnect", "IconPlug",
            "ToggleConnectionCommand", ShortcutHint: "Alt+H"),
        new("OpenSettings",       "Settings",             "IconGear",
            "OpenSettingsCommand"),
        new("OpenNavigation",     "Navigation",           "IconMap",
            "OpenNavigationCommand",   ShortcutHint: "Alt+M"),
        // Movement engine controls. Only one of Start / Pause is shown at a
        // time (the rows flip IsVisible with the engine state via
        // ApplyToolbarRowState); Stop appears whenever an engine is active.
        // Start opens the Manage dialog (or runs the staged loop) when idle.
        new("MovementStart",      "Start movement",       "IconPlay",
            "MovementStartCommand", ShortcutHint: "Alt+V",
            Tooltip: "Start movement — run the staged loop, or open Manage to pick one"),
        new("MovementPause",      "Pause movement",       "IconPause",
            "MovementPauseCommand", ShortcutHint: "Alt+B",
            Tooltip: "Pause the running engine (click again to resume)"),
        new("MovementStop",       "Stop movement",        "IconStop",
            "MovementStopCommand", ShortcutHint: "Alt+N",
            Tooltip: "Stop — back fully out of the running engine"),
        new("ToggleSprintMode",   "Sprint Mode",          "IconSprint",
            "ToggleSprintModeCommand",
            Tooltip: "Sprint Mode — never pause to rest, force Auto Combat off, keep casting heals; only death stops it"),
        new("OpenBackscroll",     "Backscroll",           "IconHistory",
            "OpenBackscrollCommand",   ShortcutHint: "Alt+L"),
        new("ToggleCapture",      "Capture",              "IconRecord",
            "ToggleDumpCommand", ShortcutHint: "Alt+S",
            Tooltip: "Capture — toggle session capture"),
        new("ToggleDisableHangups","Disable hangups",     "IconNoHangup",
            "ToggleDisableHangupsCommand",
            Tooltip: "Disable hangups — block every automatic disconnect; only you can hang up"),
        new("OpenWireInspector",  "Wire Inspector",       "IconSearch",
            "OpenWireInspectorCommand", ShortcutHint: "F5",
            Tooltip: "Wire Inspector — view raw + stripped byte streams"),
        new("OpenConversation",   "Conversation",         "IconChat",
            "OpenConversationCommand", ShortcutHint: "Alt+C"),
        new("OpenParty",          "Party",                "IconParty",
            "OpenPartyCommand"),
        new("OpenBuffWatchdog",   "Buff Watchdog",        "IconBuffWatchdog",
            "OpenBuffWatchdogCommand", Tooltip: "Buff Watchdog — configured buffs, active timers, recast markers"),
        new("OpenDebuffWatchdog", "Debuff Watchdog",      "IconDebuffWatchdog",
            "OpenDebuffWatchdogCommand", Tooltip: "Debuff Watchdog — debuffs set up per boss, the cycle from the next room, what is on the boss now"),
        new("OpenProfileManager", "Profile Management",   "IconProfileManager",
            "OpenProfileManagerCommand", Tooltip: "Profile Management — add / rename / delete / swap characters and manage BBSes"),
        new("SaveProfile",        "Save profile",         "IconSave",
            "SaveProfileCommand",
            Tooltip: "Save profile — write the current profile and its settings to disk"),
        new("OpenWorkshop",       "Player Workshop",      "IconUser",
            "OpenWorkshopCommand",     ShortcutHint: "F1"),
        new("OpenSpellBook",      "Spell Book",           "IconBook",
            "OpenSpellBookCommand",    ShortcutHint: "F2"),
        new("OpenSessionStats",   "Session Stats",        "IconStats",
            "OpenSessionStatsCommand"),
        new("OpenRoundTotals",    "Combat Round Meter",   "IconRoundTotals",
            "OpenRoundTotalsCommand",
            Tooltip: "Combat Round Meter — each fight's damage as bars, with a history of past encounters"),
        new("OpenGameDataBrowser","Game Data Browser",    "IconDatabase",
            "OpenGameDataBrowserCommand", ShortcutHint: "F3"),
        new("OpenLogPane",        "Program Log",          "IconLog",
            "OpenLogPaneCommand",      ShortcutHint: "F4"),
        new("OpenMonsterIntel",   "Monster Intel",        "IconSearch",
            "OpenMonsterIntelCommand", Tooltip: "Monster Intel — can you safely fight it? Hit chances, attacks, abilities and resistances"),

        // ----- Action menu surface -------------------------------------------
        // These mirror the Action menu in MainWindow.axaml. The CommandName
        // resolves by reflection to the matching [RelayCommand] on
        // MainWindowViewModel. Adding an entry here also makes the action
        // available in the Settings → Toolbar + Shortcuts picker.

        // Bulk one-shot actions.
        new("ActionGetAll",       "Get All",              "IconGetAll",
            "GetAllCommand",
            Tooltip: "Get All — pick up every item on the room floor"),
        new("ActionDropAll",      "Drop All",             "IconDropAll",
            "DropAllCommand",
            Tooltip: "Drop All — ▾ picks what it drops: unworn items, everything, coins or keys",
            SubActions: new SubAction[]
            {
                new("Drop All (unworn items)", "DropAllCommand"),
                new("Drop Everything", "DropEverythingCommand",
                    "Everything held — worn gear, light, keys and coins too"),
                new("Drop Coins", "DropCoinsCommand"),
                new("Drop Keys", "DropKeysCommand"),
            }),
        new("ActionHideAll",      "Hide All",             "IconHideAll",
            "HideAllCommand",
            Tooltip: "Hide All — ▾ picks what it hides in the room: unworn items, everything, coins or keys",
            SubActions: new SubAction[]
            {
                new("Hide All (unworn items)", "HideAllCommand"),
                new("Hide Everything", "HideEverythingCommand",
                    "Everything held — worn gear, light, keys and coins too"),
                new("Hide Coins", "HideCoinsCommand"),
                new("Hide Keys", "HideKeysCommand"),
            }),
        new("ActionEquipAll",     "Equip All",            "IconEquipAll",
            "EquipAllCommand",
            Tooltip: "Equip — ▾ picks which gear set it wears (Default out of the box)",
            SubActions: new SubAction[]
            {
                new("Default set", "EquipSetCommand", Parameter: "default"),
                new("Backstab set", "EquipSetCommand", Parameter: "backstab"),
                new("Pre-rest HP set", "EquipSetCommand", Parameter: "resthp"),
                new("Pre-rest Mana set", "EquipSetCommand", Parameter: "restma"),
                new("While Moving set", "EquipSetCommand", Parameter: "moving"),
                new("Bossing set", "EquipSetCommand", Parameter: "bossing"),
            }),
        new("ActionDepositAll",   "Deposit All",          "IconDepositAll",
            "DepositAllCommand",
            Tooltip: "Deposit All — bank wealth to the keep-on-hand floor"),

        // Casting spell profiles. The cycle button shows "P<active#>" and swaps on
        // click (left = next, right = previous, handled in the toolbar code-behind).
        // The menu button shows the same "P<active#>" and opens a fly-out of profiles
        // (also code-behind), so it has no bound command.
        new("CycleCombatProfile", "Combat Profile (cycle)", "IconCombatProfile",
            "CycleCombatProfileCommand",
            Tooltip: "Combat spell profile — left-click next, right-click previous"),
        new("CombatProfileMenu",  "Combat Profile (menu)",  "IconCombatProfileMenu",
            "",
            Tooltip: "Combat spell profile — click to pick one from the list"),

        // Sends the in-game "exp" command (experience-to-next readout).
        new("SendExp",            "Exp",                  "IconExp",
            "SendExpCommand",
            Tooltip: "Exp — send the in-game \"exp\" command"),

        // Recovery escape hatch — drop my own conditions and the movement holds
        // / party-wait signals they drive, returning me to an idle, unafflicted
        // state (unsticks a condition that latched but never saw its wear-off).
        new("ResetStates",        "Reset States",         "IconLoop",
            "ResetStatesCommand",
            Tooltip: "Reset States — stop every engine and clear stuck ailments, waits, holds and pending walks (return to idle; auto toggles untouched)"),

        // The master switch. Active = on; clicking it off stops everything
        // automatic (remembering which toggles were on), clicking it back on
        // gives them back.
        new("ToggleAllAutoOff",   "All auto-responses",   "IconKillSwitch",
            "AllAutoOffCommand",
            Tooltip: "Master switch — off stops everything automatic (autos, remote commands, triggers, events, polls, walks); on gives it back"),

        // Auto-engine toggles. Button is depressed (IsActive) while its
        // matching GeneralSettings.AutoMode flag is on; clicking flips it.
        new("ToggleAutoCombat",   "Auto Combat",          "IconAutoCombat",
            "ToggleAutoCombatCommand",
            Tooltip: "Toggle Auto Combat on / off"),
        new("ToggleAutoNuke",     "Auto Nuke",            "IconAutoNuke",
            "ToggleAutoNukeCommand",
            Tooltip: "Toggle Auto Nuke on / off"),
        new("ToggleAutoHealRest", "Auto Rest / Heal",     "IconAutoHeal",
            "ToggleAutoHealRestCommand",
            Tooltip: "Toggle Auto Heal and Auto Rest together: both on, or both off"),
        new("ToggleAutoHeal",     "Auto Heal",            "IconAutoHealOnly",
            "ToggleAutoHealCommand",
            Tooltip: "Toggle Auto Heal on / off: heal and cure casts, and aiding a downed party member"),
        new("ToggleAutoRest",     "Auto Rest",            "IconAutoRest",
            "ToggleAutoRestCommand",
            Tooltip: "Toggle Auto Rest on / off: resting and meditating when HP or mana runs low"),
        new("ToggleAutoBless",    "Auto Bless",           "IconAutoBless",
            "ToggleAutoBlessCommand",
            Tooltip: "Toggle Auto Bless on / off"),
        new("ToggleAutoLight",    "Auto Light",           "IconAutoLight",
            "ToggleAutoLightCommand",
            Tooltip: "Toggle Auto Light on / off"),
        new("ToggleAutoGetItems", "Auto Get Items",       "IconAutoGetItems",
            "ToggleAutoGetItemsCommand",
            Tooltip: "Toggle Auto Get Items on / off"),
        new("ToggleAutoGetCash",  "Auto Get Cash",        "IconAutoGetCash",
            "ToggleAutoGetCashCommand",
            Tooltip: "Toggle Auto Get Cash on / off"),
        new("ToggleAutoSneak",    "Auto Sneak",           "IconAutoSneak",
            "ToggleAutoSneakCommand",
            Tooltip: "Toggle Auto Sneak on / off"),
        new("ToggleAutoHide",     "Auto Hide",            "IconAutoHide",
            "ToggleAutoHideCommand",
            Tooltip: "Toggle Auto Hide on / off"),
        new("ToggleAutoSearch",   "Auto Search",          "IconSearch",
            "ToggleAutoSearchCommand",
            Tooltip: "Toggle Auto Search on / off (search each room on entry)"),

        // (Auto-train is toggled from the Player Workshop → CP Allocation tab and
        // Settings → Auto-Trainer — no toolbar/menu/keybind surface.)
    };

    // Every catalogue entry, in registration order — the pool the Settings →
    // Toolbar picker offers. The default toolbar layout (a curated subset in a
    // specific order, with separators) lives in ToolbarDefaults, not here.
    public static IReadOnlyList<Entry> AllEntries { get; } = _entries;

    private static readonly FrozenDictionary<string, Entry> _byId =
        _entries.ToFrozenDictionary(e => e.ActionId, StringComparer.OrdinalIgnoreCase);

    // Look up an entry by its ActionId; null if unknown.
    public static Entry? Find(string? actionId)
        => actionId is null ? null : (_byId.TryGetValue(actionId, out Entry? e) ? e : null);
}
