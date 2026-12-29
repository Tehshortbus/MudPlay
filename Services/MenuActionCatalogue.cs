using System.Collections.Frozen;
using System.Linq;

namespace MudPlay.Services;

// The pool of entries the user can place in the customizable terminal
// right-click menu (Settings → Toolbar + Shortcuts → Terminal right-click menu).
// Separate from ToolbarItemCatalogue on purpose: the context menu offers far
// more than the toolbar's ~40 icon actions — every main-menu command, a few
// ready-made submenus (Drop ▸ / Hide ▸ / Equip ▸), direct links to each Player
// Workshop tab, and direct links to each calculator. Command / toggle
// resolution reuses the same reflection bridge the toolbar and keybinds use: a
// CommandName is looked up as an ICommand property on MainWindowViewModel; a
// ToggleProperty as a two-way bool. Every CommandName / ToggleProperty /
// GestureProperty here is taken verbatim from the live menu bar + terminal
// context menu bindings in MainWindow.axaml, so nothing resolves to a dead item.
public static class MenuActionCatalogue
{
    public enum Kind
    {
        Command,         // CommandName → ICommand on MainWindowViewModel
        Toggle,          // ToggleProperty → two-way bool on MainWindowViewModel
        WorkshopTab,     // Parameter → CharacterWorkshop section id (OpenWorkshopTab)
        Calculator,      // Parameter → calculator id (OpenWorkshopCalculator)
        SettingsTab,     // Parameter → Settings section id (OpenSettingsTab)
        GameDataSection, // Parameter → Game Data Browser section id (OpenGameDataSection)
        WalkFlyout,      // Parameter "favorites"/"recent" → the dynamic walk submenu
        Submenu,         // Children → a ready-made submenu of other entries (Drop ▸ / Hide ▸ / Equip ▸)
    }

    public sealed record Entry(
        string Id,                 // stable id persisted in ContextMenuSettings
        string Label,              // display text in the menu + editor
        Kind EntryKind,
        string Group,              // editor grouping header (File / View / … / Workshop tabs / Calculators)
        string? CommandName = null,
        string? ToggleProperty = null,
        string? GestureProperty = null,
        string? Parameter = null,
        string? Tooltip = null,
        // Optional capability id (e.g. "sysop.goto") the rendered menu gates on: when
        // set and the capability is off, BuildContextMenuEntry omits the entry from
        // the live menu. The entry stays in the editor pool regardless — only the
        // rendered menu is gated. Null = always rendered.
        string? Capability = null,
        // Submenu kind only: the ids of the entries it nests, in order. Each is also
        // addable on its own, so a user picks the whole submenu or just the one action.
        IReadOnlyList<string>? Children = null);

    // ----- Individual File-menu commands -----
    private static readonly Entry[] _file =
    {
        new("file.connect", "Connect / Disconnect", Kind.Command, "File", CommandName: "ToggleConnectionCommand", GestureProperty: "ToggleConnectionGesture"),
        new("file.quickconnect", "Quick Connect…", Kind.Command, "File", CommandName: "OpenQuickConnectCommand"),
        new("file.disablehangups", "Disable hangups", Kind.Toggle, "File", ToggleProperty: "IsDisableHangupsActive"),
        // New / Open / Save-as profile were retired in favour of the Profile
        // Management window (add / load / rename / delete). Save profile stays as
        // a quick one-click "write current profile + settings".
        new("file.saveprofile", "Save profile", Kind.Command, "File", CommandName: "SaveProfileCommand", GestureProperty: "SaveProfileGesture"),
        new("file.quit", "Quit", Kind.Command, "File", CommandName: "QuitCommand", GestureProperty: "QuitGesture"),
    };

