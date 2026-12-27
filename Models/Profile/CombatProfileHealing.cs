using MudPlay.Services;

namespace MudPlay.Models.Profile;

// The healing a combat profile carries: healing yourself, healing the party and the
// frame-click spells. The cures and the @heal request fields stay one per character
// on the live HealingSettings, and WriteInto leaves them, so a switch never moves them.
public sealed class CombatProfileHealing
{
    // The same defaults as HealingSettings, which says what each field is.
    public ThresholdMode HpThresholdMode { get; set; } = ThresholdMode.Percentage;
    [SettingRange(0, 100_000)]
    public int HealRestTrigger { get; set; } = 80;
    [SettingRange(0, 100_000)]
    public int MinorHealCombatTrigger { get; set; } = 70;
    [SettingRange(0, 100_000)]
    public int MajorHealCombatTrigger { get; set; } = 40;
    [SettingRange(0, 100_000)]
    public int EmergencyHealTrigger { get; set; } = 20;
    public ThresholdMode MaThresholdMode { get; set; } = ThresholdMode.Percentage;
    [SettingRange(0, 100_000)]
    public int HealIfAboveMaResting { get; set; } = 50;
    [SettingRange(0, 100_000)]
    public string? MinorHealSpell { get; set; }
    public string? MajorHealSpell { get; set; }
    public string? EmergencyHealSpell { get; set; }
    public string? HpRegenSpell { get; set; }
    public string? MajorHealOverTimeSpell { get; set; }
    public int? MinorHealOverTimeTrigger { get; set; }
    public int? MajorHealOverTimeTrigger { get; set; }
    public int? MinorHealOverTimeCooldownSec { get; set; }
    public int? MajorHealOverTimeCooldownSec { get; set; }

    public string? MinorPartyHealSpell { get; set; }
    public string? MinorPartyHealAoeSpell { get; set; }
    public string? MajorPartyHealSpell { get; set; }
    public string? MajorPartyHealAoeSpell { get; set; }
    public string? PartyHealOverTimeSpell { get; set; }
    public string? MinorPartyHealOverTimeAoeSpell { get; set; }
    public string? MajorPartyHealOverTimeSpell { get; set; }
    public string? MajorPartyHealOverTimeAoeSpell { get; set; }
    public int? MinorPartyHealOverTimeMemberPercent { get; set; }
    public int? MinorPartyHealOverTimeAoeMemberPercent { get; set; }
    public int? MajorPartyHealOverTimeMemberPercent { get; set; }
    public int? MajorPartyHealOverTimeAoeMemberPercent { get; set; }
    public int? MinorPartyHealOverTimeCooldownSec { get; set; }
    public int? MinorPartyHealOverTimeAoeCooldownSec { get; set; }
    public int? MajorPartyHealOverTimeCooldownSec { get; set; }
    public int? MajorPartyHealOverTimeAoeCooldownSec { get; set; }
    [SettingRange(0, 100)]
    public int MinorHealMemberThresholdPercent { get; set; } = 70;
    [SettingRange(0, 100)]
    public int MajorHealMemberThresholdPercent { get; set; } = 40;
    [SettingRange(2, 6)]
    public int AoeMinMembers { get; set; } = 2;

    public string? LeftClickSpell { get; set; }
    public string? RightClickSpell { get; set; }

    public void CaptureFrom(HealingSettings src)
    {
        ArgumentNullException.ThrowIfNull(src);
        CopySelf(src, this);
        CopyParty(src, this);
        LeftClickSpell = src.LeftClickSpell;
        RightClickSpell = src.RightClickSpell;
    }

