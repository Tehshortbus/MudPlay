using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;
using MudPlay.ViewModels.GameData.Edit;

namespace MudPlay.ViewModels.Navigation;

// Backs the Navigation window's ROOM INFO rail section. It follows the room the
// player is in, and left-clicking a room on the map (or a Game Data room chip, via
// SelectAndInspect) shows that room for the map's recentre hold (RoomInfoFollow
// decides which). The panel lists everything attached to the room — the room name + light, the monsters that
// lair / spawn / are placed there, the obvious exits, the items on its floor
// (roomitem), the shop, and the cast-on-enter room spell. Monster / item / spell
// links open the matching Game Data record; exits re-root the map on the
// neighbour; the shop (and a shop room's title) open the shop stock popup. This
// is the enumeration RoomDetailDialogViewModel does for its popup, restructured
// as an always-present inline panel populated live.
public sealed partial class RoomInfoViewModel : ObservableObject
{
    private readonly AppServices _services;

    // Identity of the room currently shown — the target of the title-link command.
    private RoomKey _key;

    public RoomInfoViewModel(AppServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
    }

    // True once a room has been shown — drives the empty hint.
    [ObservableProperty] private bool _hasRoom;

    [ObservableProperty] private string _roomName = string.Empty;
    [ObservableProperty] private string _roomKeyLabel = string.Empty;

    // Room-illumination summary shown below the map/room number ("Room Illu:
    // <value> - <phrase>", the room alone). Shown for every room — a fully-lit
    // room is the base value 0 ("Room Illu: 0 - You can see."), not "no illu";
    // empty only when no room record is shown.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoomLight))]
    private string _roomLight = string.Empty;
    public bool HasRoomLight => RoomLight.Length > 0;

    // Player-adjusted illumination shown below Room Illu ("Your Illu: <value> -
    // <phrase>") — the room's light plus the player's carried illu (worn +illu
    // gear + readied light) and any configured light-spell illu. Empty when the
    // player carries no light (or no room is shown).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlayerLight))]
    private string _playerLight = string.Empty;
    public bool HasPlayerLight => PlayerLight.Length > 0;

    // The shop as a whole (when the room hosts one) — one link to its stock popup.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShop))]
    [NotifyPropertyChangedFor(nameof(RoomTitleTip))]
    private RoomDetailLink? _shopLink;
    public bool HasShop => ShopLink is not null;

    // The room title's tooltip — a shop room's title jumps to its shop stock
    // popup, a plain room's to the Rooms game-data record (see OpenRoomRecord).
    public string RoomTitleTip => HasShop
        ? "Open this room's shop"
        : "Open this room's Game Data record";

    // Obvious exits — one clickable row per exit; clicking re-roots the map on
    // the neighbour (and refreshes this panel). Mirrors the map tooltip's order.
    public ObservableCollection<RoomDetailLink> Exits { get; } = new();
    public bool HasExits => Exits.Count > 0;

    // The cast-on-enter room spell (when set).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoomSpell))]
    private RoomDetailLink? _roomSpellLink;
    public bool HasRoomSpell => RoomSpellLink is not null;

    // Monsters split by how the room hosts them — mirrors the map tooltip's
    // Placed / Assigned / Lair lines. Each renders under its own labelled group.
    public ObservableCollection<RoomDetailLink> PlacedMonsters { get; } = new();
    public bool HasPlaced => PlacedMonsters.Count > 0;

    public ObservableCollection<RoomDetailLink> AssignedMonsters { get; } = new();
    public bool HasAssigned => AssignedMonsters.Count > 0;

    public ObservableCollection<RoomDetailLink> LairMonsters { get; } = new();
    public bool HasLair => LairMonsters.Count > 0;

    // "Max Regen: N @ time" for the room's lair, shown beneath the Lair group
    // (mirrors the tooltip). Empty when the room has no lair.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLairRegen))]
    private string _lairRegen = string.Empty;
    public bool HasLairRegen => LairRegen.Length > 0;

