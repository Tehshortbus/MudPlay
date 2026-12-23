using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game;
using MudPlay.Game.GameData;
using MudPlay.Game.Inventory;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.ViewModels.GameData;
using MudPlay.Views.CharacterWorkshop;
using MudPlay.Game.Quests.Tasks;

namespace MudPlay.ViewModels.CharacterWorkshop;

// QUEST STATUS section — the per-character quest checklist. Crawls every quest in
// the active set (QuestCrawler), resolves each to the character's class for
// class-branched bonuses, and lists the visible ones (QuestStore owns names +
// show/hide), leaving out the flags the crawl reads as progress marks (another quest's
// kill proof, a travel unlock, a voucher). Each card carries the quest's level gate,
// class-resolved bonus + award labels, a manual Complete checkbox, and a followable
// step checklist parsed from the
// quest's step markdown — the user's edited override (QuestStore) when present, else
// the crawler's auto-draft (QuestStepGraph, band-filtered per the crawl). Completion
// is one-way: ticking the checkbox, or ticking every step, marks the quest done; both
// states persist per character in CharacterProfile.QuestLog. The union of every
// completed quest's bonus is published to the shared QuestBonusState, which the
// Character Info tab folds into its derived combat + a Quest Bonuses readout.
public sealed partial class QuestSectionViewModel : WorkshopSectionViewModel
{
    private readonly PlayerStats _stats;
    private readonly GameDataCache _gameData;
    private readonly ProfileService _profile;
    private readonly QuestStore _quests;
    private readonly QuestBonusState _bonusState;
    // The pack, and how many of an item the character holds: a fetch that moves no flag
    // is shown done by what it has brought. Null in a client with no character's pack.
    private readonly Game.Inventory.InventoryManager? _inventory;
    private readonly Func<int, int>? _heldCount;
    // What the proofs count with: _heldCount, or within a sweep the same counts taken once
    // an item (counting reads the whole pack and key ring each time).
    private Func<int, int>? _held;
    private Control? _view;

    // Re-entrancy guard: suppresses card/step callbacks while we hydrate or
    // programmatically force a card complete (those aren't user edits).
    private bool _suppress;

    // Live completion keyed by (flag, step); hydrated from the profile, written back
    // on every toggle. Survives a card rebuild so unsaved progress isn't lost.
    private readonly Dictionary<(int Flag, int Step), QuestProgress> _progress = new();

    // Class-resolved crawl bonuses per card, captured at build time so PublishBonuses
    // can fold a completed quest's reward without re-crawling.
    private readonly Dictionary<(int Flag, int Step), IReadOnlyList<QuestBonus>> _bonusesByCard = new();
    // The ability a quest awards (its flag) and the level it can be done at, for the
    // quests whose reward is the ability itself — captured like _bonusesByCard.
    private readonly Dictionary<(int Flag, int Step), QuestAbilityAward> _abilityAwardByCard = new();
    // What the flag on record and the pack prove of each card's checklist (null with no
    // flag read to go by), asked at build time and again whenever the pack changes.
    private readonly Dictionary<(int Flag, int Step), Func<IReadOnlySet<int>?>> _proofs = new();
    // Each card's checklist proofs and complete value, for the stage its ticks show
    // reached (GuideStage).
    private readonly Dictionary<(int Flag, int Step), (QuestChecklistProofs Proofs, int? Complete)> _guides = new();
    // The lines of each card that get what opens the way (QuestChecklistProofs.WayLines)
    // and have been seen done, with the flag's value then. The pack shows such a line
    // done and loses what showed it as the way is opened (a key a door takes), so a line
    // seen done stays ticked while this character is loaded and the flag hasn't fallen back.
    private readonly Dictionary<(int Flag, int Step), (int Stage, HashSet<int> Lines)> _waySeen = new();

    public const string SectionId = "queststatus";
    public override string Id => SectionId;
    public override string Title => "Quest Status";

    // The list beside the detail pane needs more room than the window's usual size
    // (user, 2026-12-02).
    public override Avalonia.Size? PreferredSize => new(890, 680);
    public override Control View => _view ??= new QuestSectionView { DataContext = this };

    // Visible, class-resolved quest cards after the name filter: incomplete first,
    // completed at the bottom; within each group ordered by required level (low→high),
    // then quest name. Rebuilt from _allCards whenever QuestSearchText changes.
    public ObservableCollection<QuestCardViewModel> Quests { get; } = new();

    // Full sorted card set behind the QuestSearchText filter. Quests is this list
    // narrowed to the search; kept so filtering doesn't re-crawl.
    private readonly List<QuestCardViewModel> _allCards = new();

    // The progress marks the last build left off the list, as logged; the log line is
    // written again only when the set changes.
    private string _loggedMarks = string.Empty;

    // Live name filter for the quest list (the search box left of "Edit Quests…").
    [ObservableProperty] private string _questSearchText = string.Empty;

    partial void OnQuestSearchTextChanged(string value)
    {
        ApplyQuestFilter();
        Tasks?.Search(value);
    }

    // Top-of-tab toggle: announce "[<quest> Quest is Now Available]" to the terminal as
    // training crosses a quest's min level, plus a full dump of what's available at login.
    // Persisted per character (CharacterProfile.AnnounceAvailableQuests).
    [ObservableProperty] private bool _announceAvailableQuests = true;

    partial void OnAnnounceAvailableQuestsChanged(bool value)
    {
        if (_suppress) return;
        if (_profile.Current is { } p) { p.AnnounceAvailableQuests = value; _profile.Save(); }
    }

    // Top-of-tab alignment-quest checkboxes: which alignment chain(s) this character is
    // committed to. An alignment-gated quest is only shown as doable when its bucket is
    // checked here. Persisted per character; toggling one re-runs eligibility so those
    // quests appear / disappear. All default off — never auto-checked (a player decision).
    [ObservableProperty] private bool _questAlignGood;
    [ObservableProperty] private bool _questAlignNeutral;
    [ObservableProperty] private bool _questAlignEvil;

    partial void OnQuestAlignGoodChanged(bool value) => SaveAlignmentPref(p => p.QuestAlignGood = value);
    partial void OnQuestAlignNeutralChanged(bool value) => SaveAlignmentPref(p => p.QuestAlignNeutral = value);
    partial void OnQuestAlignEvilChanged(bool value) => SaveAlignmentPref(p => p.QuestAlignEvil = value);

    private void SaveAlignmentPref(Action<CharacterProfile> apply)
    {
        if (_suppress) return;
        if (_profile.Current is { } p) { apply(p); _profile.Save(); }
        Rebuild();   // eligibility changed — re-mark "Cannot complete" + re-filter the list
    }

    // False when no visible quest resolves (no set / no character) — drives the empty-state hint.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsList), nameof(HasNoMatches))]
    private bool _hasQuests;

    // The automatic-run strip; null when the client has no quest runner to drive
    // (a view-model built without the app's services).
    public QuestRunPanelViewModel? RunPanel { get; }
    public bool HasRunPanel => RunPanel is not null;

    // The strip shows only while there is something in it: a quest run or its preview, or
    // a task run's state. Idle, the detail pane's Auto-run buttons are where a run begins.
    public bool ShowsRunStrip => RunPanel is not null && (RunPanel.IsInUse || ShowsTaskRun);

    // True when there is something to list but the chips and the search leave nothing —
    // drives a "no matches" hint distinct from the "load a character" empty state.
    public bool HasNoMatches => ShowsList && Entries.Count == 0;

    // The list and the detail pane: the quests, and Anomaly's tasks beside them.
    public bool ShowsList => HasQuests || Tasks?.HasTasks == true;

    // What the list shows: the quests and tasks the chips and the search leave, each
    // shelf's tasks ahead of its quests. A QuestCardViewModel or a QuestTaskCardViewModel.
    public ObservableCollection<object> Entries { get; } = new();