    // Overlay onto the live section, leaving the cures and the @heal request fields.
    public void WriteInto(HealingSettings dst)
    {
        ArgumentNullException.ThrowIfNull(dst);
        dst.HpThresholdMode = HpThresholdMode;
        dst.HealRestTrigger = HealRestTrigger;
        dst.MinorHealCombatTrigger = MinorHealCombatTrigger;
        dst.MajorHealCombatTrigger = MajorHealCombatTrigger;
        dst.EmergencyHealTrigger = EmergencyHealTrigger;
        dst.MaThresholdMode = MaThresholdMode;
        dst.HealIfAboveMaResting = HealIfAboveMaResting;
        dst.MinorHealSpell = MinorHealSpell;
        dst.MajorHealSpell = MajorHealSpell;
        dst.EmergencyHealSpell = EmergencyHealSpell;
        dst.HpRegenSpell = HpRegenSpell;
        dst.MajorHealOverTimeSpell = MajorHealOverTimeSpell;
        dst.MinorHealOverTimeTrigger = MinorHealOverTimeTrigger;
        dst.MajorHealOverTimeTrigger = MajorHealOverTimeTrigger;
        dst.MinorHealOverTimeCooldownSec = MinorHealOverTimeCooldownSec;
        dst.MajorHealOverTimeCooldownSec = MajorHealOverTimeCooldownSec;
        dst.MinorPartyHealSpell = MinorPartyHealSpell;
        dst.MinorPartyHealAoeSpell = MinorPartyHealAoeSpell;
        dst.MajorPartyHealSpell = MajorPartyHealSpell;
        dst.MajorPartyHealAoeSpell = MajorPartyHealAoeSpell;
        dst.PartyHealOverTimeSpell = PartyHealOverTimeSpell;
        dst.MinorPartyHealOverTimeAoeSpell = MinorPartyHealOverTimeAoeSpell;
        dst.MajorPartyHealOverTimeSpell = MajorPartyHealOverTimeSpell;
        dst.MajorPartyHealOverTimeAoeSpell = MajorPartyHealOverTimeAoeSpell;
        dst.MinorPartyHealOverTimeMemberPercent = MinorPartyHealOverTimeMemberPercent;
        dst.MinorPartyHealOverTimeAoeMemberPercent = MinorPartyHealOverTimeAoeMemberPercent;
        dst.MajorPartyHealOverTimeMemberPercent = MajorPartyHealOverTimeMemberPercent;
        dst.MajorPartyHealOverTimeAoeMemberPercent = MajorPartyHealOverTimeAoeMemberPercent;
        dst.MinorPartyHealOverTimeCooldownSec = MinorPartyHealOverTimeCooldownSec;
        dst.MinorPartyHealOverTimeAoeCooldownSec = MinorPartyHealOverTimeAoeCooldownSec;
        dst.MajorPartyHealOverTimeCooldownSec = MajorPartyHealOverTimeCooldownSec;
        dst.MajorPartyHealOverTimeAoeCooldownSec = MajorPartyHealOverTimeAoeCooldownSec;
        dst.MinorHealMemberThresholdPercent = MinorHealMemberThresholdPercent;
        dst.MajorHealMemberThresholdPercent = MajorHealMemberThresholdPercent;
        dst.AoeMinMembers = AoeMinMembers;
        dst.LeftClickSpell = LeftClickSpell;
        dst.RightClickSpell = RightClickSpell;
    }

    // The healing-yourself fields, one profile to another (a shared group's sync).
    public void CopySelfFrom(CombatProfileHealing from)
    {
        ArgumentNullException.ThrowIfNull(from);
        HpThresholdMode = from.HpThresholdMode;
        HealRestTrigger = from.HealRestTrigger;
        MinorHealCombatTrigger = from.MinorHealCombatTrigger;
        MajorHealCombatTrigger = from.MajorHealCombatTrigger;
        EmergencyHealTrigger = from.EmergencyHealTrigger;
        MaThresholdMode = from.MaThresholdMode;
        HealIfAboveMaResting = from.HealIfAboveMaResting;
        MinorHealSpell = from.MinorHealSpell;
        MajorHealSpell = from.MajorHealSpell;
        EmergencyHealSpell = from.EmergencyHealSpell;
        HpRegenSpell = from.HpRegenSpell;
        MajorHealOverTimeSpell = from.MajorHealOverTimeSpell;
        MinorHealOverTimeTrigger = from.MinorHealOverTimeTrigger;
        MajorHealOverTimeTrigger = from.MajorHealOverTimeTrigger;
        MinorHealOverTimeCooldownSec = from.MinorHealOverTimeCooldownSec;
        MajorHealOverTimeCooldownSec = from.MajorHealOverTimeCooldownSec;
    }

    public void CopyPartyFrom(CombatProfileHealing from)
    {
        ArgumentNullException.ThrowIfNull(from);
        MinorPartyHealSpell = from.MinorPartyHealSpell;
        MinorPartyHealAoeSpell = from.MinorPartyHealAoeSpell;
        MajorPartyHealSpell = from.MajorPartyHealSpell;
        MajorPartyHealAoeSpell = from.MajorPartyHealAoeSpell;
        PartyHealOverTimeSpell = from.PartyHealOverTimeSpell;
        MinorPartyHealOverTimeAoeSpell = from.MinorPartyHealOverTimeAoeSpell;
        MajorPartyHealOverTimeSpell = from.MajorPartyHealOverTimeSpell;
        MajorPartyHealOverTimeAoeSpell = from.MajorPartyHealOverTimeAoeSpell;
        MinorPartyHealOverTimeMemberPercent = from.MinorPartyHealOverTimeMemberPercent;
        MinorPartyHealOverTimeAoeMemberPercent = from.MinorPartyHealOverTimeAoeMemberPercent;
        MajorPartyHealOverTimeMemberPercent = from.MajorPartyHealOverTimeMemberPercent;
        MajorPartyHealOverTimeAoeMemberPercent = from.MajorPartyHealOverTimeAoeMemberPercent;
        MinorPartyHealOverTimeCooldownSec = from.MinorPartyHealOverTimeCooldownSec;
        MinorPartyHealOverTimeAoeCooldownSec = from.MinorPartyHealOverTimeAoeCooldownSec;
        MajorPartyHealOverTimeCooldownSec = from.MajorPartyHealOverTimeCooldownSec;
        MajorPartyHealOverTimeAoeCooldownSec = from.MajorPartyHealOverTimeAoeCooldownSec;
        MinorHealMemberThresholdPercent = from.MinorHealMemberThresholdPercent;
        MajorHealMemberThresholdPercent = from.MajorHealMemberThresholdPercent;
        AoeMinMembers = from.AoeMinMembers;
    }

