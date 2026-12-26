using MudPlay.Services;

namespace MudPlay.Models.Profile;

// LEGACY: the Party-tab subset combat profiles carried, party healing and the two
// party bless switches. Party healing moved to CombatSpellProfile.Healing (the Party
// & Healing window) and each buff slot carries its own bless switches, so only the
// one-time back-fills read this.
public sealed class CombatProfileParty
{
    public string? MinorPartyHealSpell { get; set; }
    public string? MinorPartyHealAoeSpell { get; set; }
    public string? MajorPartyHealSpell { get; set; }
    public string? MajorPartyHealAoeSpell { get; set; }
    public string? PartyHealOverTimeSpell { get; set; }
    [SettingRange(0, 100)]
    public int MinorHealMemberThresholdPercent { get; set; } = 70;
    [SettingRange(0, 100)]
    public int MajorHealMemberThresholdPercent { get; set; } = 40;
    [SettingRange(2, 6)]
    public int AoeMinMembers { get; set; } = 2;

    public bool BlessWhileResting { get; set; }
    public bool BlessDuringCombat { get; set; }

    public void CaptureFrom(PartySettings src)
    {
        ArgumentNullException.ThrowIfNull(src);
        MinorPartyHealSpell = src.MinorPartyHealSpell;
        MinorPartyHealAoeSpell = src.MinorPartyHealAoeSpell;
        MajorPartyHealSpell = src.MajorPartyHealSpell;
        MajorPartyHealAoeSpell = src.MajorPartyHealAoeSpell;
        PartyHealOverTimeSpell = src.PartyHealOverTimeSpell;
        MinorHealMemberThresholdPercent = src.MinorHealMemberThresholdPercent;
        MajorHealMemberThresholdPercent = src.MajorHealMemberThresholdPercent;
        AoeMinMembers = src.AoeMinMembers;
        BlessWhileResting = src.BlessWhileResting;
        BlessDuringCombat = src.BlessDuringCombat;
    }

    public CombatProfileParty Clone() => (CombatProfileParty)MemberwiseClone();
}