    // ----- Individual View-menu commands -----
    private static readonly Entry[] _view =
    {
        new("view.settings", "Settings…", Kind.Command, "View", CommandName: "OpenSettingsCommand", GestureProperty: "SettingsGesture"),
        new("view.backscroll", "Backscroll", Kind.Command, "View", CommandName: "OpenBackscrollCommand", GestureProperty: "BackscrollGesture"),
        new("view.conversation", "Conversation", Kind.Command, "View", CommandName: "OpenConversationCommand", GestureProperty: "ConversationGesture"),
        new("view.party", "Party", Kind.Command, "View", CommandName: "OpenPartyCommand", GestureProperty: "PartyGesture"),
        new("view.buffwatchdog", "Buff Watchdog", Kind.Command, "View", CommandName: "OpenBuffWatchdogCommand", GestureProperty: "BuffWatchdogGesture"),
        new("view.debuffwatchdog", "Debuff Watchdog", Kind.Command, "View", CommandName: "OpenDebuffWatchdogCommand", GestureProperty: "DebuffWatchdogGesture"),
        new("view.profilemanager", "Profile Management", Kind.Command, "View", CommandName: "OpenProfileManagerCommand", GestureProperty: "ProfileManagerGesture"),
        new("view.workshop", "Player Workshop", Kind.Command, "View", CommandName: "OpenWorkshopCommand", GestureProperty: "WorkshopGesture"),
        new("view.navigation", "Navigation", Kind.Command, "View", CommandName: "OpenNavigationCommand", GestureProperty: "NavigationGesture"),
        new("view.spellbook", "Spell Book", Kind.Command, "View", CommandName: "OpenSpellBookCommand", GestureProperty: "SpellBookGesture"),
        new("view.monsterintel", "Monster Intel", Kind.Command, "View", CommandName: "OpenMonsterIntelCommand", GestureProperty: "MonsterIntelGesture"),
        new("view.sessionstats", "Session Stats", Kind.Command, "View", CommandName: "OpenSessionStatsCommand", GestureProperty: "SessionStatsGesture"),
        new("view.roundtotals", "Combat Round Meter", Kind.Command, "View", CommandName: "OpenRoundTotalsCommand", GestureProperty: "RoundTotalsGesture"),
        new("view.events", "Events", Kind.Command, "View", CommandName: "OpenEventsCommand"),
    };

    // ----- Individual Action-menu commands -----
    // Auto-engine toggles (Auto Combat / Nuke / … and Sprint) are deliberately
    // left OUT — those live on the toolbar / Action menu as their own on/off
    // surface and don't belong in a right-click menu. One-shot manual commands
    // stay.
    private static readonly Entry[] _action =
    {
        new("action.resetstates", "Reset States", Kind.Command, "Action", CommandName: "ResetStatesCommand", Tooltip: "Stop every engine and clear stuck ailments, waits, holds and pending walks — return to idle (auto toggles untouched)"),
        new("action.getall", "Get All", Kind.Command, "Action", CommandName: "GetAllCommand", Tooltip: "Pick up every item on the room floor"),
        new("action.dropall", "Drop All", Kind.Command, "Action", CommandName: "DropAllCommand", Tooltip: "Drop every carried (unworn) item"),
        new("action.dropeverything", "Drop Everything", Kind.Command, "Action", CommandName: "DropEverythingCommand", Tooltip: "Drop everything held — worn gear, light, keys and coins too"),
        new("action.dropcoins", "Drop Coins", Kind.Command, "Action", CommandName: "DropCoinsCommand", Tooltip: "Drop every coin you're carrying"),
        new("action.dropkeys", "Drop Keys", Kind.Command, "Action", CommandName: "DropKeysCommand", Tooltip: "Drop every key on your key ring"),
        new("action.hideall", "Hide All", Kind.Command, "Action", CommandName: "HideAllCommand", Tooltip: "Hide every carried (unworn) item in the room"),
        new("action.hideeverything", "Hide Everything", Kind.Command, "Action", CommandName: "HideEverythingCommand", Tooltip: "Hide everything held in the room — worn gear, light, keys and coins too"),
        new("action.hidecoins", "Hide Coins", Kind.Command, "Action", CommandName: "HideCoinsCommand", Tooltip: "Hide every coin you're carrying in the room"),
        new("action.hidekeys", "Hide Keys", Kind.Command, "Action", CommandName: "HideKeysCommand", Tooltip: "Hide every key on your key ring in the room"),
        new("action.equipall", "Equip All", Kind.Command, "Action", CommandName: "EquipAllCommand", Tooltip: "Wear the Default gear set"),
        new("action.equip.backstab", "Equip Backstab set", Kind.Command, "Action", CommandName: "EquipSetCommand", Parameter: "backstab"),
        new("action.equip.resthp", "Equip Pre-rest HP set", Kind.Command, "Action", CommandName: "EquipSetCommand", Parameter: "resthp"),
        new("action.equip.restma", "Equip Pre-rest Mana set", Kind.Command, "Action", CommandName: "EquipSetCommand", Parameter: "restma"),
        new("action.equip.moving", "Equip While Moving set", Kind.Command, "Action", CommandName: "EquipSetCommand", Parameter: "moving"),
        new("action.equip.bossing", "Equip Bossing set", Kind.Command, "Action", CommandName: "EquipSetCommand", Parameter: "bossing"),
        // Ready-made submenus of the entries above — a user adds the submenu, or just
        // the single action they want, to their right-click menu.
        new("action.drop", "Drop ▸", Kind.Submenu, "Action", Tooltip: "Drop all / everything / coins / keys",
            Children: new[] { "action.dropall", "action.dropeverything", "action.dropcoins", "action.dropkeys" }),
        new("action.hide", "Hide ▸", Kind.Submenu, "Action", Tooltip: "Hide all / everything / coins / keys in the room",
            Children: new[] { "action.hideall", "action.hideeverything", "action.hidecoins", "action.hidekeys" }),
        new("action.equip", "Equip ▸", Kind.Submenu, "Action", Tooltip: "Wear one of your gear sets",
            Children: new[] { "action.equipall", "action.equip.backstab", "action.equip.resthp",
                              "action.equip.restma", "action.equip.moving", "action.equip.bossing" }),
        new("action.depositall", "Deposit All", Kind.Command, "Action", CommandName: "DepositAllCommand", Tooltip: "Bank wealth down to the keep-on-hand floor"),
    };