    public ObservableCollection<RoomDetailLink> FloorItems { get; } = new();
    public bool HasFloorItems => FloorItems.Count > 0;

    // Room commands — every line the map tooltip lists for the room's CMD chain
    // (RoomTooltipBuilder.ResolveRoomCommandLines): teleports, cast teleports, room
    // actions, effect commands and paid / level-gated commands such as a captain's
    // sailings. Each row links to what it names (see RoomCommandLineCommand).
    public ObservableCollection<RoomDetailLink> RoomCommands { get; } = new();
    public bool HasRoomCommands => RoomCommands.Count > 0;

    // Teleports a monster placed here offers when asked a keyword — they live on the
    // monster's greet, not the room's CMD chain, so Room commands never listed them.
    // Clicking one re-roots the map on the destination.
    public ObservableCollection<RoomDetailLink> NpcTransports { get; } = new();
    public bool HasNpcTransports => NpcTransports.Count > 0;

    // Populate every section for a room: the player's, or one picked by hand.
    public void Show(RoomKey key)
    {
        _key = key;
        PlacedMonsters.Clear();
        AssignedMonsters.Clear();
        LairMonsters.Clear();
        LairRegen = string.Empty;
        RoomLight = string.Empty;
        PlayerLight = string.Empty;
        Exits.Clear();
        FloorItems.Clear();
        RoomCommands.Clear();
        NpcTransports.Clear();
        ShopLink = null;
        RoomSpellLink = null;
        HasRoom = true;

        Room? room = _services.RoomGraph.GetRoom(key);
        if (room is null)
        {
            // No record for the key in the active set — the title still links to the
            // (possibly empty) Rooms browser row via OpenRoomRecord.
            RoomName = "???";
            RoomKeyLabel = key.ToString();
            RaiseSectionVisibility();
            return;
        }

        RoomName = room.DisplayName;
        RoomKeyLabel = $"Map {key.Map} · Room {key.Room}";
        // With no carried light, Room Illu carries the phrase and there's no Your
        // Illu line. When the player has light (worn gear + readied light + any
        // configured light-spell illu), Your Illu appears with the effective value
        // and the phrase, and Room Illu drops its phrase (shows just its value).
        int playerIllu = _services.PlayerIllumination.Current + _services.ConfiguredLightSpellIllu();
        bool hasPlayerIllu = playerIllu > 0;
        RoomLight = RoomTooltipBuilder.BuildRoomLightSummary(room, includePhrase: !hasPlayerIllu);
        PlayerLight = hasPlayerIllu
            ? RoomTooltipBuilder.BuildPlayerLightSummary(room, playerIllu)
            : string.Empty;

        // Monsters — split into Placed (the room's NPC fixture / a boss),
        // Assigned (roam / rare-random spawns), and Lair (consistent lair
        // spawners), each under its own labelled group so the panel mirrors the
        // map tooltip. A monster may appear in more than one group (a placed boss
        // that also roams) — the distinction is intentional, not a duplicate. The
        // group header carries the category, so the per-link note is dropped.
        RoomTooltipBuilder.RoomMonsters rm =
            RoomTooltipBuilder.ResolveRoomMonsters(room, _services.GameData, _services.MonsterSpawns);
        foreach (RoomTooltipBuilder.RoomMonsterRef m in rm.Placed)
            PlacedMonsters.Add(MakeMonsterLink(m.Id, m.Name, note: null));
        foreach (RoomTooltipBuilder.RoomMonsterRef m in rm.Assigned)
            AssignedMonsters.Add(MakeMonsterLink(m.Id, m.Name, note: null));
        foreach (RoomTooltipBuilder.RoomMonsterRef m in rm.Lair)
            LairMonsters.Add(MakeMonsterLink(m.Id, m.Name, note: null));
        LairRegen = RoomTooltipBuilder.FormatLairRegen(rm.LairMax, room.Delay, _services.GameData.ActiveRealm);
        if (_services.Gmcp.LairEligibility(room.Key) is { Known: true } eligibility)
            LairRegen = eligibility.EligibleAt is { } deadline
                ? $"Spawn eligible after {deadline.ToLocalTime():HH:mm:ss} (not guaranteed)"
                : "Spawn eligibility: no timer available";

        // Obvious exits — one clickable row per exit, same ordering + hint as the
        // map tooltip. Clicking re-roots the map on the neighbour and refreshes
        // this panel (NavigateToRoom → SelectAndInspect on the live nav window).
        foreach ((Direction dir, RoomExit exit) in RoomTooltipBuilder.OrderedExits(room))
        {
            RoomKey target = exit.Target;
            Room? dest = _services.RoomGraph.GetRoom(target);
            string destName = dest is not null ? dest.DisplayName : target.ToString();
            string hint = RoomTooltipBuilder.FormatExitHint(exit, _services.GameData, _services.TrapDisarm.DisarmOdds,
                _services.PlayerStats.Picklocks);
            // An action-gated exit with no action cells of its own: say what opens it
            // (a room command, or a placed NPC's `ask`), as the map tooltip does.
            if (exit.Hint == RoomExitHint.MultiActionHidden && exit.MultiAction is not { Actions.Count: > 0 }
                && RoomTooltipBuilder.ResolveExitOpeners(room, dir, _services.GameData, _services.MonsterSpawns, _services.TBInfo)
                    is { Count: > 0 } openers)
                hint += ": " + string.Join(" / ", openers);
            string label = RoomTooltipBuilder.ExitRowLabel(
                $"{RoomTooltipBuilder.DirectionLabel(dir)} → {destName} ({target})", hint);
            Exits.Add(new RoomDetailLink(label, null, new RelayCommand(() => _services.NavigateToRoom(target))));
        }

        // Floor items — TBInfo `roomitem` placements.
        foreach (int itemId in _services.RoomFloorItems.FloorItemsOf(key))
        {
            int id = itemId;
            string name = _services.GameData.FindNameByNumber("Items", id) ?? $"#{id}";
            FloorItems.Add(new RoomDetailLink(
                $"{name}(#{id})", null, new RelayCommand(() => _services.OpenItemGameData(id)))
                { StatsTip = ItemStatsTip.For(id) });
        }

        // Room commands — the same lines the map tooltip lists (teleports, cast
        // teleports, room actions, effect commands, paid / level-gated commands such
        // as a captain's sailings), from the one shared resolver so the two never
        // disagree. A teleport line re-roots the map on its destination; an effect
        // line opens the record it names; anything else opens the room's record,
        // where its CMD chain lives.
        foreach (RoomTooltipBuilder.RoomCommandLine line in RoomTooltipBuilder.ResolveRoomCommandLines(
                     room, _services.RoomGraph, _services.GameData, _services.TBInfo, _services.SpellCatalog))
        {
            string text = line.Indent > 0 ? "    " + line.Text : line.Text;
            RoomCommands.Add(new RoomDetailLink(text, null, RoomCommandLineCommand(line)));
        }

        foreach (RoomTooltipBuilder.NpcTransport t in RoomTooltipBuilder.ShortestNpcTransports(
                     room, _services.GameData, _services.MonsterSpawns, _services.TBInfo))
        {
            RoomKey dest = t.Destination;
            NpcTransports.Add(new RoomDetailLink(
                RoomTooltipBuilder.FormatNpcTransport(t, _services.RoomGraph, _services.GameData), null,
                new RelayCommand(() => _services.NavigateToRoom(dest))));
        }

        // Shop — one link that opens the interactive room-detail popup for this room (the
        // stock menu with buy/sell prices + charm picker), the same popup the Shops browser
        // tab double-click opens — not a Game Data Browser jump.
        if (room.Shop > 0)
        {
            int shop = room.Shop;
            string shopName = _services.GameData.FindNameByNumber("Shops", shop) ?? $"Shop #{shop}";
            RoomKey roomKey = key;
            ShopLink = new RoomDetailLink(
                $"{shopName}(#{shop})", null, new RelayCommand(() => RoomDetailPopup.Show(_services.Dialogs, roomKey)));
        }

        // Room spell — the cast-on-enter effect. Opens the spell record DIALOG (Message /
        // Game-Data tabs), like the monster link, not a Game Data Browser jump.
        if (room.Spell > 0)
        {
            int spell = room.Spell;
            string spellName = _services.GameData.FindNameByNumber("Spells", spell) ?? $"Spell #{spell}";
            RoomSpellLink = new RoomDetailLink(
                $"{spellName}(#{spell})", null, new AsyncRelayCommand(() => _services.OpenSpellRecordAsync(spell)));
        }

        RaiseSectionVisibility();
    }

