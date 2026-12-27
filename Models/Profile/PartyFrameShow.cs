namespace MudPlay.Models.Profile;

// What the Party & Healing frames show (the window's ☰ menu), saved per character.
// Everything is on by default; each piece can be hidden on its own.
public sealed class PartyFrameShow
{
    public bool RankChips { get; set; } = true;
    public bool ClassAndLevel { get; set; } = true;
    public bool HpNumbers { get; set; } = true;
    public bool ManaBars { get; set; } = true;
    public bool ManaNumbers { get; set; } = true;

    // Off, the HP bar keeps its healthy colour at any HP instead of taking the
    // below-minor / below-major colours under the heal lines.
    public bool HpColourByHealLines { get; set; } = true;

    // Off, a hit just moves the HP bar: no lit strip easing down, no amount shown.
    public bool AnimateHits { get; set; } = true;

    public bool HeldChip { get; set; } = true;
    public bool PoisonChip { get; set; } = true;
    public bool DiseaseChip { get; set; } = true;
    public bool BlindChip { get; set; } = true;
    public bool ConfusedChip { get; set; } = true;
}
