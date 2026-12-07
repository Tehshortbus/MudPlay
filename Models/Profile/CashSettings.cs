using MudPlay.Services;

namespace MudPlay.Models.Profile;

// Per-character "Cash" settings — drives Game.Cash.CashManager's per-currency
// pickup / discard behaviour and auto-deposit trigger. Stored as the "Cash"
// entry in CharacterProfile.Settings.
public sealed class CashSettings
{
    // Per-currency pickup behavior.
    public CashPolicy CopperPolicy { get; set; } = CashPolicy.Ignore;
    public CashPolicy SilverPolicy { get; set; } = CashPolicy.Collect;
    public CashPolicy GoldPolicy { get; set; } = CashPolicy.Collect;
    public CashPolicy PlatinumPolicy { get; set; } = CashPolicy.Collect;
    public CashPolicy RunicPolicy { get; set; } = CashPolicy.Collect;

    // Auto-deposit trigger — fire when total held wealth (copper value) exceeds
    // this value. 0 disables the trigger. CashManager raises AutoDepositRequested;
    // AutoDepositManager runs the bank / stash trip.
    [SettingRange(0, 100_000_000)]
    public long AutoDepositIfWealthExceeds { get; set; }

    // Auto-deposit trigger — fire when the total number of physical coins held
    // (summed across every denomination, regardless of each coin's value)
    // exceeds this count. 0 disables the trigger. Independent of
    // AutoDepositIfWealthExceeds: either gate firing triggers the deposit
    // (OR logic), and the single-fire guard re-arms only once BOTH gates fall
    // back below their thresholds.
    [SettingRange(0, 100_000_000)]
    public long AutoDepositIfCoinsExceed { get; set; }

    // The bank or stash room an auto-deposit trip walks to. A bank is a Shops
    // row with ShopType == 7; a key naming neither is ignored.
    public string BankRoomKey { get; set; } = string.Empty;

    // ----- Minimum cash to keep on hand (BANKING) --------------------
    // The floor the character keeps after an auto-deposit, as an amount of a
    // chosen denomination: KeepOnHandWealth counts, KeepOnHandDenomination names
    // the coin, so "1 runic" keeps 1,000,000 copper on hand. The engine converts
    // to copper (amount × the denomination's copper unit) and deposits the excess
    // as `dep <copper>`. Applies to BANKING only — stashing is gated by
    // StashCoinCutoff instead. Default 0 = deposit everything. (Legacy note:
    // KeepOnHandWealth used to be a raw copper value; with the default Copper
    // denomination it still reads back as the same copper amount, so old
    // profiles migrate cleanly.)
    [SettingRange(0, 100_000_000)]
    public long KeepOnHandWealth { get; set; }
    public CoinDenomination KeepOnHandDenomination { get; set; } = CoinDenomination.Copper;

    // ----- Stash coin up to (STASHING) -------------------------------
    // A stash offloads only coin denominations at or below StashCoinCutoff and
    // keeps the higher coins in hand (e.g. Gold hides copper / silver / gold and
    // keeps platinum / runic). Everything (the default) stashes every denomination.
    // Applies to STASHING only — banking uses the keep-on-hand floor above.
    public StashCoinCutoff StashCoinCutoff { get; set; } = StashCoinCutoff.Everything;

    // Stash while being dragged through a marked stash room as a party follower
    // (in a party, not leading). A follower's own loop / auto-lair is held by the
    // leader-drag gate, so the normal "passing through during automation" trigger
    // never fires for them; this opts a follower's pass-through back in. Default
    // off. Banking (which needs its own walk to the bank) is unaffected.
    public bool StashAsFollower { get; set; }

    // A stash → bank transfer run as a party leader has the members carry too: each
    // is telepathed `@get-stash` at the stash (search, and take coin up to its own
    // weight limits) and `@deposit-all` at the bank. Default off; the members'
    // clients must let the leader run commands on them.
    public bool StashTransferPartyShare { get; set; }

    // Leading a party to a toll or a paid ride (an NPC's transport, a sailing) that
    // a member can't pay: on, the member is handed what they lack out of what the
    // leader holds beyond its own crossing and the keep-on-hand floor above
    // (Game.Map.PartyTollGate); off, no coin is handed over and the crossing is
    // closed to the party for the trip. Off until ticked (user, 2026-10-10:
    // "default off").
    public bool FundPartyTolls { get; set; }

    // Turn Auto-Combat off during a detour — an auto-sell detour, or an auto-deposit
    // trip to the bank or stash — once it has left the loop's rooms, and back on when
    // it's back or over (Game.Cash.DetourCombatHold). Default off.
    public bool NoCombatOnSellDetour { get; set; }
    public bool NoCombatOnDepositTrip { get; set; }

