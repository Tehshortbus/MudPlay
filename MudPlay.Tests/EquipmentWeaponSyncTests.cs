using System.Linq;
using MudPlay.Game.Inventory;
using MudPlay.Models.Profile;
using Xunit;

namespace MudPlay.Tests;

// Pins EquipmentWeaponSync — the read-time overlay that derives
// CombatSettings' six weapon fields from the Equipment Manager gear sets:
// normal + alternate from the Default set, backstab from the Backstab set when
// enabled, otherwise the Default set.
public sealed class EquipmentWeaponSyncTests
{
    private static EquipmentSet SetOf(
        EquipTriggerType trigger, bool enabled, params (EquipmentSlot Slot, string Item)[] slots)
        => new()
        {
            Trigger = trigger,
            Enabled = enabled,
            Slots = slots.Select(s => new EquipmentSlotEntry(s.Slot, s.Item)).ToList(),
        };

    [Fact]
    public void ApplyWeapons_NormalAndAlternateComeFromDefaultSet()
    {
        EquipmentSettings equip = new()
        {
            Sets =
            {
                SetOf(EquipTriggerType.Default, enabled: true,
                    (EquipmentSlot.Weapon, "long sword"),
                    (EquipmentSlot.OffHand, "buckler"),
                    (EquipmentSlot.AlternateWeapon, "war hammer"),
                    (EquipmentSlot.AlternateOffHand, "tower shield")),
            },
        };
        CombatSettings combat = new();

        EquipmentWeaponSync.ApplyWeapons(combat, equip);

        Assert.Equal("long sword", combat.NormalWeapon);
        Assert.Equal("buckler", combat.NormalOffHand);
        Assert.Equal("war hammer", combat.AlternateWeapon);
        Assert.Equal("tower shield", combat.AlternateOffHand);
    }

    [Fact]
    public void ApplyWeapons_BackstabFromBackstabSet_WhenEnabled()
    {
        EquipmentSettings equip = new()
        {
            Sets =
            {
                SetOf(EquipTriggerType.Default, enabled: true,
                    (EquipmentSlot.Weapon, "long sword"), (EquipmentSlot.OffHand, "buckler")),
                SetOf(EquipTriggerType.Backstab, enabled: true,
                    (EquipmentSlot.Weapon, "dagger"), (EquipmentSlot.OffHand, "main gauche")),
            },
        };
        CombatSettings combat = new();

        EquipmentWeaponSync.ApplyWeapons(combat, equip);

        Assert.Equal("dagger", combat.BackstabWeapon);
        Assert.Equal("main gauche", combat.BackstabOffHand);
        // Normal still comes from the Default set.
        Assert.Equal("long sword", combat.NormalWeapon);
    }

    [Fact]
    public void ApplyWeapons_BackstabFallsBackToDefault_WhenBackstabDisabled()
    {
        EquipmentSettings equip = new()
        {
            Sets =
            {
                SetOf(EquipTriggerType.Default, enabled: true,
                    (EquipmentSlot.Weapon, "long sword"), (EquipmentSlot.OffHand, "buckler")),
                SetOf(EquipTriggerType.Backstab, enabled: false,
                    (EquipmentSlot.Weapon, "dagger"), (EquipmentSlot.OffHand, "main gauche")),
            },
        };
        CombatSettings combat = new();

        EquipmentWeaponSync.ApplyWeapons(combat, equip);

        // Backstab set disabled → use the Default set's weapon for BS.
        Assert.Equal("long sword", combat.BackstabWeapon);
        Assert.Equal("buckler", combat.BackstabOffHand);
    }

    [Fact]
    public void ApplyWeapons_BackstabFallsBackToDefault_WhenBackstabSetAbsent()
    {
        EquipmentSettings equip = new()
        {
            Sets =
            {
                SetOf(EquipTriggerType.Default, enabled: true,
                    (EquipmentSlot.Weapon, "long sword")),
            },
        };
        CombatSettings combat = new();

        EquipmentWeaponSync.ApplyWeapons(combat, equip);

        Assert.Equal("long sword", combat.BackstabWeapon);
        Assert.Null(combat.BackstabOffHand); // Default has no off-hand
    }

    [Fact]
    public void ApplyWeapons_OverwritesPreviousValues_ClearingUnsetSlots()
    {
        // An empty Default set must clear stale combat weapon refs so removing a
        // gear item clears the combat reference too.
        EquipmentSettings equip = new() { Sets = { SetOf(EquipTriggerType.Default, enabled: true) } };
        CombatSettings combat = new()
        {
            NormalWeapon = "stale", NormalOffHand = "stale",
            AlternateWeapon = "stale", AlternateOffHand = "stale",
            BackstabWeapon = "stale", BackstabOffHand = "stale",
        };

        EquipmentWeaponSync.ApplyWeapons(combat, equip);

        Assert.Null(combat.NormalWeapon);
        Assert.Null(combat.NormalOffHand);
        Assert.Null(combat.AlternateWeapon);
        Assert.Null(combat.AlternateOffHand);
        Assert.Null(combat.BackstabWeapon);
        Assert.Null(combat.BackstabOffHand);
    }

    [Fact]
    public void ApplyWeapons_EmptyEquipment_AllNull()
    {
        CombatSettings combat = new()
        {
            NormalWeapon = "stale", AlternateWeapon = "stale", BackstabWeapon = "stale",
            NormalOffHand = "stale", AlternateOffHand = "stale", BackstabOffHand = "stale",
        };

        EquipmentWeaponSync.ApplyWeapons(combat, new EquipmentSettings());

        Assert.Null(combat.NormalWeapon);
        Assert.Null(combat.AlternateWeapon);
        Assert.Null(combat.BackstabWeapon);
        Assert.Null(combat.NormalOffHand);
        Assert.Null(combat.AlternateOffHand);
        Assert.Null(combat.BackstabOffHand);
    }

    // Settings → Combat's weapon boxes lock while any set besides Default is enabled,
    // so the fighting weapon is set beside the Backstab set's in the Equipment
    // Manager (report paradigm-20261203-211224: a backstab weapon set there and no
    // fighting weapon anywhere left the spear in hand after every stab). Only Default,
    // or no sets, leaves them free; a set filled in but disabled doesn't count.
    [Theory]
    [InlineData(EquipTriggerType.Backstab)]
    [InlineData(EquipTriggerType.PreRestHp)]
    [InlineData(EquipTriggerType.WhileMoving)]
    [InlineData(EquipTriggerType.Bossing)]
    public void OtherSetsEnabled_OnlyWhenASetBesidesDefaultIsEnabled(EquipTriggerType other)
    {
        Assert.False(EquipmentWeaponSync.OtherSetsEnabled(null));
        Assert.False(EquipmentWeaponSync.OtherSetsEnabled(new EquipmentSettings()));

        EquipmentSettings equip = new()
        {
            Sets =
            {
                SetOf(EquipTriggerType.Default, enabled: true, (EquipmentSlot.Weapon, "blades of balance")),
                SetOf(other, enabled: false, (EquipmentSlot.Weapon, "witchwood spear")),
            },
        };
        Assert.False(EquipmentWeaponSync.OtherSetsEnabled(equip));

        equip.Sets[1].Enabled = true;
        Assert.True(EquipmentWeaponSync.OtherSetsEnabled(equip));
    }
}