    // The room title's click target. A shop room jumps to its shop stock popup
    // (item · max · regen · buy · sell + charm picker) — the useful view for a
    // merchant / bank / trainer — while a plain room opens the Rooms game-data
    // record. (The shop link below opens the same popup; the title is a second
    // path so a shop room's most prominent control lands on its stock.)
    [RelayCommand]
    private void OpenRoomRecord()
    {
        if (HasShop)
            RoomDetailPopup.Show(_services.Dialogs, _key);
        else
            _services.OpenRoomGameData(_key.Map, _key.Room);
    }

    // The record a room-command row opens: the monster it summons, the spell it
    // teaches, the item it drops or takes. An ability grant names no record — no
    // shipped table indexes ability ids — so it falls back to the ROOM's record,
    // where the CMD chain that awards it is actually defined. That keeps every row
    // clickable (RoomDetailLink requires a command, and a null one would grey the
    // row out as if it were disabled).
    private System.Windows.Input.ICommand RoomCommandLineCommand(RoomTooltipBuilder.RoomCommandLine line)
    {
        if (line.Destination is { } dest)
            return new RelayCommand(() => _services.NavigateToRoom(dest));
        if (line.Effect is { } effect)
            return EffectRowCommand(effect);
        return new RelayCommand(OpenRoomRecord);
    }