    // A bank run that comes due while Auto-sell items are carried sells them first
    // at a shop this many steps or fewer from the bank (SellDetourManager's
    // SellAheadOfBankRun). 0 never adds the stop.
    [SettingRange(0, 500)]
    public int SellOnBankRunWithinSteps { get; set; } = 25;

    // ----- Coin encumbrance gate + cascade ---------------------------
    // The "Cash + Items" tab exposes these; CashManager.CollectCoins gates coin
    // pickups against the bracket boundary they name.

    // Skip a coin pickup that would push the character into the Light
    // encumbrance bracket.
    public bool SkipCollectIfMakesLight { get; set; }

    // Skip a coin pickup that would push past Light → Medium.
    public bool SkipCollectIfMakesMedium { get; set; }

    // Skip a coin pickup that would push past Medium → Heavy.
    public bool SkipCollectIfMakesHeavy { get; set; }

    // Skip a coin pickup that would carry the character past 90% of max — lets
    // them load up (Heavy included) while keeping headroom, so a carry-cutting
    // debuff doesn't tip them over max and strand them "too heavy to move".
    public bool SkipCollectPast90Percent { get; set; }

    // Defer pickups until the room's combat finishes before sending gets.
    // Shared by CashManager and the AutoGetItemsManager item engine.
    public bool CollectAfterCombatFinished { get; set; }

    // After a kill of a monster whose data gives it a chance to drop an item, send a
    // bare Enter so the room, and anything dropped on its floor, is shown again
    // (Game.Inventory.PostKillFloorCheck). On by default (user, 2026-10-26).
    public bool LookAfterKillingDropper { get; set; } = true;

    // With Auto-Get Items on, collect our own `lootbox for <name>` from the floor once
    // the room's fight is over (Game.Recovery.LootboxCollector). A boss's drops go into
    // the lootboxes of those who fought it, not onto the floor. On by default (user,
    // 2026-12-06).
    public bool CollectOwnLootbox { get; set; } = true;

    // When a Collect-flagged currency would push past an encumbrance gate, drop
    // just enough lower-value Collect-flagged held coin to make room. Never
    // sacrifices Ignore-flagged coin.
    public bool DropSmallerForLarger { get; set; }

    // ----- Item encumbrance gate -------------------------------------
    // Independent of the coin gate above: these cap the AutoGetItemsManager
    // ground-item pickups at the named bracket boundary. The hard capacity cap
    // (never grab an item that would exceed MaxWeight) is always on regardless
    // of these; the flags add the optional tighter bracket ceilings.

    // Skip a ground-item pickup that would push the character into Light.
    public bool SkipGetItemIfMakesLight { get; set; }

    // Skip a ground-item pickup that would push past Light → Medium.
    public bool SkipGetItemIfMakesMedium { get; set; }

    // Skip a ground-item pickup that would push past Medium → Heavy.
    public bool SkipGetItemIfMakesHeavy { get; set; }

    // Skip a ground-item pickup that would carry the character past 90% of max
    // (see SkipCollectPast90Percent).
    public bool SkipGetItemPast90Percent { get; set; }

    // An Auto-collect item that is also flagged Auto-sell, and that the item
    // ceiling above would leave on the ground, is picked up anyway by dropping
    // held coin first: cheapest denomination first, and none dearer than
    // DropCoinForSellItemsUpTo (CashManager.TryDropCoinForWeight). Default off.
    public bool DropCoinForSellItems { get; set; }
    public CoinDenomination DropCoinForSellItemsUpTo { get; set; } = CoinDenomination.Silver;
}

// Per-currency pickup decision.
public enum CashPolicy
{
    // Don't touch — leave on the ground.
    Ignore,

    // Pick up via get all <coin>.
    Collect,

    // If we already hold any of this currency, drop it. Doesn't pick up new piles.
    Discard,
}

// A MajorMUD coin denomination, low to high. The copper-farthing unit of each
// (1 / 10 / 100 / 10,000 / 1,000,000) lives with the rest of the ratio ladder in
// Game.Inventory.CurrencyHoldings; declared low→high so the enum order matches
// value order (an "up to X" stash filter compares by it).
public enum CoinDenomination
{
    Copper,
    Silver,
    Gold,
    Platinum,
    Runic,
}

// The highest coin denomination a stash will offload, low → high. Nothing stashes
// no coin (a stash still hides flagged items); a denomination stashes every coin
// at or below it and keeps the higher coins in hand; Everything stashes them all.
public enum StashCoinCutoff
{
    Nothing,
    Copper,
    Silver,
    Gold,
    Platinum,
    Everything,
}