    // ----- Individual Tools-menu commands -----
    private static readonly Entry[] _tools =
    {
        new("tools.capture", "Toggle Capture", Kind.Command, "Tools", CommandName: "ToggleDumpCommand"),
        new("tools.log", "Program Log…", Kind.Command, "Tools", CommandName: "OpenLogPaneCommand", GestureProperty: "LogPaneGesture"),
        new("tools.wireinspector", "Wire Inspector…", Kind.Command, "Tools", CommandName: "OpenWireInspectorCommand"),
        new("tools.clearchatlog", "Clear chatlog", Kind.Command, "Tools", CommandName: "ClearChatlogCommand"),
        new("tools.logsfolder", "Open Logs folder…", Kind.Command, "Tools", CommandName: "OpenLogsFolderCommand"),
        new("tools.bugreport", "Bug report…", Kind.Command, "Tools", CommandName: "ReportBugCommand", Tooltip: "Capture current client state and recent output to a report file on your Desktop"),
    };

    // ----- Player Workshop tab deep-links -----
    // Parameter = the WorkshopSectionViewModel.Id (CharacterWorkshopViewModel).
    private static readonly Entry[] _tabs =
    {
        new("tab.characterinfo", "Workshop: Character Info", Kind.WorkshopTab, "Workshop tabs", Parameter: "characterinfo"),
        new("tab.death", "Workshop: Death Recovery", Kind.WorkshopTab, "Workshop tabs", Parameter: "death"),
        new("tab.levelprojection", "Workshop: Level Projection", Kind.WorkshopTab, "Workshop tabs", Parameter: "levelprojection"),
        new("tab.cpallocation", "Workshop: CP Allocation", Kind.WorkshopTab, "Workshop tabs", Parameter: "cpallocation"),
        new("tab.queststatus", "Workshop: Quest Status", Kind.WorkshopTab, "Workshop tabs", Parameter: "queststatus"),
        new("tab.equipment", "Workshop: Equipment Manager", Kind.WorkshopTab, "Workshop tabs", Parameter: "equipment"),
        new("tab.itemfinder", "Workshop: Item Finder", Kind.WorkshopTab, "Workshop tabs", Parameter: "itemfinder"),
        new("tab.calculators", "Workshop: Calculators", Kind.WorkshopTab, "Workshop tabs", Parameter: "calculators"),
        new("tab.bosses", "Workshop: Bosses", Kind.WorkshopTab, "Workshop tabs", Parameter: "bosses"),
        new("tab.chestoffload", "Workshop: Chest Offload", Kind.WorkshopTab, "Workshop tabs", Parameter: "chestoffload"),
        new("tab.ghmanagement", "Workshop: Roomba", Kind.WorkshopTab, "Workshop tabs", Parameter: "ghmanagement"),
        // Realm Rankings was a calculator before it became a tab; the key stays so
        // a menu that already lists it keeps its entry.
        new("calc.realmrankings", "Workshop: Realm Rankings", Kind.WorkshopTab, "Workshop tabs", Parameter: "realmrankings"),
    };