    private System.Windows.Input.ICommand EffectRowCommand(RoomTooltipBuilder.RoomEffectRow row)
    {
        int id = row.TargetId;
        RoomKey key = _key;
        return row.Kind switch
        {
            TBInfoActionResolver.RoomEffectKind.Summon =>
                new AsyncRelayCommand(() => _services.OpenMonsterRecordAsync(id)),
            TBInfoActionResolver.RoomEffectKind.LearnSpell or
            TBInfoActionResolver.RoomEffectKind.CastSpell =>
                new AsyncRelayCommand(() => _services.OpenSpellRecordAsync(id)),
            TBInfoActionResolver.RoomEffectKind.PlaceRoomItem or
            TBInfoActionResolver.RoomEffectKind.TakeItem =>
                new RelayCommand(() => _services.OpenItemGameData(id)),
            _ => new RelayCommand(() => _services.OpenRoomGameData(key.Map, key.Room)),
        };
    }

    // The label carries the monster's record number — "chest(#69)" — mirroring the
    // room-detail popup so the panel doubles as a quick lookup key. Clicking opens the
    // monster record DIALOG (like the item record), not a Game Data Browser jump.
    private RoomDetailLink MakeMonsterLink(int id, string name, string? note)
        => new($"{name}(#{id})", note, new AsyncRelayCommand(() => _services.OpenMonsterRecordAsync(id)));

    // Has* flags track collection counts, not observable fields, so a re-populate
    // has to poke their bindings by hand. (HasLairRegen is auto-notified via the
    // LairRegen [ObservableProperty].)
    private void RaiseSectionVisibility()
    {
        OnPropertyChanged(nameof(HasPlaced));
        OnPropertyChanged(nameof(HasAssigned));
        OnPropertyChanged(nameof(HasLair));
        OnPropertyChanged(nameof(HasExits));
        OnPropertyChanged(nameof(HasFloorItems));
        OnPropertyChanged(nameof(HasRoomCommands));
        OnPropertyChanged(nameof(HasNpcTransports));
    }
}
