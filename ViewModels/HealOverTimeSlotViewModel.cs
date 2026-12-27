using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Spells;

namespace MudPlay.ViewModels;

// One heal over time row on the Party & Healing window's Healing tab: the spell box,
// its own "below" line and its recast cooldown. Until the line is set it shows and
// follows the band's direct heal line; until the cooldown is set it is the spell's
// duration, shown greyed in the box.
public sealed partial class HealOverTimeSlotViewModel : ObservableObject
{
    private readonly Func<int> _bandLine;
    private readonly Func<int, string> _converted;
    private readonly Func<string, int?> _durationSec;
    private readonly Action<int?> _commitLine;
    private readonly Action<int?> _commitCooldown;
    private int? _line;
    private bool _loading;

    public HealOverTimeSlotViewModel(HealSpellSlotViewModel spell, Func<int> bandLine, Func<int, string> converted,
        Func<string, int?> durationSec, Action<int?> commitLine, Action<int?> commitCooldown)
    {
        Spell = spell ?? throw new ArgumentNullException(nameof(spell));
        _bandLine = bandLine;
        _converted = converted;
        _durationSec = durationSec;
        _commitLine = commitLine;
        _commitCooldown = commitCooldown;
        Spell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HealSpellSlotViewModel.Spell)) OnPropertyChanged(nameof(CooldownHint));
        };
    }

    public HealSpellSlotViewModel Spell { get; }

    public int Line
    {
        get => _line ?? _bandLine();
        set
        {
            if (_line is null && value == _bandLine()) return;
            if (_line == value) return;
            _line = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LineConverted));
            if (!_loading) _commitLine(value);
        }
    }

    public string LineConverted => _converted(Line);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CooldownInvalid))]
    private string? _cooldownText;

    public bool CooldownInvalid => !TryParseCooldown(CooldownText, out _);

    // The greyed text an empty cooldown box shows: the spell's duration.
    public string CooldownHint =>
        Spell.Spell is { Length: > 0 } code && _durationSec(code.Trim()) is { } sec
            ? CastingDirector.FormatCooldown(sec)
            : "duration";

    public void Load(string? spell, int? line, int? cooldownSec)
    {
        _loading = true;
        Spell.Load(spell);
        _line = line;
        CooldownText = cooldownSec is { } sec ? CastingDirector.FormatCooldown(sec) : null;
        _loading = false;
        RefreshLine();
    }

    // The band's line or the HP unit changed: a line that follows it shows the new one.
    public void RefreshLine()
    {
        OnPropertyChanged(nameof(Line));
        OnPropertyChanged(nameof(LineConverted));
    }

    // A line switched to % is clamped to 100, as the direct lines are.
    public void ClampToPercent()
    {
        if (_line > 100) Line = 100;
    }

    partial void OnCooldownTextChanged(string? value)
    {
        if (_loading || !TryParseCooldown(value, out int? seconds)) return;
        _commitCooldown(seconds);
    }

    // "m:ss" or plain seconds; blank is the spell's duration.
    public static bool TryParseCooldown(string? text, out int? seconds)
    {
        seconds = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        string t = text.Trim();
        int colon = t.IndexOf(':');
        if (colon < 0)
        {
            if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int plain)) return false;
            seconds = plain;
            return true;
        }
        if (!int.TryParse(t[..colon], NumberStyles.None, CultureInfo.InvariantCulture, out int minutes)
            || !int.TryParse(t[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out int secs)
            || secs > 59 || minutes > 99_999)
            return false;
        seconds = minutes * 60 + secs;
        return true;
    }
}