    // ----- Calculator deep-links (Workshop → Calculators tab → expanded + centered) -----
    // Parameter = the CalculatorId enum name (see CalculatorsSectionViewModel).
    private static readonly Entry[] _calcs =
    {
        new("calc.hit", "Calculator: Hit Calculator", Kind.Calculator, "Calculators", Parameter: "Hit"),
        new("calc.movement", "Calculator: Movement Speed", Kind.Calculator, "Calculators", Parameter: "Movement"),
        new("calc.swing", "Calculator: Swing Calculator", Kind.Calculator, "Calculators", Parameter: "Swing"),
        new("calc.backstab", "Calculator: Backstab Calculator", Kind.Calculator, "Calculators", Parameter: "Backstab"),
        new("calc.manaregen", "Calculator: Mana Regen", Kind.Calculator, "Calculators", Parameter: "ManaRegen"),
        new("calc.monsteraggro", "Calculator: Monster Aggro", Kind.Calculator, "Calculators", Parameter: "MonsterAggro"),
    };

    // ----- Settings-window tab deep-links -----
    // Parameter = the SettingsSectionViewModel.Id (SettingsWindowViewModel). Opens
    // Settings straight to that tab (the base "Settings…" entry above just opens
    // the window on whatever tab was last shown).
    private static readonly Entry[] _settingsTabs =
    {
        new("settings.general", "Settings: General", Kind.SettingsTab, "Settings tabs", Parameter: "general"),
        new("settings.toolbar", "Settings: Toolbar + Shortcuts", Kind.SettingsTab, "Settings tabs", Parameter: "toolbar"),
        new("settings.bbs", "Settings: BBS + Status Bar", Kind.SettingsTab, "Settings tabs", Parameter: "bbs"),
        new("settings.display", "Settings: Display", Kind.SettingsTab, "Settings tabs", Parameter: "display"),
        new("settings.health", "Settings: Health + Healing", Kind.SettingsTab, "Settings tabs", Parameter: "health"),
        new("settings.spells", "Settings: Spells + Ailments", Kind.SettingsTab, "Settings tabs", Parameter: "spells"),
        new("settings.combat", "Settings: Combat", Kind.SettingsTab, "Settings tabs", Parameter: "combat"),
        new("settings.party", "Settings: Party", Kind.SettingsTab, "Settings tabs", Parameter: "party"),
        new("settings.pvp", "Settings: PvP", Kind.SettingsTab, "Settings tabs", Parameter: "pvp"),
        new("settings.cash", "Settings: Cash + Items", Kind.SettingsTab, "Settings tabs", Parameter: "cash"),
        new("settings.statline", "Settings: Statline", Kind.SettingsTab, "Settings tabs", Parameter: "statline"),
        new("settings.talk", "Settings: Talk", Kind.SettingsTab, "Settings tabs", Parameter: "talk"),
        new("settings.autolight", "Settings: Auto-Light", Kind.SettingsTab, "Settings tabs", Parameter: "autolight"),
        new("settings.autolair", "Settings: Auto-Lair", Kind.SettingsTab, "Settings tabs", Parameter: "auto-lair"),
        new("settings.autotrainer", "Settings: Auto-Trainer", Kind.SettingsTab, "Settings tabs", Parameter: "autotrainer"),
        new("settings.other", "Settings: Other", Kind.SettingsTab, "Settings tabs", Parameter: "other"),
        new("settings.events", "Settings: Events", Kind.SettingsTab, "Settings tabs", Parameter: "events"),
        new("settings.sounds", "Settings: Sounds", Kind.SettingsTab, "Settings tabs", Parameter: "sounds"),
        new("settings.discord", "Settings: Discord", Kind.SettingsTab, "Settings tabs", Parameter: "discord"),
    };

