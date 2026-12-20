using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Tables;
using MudPlay.ViewModels.Guides;

namespace MudPlay.ViewModels.GameData;

// Shell view-model for the Game Data Browser window. Holds two sidebar groups
// (engine-backed tabs on top in EngineSections, MDB-derived JSON tables below in
// TableSections), a search box, and the currently selected section (whose View renders
// in the content pane).
public sealed partial class GameDataBrowserViewModel : ObservableObject, IDisposable
{
    private readonly GameDataCache _gameData;

    // Full section catalog — drives the search filter.
    public ObservableCollection<GameDataSectionViewModel> Sections { get; } = new();

    // Top sidebar group — engine-backed tabs that don't come from a MajorMUD MDB
    // (Players / Macros / Triggers / Aliases / Messages).
    public ObservableCollection<GameDataSectionViewModel> EngineSections { get; } = new();

    // Bottom sidebar group — MDB-derived JSON tables (Monsters / Items / Spells / Rooms
    // / Shops / Races / Classes / TextBlocks).
    public ObservableCollection<GameDataSectionViewModel> TableSections { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private GameDataSectionViewModel? _selectedSection;

    [ObservableProperty]
    private string _searchText = string.Empty;

    // Footer status line — shows the active section name and the active game-data set.
    // Empty set name renders as "(no set)" so users notice when no data is loaded.
    public string StatusText
    {
        get
        {
            string section = SelectedSection?.Title ?? "Pick a section from the sidebar.";
            string set = _gameData.ActiveSet ?? "(no set)";
            return $"{section}  ·  Set: {set}";
        }
    }

    private readonly TriggerEngine? _triggers;
    private readonly AliasEngine? _aliases;
    private readonly PlayerDatabase? _players;
    private readonly MacroStore? _macros;
    private readonly MessageStore? _messages;
    private readonly MessageCandidateStore? _messageCandidates;
    private readonly FlavorPrefixStore? _flavorPrefixes;
    private readonly MonsterOverlaySeedStore? _monsterOverlaySeed;
    private readonly ItemOverlaySeedStore? _itemOverlaySeed;
    private readonly SettingsResolver? _resolver;
    private readonly DialogService? _dialogs;
    private readonly KeybindingStore? _keybindings;
    private readonly ProfileService? _profile;
    private readonly RoomGraphManager? _roomGraph;
    private readonly PlayerStats? _playerStats;
    private readonly ItemSourceIndex? _itemSources;
    private readonly Game.Map.BareKeyLockBook? _bareKeyLocks;
    private readonly BareKeyLockStore? _bareKeyLockStore;

    // Derived from the active set's TBInfo for the Quest Flags table; browser-scoped and
    // self-caching per set (only GameDataCache needed, so no injection).
    private readonly QuestFlagIndex _questFlags;

    public GameDataBrowserViewModel(
        GameDataCache gameData,
        TriggerEngine? triggers,
        AliasEngine? aliases = null,
        PlayerDatabase? players = null,
        MacroStore? macros = null,
        MessageStore? messages = null,
        MessageCandidateStore? messageCandidates = null,
        FlavorPrefixStore? flavorPrefixes = null,
        MonsterOverlaySeedStore? monsterOverlaySeed = null,
        ItemOverlaySeedStore? itemOverlaySeed = null,
        SettingsResolver? resolver = null,
        DialogService? dialogs = null,
        KeybindingStore? keybindings = null,
        ProfileService? profile = null,
        RoomGraphManager? roomGraph = null,
        PlayerStats? playerStats = null,
        ItemSourceIndex? itemSources = null,
        string? initialSectionId = null,
        Game.Map.BareKeyLockBook? bareKeyLocks = null,
        BareKeyLockStore? bareKeyLockStore = null)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        _gameData = gameData;
        _triggers = triggers;
        _aliases = aliases;
        _players = players;
        _macros = macros;
        _messages = messages;
        _messageCandidates = messageCandidates;
        _flavorPrefixes = flavorPrefixes;
        _monsterOverlaySeed = monsterOverlaySeed;
        _itemOverlaySeed = itemOverlaySeed;
        _resolver = resolver;
        _dialogs = dialogs;
        _keybindings = keybindings;
        _profile = profile;
        _roomGraph = roomGraph;
        _playerStats = playerStats;
        _itemSources = itemSources;
        _bareKeyLocks = bareKeyLocks;
        _bareKeyLockStore = bareKeyLockStore;
        _questFlags = new QuestFlagIndex(gameData);
        _gameData.ActiveSetChanged += OnActiveSetChanged;

        SeedSections();
        RebuildVisibleSections();

        SelectedSection = initialSectionId is not null
            ? Sections.FirstOrDefault(s => string.Equals(s.Id, initialSectionId, StringComparison.OrdinalIgnoreCase))
              ?? Sections.FirstOrDefault()
            : Sections.FirstOrDefault();
    }