    public QuestSectionViewModel(PlayerStats stats, GameDataCache gameData,
                                 ProfileService profile, QuestStore quests, QuestBonusState bonusState,
                                 Game.Inventory.InventoryManager? inventory = null, Func<int, int>? held = null,
                                 Func<TimeSpan, Action, IDisposable>? schedule = null,
                                 QuestTaskTracker? taskTracker = null, QuestTaskRunner? taskRunner = null)
    {
        _schedule = schedule ?? DispatcherTicks.Once;
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(bonusState);
        _stats = stats;
        _gameData = gameData;
        _profile = profile;
        _quests = quests;
        _bonusState = bonusState;
        _inventory = inventory;
        _heldCount = _held = held;

        Rebuild();

        _stats.PropertyChanged += OnStatsChanged;
        if (_inventory is not null) _inventory.Changed += OnPackChanged;
        _profile.ProfileLoaded += OnProfileLoaded;
        _gameData.ActiveSetChanged += OnActiveSetChanged;
        // The overlay is BBS-tier now, so re-resolve the displayed text when it
        // reloads (BBS change) — a set switch alone no longer implies an overlay swap.
        _quests.Reloaded += Rebuild;
        // The login flag-sync writes completions straight to the profile's QuestLog; reload
        // so an open tab reflects them (and doesn't overwrite them on its next Persist).
        if (AppServices.CurrentOrNull?.QuestFlagSync is { } sync) sync.Synced += OnQuestFlagsSynced;
        if (AppServices.CurrentOrNull is { QuestRun: { } runner } services)
            RunPanel = new QuestRunPanelViewModel(runner, services.Confirm.ConfirmAsync);
        if (RunPanel is not null) RunPanel.PropertyChanged += OnRunPanelChanged;
        // Anomaly's daily and weekly tasks. Opening the tab sends nothing: the ledger is read
        // on entering the game and after each accept, turn-in and give-up (user, 2026-12-04).
        // taskTracker / taskRunner name the character's own when the client isn't built
        // around the tab (a test drives it); otherwise they're the client's.
        if ((taskTracker ?? AppServices.CurrentOrNull?.QuestTasks) is { } tasks)
        {
            Tasks = new QuestTasksViewModel(tasks, () => _stats.Level, WalkToAsync, _schedule,
                taskRunner ?? AppServices.CurrentOrNull?.QuestTaskRun, LevelExpSpan,
                () => AppServices.CurrentOrNull?.Loops.Loops ?? (IReadOnlyList<Game.Map.Loop>)Array.Empty<Game.Map.Loop>());
            Tasks.PropertyChanged += OnTasksChanged;
            Tasks.Filtered += OnTasksFiltered;
            _taskShownLast = Tasks.HasRun && RunPanel?.RunActive != true;
            SyncTasks();
            RebuildEntries();
        }
    }

    // The exp the character's current level spans, from the exp table for its class and
    // race: the next level's total less this one's. 0 while either isn't known. A task pays
    // a share of it. The `exp` line's figure in brackets is the next level's total, not the
    // span (GAME_MECHANICS "Replies of the small housekeeping commands"): taken as the span,
    // a level-10 daily read as 44,171 instead of 15,775 (paradigm-20261204-062806).
    private long LevelExpSpan()
    {
        if (_stats.Level <= 0
            || _gameData.FindRowByName("Classes", _stats.Class) is not { } classRow
            || _gameData.FindRowByName("Races", _stats.Race) is not { } raceRow)
            return 0;
        int chart = Game.Calculators.ExperienceTableCalculator.CalcExpChart(ReadExpTable(classRow), ReadExpTable(raceRow));
        Game.RealmType realm = _gameData.ActiveRealm;
        return Game.Calculators.ExperienceTableCalculator.CalcExpNeeded(_stats.Level + 1, chart, realm)
            - Game.Calculators.ExperienceTableCalculator.CalcExpNeeded(_stats.Level, chart, realm);
    }

    private static int ReadExpTable(GameRow row) =>
        row.TryGetProperty("ExpTable", out GameValue v) && v.ValueKind == System.Text.Json.JsonValueKind.Number
        && v.TryGetInt32(out int n) ? n : 0;

    // Anomaly's daily and weekly tasks; null with no app services.
    public QuestTasksViewModel? Tasks { get; }

    // The picked quest's Auto-run Solo… and Auto-run Party… buttons: show what a run of it
    // would do. Starting is the strip's own Start.
    [RelayCommand]
    private Task PreviewRunAsync(QuestCardViewModel? card) => PreviewAsync(card, party: false);

    [RelayCommand]
    private Task PreviewPartyRunAsync(QuestCardViewModel? card) => PreviewAsync(card, party: true);

    private async Task PreviewAsync(QuestCardViewModel? card, bool party)
    {
        if (card is null || RunPanel is null) return;
        Guides.GuideActions.Report(Guides.GuideActions.QuestPreviewed);
        await RunPanel.PreviewAsync(card.Flag, card.Step, card.Title, () => GuideStage(card), party);
    }

    // The flag value the card shows reached (user, 2026-12-03: on Stock, where the flag
    // can't be read without sys-god powers, a run starts from the guide): the value on
    // record, the complete value for a quest marked complete, or the highest value whose
    // lines are all ticked, whichever is highest. A value counts from the ticks only when
    // it proves a line the value below it doesn't, so a value with no line of its own is
    // never taken as reached.
    internal int GuideStage(QuestCardViewModel card)
    {
        ArgumentNullException.ThrowIfNull(card);
        QuestProgress prog = GetOrCreateProgress(card.Flag, card.Step);
        int stage = prog.FlagValue ?? 0;
        if (!_guides.TryGetValue((card.Flag, card.Step), out (QuestChecklistProofs Proofs, int? Complete) guide)) return stage;
        if (guide.Complete is int complete)
        {
            if (prog.Complete) return Math.Max(stage, complete);
            HashSet<int> ticked = card.Steps.Where(r => r.IsCheckable && r.IsChecked).Select(r => r.Order).ToHashSet();
            int below = 0;
            // Bounded however large a complete value the data writes: no quest climbs this far.
            for (int value = 1; value <= Math.Min(complete, MaxGuideValue); value++)
            {
                IReadOnlySet<int> proven = guide.Proofs.Proven(value, null);
                if (proven.Count > below && proven.IsSubsetOf(ticked)) stage = Math.Max(stage, value);
                below = proven.Count;
            }
        }
        return stage;
    }

    // A burst of synced values (a Stock run's responses, each confirmed step) is one
    // rebuild, not one each: the whole list is crawled and drafted again.
    private void OnQuestFlagsSynced()
    {
        if (_rebuildPending) return;
        _rebuildPending = true;
        _schedule(SyncedRebuildDelay, () =>
        {
            _rebuildPending = false;
            if (!_disposed) Rebuild();
        });
    }

    private readonly Func<TimeSpan, Action, IDisposable> _schedule;
    private bool _disposed;
    private bool _rebuildPending;
    private bool _packSweepPending;
    private const int MaxGuideValue = 1000;
    private static readonly TimeSpan SyncedRebuildDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan PackSweepDelay = TimeSpan.FromMilliseconds(250);

    // ----- build ----------------------------------------------------------