    // ----- Game Data Browser section deep-links -----
    // Parameter = the GameDataBrowserViewModel section id. The first four keep their
    // original ids (they were View-menu Command entries before) so a user's saved
    // menu doesn't lose them; the rest expose the remaining browser tables.
    private static readonly Entry[] _gameData =
    {
        // The blanket "open the Game Data window" opener (on whatever tab was last
        // shown) — the base command, alongside the per-section deep-links below.
        // Mirrors "Settings…" vs the Settings-tab deep-links.
        new("view.gamedata", "Game Data Browser…", Kind.Command, "Game Data", CommandName: "OpenGameDataBrowserCommand", GestureProperty: "GameDataBrowserGesture"),
        new("view.gdplayers", "Players", Kind.GameDataSection, "Game Data", Parameter: "players"),
        new("view.gdmacros", "Macros", Kind.GameDataSection, "Game Data", Parameter: "macros"),
        new("view.gdtriggers", "Triggers", Kind.GameDataSection, "Game Data", Parameter: "triggers"),
        new("view.gdaliases", "Aliases", Kind.GameDataSection, "Game Data", Parameter: "aliases"),
        new("gamedata.monsters", "Monsters", Kind.GameDataSection, "Game Data", Parameter: "monsters"),
        new("gamedata.items", "Items", Kind.GameDataSection, "Game Data", Parameter: "items"),
        new("gamedata.spells", "Spells", Kind.GameDataSection, "Game Data", Parameter: "spells"),
        new("gamedata.rooms", "Rooms", Kind.GameDataSection, "Game Data", Parameter: "rooms"),
        new("gamedata.lairs", "Lairs", Kind.GameDataSection, "Game Data", Parameter: "lairs"),
        new("gamedata.shops", "Shops", Kind.GameDataSection, "Game Data", Parameter: "shops"),
        new("gamedata.corrections", "Corrections", Kind.GameDataSection, "Game Data", Parameter: "corrections"),
        new("gamedata.races", "Races", Kind.GameDataSection, "Game Data", Parameter: "races"),
        new("gamedata.classes", "Classes", Kind.GameDataSection, "Game Data", Parameter: "classes"),
        new("gamedata.messages", "Messages", Kind.GameDataSection, "Game Data", Parameter: "messages"),
        new("gamedata.textblocks", "TextBlocks", Kind.GameDataSection, "Game Data", Parameter: "textblocks"),
        new("gamedata.info", "Info", Kind.GameDataSection, "Game Data", Parameter: "info"),
        new("gamedata.unobtainable", "Unobtainable", Kind.GameDataSection, "Game Data", Parameter: "unobtainable"),
        new("gamedata.questflags", "Quest Flags", Kind.GameDataSection, "Game Data", Parameter: "questflags"),
        new("gamedata.flavorprefixes", "Flavor Prefixes", Kind.GameDataSection, "Game Data", Parameter: "flavor-prefixes"),
        new("gamedata.doors", "Doors", Kind.GameDataSection, "Game Data", Parameter: "doors"),
    };

    // ----- Walk-destination fly-outs (the same GOTO submenus that used to be
    // pinned at the top of the menu — now placeable / renamable like anything
    // else). Each renders its live ObservableCollection and hides when empty. -----
    private static readonly Entry[] _walk =
    {
        new("walk.favorites", "Favorites", Kind.WalkFlyout, "Walk shortcuts", Parameter: "favorites",
            Tooltip: "Your starred GOTO locations — click one to walk there. Hidden when you have none."),
        new("walk.recent", "Recent destinations", Kind.WalkFlyout, "Walk shortcuts", Parameter: "recent",
            Tooltip: "The last places you walked — click one to walk there. Hidden when empty."),
        new("walk.sysgotos", "Sys Gotos", Kind.WalkFlyout, "Walk shortcuts", Parameter: "sysgotos",
            Capability: "sysop.goto",
            Tooltip: "Jump to a curated `sys goto` location. Only shown when the Sysop goto power is on for this BBS."),
    };

    private static readonly Entry[] _all =
        _walk
        .Concat(_file).Concat(_view).Concat(_action).Concat(_tools)
        .Concat(_tabs).Concat(_calcs).Concat(_settingsTabs).Concat(_gameData)
        .ToArray();

    private static readonly FrozenDictionary<string, Entry> _byId =
        _all.ToFrozenDictionary(e => e.Id, System.StringComparer.OrdinalIgnoreCase);

    // Every addable entry, in editor-picker order (each menu's commands, then
    // Workshop tabs, then calculators). Users build their own submenus via
    // folders in the editor — there are no pre-canned whole-menu submenus.
    public static IReadOnlyList<Entry> AllEntries => _all;

    // Ids saved in a user's right-click menu before their entry was folded into another.
    private static readonly FrozenDictionary<string, string> _folded =
        new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            ["settings.healing"] = "settings.health",
        }.ToFrozenDictionary(System.StringComparer.OrdinalIgnoreCase);

    public static Entry? Find(string? id)
    {
        if (id is null) return null;
        if (_folded.TryGetValue(id, out string? into)) id = into;
        return _byId.TryGetValue(id, out Entry? e) ? e : null;
    }
}
