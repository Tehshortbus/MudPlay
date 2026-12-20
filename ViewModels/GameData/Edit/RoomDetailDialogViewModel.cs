using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game;
using MudPlay.Game.Calculators;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.GameData.Edit;

// Interactive shop / room detail popup — the shop stock table (item · max ·
// regen · buy · sell + charm picker) plus the room's monsters, exits, and
// descriptive tail. Opened from the Shops tab (row double-click) and the
// Navigation ROOM INFO panel's shop link / shop-room title; the Rooms tab and
// the Monsters tab's room chips open the map's ROOM INFO panel instead.
// Blacklisting lives on the map's right-click menu, so this popup carries no
// blacklist controls. Reuses RoomTooltipBuilder for the descriptive tail (shop /
// room spell / light / room commands / regen) so the popup never drifts from the
// map hover, and layers clickable affordances on top:
//   - the room title centres the Navigation map on that room (opening the
//     window if it's closed) and inspects it,
//   - each exit destination re-roots the popup itself on the neighbour and, if
//     the map is already open, lets it follow along (never force-opens it),
//   - each monster name jumps to its Game Data record.
public sealed partial class RoomDetailDialogViewModel
    : ObservableObject, IDialogViewModel<bool>
{
    public event Action<bool>? CloseRequested;

    private readonly AppServices _services;
    private RoomKey _key;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _keyLabel = string.Empty;

    [ObservableProperty]
    private string _monsterHeader = string.Empty;

    public ObservableCollection<RoomDetailLink> Monsters { get; } = new();
    public bool HasMonsters => Monsters.Count > 0;

    public ObservableCollection<RoomDetailLink> Exits { get; } = new();
    public bool HasExits => Exits.Count > 0;

    // Other rooms hosting the same shop as the current room, shown as clickable siblings in
    // brackets next to the title (a multi-branch bank, a tower's stacked shop floors). Clicking
    // one re-roots the popup on it. Empty when the room has no shop or the shop lives only here.
    public ObservableCollection<RoomDetailLink> ShopSiblingRooms { get; } = new();
    public bool HasShopSiblings => ShopSiblingRooms.Count > 0;

    // Shop readout — a stock table (item · max · regen · buy · sell), rendered
    // only for merchant shops that actually carry stock. Banks fall back to the
    // plain "Shop: <name>" line in ExtrasText; trainers render a level band
    // (below) instead of a stock table.
    public ObservableCollection<ShopStockRow> ShopStock { get; } = new();
    public bool HasShop => ShopStock.Count > 0;

    // The name/subtitle header block is shared by merchant shops and trainers,
    // so it shows whenever either is present. Trainers carry no stock, so they'd
    // fail HasShop's count gate on their own.
    public bool HasShopSection => HasShop || HasTrainer;

    [ObservableProperty]
    private string _shopName = string.Empty;

    [ObservableProperty]
    private string _shopSubtitle = string.Empty;

    // Trainer level band — "Trains levels X–Y" for a training room (ShopType 8),
    // empty otherwise. Its own line so a hypothetical multi-band trainer could
    // list several; the stock schema only ever expresses one contiguous band.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrainer))]
    [NotifyPropertyChangedFor(nameof(HasShopSection))]
    private string _trainerBand = string.Empty;
    public bool HasTrainer => TrainerBand.Length > 0;

    // Per-level training cost at this trainer — one row per level in its band, the
    // copper to advance into that level at the trainer's own markup. Charm plays no
    // part in training price, so these read the same for every character.
    public ObservableCollection<TrainerCostRow> TrainerCosts { get; } = new();
    public bool HasTrainerCosts => TrainerCosts.Count > 0;

    // A wide-band trainer (e.g. a 1–999 sentinel room) would list hundreds of rows;
    // cap the table and flag the tail so the popup stays readable. 80 clears every
    // bounded band in the data — only the 999 sentinel actually trips the cap.
    private const int MaxTrainerCostRows = 80;

    [ObservableProperty]
    private bool _trainerCostsTruncated;

    // Charm the shop stock prices are shown at — a picker (default 50, the
    // neutral retail point) the user can drag to see buy/sell at a different
    // charm. Rebuilds the stock table + subtitle on change (see OnCharmChanged).
    [ObservableProperty] private int _charm = 50;

    // The shop being displayed (if any), retained so the charm picker can re-price
    // its stock without re-reading the room. Null for a non-shop room.
    private ShopDefinition? _shopDef;
    private bool _shopIsTrainer;
    private bool _shopHasStock;

    partial void OnCharmChanged(int value)
    {
        if (_shopDef is not { } def) return;
        ShopSubtitle = BuildShopSubtitle(def, _shopIsTrainer, _shopHasStock);
        if (_shopHasStock)
        {
            ShopStock.Clear();
            PopulateStock(def);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExtras))]
    private string _extrasText = string.Empty;
    public bool HasExtras => ExtrasText.Length > 0;

    public RoomDetailDialogViewModel(AppServices services, RoomKey key)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        LoadRoom(key);
    }

    // Populate every section for a room. Called once at construction and again
    // whenever an exit is clicked, so the same window walks room-to-room.
    private void LoadRoom(RoomKey key)
    {
        _key = key;
        Monsters.Clear();
        Exits.Clear();
        ShopSiblingRooms.Clear();
        ShopStock.Clear();
        TrainerCosts.Clear();
        TrainerCostsTruncated = false;
        ShopName = string.Empty;
        ShopSubtitle = string.Empty;
        TrainerBand = string.Empty;
        _shopDef = null;   // re-rooted; a non-shop room mustn't re-price a stale def

        Room? room = _services.RoomGraph.GetRoom(key);
        if (room is null)
        {
            Title = $"Room {key}";
            KeyLabel = key.ToString();
            MonsterHeader = string.Empty;
            ExtrasText = $"No room record for {key} in the active game-data set.";
            RaiseSectionVisibility();
            return;
        }

        Title = room.DisplayName;
        KeyLabel = $"Map {key.Map} · Room {key.Room}";

        // Monsters — split into Placed (the room's NPC fixture / a boss),
        // Assigned (roam / rare-random spawns), and Lair (consistent lair
        // spawners), each link tagged with its category. A monster may appear
        // under more than one group (a placed boss that also roams) — the
        // distinction is intentional, not a duplicate.
        RoomTooltipBuilder.RoomMonsters rm =
            RoomTooltipBuilder.ResolveRoomMonsters(room, _services.GameData, _services.MonsterSpawns);
        MonsterHeader = rm.LairMax is { } m ? $"Monsters (lair max {m}):" : "Monsters:";
        foreach (RoomTooltipBuilder.RoomMonsterRef mref in rm.Placed)
            Monsters.Add(MakeMonsterLink(mref.Id, mref.Name, note: "placed"));
        foreach (RoomTooltipBuilder.RoomMonsterRef mref in rm.Assigned)
            Monsters.Add(MakeMonsterLink(mref.Id, mref.Name, note: "assigned"));
        foreach (RoomTooltipBuilder.RoomMonsterRef mref in rm.Lair)
            Monsters.Add(MakeMonsterLink(mref.Id, mref.Name, note: "lair"));

        // Exits — one clickable row per obvious exit, using the same ordering +
        // hint rendering as the map tooltip.
        foreach ((Direction dir, RoomExit exit) in RoomTooltipBuilder.OrderedExits(room))
        {
            Room? dest = _services.RoomGraph.GetRoom(exit.Target);
            string destName = dest is not null ? dest.DisplayName : exit.Target.ToString();
            string label = $"{RoomTooltipBuilder.DirectionLabel(dir)} → {destName} ({exit.Target})";
            string hint = RoomTooltipBuilder.FormatExitHint(exit, _services.GameData, _services.TrapDisarm.DisarmOdds,
                _services.PlayerStats.Picklocks);
            RoomKey target = exit.Target;
            Exits.Add(new RoomDetailLink(
                label,
                hint.Length > 0 ? hint : null,
                new RelayCommand(() => OnExitClicked(target))));
        }

        bool richShop = PopulateShop(room);
        PopulateShopSiblings(room);

        ExtrasText = RoomTooltipBuilder.BuildDetailExtras(
            room, _services.RoomGraph, _services.GameData, _services.TBInfo,
            _services.SpellCatalog, _services.PlayerIllumination.Current,
            includeShop: !richShop);

        RaiseSectionVisibility();
    }

    // The MajorMUD ShopType that marks a training room. A trainer carries a level
    // band + served class; some (Bard / Thief rooms) also stock items, so a shop
    // can be a trainer AND a merchant at once.
    private const int TrainingShopType = 8;

    // Fill the rich shop section. A merchant with stock gets the item table; a
    // trainer (ShopType 8) gets a level band; a trainer that also stocks items
    // (Bard / Thief rooms) gets both. Assumes the collection + header fields were
    // cleared by LoadRoom. Returns true when anything was rendered (so the plain
    // "Shop:" line is dropped from ExtrasText); false for no shop, an empty bank,
    // or an unresolved shop id — those keep the plain line.
    private bool PopulateShop(Room room)
    {
        if (room.Shop <= 0) return false;

        ShopDefinition? def = ShopInventoryReader.Read(_services.GameData, room.Shop);
        if (def is null) return false;

        bool isTrainer = def.ShopType == TrainingShopType;
        bool hasStock = def.Stock.Count > 0;
        if (!isTrainer && !hasStock) return false;   // bank / empty → plain line

        _shopDef = def;
        _shopIsTrainer = isTrainer;
        _shopHasStock = hasStock;
        ShopName = string.IsNullOrEmpty(def.Name) ? $"Shop #{def.Number}" : def.Name;
        ShopSubtitle = BuildShopSubtitle(def, isTrainer, hasStock);

        if (isTrainer)
        {
            TrainerBand = def.MaxLevel > def.MinLevel
                ? $"Trains levels {def.MinLevel}–{def.MaxLevel}"
                : $"Trains level {def.MinLevel}";
            PopulateTrainerCosts(def);
        }

        if (hasStock)
            PopulateStock(def);

        return true;
    }

    // Fill the per-level training cost table. A row's cost is the copper to advance
    // INTO that level, so it's priced off the previous level's exp step —
    // TrainCopper takes level-1. Level 1 is the free 0-exp start, so the table
    // begins at level 2 (or the trainer's floor, whichever is higher). The band is
    // capped at MaxTrainerCostRows; a wider band flags the omitted tail. A trainer the user
    // marked has no known fee, so each level reads "unknown".
    private void PopulateTrainerCosts(ShopDefinition def)
    {
        int first = Math.Max(2, def.MinLevel);
        int last = def.MaxLevel;
        if (last < first) return;

        int shown = 0;
        for (int level = first; level <= last && shown < MaxTrainerCostRows; level++, shown++)
        {
            TrainerCosts.Add(new TrainerCostRow(
                level.ToString(CultureInfo.InvariantCulture),
                def.FeeUnknown ? "unknown"
                    : ShopPriceCalculator.FormatCopper(ShopPriceCalculator.TrainCopper(level - 1, def.MarkupPercent))));
        }
        TrainerCostsTruncated = last >= first + MaxTrainerCostRows;
    }

    // One subtitle line composed from whichever facets apply: the shop type, the
    // class a trainer serves (ClassRest 0 = any class), and — for a stock-bearing
    // shop — the buy markup + the charm the prices are quoted at.
    private string BuildShopSubtitle(ShopDefinition def, bool isTrainer, bool hasStock)
    {
        var parts = new List<string>
        {
            LookupEnums.FormatShopType(def.ShopType.ToString(CultureInfo.InvariantCulture))
                ?? (isTrainer ? "Training" : "Shop"),
        };
        if (isTrainer)
            parts.Add(def.ClassRestriction > 0
                ? _services.GameData.FindNameByNumber("Classes", def.ClassRestriction)
                    ?? $"Class {def.ClassRestriction}"
                : "all classes");
        if (hasStock)
        {
            if (def.MarkupPercent > 0) parts.Add($"buy markup {def.MarkupPercent}%");
            parts.Add($"prices at {Charm} charm");
        }
        return string.Join(" · ", parts);
    }

    // Populate the stock table rows for a shop that carries stock, priced at the
    // neutral retail charm under the active realm's formula.
    private void PopulateStock(ShopDefinition def)
    {
        RealmType realm = _services.GameData.ActiveRealm;
        foreach (ShopStockEntry e in def.Stock)
        {
            string buy, sell;
            if (e.BaseCopper > 0)
            {
                buy = ShopPriceCalculator.FormatCopper(
                    ShopPriceCalculator.BuyCopper(e.BaseCopper, def.MarkupPercent, Charm));
                sell = ShopPriceCalculator.FormatCopper(
                    ShopPriceCalculator.SellCopper(e.BaseCopper, Charm, realm));
            }
            else
            {
                buy = "Free";
                sell = "—";
            }

            int id = e.ItemId;
            ShopStock.Add(new ShopStockRow(
                e.ItemName,
                e.MaxStock.ToString(CultureInfo.InvariantCulture),
                FormatRegen(e),
                buy, sell,
                new RelayCommand(() => _services.OpenItemGameData(id)), id));
        }
    }

    // Restock phrase. %-N 100 → always
    // replenishes; 0 → never self-restocks ("no regen" — the shop only holds one
    // when a player sold it there); between → a probabilistic trickle. Renders as
    // "<%> for <amount> per <period>", the period humanised from minutes.
    private static string FormatRegen(ShopStockEntry e)
    {
        if (e.RestockPercent <= 0) return "no regen";
        int amount = e.RestockAmount > 0 ? e.RestockAmount : 0;
        return $"{e.RestockPercent}% for {amount} per {FormatRegenPeriod(e.RestockPeriod)}";
    }

    // Restock period (Time-N, in minutes) humanised the way the reference client
    // shows it: 10 → "10m", 120 → "2h", 240 → "4h", 90 → "1h30m".
    private static string FormatRegenPeriod(int minutes)
    {
        if (minutes <= 0) return "?";
        int h = minutes / 60, m = minutes % 60;
        if (h > 0 && m > 0) return $"{h}h{m}m";
        return h > 0 ? $"{h}h" : $"{m}m";
    }

    // HasMonsters / HasExits / HasShop track collection counts, not observable
    // fields, so a re-load has to poke their bindings by hand.
    private void RaiseSectionVisibility()
    {
        OnPropertyChanged(nameof(HasMonsters));
        OnPropertyChanged(nameof(HasExits));
        OnPropertyChanged(nameof(HasShop));
        OnPropertyChanged(nameof(HasShopSection));
        OnPropertyChanged(nameof(HasTrainerCosts));
        OnPropertyChanged(nameof(HasShopSiblings));
    }

    // Other rooms hosting the SAME shop as the current room, resolved from each room's Shop
    // field (the room graph is authoritative). A shop can span several rooms — a multi-branch
    // bank, a tower's stacked floors; clicking a sibling re-roots the popup on it (reusing the
    // exit-click re-root). Each label carries a trailing comma except the last so the title
    // reads "Room [sibling, sibling]". Empty when the room has no shop or the shop lives here only.
    private void PopulateShopSiblings(Room room)
    {
        if (room.Shop <= 0) return;
        List<Room> siblings = _services.RoomGraph.Rooms
            .Where(r => r.Shop == room.Shop && r.Key != room.Key)
            .OrderBy(r => r.Key.Map).ThenBy(r => r.Key.Room)
            .ToList();
        for (int i = 0; i < siblings.Count; i++)
        {
            RoomKey sibKey = siblings[i].Key;
            string label = i < siblings.Count - 1 ? $"{siblings[i].DisplayName}," : siblings[i].DisplayName;
            ShopSiblingRooms.Add(new RoomDetailLink(label, null, new RelayCommand(() => OnExitClicked(sibKey))));
        }
    }

    // Exit click — walk the popup to the neighbour and let an already-open map
    // follow, without dragging the map onto the screen when it's closed.
    private void OnExitClicked(RoomKey target)
    {
        LoadRoom(target);
        _services.CenterNavigationIfOpen(target);
    }

    // The label carries the monster's record number — "chest(#69)" — so the popup
    // doubles as a quick lookup key (matches the map hover tooltip).
    private RoomDetailLink MakeMonsterLink(int id, string name, string? note)
        => new($"{name}(#{id})", note, new RelayCommand(() => _services.OpenMonsterGameData(id)));

    // Title / key click — open (or focus) the Navigation map, centre it on
    // whichever room the popup is currently showing, and inspect it in ROOM INFO.
    [RelayCommand]
    private void OpenInNavigation() => _services.NavigateToRoom(_key);

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(true);
}