    public void CopyClickFrom(CombatProfileHealing from)
    {
        ArgumentNullException.ThrowIfNull(from);
        LeftClickSpell = from.LeftClickSpell;
        RightClickSpell = from.RightClickSpell;
    }

    private static void CopySelf(HealingSettings src, CombatProfileHealing dst)
    {
        dst.HpThresholdMode = src.HpThresholdMode;
        dst.HealRestTrigger = src.HealRestTrigger;
        dst.MinorHealCombatTrigger = src.MinorHealCombatTrigger;
        dst.MajorHealCombatTrigger = src.MajorHealCombatTrigger;
        dst.EmergencyHealTrigger = src.EmergencyHealTrigger;
        dst.MaThresholdMode = src.MaThresholdMode;
        dst.HealIfAboveMaResting = src.HealIfAboveMaResting;
        dst.MinorHealSpell = src.MinorHealSpell;
        dst.MajorHealSpell = src.MajorHealSpell;
        dst.EmergencyHealSpell = src.EmergencyHealSpell;
        dst.HpRegenSpell = src.HpRegenSpell;
        dst.MajorHealOverTimeSpell = src.MajorHealOverTimeSpell;
        dst.MinorHealOverTimeTrigger = src.MinorHealOverTimeTrigger;
        dst.MajorHealOverTimeTrigger = src.MajorHealOverTimeTrigger;
        dst.MinorHealOverTimeCooldownSec = src.MinorHealOverTimeCooldownSec;
        dst.MajorHealOverTimeCooldownSec = src.MajorHealOverTimeCooldownSec;
    }

    private static void CopyParty(HealingSettings src, CombatProfileHealing dst)
    {
        dst.MinorPartyHealSpell = src.MinorPartyHealSpell;
        dst.MinorPartyHealAoeSpell = src.MinorPartyHealAoeSpell;
        dst.MajorPartyHealSpell = src.MajorPartyHealSpell;
        dst.MajorPartyHealAoeSpell = src.MajorPartyHealAoeSpell;
        dst.PartyHealOverTimeSpell = src.PartyHealOverTimeSpell;
        dst.MinorPartyHealOverTimeAoeSpell = src.MinorPartyHealOverTimeAoeSpell;
        dst.MajorPartyHealOverTimeSpell = src.MajorPartyHealOverTimeSpell;
        dst.MajorPartyHealOverTimeAoeSpell = src.MajorPartyHealOverTimeAoeSpell;
        dst.MinorPartyHealOverTimeMemberPercent = src.MinorPartyHealOverTimeMemberPercent;
        dst.MinorPartyHealOverTimeAoeMemberPercent = src.MinorPartyHealOverTimeAoeMemberPercent;
        dst.MajorPartyHealOverTimeMemberPercent = src.MajorPartyHealOverTimeMemberPercent;
        dst.MajorPartyHealOverTimeAoeMemberPercent = src.MajorPartyHealOverTimeAoeMemberPercent;
        dst.MinorPartyHealOverTimeCooldownSec = src.MinorPartyHealOverTimeCooldownSec;
        dst.MinorPartyHealOverTimeAoeCooldownSec = src.MinorPartyHealOverTimeAoeCooldownSec;
        dst.MajorPartyHealOverTimeCooldownSec = src.MajorPartyHealOverTimeCooldownSec;
        dst.MajorPartyHealOverTimeAoeCooldownSec = src.MajorPartyHealOverTimeAoeCooldownSec;
        dst.MinorHealMemberThresholdPercent = src.MinorHealMemberThresholdPercent;
        dst.MajorHealMemberThresholdPercent = src.MajorHealMemberThresholdPercent;
        dst.AoeMinMembers = src.AoeMinMembers;
    }

    public CombatProfileHealing Clone() => (CombatProfileHealing)MemberwiseClone();
}
