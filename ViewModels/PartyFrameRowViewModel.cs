using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game;
using MudPlay.Models.Profile;

namespace MudPlay.ViewModels;

// One frame in the Party & Healing window. It mirrors its PartyMember rather than
// binding to it, because PartyManager is the members' only writer and Simulate
// replays made-up hits on the frames: while simulating, the vitals here are the
// simulation's and the member's own changes wait until it ends. A stand-in row
// (Member null) exists only while simulating solo.
public sealed partial class PartyFrameRowViewModel : ObservableObject, IDisposable
{
    public PartyMember? Member { get; }
    public bool IsStandIn => Member is null;

    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _subtitle = string.Empty;
    [ObservableProperty] private int _hpPercent;
    [ObservableProperty] private int _mpPercent;
    [ObservableProperty] private int _baselineHp;
    [ObservableProperty] private int _baselineMp;
    [ObservableProperty] private bool _isKai;
    [ObservableProperty] private string _hpText = string.Empty;
    [ObservableProperty] private string _mpText = string.Empty;
    [ObservableProperty] private bool _isSelf;
    [ObservableProperty] private bool _isLeader;
    [ObservableProperty] private PartyRank _rank = PartyRank.Mid;
    [ObservableProperty] private string _trainInfo = string.Empty;

    [ObservableProperty] private bool _resting;
    [ObservableProperty] private bool _meditating;
    [ObservableProperty] private bool _blinded;
    [ObservableProperty] private bool _poisoned;
    [ObservableProperty] private bool _diseased;
    [ObservableProperty] private bool _confused;
    [ObservableProperty] private bool _held;
    [ObservableProperty] private bool _isWaiting;
    [ObservableProperty] private bool _isInvited;

    // The marker lines and colour bands drawn on the HP bar, as HP %; -1 is none.
    [ObservableProperty] private double _waitLine = -1;
    [ObservableProperty] private double _minorLine = -1;
    [ObservableProperty] private double _majorLine = -1;
    [ObservableProperty] private double _emergencyLine = -1;
    [ObservableProperty] private double _minorBand = -1;
    [ObservableProperty] private double _majorBand = -1;

    // The cure each ailment chip queues when clicked (null: the chip only shows), and
    // its hover text.
    [ObservableProperty] private string? _heldCure;
    [ObservableProperty] private string? _poisonCure;
    [ObservableProperty] private string? _diseaseCure;
    [ObservableProperty] private string? _blindCure;
    [ObservableProperty] private string _heldTip = string.Empty;
    [ObservableProperty] private string _poisonTip = string.Empty;
    [ObservableProperty] private string _diseaseTip = string.Empty;
    [ObservableProperty] private string _blindTip = string.Empty;

    [ObservableProperty] private string _clickTip = string.Empty;
    // What a click queued on this member, while it waits ("mhea queued").
    [ObservableProperty] private string? _pendingText;

    // A pool once seen keeps its bar: a member whose size isn't known yet shows mana
    // only as a percent, and the frame mustn't lose its bar (and jump) at 0%.
    public bool HasMana => _manaSeen;
    public bool HasTrainInfo => TrainInfo.Length > 0;
    public bool HasPending => PendingText is not null;

    private bool _simulated;
    private bool _manaSeen;

    public PartyFrameRowViewModel(PartyMember member)
    {
        Member = member ?? throw new ArgumentNullException(nameof(member));
        Member.PropertyChanged += OnMemberChanged;
        SyncFromMember();
    }

    // A made-up member for a solo simulation.
    public PartyFrameRowViewModel(string name, string subtitle, int baselineHp, int baselineMp, bool isKai, PartyRank rank)
    {
        _simulated = true;
        Name = name;
        Subtitle = subtitle;
        BaselineHp = baselineHp;
        BaselineMp = baselineMp;
        IsKai = isKai;
        Rank = rank;
        HpPercent = 100;
        MpPercent = 100;
        RefreshNumbers();
    }

    public void Dispose()
    {
        if (Member is not null) Member.PropertyChanged -= OnMemberChanged;
    }

    // Simulate starts (the vitals become the simulation's) or ends (back to the member's).
    public void SetSimulated(bool simulated)
    {
        _simulated = simulated;
        if (!simulated) SyncFromMember();
    }

    // A simulated change of HP / mana, in percent of the pools.
    public void SimulateVitals(int hpPercent, int mpPercent)
    {
        HpPercent = hpPercent;
        MpPercent = Math.Clamp(mpPercent, 0, 100);
        RefreshNumbers();
    }

    public void SimulateAilments(bool held, bool poisoned, bool diseased, bool blinded, bool confused)
    {
        Held = held;
        Poisoned = poisoned;
        Diseased = diseased;
        Blinded = blinded;
        Confused = confused;
    }

    private void OnMemberChanged(object? sender, PropertyChangedEventArgs e) => SyncFromMember();

    private void SyncFromMember()
    {
        if (Member is not { } m) return;
        Name = m.Name;
        Subtitle = m.ClassDisplay;
        IsSelf = m.IsSelf;
        IsLeader = m.IsLeader;
        Rank = m.Rank;
        TrainInfo = m.TrainInfo;
        Resting = m.Resting;
        Meditating = m.Meditating;
        IsWaiting = m.IsWaiting;
        IsInvited = m.IsInvited;
        if (_simulated) return;
        HpPercent = m.HpPercent;
        MpPercent = m.MpPercent;
        BaselineHp = m.BaselineHp;
        BaselineMp = m.BaselineMp;
        IsKai = m.IsKai;
        Held = m.Held;
        Poisoned = m.Poisoned;
        Diseased = m.Diseased;
        Blinded = m.Blinded;
        Confused = m.Confused;
        RefreshNumbers();
    }

    // "779/817   95%" on the HP bar and the same for mana; just the % until the pool's
    // size is known. The mana bar names no pool: a mystic's bar is coloured as kai.
    private void RefreshNumbers()
    {
        HpText = BaselineHp > 0 ? $"{BaselineHp * HpPercent / 100}/{BaselineHp}   {HpPercent}%" : $"{HpPercent}%";
        MpText = BaselineMp > 0 ? $"{BaselineMp * MpPercent / 100}/{BaselineMp}   {MpPercent}%" : $"{MpPercent}%";
    }

    partial void OnBaselineMpChanged(int value) => NoteMana(value);
    partial void OnMpPercentChanged(int value) => NoteMana(value);

    private void NoteMana(int value)
    {
        if (value <= 0 || _manaSeen) return;
        _manaSeen = true;
        OnPropertyChanged(nameof(HasMana));
    }
    partial void OnTrainInfoChanged(string value) => OnPropertyChanged(nameof(HasTrainInfo));
    partial void OnPendingTextChanged(string? value) => OnPropertyChanged(nameof(HasPending));
}