    private void Rebuild()
    {
        Tasks?.Rebuild();
        _suppress = true;
        try
        {
            AnnounceAvailableQuests = _profile.Current?.AnnounceAvailableQuests ?? true;
            QuestAlignGood = _profile.Current?.QuestAlignGood ?? false;
            QuestAlignNeutral = _profile.Current?.QuestAlignNeutral ?? false;
            QuestAlignEvil = _profile.Current?.QuestAlignEvil ?? false;
            // Item-acquisition indexes, so the draft can add a line fetching an item a
            // step turns in or needs (an NPC or room that gives it, a monster that drops
            // it, a chest) when no earlier step of the quest hands it over.
            ItemSourceIndex? itemSources = AppServices.CurrentOrNull?.ItemSources;
            MonsterDropIndex? itemDrops = AppServices.CurrentOrNull?.MonsterDrops;

            // Ticks saved against an older shape of the drafts are put back on their
            // steps before anything reads them.
            if (_profile.Current is { } loaded
                && QuestTickMigration.Apply(loaded, _gameData, _quests.Resolve, out int moved, itemSources, itemDrops))
            {
                _profile.Save();
                if (moved > 0)
                    AppServices.CurrentOrNull?.Log.Info("Quests",
                        $"Quest step ticks on {moved} drafted checklist(s) moved onto their steps, after the drafts gained lines.");
            }
            _allCards.Clear();
            _bonusesByCard.Clear();
            _abilityAwardByCard.Clear();
            _proofs.Clear();
            _guides.Clear();
            LoadProgressFromProfile();

            // Where each quest-kill / quest-NPC monster stands, resolved once (this loop
            // drafts a step checklist per quest, each kill / ask step consulting the map)
            // so a step can link to the room the quest places its target / NPC in.
            IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms =
                AppServices.CurrentOrNull?.RoomSearch?.QuestKillRooms();

            int? classId = ResolveClassId();
            int? raceId = ResolveRaceId();
            bool alGood = _profile.Current?.QuestAlignGood ?? false;
            bool alNeutral = _profile.Current?.QuestAlignNeutral ?? false;
            bool alEvil = _profile.Current?.QuestAlignEvil ?? false;
            var marks = new SortedSet<int>();
            foreach (CrawledQuest q in QuestCrawler.Crawl(_gameData, classId))
            {
                QuestDefinition def = _quests.Resolve(q.Flag, q.Step);
                bool ineligible = QuestEligibilityResolver.IsIneligible(
                    q, classId, raceId, def.ClassRestrict, alGood, alNeutral, alEvil);
                // Blocked = a false positive the user flagged out of the journal. A quest
                // this character can't complete is hidden unless they opted back in per
                // character (QuestProgress.ShowIfIneligible); an eligible one honours the
                // per-taste Visible hide. Either way it stays in the editor, which lists
                // every quest regardless.
                if (def.Blocked) continue;

                // Capture the quest's bonuses for every non-blocked quest — even ones we're
                // about to hide from the journal — so PublishBonuses can still apply a
                // completed quest's permanent bonus when it's out of the list (a quest's
                // stat gain follows its completion, not its journal visibility).
                _bonusesByCard[(q.Flag, q.Step)] = q.Bonuses;
                if (q.AwardsAbility)
                    _abilityAwardByCard[(q.Flag, q.Step)] =
                        new QuestAbilityAward(q.Flag, def.RequiredLevel ?? q.RequiredLevel);

                // A progress mark is a step of another quest, a travel unlock or a voucher,
                // never a quest to pick or run. Its saved progress stays in _progress, so
                // Persist keeps it, and the flag sync still reads it.
                if (q.IsProgressMark) { marks.Add(q.Flag); continue; }

                if (ineligible) { if (!ShowsWhenIneligible(q.Flag, q.Step)) continue; }
                else if (!def.Visible) continue;

                QuestProgress prog = GetOrCreateProgress(q.Flag, q.Step);

                // The user's reward override (set in the editor) wins over the crawler's
                // inferred award — it's how awards the give-chain crawl can't see (e.g.
                // 5th-tier alignment weapons from per-class random textblocks) get shown.
                string awardText = !string.IsNullOrWhiteSpace(def.Rewards)
                    ? def.Rewards!
                    : QuestTextFormatter.Awards(_gameData, q);

                // Same override-wins rule for the level gate: a user-set requirement
                // (the editor's spinner) covers gates the crawl misses, else the crawl.
                int requiredLevel = def.RequiredLevel ?? q.RequiredLevel;

                var steps = new ObservableCollection<QuestStepRowViewModel>();
                string? why = ineligible ? IneligibleWhy(q, def, classId, raceId) : null;
                IReadOnlyList<string> startItems = QuestTextFormatter.StartItems(_gameData, q, itemSources, itemDrops, classId);
                var card = new QuestCardViewModel(
                    q.Flag, q.Step,
                    QuestTextFormatter.Title(_quests, q),
                    requiredLevel,
                    QuestTextFormatter.Level(requiredLevel),
                    QuestTextFormatter.Bonuses(q.Bonuses),
                    awardText,
                    // Crawl-derived exp reward, shown straight (no user override): a reward
                    // override edits the item/ability award line, not the raw give-chain exp.
                    q.ExpAward,
                    QuestTextFormatter.Requirements(_gameData, q),
                    q.RequiredAlignment?.ToString() ?? string.Empty,
                    prog.Complete,
                    steps,
                    OnCardCompletionChanged,
                    complete => QuestShelving.Classify(q.Flag, complete, ineligible, why, q.LockedBy,
                        FlagValue, AbilityNames.FormatId, requiredLevel, _stats.Level, startItems, Carried),
                    FlagRead(q.Flag));

                // Every quest carries a followable checklist (multi-part bands too,
                // filtered to the band's give-step range by the crawl + StepLines).
                PopulateSteps(card, q, def, prog, monsterRooms, itemSources, itemDrops, classId);

                // A flag the guide can say nothing about (no step drafted, no level, no
                // reward, no name) is no quest to follow: Anomaly's travel passes an NPC
                // hands out on greeting (3401-3410) are such flags. The editor still
                // lists them, where naming one or writing its steps brings it back.
                if (card.Steps.Count == 0 && requiredLevel <= 0 && q.ExpAward == 0 && q.AwardItems.Count == 0
                    && q.Bonuses.Count == 0 && string.IsNullOrWhiteSpace(_quests.DisplayName(q.Flag, q.Step, q.StepRangeStart)))
                    continue;

                _allCards.Add(card);
            }

            // User-added quests the crawl never produces — self-contained from the overlay.
            foreach (QuestDefinition def in _quests.ManualQuests())
                if (BuildManualCard(def) is { } card)
                    _allCards.Add(card);

            HasQuests = _allCards.Count > 0;
            SortQuests();   // sorts _allCards, then rebuilds the filtered Quests view
            LogMarks(marks);
        }
        finally { _suppress = false; }

        PublishBonuses();
    }

    private void LogMarks(SortedSet<int> marks)
    {
        string flags = string.Join(", ", marks);
        if (flags == _loggedMarks) return;
        _loggedMarks = flags;
        if (marks.Count > 0)
            AppServices.CurrentOrNull?.Log.Info("Quests",
                $"Quest Status leaves {marks.Count} progress mark(s) off the list, flags {flags}: their values are still read and kept.");
    }

    // Order the Quest Status list by shelf (Available, Not yet, Locked out, Done);
    // within each shelf, required level low→high, ties broken alphabetically by the
    // user-facing quest name (case-insensitive), then flag and step
    // so cards of one name (the alignment flags' tiers) keep one order: List.Sort isn't
    // stable. Re-runs live on a completion toggle so a card slides to its group as it's
    // checked, not only on rebuild.
    private void SortQuests()
    {
        _allCards.Sort(static (a, b) =>
        {
            int c = a.Shelf.CompareTo(b.Shelf);   // Available, Not yet, Locked out, Done
            if (c != 0) return c;
            c = a.RequiredLevel.CompareTo(b.RequiredLevel);
            if (c != 0) return c;
            c = string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            if (c != 0) return c;
            c = a.Flag.CompareTo(b.Flag);
            return c != 0 ? c : a.Step.CompareTo(b.Step);
        });
        ApplyQuestFilter();
    }

    // Rebuild the visible Quests collection from the sorted _allCards, keeping only
    // cards whose name contains the QuestSearchText (case-insensitive; empty = all).
    // and, with a shelf picked, to that shelf. The picked quest stays picked while it
    // is listed; otherwise the first listed quest is.
    private void ApplyQuestFilter()
    {
        string filter = (QuestSearchText ?? string.Empty).Trim();
        (int Flag, int Step)? picked = SelectedQuest is { } sel ? (sel.Flag, sel.Step) : null;
        Quests.Clear();
        if (QuestsListed)
            foreach (QuestCardViewModel card in _allCards)
                if ((ShelfFilter is not { } shelf || card.Shelf == shelf)
                    && (filter.Length == 0
                        || card.Title.Contains(filter, StringComparison.CurrentCultureIgnoreCase)))
                    Quests.Add(card);
        SelectedQuest = Quests.FirstOrDefault(c => picked == (c.Flag, c.Step)) ?? Quests.FirstOrDefault();
        RebuildEntries();
        RefreshSummary();
    }

    // ----- shelves, summary and selection -----------------------------------

    // The kind chips: every kind, the one-time quests alone (Standard), or one kind of
    // Anomaly's tasks (user, 2026-12-04).
    private enum ListKind { Any, Standard, Daily, Weekly }

    private ListKind _listKind = ListKind.Any;

    // The tasks' own filters are being set: their list is merged in once, after.
    private bool _syncingTasks;

