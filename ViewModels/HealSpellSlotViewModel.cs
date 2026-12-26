using CommunityToolkit.Mvvm.ComponentModel;
using MudPlay.Game.Spells;
using MudPlay.ViewModels.Settings;

namespace MudPlay.ViewModels;

// One spell box on the Party & Healing window's Healing tab. A box outlines red for a
// spell the character hasn't learned, and, when its spell is cast on ourselves, for
// one only another player can take.
public sealed partial class HealSpellSlotViewModel : ObservableObject
{
    private readonly SpellbookState? _spellbook;
    private readonly bool _castsOnSelf;
    private readonly Action<string?> _commit;
    private bool _loading;

    public string Label { get; }
    public string Tip { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Unlearned), nameof(OthersOnly), nameof(IsSet))]
    private string? _spell;

    public HealSpellSlotViewModel(string label, string tip, SpellbookState? spellbook, bool castsOnSelf, Action<string?> commit)
    {
        Label = label;
        Tip = tip;
        _spellbook = spellbook;
        _castsOnSelf = castsOnSelf;
        _commit = commit ?? throw new ArgumentNullException(nameof(commit));
    }

    public IReadOnlyList<SpellPick> SpellSuggestions => _spellbook?.AvailablePicks ?? Array.Empty<SpellPick>();
    public Avalonia.Controls.AutoCompleteFilterPredicate<object?> SpellSuggestionFilter => SettingsSectionViewModel.SpellFilter;

    public bool IsSet => !string.IsNullOrWhiteSpace(Spell);

    public bool Unlearned => _spellbook is not null && SettingsSectionViewModel.IsSpellUnlearned(_spellbook.AvailablePicks, Spell);

    public bool OthersOnly =>
        _castsOnSelf && _spellbook is not null && !string.IsNullOrWhiteSpace(Spell)
        && _spellbook.FindByCastCode(Spell.Trim()) is { } spell && BuffClassifier.IsOthersOnlyBuff(spell.Targets);

    // Show a stored value without counting it as an edit.
    public void Load(string? spell)
    {
        _loading = true;
        Spell = spell;
        _loading = false;
    }

    // The spell list changed: re-check the red outlines.
    public void RefreshFlags()
    {
        OnPropertyChanged(nameof(SpellSuggestions));
        OnPropertyChanged(nameof(Unlearned));
        OnPropertyChanged(nameof(OthersOnly));
    }

    partial void OnSpellChanged(string? value)
    {
        if (!_loading) _commit(string.IsNullOrWhiteSpace(value) ? null : value.Trim());
    }
}