    private void OnActiveSetChanged(string? set) => OnPropertyChanged(nameof(StatusText));

    // Detach from GameDataCache.ActiveSetChanged and dispose every section in Sections.
    // The browser window calls this from its Closed handler — without it each open leaks
    // the entire VM tree (sections subscribe to long-lived service events that pin their
    // cached rows and View instances forever, growing the heap on every reopen).
    public void Dispose()
    {
        _gameData.ActiveSetChanged -= OnActiveSetChanged;
        foreach (GameDataSectionViewModel section in Sections)
            section.Dispose();
    }

    partial void OnSearchTextChanged(string value) => RebuildVisibleSections();

    // Drive each section's lazy-load on first selection AND break the dual-ListBox
    // feedback loop. The sidebar splits the section list into two ListBoxes
    // (engine-backed / MDB-derived); both bind SelectedItem TwoWay to SelectedSection.
    // When the user picks an item in one, the other ListBox sees a SelectedSection value
    // not in its ItemsSource and writes back null — which would blow away the real
    // selection. Restore the previous value whenever we receive a null from that feedback
    // path. Sections shouldn't be "no selection" anyway; clicking empty space in a
    // ListBox isn't a meaningful "clear" gesture for this browser.
    partial void OnSelectedSectionChanged(GameDataSectionViewModel? oldValue, GameDataSectionViewModel? newValue)
    {
        if (newValue is null && oldValue is not null)
        {
            SelectedSection = oldValue;
            return;
        }
        if (newValue is Tables.GameDataTableSectionViewModel tab)
            tab.OnActivated();
        if (newValue is null) return;
        foreach (string key in GuidePageActions.ForBrowserSection(oldValue?.Id, newValue.Id))
            GuideActions.Report(key);
    }

    private void RebuildVisibleSections()
    {
        string filter = (SearchText ?? string.Empty).Trim();

        EngineSections.Clear();
        TableSections.Clear();

        foreach (GameDataSectionViewModel s in Sections)
        {
            bool matches = filter.Length == 0 ||
                s.SearchableLabels.Any(l => l.Contains(filter, StringComparison.OrdinalIgnoreCase));
            if (!matches) continue;

            // Engine-backed sections live in EngineSections; MDB-derived JSON tables and
            // their derived views (Unobtainable / Quest Flags) live in TableSections — the
            // sidebar renders the two groups with a visual separator between them.
            if (s.ShowInTableGroup) TableSections.Add(s);
            else                    EngineSections.Add(s);
        }
    }