    // The shelf the list is narrowed to; null lists every shelf. The tab opens on what
    // the character can take now (user, 2026-12-04), tasks as well as quests.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllShelves), nameof(IsAvailableShelf), nameof(IsNotYetShelf),
        nameof(IsLockedOutShelf), nameof(IsDoneShelf))]
    private QuestShelf? _shelfFilter = QuestShelf.Available;

    partial void OnShelfFilterChanged(QuestShelf? value)
    {
        SyncTasks();
        ApplyQuestFilter();
    }

    public bool IsAllShelves => ShelfFilter is null;
    public bool IsAvailableShelf => ShelfFilter == QuestShelf.Available;
    public bool IsNotYetShelf => ShelfFilter == QuestShelf.NotYet;
    public bool IsLockedOutShelf => ShelfFilter == QuestShelf.LockedOut;
    public bool IsDoneShelf => ShelfFilter == QuestShelf.Done;

    public bool IsStandardKind => _listKind == ListKind.Standard;
    public bool IsDailyShelf => _listKind == ListKind.Daily;
    public bool IsWeeklyShelf => _listKind == ListKind.Weekly;
    // A task chip is picked: the header counts that kind's tasks.
    public bool IsTaskShelf => _listKind is ListKind.Daily or ListKind.Weekly;
    // The one-time quests are listed (no kind chip, or Standard).
    public bool IsQuestShelf => !IsTaskShelf;
    private bool QuestsListed => IsQuestShelf;

    // The chips' counts: what each would list under the kind chip picked, the search aside.
    public int AllChipCount => ChipCount(null);
    public int AvailableChipCount => ChipCount(QuestShelf.Available);
    public int NotYetChipCount => ChipCount(QuestShelf.NotYet);
    public int LockedOutChipCount => ChipCount(QuestShelf.LockedOut);
    public int DoneChipCount => ChipCount(QuestShelf.Done);

    private int ChipCount(QuestShelf? shelf) =>
        (QuestsListed ? _allCards.Count(c => shelf is null || c.Shelf == shelf) : 0) + (Tasks?.CountOn(shelf) ?? 0);

    // A chip: "All" or a shelf's name narrows the list to that shelf, across quests and
    // tasks; "Standard", "Daily" or "Weekly" narrows it to that kind, and pressed again
    // lists every kind. Picking Daily or Weekly lists every shelf of it, so the tasks
    // with no slot left can still be read.
    [RelayCommand]
    private void ShowShelf(string? chip)
    {
        if (Enum.TryParse(chip, out ListKind kind) && kind != ListKind.Any)
        {
            _listKind = _listKind == kind ? ListKind.Any : kind;
            if (IsTaskShelf && ShelfFilter is not null) ShelfFilter = null;
            SyncTasks();
            ApplyQuestFilter();
        }
        else ShelfFilter = Enum.TryParse(chip, out QuestShelf picked) ? picked : null;
        foreach (string name in new[]
                 {
                     nameof(IsStandardKind), nameof(IsDailyShelf), nameof(IsWeeklyShelf), nameof(IsTaskShelf),
                     nameof(IsQuestShelf), nameof(ShowsList), nameof(RunningQuestNotPicked),
                 })
            OnPropertyChanged(name);
    }

    // The tasks' list follows the chips: which kinds, and which shelf.
    private void SyncTasks()
    {
        if (Tasks is not { } tasks) return;
        _syncingTasks = true;
        try
        {
            tasks.Listed = _listKind != ListKind.Standard;
            tasks.Kind = _listKind switch
            {
                ListKind.Daily => QuestTaskKind.Daily,
                ListKind.Weekly => QuestTaskKind.Weekly,
                _ => null,
            };
            tasks.Shelf = ShelfFilter;
        }
        finally { _syncingTasks = false; }
    }

    private void OnTasksFiltered()
    {
        if (!_syncingTasks) RebuildEntries();
    }

    // The list: shelf by shelf, the tasks first (they reset), then the quests. The entry
    // picked stays picked while it is listed; otherwise the first is.
    private void RebuildEntries()
    {
        object? picked = SelectedEntry;
        Entries.Clear();
        IReadOnlyList<QuestTaskCardViewModel> tasks = Tasks?.Cards is { } cards ? cards.ToList() : Array.Empty<QuestTaskCardViewModel>();
        foreach (QuestShelf shelf in Enum.GetValues<QuestShelf>())
        {
            foreach (QuestTaskCardViewModel task in tasks) if (task.Shelf == shelf) Entries.Add(task);
            foreach (QuestCardViewModel quest in Quests) if (quest.Shelf == shelf) Entries.Add(quest);
        }
        SelectedEntry = StillListed(picked) ?? Entries.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoMatches));
        foreach (string name in new[]
                 {
                     nameof(AllChipCount), nameof(AvailableChipCount), nameof(NotYetChipCount),
                     nameof(LockedOutChipCount), nameof(DoneChipCount),
                 })
            OnPropertyChanged(name);
    }

    // The entry picked, as the list now holds it. The task cards are built afresh on every
    // ledger read and each minute's tick, so a task is found again by its kind and name.
    private object? StillListed(object? picked) => picked switch
    {
        null => null,
        _ when Entries.Contains(picked) => picked,
        QuestTaskCardViewModel task => Entries.OfType<QuestTaskCardViewModel>().FirstOrDefault(c =>
            c.Task.Kind == task.Task.Kind && c.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase)),
        QuestCardViewModel quest => Entries.OfType<QuestCardViewModel>().FirstOrDefault(c =>
            (c.Flag, c.Step) == (quest.Flag, quest.Step)),
        _ => null,
    };

    // The entry the detail pane shows: a quest or a task.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsQuestDetail), nameof(ShowsTaskDetail), nameof(RunningQuestNotPicked),
        nameof(RunningTaskNotPicked))]
    private object? _selectedEntry;

    partial void OnSelectedEntryChanged(object? value)
    {
        if (value is QuestCardViewModel quest) SelectedQuest = quest;
        else if (value is QuestTaskCardViewModel task && Tasks is { } tasks) tasks.Selected = task;
    }

    [RelayCommand]
    private void SelectEntry(object? entry)
    {
        if (entry is not null) SelectedEntry = entry;
    }

    // The quest the detail pane shows.
    [ObservableProperty]
    private QuestCardViewModel? _selectedQuest;

    public bool ShowsQuestDetail => SelectedEntry is QuestCardViewModel;
    public bool ShowsTaskDetail => SelectedEntry is QuestTaskCardViewModel;

    // A task run takes the Automatic quest strip while it holds the character, or shows
    // how it ended until a quest run starts.
    // The client runs one quest or task at a time, and the strip shows one: a run under
    // way owns it; otherwise whichever was touched last, a task run's end or a quest's
    // preview or end (a stopped task stayed up under a quest's preview).
    private bool _taskShownLast;

    public bool ShowsTaskRun => Tasks?.HasRun == true
        && (Tasks.RunActive || _taskShownLast && RunPanel?.RunActive != true);

    public bool ShowsQuestRun => RunPanel?.HasRun == true && !TaskRunHolds
        && (RunPanel.RunActive || !_taskShownLast);

    public bool ShowsQuestPreview => RunPanel?.HasPreview == true && !_taskShownLast;

    private void ShowLastTouched(bool task)
    {
        _taskShownLast = task;
        OnPropertyChanged(nameof(ShowsTaskRun));
        OnPropertyChanged(nameof(ShowsQuestRun));
        OnPropertyChanged(nameof(ShowsQuestPreview));
        OnPropertyChanged(nameof(ShowsRunStrip));
        OnPropertyChanged(nameof(RunningQuestNotPicked));
    }

    // The running quest isn't the card picked: the strip offers to pick it.
    public bool RunningQuestNotPicked => ShowsQuestRun && RunPanel?.RunQuest is { } run
        && (SelectedEntry is not QuestCardViewModel picked || (picked.Flag, picked.Step) != run);

    // The running task isn't the entry picked: the strip offers to pick it.
    public bool RunningTaskNotPicked => Tasks is { HasRun: true } tasks && tasks.RunName.Length > 0
        && (SelectedEntry is not QuestTaskCardViewModel picked
            || !picked.Name.Equals(tasks.RunName, StringComparison.OrdinalIgnoreCase));

    // Picks the running quest's card, listing every shelf (and clearing the search) when
    // the list as narrowed doesn't hold it.
    [RelayCommand]
    private void SelectRunningQuest()
    {
        if (RunPanel?.RunQuest is not { } run
            || _allCards.FirstOrDefault(c => (c.Flag, c.Step) == run) is not { } card) return;
        if (!Entries.Contains(card))
        {
            QuestSearchText = string.Empty;
            _listKind = ListKind.Any;
            ShowShelf("All");
            if (!Entries.Contains(card)) ApplyQuestFilter();
        }
        SelectedEntry = card;
    }

    // Picks the running task's card under its own chip.
    [RelayCommand]
    private void SelectRunningTask()
    {
        if (Tasks?.RunKind is not { } kind || Tasks.RunName.Length == 0) return;
        if (QuestSearchText.Length > 0) QuestSearchText = string.Empty;
        _listKind = ListKind.Any;
        ShowShelf(kind.ToString());
        SelectedEntry = Entries.OfType<QuestTaskCardViewModel>()
            .FirstOrDefault(c => c.Task.Kind == kind && c.Name.Equals(Tasks.RunName, StringComparison.OrdinalIgnoreCase))
            ?? SelectedEntry;
    }
    public bool TaskRunHolds => Tasks?.RunActive == true;
    public bool TaskRunPaused => Tasks?.RunPaused == true;

    private void OnRunPanelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(QuestRunPanelViewModel.IsInUse):
                OnPropertyChanged(nameof(ShowsRunStrip));
                break;
            case nameof(QuestRunPanelViewModel.IsPreviewing) when RunPanel?.IsPreviewing == true:
            case nameof(QuestRunPanelViewModel.HasPreview) when RunPanel?.HasPreview == true:
            case nameof(QuestRunPanelViewModel.RunName):
            case nameof(QuestRunPanelViewModel.RunLabel):
            case nameof(QuestRunPanelViewModel.HasRun):
            case nameof(QuestRunPanelViewModel.RunActive):
                ShowLastTouched(task: false);
                break;
        }
    }

    private void OnTasksChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(QuestTasksViewModel.RunActive):
                OnPropertyChanged(nameof(TaskRunHolds));
                if (Tasks?.HasRun == true) ShowLastTouched(task: true);
                break;
            case nameof(QuestTasksViewModel.HasRun):
            case nameof(QuestTasksViewModel.RunLabel):
            case nameof(QuestTasksViewModel.RunName):
                OnPropertyChanged(nameof(RunningTaskNotPicked));
                if (Tasks?.HasRun == true) ShowLastTouched(task: true);
                break;
            case nameof(QuestTasksViewModel.HasTasks):
                OnPropertyChanged(nameof(ShowsList));
                break;
            case nameof(QuestTasksViewModel.RunPaused):
                OnPropertyChanged(nameof(TaskRunPaused));
                break;
            case nameof(QuestTasksViewModel.OpenCount):
            case nameof(QuestTasksViewModel.UnderWayCount):
            case nameof(QuestTasksViewModel.GivenUpCount):
            case nameof(QuestTasksViewModel.DoneCount):
            case nameof(QuestTasksViewModel.SlotsUsed):
            case nameof(QuestTasksViewModel.SlotsTotal):
            case nameof(QuestTasksViewModel.ExpLeft):
            case nameof(QuestTasksViewModel.Kind):
                RefreshHeader();
                break;
        }
    }

    partial void OnSelectedQuestChanged(QuestCardViewModel? oldValue, QuestCardViewModel? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is null) return;
        newValue.IsSelected = true;
        FillMoves(newValue);
    }

    public int TotalCount => _allCards.Count;
    public int AvailableCount => _allCards.Count(c => c.Shelf == QuestShelf.Available);
    public int NotYetCount => _allCards.Count(c => c.Shelf == QuestShelf.NotYet);
    public int LockedOutCount => _allCards.Count(c => c.Shelf == QuestShelf.LockedOut);
    public int DoneCount => _allCards.Count(c => c.Shelf == QuestShelf.Done);

    // The header's ring: the share of listed quests done, as the arc's sweep.
    public string DoneOfTotalText => $"{DoneCount}/{TotalCount}";
    public double DoneSweep => TotalCount == 0 ? 0 : 360.0 * DoneCount / TotalCount;

    // The header's bar, one stretch per shelf, sized out of BarWidth pixels.
    public const double BarWidth = 300;
    public double AvailableBar => Bar(AvailableCount);
    public double NotYetBar => Bar(NotYetCount);
    public double LockedOutBar => Bar(LockedOutCount);
    public double DoneBar => Bar(DoneCount);
    private double Bar(int count) => TotalCount == 0 ? 0 : BarWidth * count / TotalCount;

    // The experience the Available shelf's quests hand out between them.
    public string ExpToEarnText =>
        QuestTextFormatter.ExperienceShort(_allCards.Where(c => c.Shelf == QuestShelf.Available).Sum(c => c.Exp)) is { Length: > 0 } exp
            ? exp : "none";

    private void RefreshSummary()
    {
        foreach (string name in new[]
                 {
                     nameof(TotalCount), nameof(AvailableCount), nameof(NotYetCount), nameof(LockedOutCount),
                     nameof(DoneCount), nameof(DoneOfTotalText), nameof(DoneSweep), nameof(AvailableBar),
                     nameof(NotYetBar), nameof(LockedOutBar), nameof(DoneBar), nameof(ExpToEarnText),
                 })
            OnPropertyChanged(name);
        RefreshHeader();
    }

    // ----- the header: the quests' numbers, or under a task chip the tasks' ------------

    // The ring: quests done of all listed, or the day's (week's) task slots spent.
    public string HeaderRingText => Tasks is { Kind: not null } t ? $"{t.SlotsUsed}/{t.SlotsTotal}" : DoneOfTotalText;
    public double HeaderRingSweep => Tasks is { Kind: not null } t
        ? (t.SlotsTotal == 0 ? 0 : 360.0 * t.SlotsUsed / t.SlotsTotal)
        : DoneSweep;
    public string HeaderRingTip => Tasks is { Kind: QuestTaskKind.Daily }
        ? "Daily tasks finished or given up today, of the five a day."
        : Tasks is { Kind: QuestTaskKind.Weekly }
            ? "This week's weekly: finished or given up, of one a week."
            : "Quests done, of all the quests listed for this character.";

    // The bar's four parts: the shelves for quests; open, under way, given up and done
    // for tasks.
    public string HeaderLabel1 => IsTaskShelf ? "Open" : "Available";
    public string HeaderLabel2 => IsTaskShelf ? "Under way" : "Not yet";
    public string HeaderLabel3 => IsTaskShelf ? "Given up" : "Locked out";
    public int HeaderCount1 => Tasks is { Kind: not null } t ? t.OpenCount : AvailableCount;
    public int HeaderCount2 => Tasks is { Kind: not null } t ? t.UnderWayCount : NotYetCount;
    public int HeaderCount3 => Tasks is { Kind: not null } t ? t.GivenUpCount : LockedOutCount;
    public int HeaderCount4 => Tasks is { Kind: not null } t ? t.DoneCount : DoneCount;
    private int HeaderTotal => HeaderCount1 + HeaderCount2 + HeaderCount3 + HeaderCount4;
    private double HeaderBar(int count) => HeaderTotal == 0 ? 0 : BarWidth * count / HeaderTotal;
    public double HeaderBar1 => HeaderBar(HeaderCount1);
    public double HeaderBar2 => HeaderBar(HeaderCount2);
    public double HeaderBar3 => HeaderBar(HeaderCount3);
    public double HeaderBar4 => HeaderBar(HeaderCount4);

    // The exp tile: what the Available shelf's quests pay, or what the task slots left pay.
    public string HeaderExpCaption => Tasks?.Kind switch
    {
        QuestTaskKind.Daily => "DAILY EXP LEFT TODAY",
        QuestTaskKind.Weekly => "WEEKLY EXP LEFT",
        _ => "AVAILABLE QUEST EXP",
    };
    public string HeaderExpText => Tasks is { Kind: not null } t
        ? t.ExpLeft is long exp ? (QuestTextFormatter.ExperienceShort(exp) is { Length: > 0 } e ? e : "none") : "not known"
        : ExpToEarnText;
    public string HeaderExpTip => IsTaskShelf
        ? "Each task pays a share of the exp of your current level (a daily 20%, a weekly all of it), so this is that share times the slots left. Not known until the game has told the client your level's exp (exp)."
        : "The experience the quests on the Available shelf pay between them.";

    private void RefreshHeader()
    {
        foreach (string name in new[]
                 {
                     nameof(HeaderRingText), nameof(HeaderRingSweep), nameof(HeaderRingTip),
                     nameof(HeaderLabel1), nameof(HeaderLabel2), nameof(HeaderLabel3),
                     nameof(HeaderCount1), nameof(HeaderCount2), nameof(HeaderCount3), nameof(HeaderCount4),
                     nameof(HeaderBar1), nameof(HeaderBar2), nameof(HeaderBar3), nameof(HeaderBar4),
                     nameof(HeaderExpCaption), nameof(HeaderExpText), nameof(HeaderExpTip),
                 })
            OnPropertyChanged(name);
    }

    // How far each room the picked quest's steps name is from where the character
    // stands, worked out when the quest is picked rather than for every quest.
    private static void FillMoves(QuestCardViewModel card)
    {
        if (AppServices.CurrentOrNull is not { } svc || svc.RoomTracker.State.CurrentRoom is not { } here) return;
        // Counted as a walk there plans it, through the gates it can open on the way;
        // a room even that can't reach shows no count rather than a guess.
        Func<RoomKey, RoomKey, int?> distance = svc.Bfs.DistanceMemo(svc.Movement);
        using IDisposable gates = svc.Movement.SuspendAcquirableGatesButUncounteredHazards();
        foreach (QuestStepRowViewModel row in card.Steps)
            foreach (QuestStepSegmentViewModel seg in row.Segments)
                if (seg.Room is { } room)
                    seg.MovesText = room.Equals(here.Key) ? "here"
                        : distance(here.Key, room) is int moves ? $"{moves} moves" : null;
    }

    // Why a quest the eligibility check rules out is ruled out, for its Locked out card.
    private string IneligibleWhy(CrawledQuest q, QuestDefinition def, int? classId, int? raceId)
    {
        if (classId is int c && ((q.ClassIds is { Count: > 0 } cls && !cls.Contains(c))
                                 || (def.ClassRestrict is { Count: > 0 } ov && !ov.Contains(c))))
            return "not for your class";
        if (raceId is int r && q.RaceIds is { Count: > 0 } races && !races.Contains(r))
            return "not for your race";
        return q.RequiredAlignment is { } path ? $"{path} path not ticked" : "not for this character";
    }

    // The character's last read of a quest flag off the game; null when never read.
    private int? FlagValue(int flag) =>
        _profile.Current?.QuestFlagReads is { } reads && reads.TryGetValue(flag, out QuestFlagRead? read)
            ? read.Value : null;

    // Whether the character carries an item, by name, as the last inventory read shows.
    private static bool Carried(string item) =>
        AppServices.CurrentOrNull?.Inventory.Snapshot.CarriedItems.Any(entry =>
            string.Equals(CountedCommand.SplitLeadingCount(entry.Trim()).Name, item, StringComparison.OrdinalIgnoreCase))
        == true;

    // Build the followable checklist from the quest's step markdown: the user-edited
    // override when present, else the crawler's auto-draft (band-filtered). Each
    // `[]`-marked line is a tickable step keyed by its 0-based checkbox index (the
    // CheckedSteps key — stable across edits to the surrounding prose); a plain line
    // is a context label. A step is pre-ticked when its index is in saved progress.
    //
    // A live flag read (QuestProgress.FlagValue) also ticks every line the game's own
    // state proves done (QuestChecklistProofs): a step the flag has reached, and a fetch
    // that moves no flag while the pack holds what it brings, so a line is ticked as a
    // quest run moves on from it. The auto-draft's lines carry what proves them; a written
    // checklist (a shipped guide, which every alignment quest has, or the user's own)
    // takes each line's proof from the drafted step it names, and is ticked whole once
    // the flag is at the quest's complete value.
    private void PopulateSteps(QuestCardViewModel card, CrawledQuest q, QuestDefinition def, QuestProgress prog,
        IReadOnlyDictionary<int, IReadOnlyList<RoomKey>>? monsterRooms, ItemSourceIndex? itemSources, MonsterDropIndex? itemDrops,
        int? classId)
    {
        IReadOnlyDictionary<string, int> questItems = QuestTextFormatter.ItemNumbers(_gameData, q, itemSources, itemDrops, classId);
        int? ItemOf(string name) => questItems.TryGetValue(name, out int id) ? id : QuestTextFormatter.ItemNumber(_gameData, name);
        IReadOnlyList<QuestDraftLine> draft = QuestTextFormatter.DraftLines(_gameData, q, monsterRooms, itemSources, itemDrops, classId);
        bool written = !string.IsNullOrWhiteSpace(def.Steps);
        QuestChecklistProofs proofs = written
            ? QuestChecklistProofs.OfWritten(def.Steps!, draft,
                name => GetInt(_gameData.FindRowByName("Items", name), "Number") is > 0 and int item ? item : null,
                item => itemSources is null ? Array.Empty<int>() : itemSources.GiversOf(item)
                    .SelectMany(g => (g.AlsoTaken ?? Array.Empty<(int Item, int Count)>()).Select(t => t.Item).Append(g.TakenItemId))
                    .Where(taken => taken > 0).Distinct().ToList())
            : QuestChecklistProofs.OfDraft(draft);
        int? complete = def.CompleteValueOverride ?? q.CompleteValue;
        IReadOnlySet<int>? Proven()
        {
            // The value on record, or for a quest's first tier a read of 0: 0 proves no
            // step, but lets the pack show what is fetched.
            QuestProgress now = GetOrCreateProgress(q.Flag, q.Step);
            bool first = q.BandOrdinal <= 1;
            if ((now.FlagValue ?? (first && FlagRead(q.Flag) is { Value: 0 } ? 0 : null)) is not int stage) return null;
            return written && complete is > 0 && stage >= complete
                ? Enumerable.Range(0, proofs.Count).ToHashSet()
                : WithWaySeen((q.Flag, q.Step), stage, proofs, proofs.Proven(stage, _held));
        }
        _proofs[(q.Flag, q.Step)] = Proven;
        _guides[(q.Flag, q.Step)] = (proofs, complete);

        if (written)
        {
            // The draft's notes only extend lines, so the guide's checkbox numbers hold.
            AddStepRows(card, QuestTextFormatter.WithDraftNotes(_gameData, q, def.Steps!, itemSources, itemDrops, classId), prog, ItemOf,
                Proven());
            return;
        }
        // A later tier opens with a plain "-Complete <tier> first-" line, which is no
        // checkbox, so the draft's lines keep their checkbox indices.
        string? prior = QuestTextFormatter.PriorTierLine(_gameData, q, c => QuestTextFormatter.Title(_quests, c));
        AddStepRows(card, string.Join("\n", new[] { prior }.OfType<string>().Concat(draft.Select(e => e.Line))),
            prog, ItemOf, Proven());
    }

    // The lines proven now, and those that get what opens the way seen proven before.
    private IReadOnlySet<int> WithWaySeen((int Flag, int Step) card, int stage, QuestChecklistProofs proofs, IReadOnlySet<int> proven)
    {
        IReadOnlyList<int> way = proofs.WayLines;
        if (way.Count == 0) return proven;
        if (!_waySeen.TryGetValue(card, out (int Stage, HashSet<int> Lines) seen) || stage < seen.Stage)
            seen = (stage, new HashSet<int>());
        seen.Lines.IntersectWith(way);
        seen.Lines.UnionWith(way.Where(proven.Contains));
        _waySeen[card] = (stage, seen.Lines);
        return seen.Lines.IsSubsetOf(proven) ? proven : proven.Union(seen.Lines).ToHashSet();
    }

    // The pack changed: what it proves of each checklist is worked out again and shown
    // where it moved, once for a burst of changes (looting a pile raises several a
    // second, and the sweep goes over every card). The cards stay as they are, open or
    // shut; only the ticks change, and a tick the pack gives or takes back is not the
    // user's own.
    private void OnPackChanged()
    {
        if (_packSweepPending) return;
        _packSweepPending = true;
        _schedule(PackSweepDelay, () =>
        {
            _packSweepPending = false;
            if (!_disposed) SweepPackTicks();
        });
    }

    private void SweepPackTicks()
    {
        _suppress = true;
        if (_heldCount is { } count)
        {
            Dictionary<int, int> counted = new();
            _held = item => counted.TryGetValue(item, out int n) ? n : counted[item] = count(item);
        }
        try
        {
            foreach (QuestCardViewModel card in _allCards)
            {
                if (!_proofs.TryGetValue((card.Flag, card.Step), out Func<IReadOnlySet<int>?>? proofs)) continue;
                IReadOnlySet<int>? proven = proofs();
                List<int>? ticked = GetOrCreateProgress(card.Flag, card.Step).CheckedSteps;
                List<int> gained = new(), lost = new();
                foreach (QuestStepRowViewModel row in card.Steps)
                {
                    if (!row.IsCheckable) continue;
                    bool done = ticked?.Contains(row.Order) == true || proven?.Contains(row.Order) == true;
                    if (done == row.IsChecked) continue;
                    (done ? gained : lost).Add(row.Order + 1);
                    row.IsChecked = done;
                }
                // The card's "n of m" and next-step line read the ticks.
                if (gained.Count > 0 || lost.Count > 0) card.RefreshProgress();
                if (gained.Count > 0)
                    AppServices.CurrentOrNull?.Log.Info("Quests",
                        $"{card.Title} (flag {card.Flag}): checklist line(s) {string.Join(", ", gained)} ticked by what is carried.");
                if (lost.Count > 0)
                    AppServices.CurrentOrNull?.Log.Info("Quests",
                        $"{card.Title} (flag {card.Flag}): checklist line(s) {string.Join(", ", lost)} unticked, what they fetch is no longer carried.");
            }
        }
        finally
        {
            _suppress = false;
            _held = _heldCount;
        }
    }

    // Materialize a quest's step markdown into tickable/label rows on the card. Shared by
    // crawled quests (auto-draft or edited override) and manual quests (override only).
    // provenDone: checkbox indices the game's own state shows done, ticked on top of saved progress.
    // itemOf names the item a chip's name stands for.
    private void AddStepRows(QuestCardViewModel card, string text, QuestProgress prog,
        Func<string, int?> itemOf, IReadOnlySet<int>? provenDone = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        int checkIndex = 0;
        foreach ((bool checkable, string display) in QuestTextFormatter.ParseStepLines(text))
        {
            int order = checkable ? checkIndex++ : -1;
            bool isChecked = checkable
                && (prog.CheckedSteps?.Contains(order) == true || provenDone?.Contains(order) == true);
            card.Steps.Add(new QuestStepRowViewModel(order, BuildSegments(display, itemOf), isChecked, checkable, row => OnStepToggled(card, row)));
        }
    }

    private QuestFlagRead? FlagRead(int flag) =>
        _profile.Current?.QuestFlagReads is { } reads && reads.TryGetValue(flag, out QuestFlagRead? read) ? read : null;

    // Build a card for a user-added quest (null when it's blocked / hidden). It has no
    // crawl backing, so every field comes from the definition: no class-resolved bonus,
    // no crawled requirements, the user's reward label as the award, and the user's step
    // markdown as the checklist.
    private QuestCardViewModel? BuildManualCard(QuestDefinition def)
    {
        if (def.Blocked || !def.Visible) return null;

        QuestProgress prog = GetOrCreateProgress(def.Flag, def.Step);
        _bonusesByCard[(def.Flag, def.Step)] = Array.Empty<QuestBonus>();

        var steps = new ObservableCollection<QuestStepRowViewModel>();
        int requiredLevel = def.RequiredLevel ?? 0;
        var card = new QuestCardViewModel(
            def.Flag, def.Step,
            string.IsNullOrWhiteSpace(def.Name) ? "(unnamed quest)" : def.Name,
            requiredLevel,
            QuestTextFormatter.Level(requiredLevel),
            string.Empty,
            def.Rewards ?? string.Empty,
            0,   // manual quests carry no crawled exp reward
            string.Empty,
            string.Empty,
            prog.Complete,
            steps,
            OnCardCompletionChanged,
            complete => QuestShelving.Classify(def.Flag, complete, false, null, null,
                FlagValue, AbilityNames.FormatId, requiredLevel, _stats.Level, Array.Empty<string>(), Carried),
            FlagRead(def.Flag));

        AddStepRows(card, def.Steps ?? string.Empty, prog, name => QuestTextFormatter.ItemNumber(_gameData, name));
        return card;
    }

    // Split a step label into render runs, wrapping each `(map/room)` coordinate in
    // a walk-there command, each quoted command (QuestTextFormatter.SplitStepLinks) in a send-to-game
    // command, and a kill loop's rooms in a show-on-the-map command. Each item a note names is a chip of its own, opening the item's record
    // when itemOf knows it. Plain runs carry no command.
    private static IReadOnlyList<QuestStepSegmentViewModel> BuildSegments(string display, Func<string, int?> itemOf)
    {
        var segments = new List<QuestStepSegmentViewModel>();
        RoomGraphManager? graph = AppServices.CurrentOrNull?.RoomGraph;
        foreach ((string segText, RoomKey? room, string? command, IReadOnlyList<int>? loopMonsters) in QuestTextFormatter.SplitStepLinks(display))
        {
            if (loopMonsters is { } monsters)
                segments.Add(new QuestStepSegmentViewModel(
                    segText, new RelayCommand(() => AppServices.Current.ShowKillLoopRooms(monsters)), QuestStepLinkKind.KillLoop,
                    tip: "A quest run loops through the nearest of these rooms: click to see them on the map"));
            else if (room is { } key)
            {
                // The room by name, so the step reads as a place; the coordinate is in the tip.
                string name = graph?.GetRoom(key)?.DisplayName ?? $"{key.Map}/{key.Room}";
                segments.Add(new QuestStepSegmentViewModel(
                    name, new AsyncRelayCommand(() => WalkToAsync(key)), QuestStepLinkKind.Walk,
                    key, $"{key.Map}/{key.Room} — click to walk there"));
            }
            else if (command is { } cmd)
                segments.Add(new QuestStepSegmentViewModel(
                    cmd, new RelayCommand(() => SendStepCommand(cmd)), QuestStepLinkKind.Send,
                    tip: "Click to type this at the game"));
            else
                foreach ((string part, QuestStepLinkKind kind) in QuestTextFormatter.SplitItemNotes(segText))
                {
                    if (kind == QuestStepLinkKind.None)
                    {
                        segments.Add(new QuestStepSegmentViewModel(part, kind));
                        continue;
                    }
                    foreach (string item in part.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        segments.Add(itemOf(item) is int id
                            ? new QuestStepSegmentViewModel(item, new AsyncRelayCommand(() => AppServices.Current.ItemRecord.OpenAsync(id)),
                                kind, tip: "Click to see the item's record and where it comes from",
                                statsTip: MudPlay.ViewModels.GameData.Edit.ItemStatsTip.For(id))
                            : new QuestStepSegmentViewModel(item, kind));
                }
        }
        return segments;
    }

    // Walk to a quest step's map/room. Stop whatever movement engine is running
    // first, then hand off to the shared route picker — the same entry point every
    // other user-started walk uses. A straight Walker.WalkTo skipped route planning,
    // so a room past a hazard just failed "blocked" instead of offering the obtain-
    // the-counter / cross-unprotected routes.
    private static async Task WalkToAsync(RoomKey room)
    {
        // Before the Stop: a run frozen by the master switch is not given up for
        // a walk that won't start.
        if (AppServices.Current.RefuseWalkStart(room)) return;
        AppServices.Current.MovementControl.Stop();
        await Navigation.RouteChoicePrompt.WalkAsync(AppServices.Current, room);
    }

    // Send a quest-step's quoted command as the user's own typed line (SendTypedInput):
    // macro separators split it, aliases expand, and the outbound observers all run.
    private static void SendStepCommand(string command)
        => AppServices.Current.SendTypedInput(command);

    // ----- editor ---------------------------------------------------------

    // Open the modeless Quest editor (name / show-hide / step markdown). The async
    // command auto-disables while open, so a second click can't stack a window. On
    // Save the overlay changed under us — re-crawl so renames / visibility apply.
    [RelayCommand]
    private async Task EditQuests()
    {
        // Seed the editor with this character's current show-anyway opt-ins (per-quest),
        // so a "Cannot complete" quest's "Show in quest journal" checkbox reflects the
        // character's saved choice rather than the board's.
        Dictionary<(int Flag, int Step), bool> showAnyway = _progress.Values
            .Where(p => p.ShowIfIneligible)
            .ToDictionary(p => (p.Flag, p.Step), _ => true);

        var editor = new QuestEditorViewModel(
            _gameData, _quests, ResolveClassId(), ResolveRaceId(),
            _profile.Current?.QuestAlignGood ?? false,
            _profile.Current?.QuestAlignNeutral ?? false,
            _profile.Current?.QuestAlignEvil ?? false,
            showAnyway);
        bool? saved;
        try { saved = await AppServices.Current.Dialogs.OpenWindowAsync<QuestEditorViewModel, bool>(editor); }
        finally { editor.Dispose(); }
        if (saved != true) return;

        // The show-anyway opt-in is per character, so it lands on QuestProgress here (the
        // sole QuestLog writer) rather than through QuestStore's per-set overlay. Only
        // ineligible rows carry a meaningful value; write it (incl. clearing to false).
        foreach (QuestEditRowViewModel row in editor.Quests)
            if (row.IsIneligible)
                GetOrCreateProgress(row.Flag, row.Step).ShowIfIneligible = row.ShowIfIneligibleOverride;

        Persist();
        Rebuild();
    }

    // ----- toggle handlers ------------------------------------------------

    // The manual Complete checkbox flipped: mirror it into the progress record and
    // persist. (Programmatic forces during step-toggle are suppressed.)
    private void OnCardCompletionChanged(QuestCardViewModel card)
    {
        if (_suppress) return;
        QuestProgress prog = GetOrCreateProgress(card.Flag, card.Step);
        prog.Complete = card.IsComplete;
        SortQuests();
        Persist();
        PublishBonuses();
    }

    // A step ticked / unticked: capture the new checked-index set (checkable rows
    // only — plain label rows never count), and when every checkable step is ticked
    // force the card complete (one-way — unticking never auto-clears). A tick the flag
    // or the pack gave is not saved as the user's own: the pack takes its ticks back.
    private void OnStepToggled(QuestCardViewModel card, QuestStepRowViewModel row)
    {
        if (_suppress) return;
        // Unticked by hand: a line only remembered as done is forgotten.
        if (!row.IsChecked && _waySeen.TryGetValue((card.Flag, card.Step), out (int Stage, HashSet<int> Lines) seen))
            seen.Lines.Remove(row.Order);
        QuestProgress prog = GetOrCreateProgress(card.Flag, card.Step);
        IReadOnlySet<int>? proven = _proofs.TryGetValue((card.Flag, card.Step), out Func<IReadOnlySet<int>?>? proofs) ? proofs() : null;

        card.RefreshProgress();
        List<QuestStepRowViewModel> checkable = card.Steps.Where(s => s.IsCheckable).ToList();
        List<int> checkedOrders = checkable
            .Where(s => s.IsChecked && (proven?.Contains(s.Order) != true || prog.CheckedSteps?.Contains(s.Order) == true))
            .Select(s => s.Order).ToList();
        prog.CheckedSteps = checkedOrders.Count == 0 ? null : checkedOrders;

        if (checkable.Count > 0 && checkable.All(s => s.IsChecked) && !card.IsComplete)
        {
            _suppress = true;
            try { card.IsComplete = true; }
            finally { _suppress = false; }
            prog.Complete = true;
            SortQuests();
        }

        Persist();
        PublishBonuses();
    }

    // ----- publish + persist ----------------------------------------------

    // Flatten every completed quest's class-resolved bonuses (quests stack, so no dedup)
    // and hand them to the shared state the Character Info tab reads. Keyed off the
    // per-character completion records, not the visible cards, so a completed quest's
    // permanent bonus still applies when the quest is hidden from the journal (search
    // filter, per-taste hide, or the cannot-complete auto-hide) — its stat gain is a
    // function of completion, not visibility. _bonusesByCard holds every non-blocked
    // crawled quest this set produced (captured before any hide).
    private void PublishBonuses()
    {
        var bonuses = new List<QuestBonus>();
        var awards = new List<QuestAbilityAward>();
        foreach (QuestProgress p in _progress.Values)
        {
            if (!p.Complete) continue;
            if (_bonusesByCard.TryGetValue((p.Flag, p.Step), out IReadOnlyList<QuestBonus>? b))
                bonuses.AddRange(b);
            if (_abilityAwardByCard.TryGetValue((p.Flag, p.Step), out QuestAbilityAward award))
                awards.Add(award);
        }
        _bonusState.Update(bonuses, awards);
    }

    private void Persist()
    {
        if (_profile.Current is not { } p) return;
        List<QuestProgress> log = _progress.Values
            .Where(IsMeaningful)
            .OrderBy(e => e.Flag).ThenBy(e => e.Step)
            .ToList();
        p.QuestLog = log.Count == 0 ? null : log;
        _profile.Save();
    }

    // A record is worth persisting only when it carries completion, step progress, the
    // flag's value at its last read (the checklist's ticks are read from it), or the
    // show-a-cannot-complete-quest opt-in; empty drafts are dropped so the log stays a
    // delta, not a full crawl mirror.
    private static bool IsMeaningful(QuestProgress p) =>
        p.Complete || p.CheckedSteps is { Count: > 0 } || p.FlagValue is not null || p.ShowIfIneligible;

    // Whether the character opted to keep this cannot-complete quest in the journal —
    // a read against the hydrated per-character progress (no entry created for a quest
    // that's staying hidden).
    private bool ShowsWhenIneligible(int flag, int step) =>
        _progress.TryGetValue((flag, step), out QuestProgress? p) && p.ShowIfIneligible;

    // ----- helpers --------------------------------------------------------

    private QuestProgress GetOrCreateProgress(int flag, int step)
    {
        (int Flag, int Step) key = (flag, step);
        if (!_progress.TryGetValue(key, out QuestProgress? p))
        {
            p = new QuestProgress(flag, step);
            _progress[key] = p;
        }
        return p;
    }

    private void LoadProgressFromProfile()
    {
        _progress.Clear();
        if (_profile.Current?.QuestLog is not { } log) return;
        foreach (QuestProgress p in log)
            _progress[(p.Flag, p.Step)] = p;
    }

    private int? ResolveClassId()
    {
        if (string.IsNullOrEmpty(_stats.Class)) return null;
        int num = GetInt(_gameData.FindRowByName("Classes", _stats.Class), "Number");
        return num > 0 ? num : null;
    }

    private int? ResolveRaceId()
    {
        if (string.IsNullOrEmpty(_stats.Race)) return null;
        int num = GetInt(_gameData.FindRowByName("Races", _stats.Race), "Number");
        return num > 0 ? num : null;
    }

    private static int GetInt(GameRow? row, string property)
    {
        if (row is not GameRow el) return 0;
        if (!el.TryGetProperty(property, out GameValue v)) return 0;
        return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;
    }

    // ----- events ---------------------------------------------------------

    // Class drives the bonus / award resolution baked into each card, and class + race
    // drive the "Cannot complete" eligibility badge; all change only on a `stat` re-parse
    // (or character swap) — rebuild on those, not on every HP/level tick.
    private void OnStatsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PlayerStats.Class) or nameof(PlayerStats.Race) or nameof(PlayerStats.Level)) Rebuild();
    }

    private void OnProfileLoaded(CharacterProfile _)
    {
        _waySeen.Clear();
        Rebuild();
    }

    private void OnActiveSetChanged(string? _)
    {
        _waySeen.Clear();
        Rebuild();
    }

    // ----- Quest Flag Steps --------------------------------------------------

    // A card's Quest Flags button opens the Quest Flag Steps window on its flag, the
    // window a double-click in Game Data → Quest Flags opens. One window serves every
    // card: another card's button turns it to that card's flag.
    private QuestFlagStepsViewModel? _openFlagSteps;
    private QuestFlagIndex? _flagIndex;

    [RelayCommand]
    private async Task OpenQuestFlagsAsync(QuestCardViewModel? card)
    {
        if (card is null || AppServices.CurrentOrNull is not { } svc) return;
        if (_openFlagSteps is { } open)
        {
            // Already on this flag it's the window's own toggle: to the front, or closed
            // when it's in front.
            if (open.Flag == card.Flag) svc.Dialogs.RaiseOrCloseIfOpen(open);
            else
            {
                open.Show(card.Flag);
                svc.Dialogs.RaiseIfOpen(open);
            }
            return;
        }
        QuestFlagStepsViewModel vm = new(
            _flagIndex ??= new QuestFlagIndex(_gameData), _gameData, card.Flag,
            monsterRooms: () => svc.RoomSearch?.QuestKillRooms(),
            questName: q => svc.Quests.DisplayName(q.Flag, q.Step, q.StepRangeStart),
            log: svc.Log);
        _openFlagSteps = vm;
        try
        {
            await svc.Dialogs.OpenWindowAsync<QuestFlagStepsViewModel, bool>(vm);
        }
        finally
        {
            _openFlagSteps = null;
        }
    }

    public override void Dispose()
    {
        // Left open past the Workshop, the next one's cards wouldn't know the window and
        // would open a second.
        _openFlagSteps?.CloseCommand.Execute(null);
        if (RunPanel is not null) RunPanel.PropertyChanged -= OnRunPanelChanged;
        RunPanel?.Dispose();
        if (Tasks is not null)
        {
            Tasks.PropertyChanged -= OnTasksChanged;
            Tasks.Filtered -= OnTasksFiltered;
            Tasks.Dispose();
        }
        _stats.PropertyChanged -= OnStatsChanged;
        _profile.ProfileLoaded -= OnProfileLoaded;
        _gameData.ActiveSetChanged -= OnActiveSetChanged;
        _quests.Reloaded -= Rebuild;
        if (_inventory is not null) _inventory.Changed -= OnPackChanged;
        if (AppServices.CurrentOrNull?.QuestFlagSync is { } sync) sync.Synced -= OnQuestFlagsSynced;
        _disposed = true;
    }
}