    // Seed the sidebar in the order the user expects: engine-backed tabs (Players →
    // Macros → Triggers → Aliases → Messages) first, then MDB-derived tables (Monsters /
    // Items / Spells / Rooms / Shops / Races / Classes / TextBlocks). An engine-backed
    // tab whose service wasn't passed to the ctor is left out.
    private void SeedSections()
    {
        // ----- Engine-backed (top group) ----------------------------------

        if (_players is not null)
            Sections.Add(new PlayersSectionViewModel(_players, _dialogs, _profile,
                liveSelfName: () => AppServices.Current.Party.LocalCharacterName));

        if (_macros is not null)
            Sections.Add(new MacrosSectionViewModel(_macros, _dialogs, _keybindings));

        if (_triggers is not null)
            Sections.Add(new TriggersSectionViewModel(_triggers, _dialogs));

        if (_aliases is not null)
            Sections.Add(new AliasesSectionViewModel(_aliases, _dialogs));

        if (_messages is not null)
            Sections.Add(new MessagesSectionViewModel(_messages, _dialogs, _resolver, _gameData));

        if (_messageCandidates is not null && _messages is not null)
            Sections.Add(new MessageCandidatesSectionViewModel(
                _messageCandidates, _messages, _dialogs, _gameData,
                AppServices.CurrentOrNull?.MessageCandidateWatcher,
                AppServices.CurrentOrNull?.LogDiagnostics,
                // The captured text is passed in as well as the location: the
                // attribution reads the line for a monster it names, and falls back to
                // the room's own on-entry spell.
                likelySource: (map, room, rawText) => Game.Combat.RoomSpellAttributor.LikelySource(
                    new Game.Map.RoomKey(map, room),
                    rawText,
                    AppServices.CurrentOrNull?.RoomGraph,
                    AppServices.CurrentOrNull?.GameData,
                    AppServices.CurrentOrNull?.MonsterSpawns,
                    AppServices.CurrentOrNull?.MonsterCatalog,
                    AppServices.CurrentOrNull?.SpellCatalog)));

        if (_flavorPrefixes is not null)
            Sections.Add(new FlavorPrefixesSectionViewModel(_flavorPrefixes));

        if (_bareKeyLocks is not null && _roomGraph is not null)
            Sections.Add(new DoorsSectionViewModel(
                _bareKeyLocks, _roomGraph,
                itemName: id => AppServices.CurrentOrNull?.ItemNames.GetName(id),
                realmFolder: () => _bareKeyLockStore?.ActiveRealmFolder,
                _dialogs,
                confirm: (title, body) => AppServices.Current.Confirm.ConfirmAsync(title, body, "Forget")));

        // ----- MDB-derived (bottom group) ---------------------------------

        Sections.Add(new MonstersSectionViewModel(_gameData, _resolver, _dialogs, _monsterOverlaySeed, _roomGraph));
        Sections.Add(new ItemsSectionViewModel(_gameData, _resolver, _dialogs, _itemOverlaySeed, _playerStats, _itemSources));
        Sections.Add(new SpellsSectionViewModel(_gameData, _resolver, _messages, _dialogs));
        Sections.Add(new RoomsSectionViewModel(_gameData, _resolver, _dialogs));
        Sections.Add(new LairsSectionViewModel(_gameData, _resolver));
        Sections.Add(new ShopsSectionViewModel(_gameData, _resolver));
        if (AppServices.CurrentOrNull is { } app)
            Sections.Add(new CorrectionsSectionViewModel(app.Discovered, app.RoomDiscoverer,
                () => app.RoomTracker.State.CurrentRoom?.Key, app.Confirm.ConfirmAsync, _dialogs));
        Sections.Add(new RacesSectionViewModel(_gameData, _resolver));
        Sections.Add(new ClassesSectionViewModel(_gameData, _resolver));
        Sections.Add(new TextBlocksSectionViewModel(_gameData, _resolver));
        Sections.Add(new InfoSectionViewModel(_gameData, _resolver));

        // Derived views over the MDB tables (not backed by their own JSON): the unobtainable
        // Items and the quest-flag → source index.
        Sections.Add(new UnobtainableSectionViewModel(_gameData, _resolver, _roomGraph));
        Sections.Add(new QuestFlagsSectionViewModel(_questFlags, _gameData, _dialogs,
            () => AppServices.CurrentOrNull?.RoomSearch.QuestKillRooms()));
    }

    // External entry point (e.g. the Item Finder's row double-click) to jump the browser
    // to a specific record in a table section.
    public void NavigateToRecord(string targetSectionId, Func<Tables.GameDataRow, bool> rowSelector)
        => OnNavigationRequested(new NavigationRequest(targetSectionId, rowSelector));

    // Route a navigation to the named target: activate the
    // target tab, then defer the row-selection one dispatcher tick so the DataGrid has a
    // chance to swap views before we touch SelectedItem. The target's SelectRowMatching
    // queues the predicate when called before the rows materialise.
    //
    // Switching the visible section first matters for a re-selection in the warm-load
    // path: setting SelectedRow while the target tab is still hidden lets the DataGrid
    // skip applying the new selection visual when the tab eventually shows (Avalonia's
    // virtualised DataGrid doesn't always realise a row container for the new
    // SelectedItem if the previous SelectedItem was already in view from a prior
    // navigation).
    private void OnNavigationRequested(NavigationRequest req)
    {
        GameDataSectionViewModel? target =
            Sections.FirstOrDefault(s => string.Equals(s.Id, req.TargetSectionId, StringComparison.OrdinalIgnoreCase));
        if (target is null) return;

        SelectedSection = target;

        if (req.RowSelector is not null && target is Tables.GameDataTableSectionViewModel table)
        {
            // Defer past the tab-swap layout pass. Background priority
            // is low enough that Avalonia's section-switch render runs
            // first; SelectRowMatching either fires immediately (warm
            // load) or queues the predicate for LoadAsync's
            // continuation (cold load).
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => table.SelectRowMatching(req.RowSelector),
                Avalonia.Threading.DispatcherPriority.Background);
        }
    }
}
