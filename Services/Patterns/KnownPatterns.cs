namespace MudPlay.Services.Patterns;

// Stable identifiers for the default MessageRouter pattern seed. Subsystems
// subscribe by name — router.Subscribe(KnownPatterns.UserHits, handler) —
// instead of re-typing regex strings everywhere.
//
// Naming convention: category.action in lower-kebab.
public static class KnownPatterns
{
    // ----- Stealth -------------------------------------------------------
    public const string UserSneaking      = "stealth.user-sneaking";
    public const string UserNotSneaking   = "stealth.user-not-sneaking";
    public const string UserSneakFailed   = "stealth.user-sneak-failed";
    public const string UserSneakInitiate = "stealth.user-sneak-initiate";
    public const string UserCantSneak     = "stealth.user-cant-sneak";
    // Hide has no positive self-confirmation: a clean "Attempting to hide..."
    // means the server ran a hide check but does NOT report the outcome, so the
    // client treats it as *optimistically* hidden. The only knowable failure is
    // the suffixed "...You don't think you are hidden." line.
    public const string UserHideInitiate  = "stealth.user-hide-initiate";
    public const string UserHideFailed    = "stealth.user-hide-failed";
    // The game turned an `hid` away with no "Attempting to hide..." at all.
    public const string UserHideRefused   = "stealth.user-hide-refused";
    // The wait refusal many commands share, `hid` among them.
    public const string UserMustWait      = "stealth.user-must-wait";

    // ----- Movement ------------------------------------------------------
    public const string DirectionFailed   = "movement.direction-failed";
    public const string BashFailed        = "movement.bash-failed";
    public const string HeardMovement     = "movement.heard-movement";
    // Left-behind disambiguators. When a party leader moves and we can't
    // follow, the game prints one of these the instant
    // before "You are no longer following X." — distinguishing a genuine
    // left-behind (auto-`@comeback`) from a deliberate uninvite/unfollow.
    public const string MovementFailedStuck = "movement.failed-stuck";   // "You can't seem to move anywhere!" — a prevents-movement gamedata flag blocked us; Stock's "You are too stunned to move anywhere!" too
    public const string RestRefusedSick     = "rest.refused-sick";       // "You are too sick to rest!" / "…to meditate!" — poisoned
    public const string MeditateNotNeeded   = "rest.meditate-not-needed"; // "Meditation will not help at this time." — mana already full
    public const string MovementFailedHeavy = "movement.failed-heavy";   // "...too heavy to move" — over-encumbered (system line; never inside a chat channel)
    // Anomaly's roost keepers turning a flight down: a destination never stood on, and a fare not carried.
    public const string RoostNeverStood     = "movement.roost-never-stood";
    public const string RoostFareShort      = "movement.roost-fare-short";
    // Anomaly turning a talk line away for coming too fast: "You are talking too fast. Please wait a moment."
    public const string TalkTooFast         = "wire.talk-too-fast";
    // "You are blind." (period) — a move issued while blinded SUCCEEDS but
    // starves the room display, exactly like a dark room. Distinct from the
    // affliction-onset "You are blind!" (exclamation) and from the refusal
    // "You can't see well enough to move." (a bonk). Drives dead-reckoning.
    public const string BlindMoveStarved  = "movement.blind-move-starved";
    // Paradigm-only `rm` reply — "Location:      <map>,<room>". The authoritative
    // (map, room) the game reports for the player's own position; stock realms
    // have no `rm`. ParadigmPositionResolver consumes this while it has an `rm`
    // request in flight to re-anchor the tracker + recovery gate. The sibling
    // "Regen Time:" / "Room Illu:" lines of the same block deliberately don't
    // match (the pattern is anchored to the Location label + a numeric pair).
    public const string ParadigmLocation  = "movement.paradigm-location";

    // ----- Failure -------------------------------------------------------
    public const string CommandNoEffect   = "failure.command-no-effect";
    // "That is not a door or a gate!" — an `open` or `close` aimed at an exit that
    // has no door. DoorOpenManager ends its request on it.
    public const string NotADoorOrGate    = "failure.not-a-door-or-gate";
    public const string CommandIgnored    = "failure.command-ignored";
    public const string SlowDown          = "failure.slow-down";

    // ----- Searching -----------------------------------------------------
    public const string UserSearchFailed     = "search.user-search-failed";
    public const string UserSearchSucceeded  = "search.user-search-succeeded";
    // An exit of the room we stand in opened or shut in place: a timed exit's
    // "The exit to the <dir> just opened!" / "…just closed!", and the line a
    // hidden exit opened by its actions prints when it has none of its own.
    public const string RoomExitOpenedOrClosed     = "search.room-exit-opened-or-closed";  // (?<direction>) (?<what>opened|closed)
    public const string RoomConcealedPassageOpened = "search.room-concealed-passage-opened";

    // ----- Combat --------------------------------------------------------
    public const string CombatStatus         = "combat.status";   // captures (?<status>Engaged|Off)
    public const string UserHits             = "combat.user-hits";
    public const string MobMisses            = "combat.mob-misses";
    public const string MobHits              = "combat.mob-hits";

    // A mob melee attack landing ON us, regardless of outcome — "The <mob> <verb>
    // you...", covering hits without a "for N damage" tail ("...slashes you with
    // their shortsword!") and armour-deflected / non-damage swings ("...slashes
    // you, but your armour deflects the blow!") that MobHits (needs "for N
    // damage") and MobMisses (needs "at you") both miss. Deliberately broad and
    // used ONLY as an idle-stall combat-activity signal (CombatStateTracker) — NOT
    // counted for hit/miss stats. Keeps the stall watchdog from mistaking an
    // active fight (whose per-round lines don't match the stricter patterns) for
    // an empty, stuck-gate room and abandoning the fight (report
    // stock-20260730-190736).
    public const string MobAttacksYou        = "combat.mob-attacks-you";

    // A monster's hit that prints no damage figure, from the set's own Messages table
    // (RealmEventLines): "The <monster> sweeps your feet out from under you!". Groups:
    // the monster. MobHits needs "for N damage", so these are its damage-free kin.
    public const string MobHitsNoDamage      = "combat.mob-hits-no-damage";

    // The same on someone else: "The <monster> sweeps <name>'s feet!". Groups: the
    // monster, then whoever it hit.
    public const string MobHitsOtherNoDamage = "combat.mob-hits-other-no-damage";

    // SOMETHING DAMAGED US, whoever or whatever it was. Keyed on the one phrase
    // that can only mean that — "... you for N damage!" — with no article
    // required, because a monster with a proper name is printed without one.
    //
    // It also catches damage whose line names no attacker at all, which is most
    // spell wordings.
    //
    // Our own swing is excluded by the leading (?!You ): "You hit X for 41
    // damage!" names a number too. A blow landing on a PARTY MEMBER says "...
    // Bob for 8 damage!" and is likewise out — the literal "you for" is what
    // makes this OUR health. Deliberately NOT wired into the hit/miss statistics,
    // which stay on MobHits so their denominators keep meaning what they meant.
    public const string IncomingDamage       = "combat.incoming-damage";

    // SOMETHING IS SWINGING AT US, hit or miss. Article-optional for the same
    // reason as IncomingDamage, and deliberately loose about the verb, because
    // every monster brings its own from the .mdb ("swings at you with their
    // greataxe", "lunges at you", "spits at you").
    //
    // THAT LOOSENESS MEANS IT CANNOT BE TRUSTED ALONE: "The barmaid smiles at
    // you." fits it exactly, and nothing in the sentence separates the two. A
    // consumer must require the SAME source twice inside one round before acting
    // — a monster names itself on every swing, an emote says its line once.
    // Never use this as a standalone attack signal.
    public const string IncomingAttack       = "combat.incoming-attack";
    public const string UserGainExperience   = "combat.user-gain-experience";

    // The local player's own swing MISSING. On the live realm a whiff prints the
    // same first-person swing skeleton as a hit ("You punch acid slime!") but
    // WITHOUT the "for N damage" tail — there is no literal "miss" word — so the
    // pattern matches a "You <verb> <target>!" line and excludes the hit form
    // (owned by UserHits) via a look-ahead for "for N damage". Distinct from
    // MobMisses (an incoming attack the mob whiffs): this is OUR offensive miss,
    // the denominator for the session hit/miss accuracy. The skeleton also
    // matches self-emotes ending in "!", so CombatSessionTracker only counts a
    // match while combat is engaged.
    public const string UserMisses           = "combat.user-misses";

    // The local player DODGING an incoming attack — "The <mob> … but you
    // dodge!". Carved out of MobMisses (whose broad "<mob> … at you" shape also
    // matches a dodge line) so dodges can be counted separately for the
    // dodge-rate denominator. Keys off the canonical "you dodge" phrase, which
    // only appears on a successful dodge.
    public const string UserDodges           = "combat.user-dodges";

    // A PHYSICAL attack between two third parties — a partymate swinging at a mob,
    // or a mob swinging at a partymate. The existing combat patterns all require
    // the local player as one side ("… at you", "You …"), so these were the only
    // routine combat text nothing in the catalogue accounted for, and every round
    // of a party fight staged them as unrecognized lines.
    //
    // Recognition is deliberately limited to the two shapes that are unmistakably
    // physical: an attack naming the weapon or body part it was made with, and a
    // bare "<actor> <verb>s at <target>!" swing. A monster CASTING at a third party
    // ("The dark elf hurls a fireball at Suijin!") is left unrecognized on purpose —
    // monster spell messages are exactly what the capture exists to surface, so no
    // pattern here may swallow one.
    public const string OtherAttacksWithWeapon = "combat.other-attacks-with-weapon";
    public const string OtherSwingsAtTarget    = "combat.other-swings-at-target";

    // A MONSTER'S blow naming its weapon and its victim, with no "at" anywhere in
    // the line and no damage figure: "The big depraved murderer clubs Ironbar with
    // their spiked club!", "... clubs you with their spiked club!". Neither
    // MobHits (needs "for N damage"), MobMisses (needs "at you") nor
    // OtherAttacksWithWeapon (needs "at <target>") reads it, so a monster that
    // came in with no arrival line and swung only like this stayed off the roster
    // and was never fought (report paradigm-20261021-085438). The victim group is
    // "you" or any capitalized name; CombatManager acts on it only for us or a
    // party member (a guard fighting a stranger in our room is none of ours), and
    // then through its empty-room net. Counted in no hit or miss statistic.
    public const string MonsterWeaponBlow      = "combat.monster-weapon-blow";

    // Local-player death — "You have been killed!". DeathLineWatcher subscribes
    // here and raises PlayerDied.
    public const string UserKilled           = "combat.user-killed";

    // "X moves to attack Y." — emitted by the server for every player's combat
    // announce, including ours, which is what the AttackTiming re-fire modes
    // (AttackLastParty / AttackLastRoom / AttackAfter) key on. The pattern
    // tolerates the bracketed-prompt prefix
    // ("[HP=100/MA=50]:X moves to attack Y.") plus a bare colon prefix; the
    // announcer name + target are positional captures.
    public const string PartyAttackAnnounce  = "combat.party-attack-announce";

    // "X moves to cast <spell> upon Y." — a caster's round action. GAME_MECHANICS:
    // a party member has "gone" for the round via EITHER the melee "moves to attack"
    // form OR this spell form, so attack-last coordination treats both as equivalent
    // per-member announce signals. CombatManager routes this to the Attack-Order
    // re-fire only (never target-follow, so a heal can't make us swing at a mate).
    // Same prefix tolerance + positional announcer/target captures as the melee form.
    public const string PartyCastAnnounce    = "combat.party-cast-announce";

    // "<player> is poised to assault the room!" — PARADIGM ONLY. Shown when we ENTER
    // a room where someone is already room-spelling (they've committed to rooming, the
    // round hasn't fired). Stock emits no such line. The "already-active roomer"
    // counterpart to the fresh "moves to attack everyone in the room" commit;
    // CombatManager treats it as a room commit for attack-last (room after them).
    public const string PartyRoomPoised      = "combat.party-room-poised";

    // "<player> moves to attack you!" — what the victim of another player's attack
    // sees, for a weapon and an attack spell alike (onlookers get the two-name form).
    public const string PlayerAttacksYou     = "pvp.player-attacks-you";

    // The game refusing an attack on a player because our evil warnings are on.
    public const string EvilWarningsRefusal  = "pvp.evil-warnings-refusal";

    // The game refusing an attack on a player for a reason no setting of ours
    // changes: too evil already, lawful, or the two characters too far apart.
    public const string PlayerAttackRefused  = "pvp.attack-refused";

    // The game refusing an attack on a monster only a weapon (or spell) made for it
    // hits: "You are not using the required weapon to hit this monster!".
    public const string RequiredToHitRefusal = "combat.required-to-hit-refusal";

    // `track`'s answers: "<name> went <dir> from here." and the failure line.
    public const string TrackWentFromHere    = "pvp.track-went";
    public const string TrackFailed          = "pvp.track-failed";

    // "<guard> moves to protect <protected>." — MajorMUD guard/redirect mechanic.
    // A "guarded" monster (e.g. a brigand chief guarded by brigands) can't be
    // attacked directly while a guard is in the room: the server redirects our
    // swing to the guard and emits this line. CombatManager uses it to remember
    // the intended priority and re-attack it once the guard falls. Both names are
    // monsters (multi-word), so the captures are lazy .+? — unlike the player
    // "moves to attack" form's single-token \w+ announcer.
    public const string MonsterMovesToProtect = "combat.monster-protect";

    // "You don't see <X> here!" — server's response when our `attack X` resolves
    // against a target that left or died between our send and the server's
    // resolve (our death-line match was missed, the mob fled, a partymate killed
    // it first, etc.). CombatManager clears _currentTarget and forces a room
    // re-display.
    public const string TargetNotHere        = "combat.target-not-here";

    // "Your weapon has no effect against this monster!" — server's signal that
    // the currently-equipped weapon can't damage the current target.
    // CombatManager swaps to the AlternateWeapon on the first such line (or
    // marks the monster unhittable if already on alt) — continuing to swing the
    // same weapon can't turn a no-effect into a hit.
    public const string WeaponNoEffect       = "combat.weapon-no-effect";

    // "Your fists have no effect against this monster!" — our weapon fell off
    // (encumbrance, server quirk, missed equip-confirm). CombatManager treats
    // this as "re-equip from scratch" and clears the shadow-equipped state.
    // A kick or a jumpkick says "feet"; from a martial-arts strike either wording
    // means the strike can't hurt the monster, not that a weapon is missing.
    public const string FistsNoEffect        = "combat.fists-no-effect";

    // ----- Spellcasting -------------------------------------------------
    // "You attempt to cast <spell>, but fail." — failed concentration / fizzle.
    // Blocks further casts for the current round.
    public const string CastFizzled          = "spell.cast-fizzled";

    // "<Player> attempted to cast <spell>, but failed." — somebody ELSE's fizzle.
    // The first-person form above is the one that gates our own casting; this is the
    // witnessed third-party wording, recognized so a partymate's failed cast isn't
    // staged as an unrecognized line every time it happens.
    public const string OtherCastFizzled     = "spell.other-cast-fizzled";

    // "You do not have enough mana to cast that spell." — blocks further casts
    // until mana recovers.
    public const string CastNoMana           = "spell.cast-no-mana";

    // "You have already cast a spell this round!" — only one cast per combat
    // round; blocks until the next tick.
    public const string CastAlreadyThisRound = "spell.cast-already-this-round";

    // "You lost your concentration on the spell!" — mid-cast interrupt (took
    // damage during prep, broke stealth, etc.).
    public const string CastInterrupted      = "spell.cast-interrupted";

    // "Your spell has no effect on <monster>." — the target is immune to the
    // attack spell we just cast (priest `harm` vs an acid slime, etc.). Group 0
    // captures the monster name. CombatManager canonicalizes it to base species
    // and marks that species attack-spell-immune so the chooser skips the
    // primary attack spell to the alternate (then the weapon command) for the
    // rest of the room.
    public const string SpellNoEffect        = "spell.no-effect";

    // "Your spell has no effect in this room!" — a room-wide spell found nothing in
    // the room to act on: a room attack's round with every monster gone, or an area
    // debuff cast after its targets left. The cast did nothing, so the caster's
    // bookkeeping for it rolls back.
    public const string SpellNoEffectInRoom  = "spell.no-effect-in-room";

    // "You cannot engage the <monster> again so soon! (<time> remaining)" — a realm with
    // personal boss spawns refusing an attack or spell for a monster this character is
    // boss-marked for. Groups: monster, time.
    public const string BossEngageRefused    = "boss.engage-refused";

    // "A dark force prevents your healing magic here!" — the same realms refusing a heal
    // on another while such a monster lives in the room.
    public const string BossHealingBlocked   = "boss.healing-blocked";

    // "<name> retches uncontrollably!" and its siblings — the room's view of a
    // confused monster or player losing an action. The first-person wordings are
    // data (a Confused record's ConfuseFumbleLine) because a fumble eats our own
    // command; the room's view gates nothing and is recognized only so it isn't
    // staged as an unrecognized line.
    public const string OtherFumbled         = "spell.other-fumbled";

    // ----- Cash --------------------------------------------------------
    // "There are N <coin> pieces here." / singular variant. Fired on room
    // display when cash is on the ground. CashManager subscribes to react per
    // CashSettings policy.
    public const string CashOnGround        = "cash.on-ground";

    // "You picked up N <coin> pieces." / singular variant — confirmation that a
    // get succeeded. CashManager settles the get and re-checks auto-deposit.
    public const string CashPickedUp        = "cash.picked-up";

    // "You dropped N <coin> pieces." — discard confirmation.
    public const string CashDropped         = "cash.dropped";

    // "You don't have N <coin> to drop!" — a discard drop the server refused: the
    // coin count we dropped from was stale (report paradigm-20260929-183240).
    public const string CashDropRefused     = "cash.drop-refused";

    // "You hid N <coin> pieces." — stash-room confirmation. Wire shape distinct
    // from CashDropped because the `hide` command is the stash-room verb in stock
    // MajorMUD.
    public const string CashHidden          = "cash.hidden";

    // "N <coin> drop to the ground." — corpse-spawned cash after a monster kill
    // (combat-log shape, distinct from the room-display CashOnGround). Currency
    // word is the short form ("silver", "gold", …) without the "pieces" suffix.
    // CashManager dispatches through the same per-currency policy as CashOnGround
    // so kill-loot follows the user's Collect / Discard / Ignore choices.
    public const string CashFromKill        = "cash.from-kill";

    // "<Name> picks up some <coin-plural>" — another player grabbing ground cash.
    // Non-specific: no count, "some", full coin plural, NO trailing period (so it
    // never collides with the period-terminated PlayerGets item line). It doesn't
    // say how much was taken and may take part or all of the pile, so any exact
    // per-pile count we've deferred goes stale. CashManager arms a re-survey (a
    // bare `look`) before the post-combat flush when a witnessed pickup names a
    // denomination we're holding.
    public const string CashPickedUpByOther = "cash.picked-up-by-other";

    // "You notice <list> here." — the realm-specific room-survey line. Cash
    // entries appear FIRST (server orders runic → platinum → gold → copper →
    // silver), followed by items. Comma-separated, last entry ends with a period.
    // Server wraps at 80 cols mid-token so multi-line stitching is required.
    // CashManager parses each comma-separated entry and pulls recognisable
    // currency tokens for tally + collect dispatch.
    public const string YouNoticeRoom       = "cash.you-notice-room";

    // Room-entry arrival — "<name> <verb> into the room from <direction>." Fires
    // when a monster spawns OR a player walks in mid-room (no full re-display).
    // The wire colours the name segment yellow for monsters, red for players;
    // RoomEntryWatcher reads the colour off the line's attribute strip and uses
    // it as a hint when the name doesn't match the active game-data tables.
    // Direction is any cardinal / non-cardinal / up / down or the literal
    // "nowhere" (script-spawn).
    public const string RoomEntryArrival     = "presence.room-entry-arrival";

    // Room spawn arrival — a monster bursting into the room with no direction, e.g.
    // "A slimeworm crashes through the ground into the room!" The verb phrase is
    // free-form per-monster flavor (GreetTXT), so the name can't be reliably parsed
    // out of it the way RoomEntryArrival's directional form allows — the only fixed
    // marker is the trailing "into the room". CombatManager keys the same bare-CR
    // room refresh off this line so the authoritative "Also here:" repopulates the
    // roster and combat engages a round BEFORE the spawn's first swing, instead of
    // waiting for that swing to trip the empty-room recovery net. Distinct from
    // RoomEntryArrival, whose directional form ends in "from <direction>", never here.
    public const string RoomSpawnArrival     = "presence.room-spawn-arrival";

    // Room-exit departure — "<name> walks out of the room to <direction>." Fires
    // when a monster leaves our room, most often when a fleeing player drags the
    // mob we were engaged with out with them. RoomDepartureWatcher strips the
    // article and removes the matching entity from the room observation so the
    // Combat gate the mob was holding drops instead of freezing the walker.
    public const string RoomEntryDeparture   = "presence.room-entry-departure";

    // Sneak-arrival notice — "You notice <name> sneaking in from the <dir>." (the
    // Stock engine's wording is "sneak in from").
    // Fires ONLY when a player fails a sneak into our room; monsters never emit
    // it. Split out from RoomEntryArrival because that pattern greedily captured
    // the whole "You notice <name>" as the arrival name and — the wire paints
    // this line the monster hue — tagged it a null-numbered Monster that held
    // the Combat gate open with no death/departure line to ever clear it.
    // RoomEntryWatcher classifies this line Player unconditionally.
    public const string SneakArrivalNotice   = "presence.sneak-arrival-notice";

    // ----- Conversation --------------------------------------------------
    // Id prefix shared by every conversation pattern below. MessageRouter lets a
    // chat line (EmittedLine.IsChat) reach ONLY patterns whose id starts with this.
    public const string ConversationPrefix      = "conversation.";
    public const string ConversationGossip      = "conversation.gossip";
    public const string ConversationBroadcast   = "conversation.broadcast";
    public const string ConversationGangpath    = "conversation.gangpath";
    public const string ConversationTelepathIn  = "conversation.telepath-in";    // incoming "X telepaths: msg"
    public const string ConversationTelepathOut = "conversation.telepath-out";   // outgoing "--- Telepath sent to X ---"
    public const string ConversationYell        = "conversation.yell";           // "You yell", "From X (Yelling):", "Someone yells from …", "X yells"
    public const string ConversationLocal       = "conversation.local";
    public const string ConversationDirectedSayOut = "conversation.directed-say-out";  // outgoing "--- Message Directed to X ---"
    // Paradigm-only server PvP announcements — every one leads with the
    // "Server PvP Message: " prefix (a kill, "X just killed Y!", is one form).
    // ChatRouter realm-gates these to paradigm before emitting.
    public const string ConversationServerPvp   = "conversation.server-pvp";
    // Anomaly's own server notices: "REALM FIRST! <boss> has been slain!" and the
    // daily maintenance pair.
    public const string ConversationAnomalyNotice = "conversation.anomaly-notice";
    // A sysop's message to one player, printed by the game: "The gods tell you: <msg>".
    public const string ConversationGodsTell = "conversation.gods-tell";
    // UserEmote intentionally omitted — the emote line is distinguished purely
    // by ANSI colour bytes the LineExtractor consumes. Re-add when
    // attribute-aware matching ships.

    // ----- Item actions --------------------------------------------------
    public const string UserHides         = "item.user-hides";
    public const string PlayerGets        = "item.player-gets";     // combined: own + others
    public const string PlayerDrops       = "item.player-drops";    // combined: own + others
    public const string RoomDropRefused   = "item.room-drop-refused"; // "There is no room to drop X here." — room at item capacity
    public const string RoomHideRefused   = "item.room-hide-refused"; // "There is no room to hide X here." — the room's hidden side is full
    public const string UserEquipped      = "item.user-equipped";   // wearing + lit (torches etc.)
    public const string UserEquipFailed   = "item.user-equip-failed";  // armor: "You may not wear that item!"
    public const string UserWieldFailed   = "item.user-wield-failed";  // weapon EP-zap: "You may not use that weapon."
    public const string UserEquipCannotBeWorn = "item.user-equip-cannot-be-worn"; // "<item> may not be worn!" / "You have no more room to wear that item!" — nothing to do with alignment
    public const string UserRemoved       = "item.user-removed";
    public const string UserEquipNotInPack = "item.user-equip-not-in-pack"; // "You do not have <item> left unequipped."
    public const string UserEquipOccupantStuck = "item.user-equip-occupant-stuck"; // "You are already wearing <other> and it may not be removed."
    public const string HiddenItems       = "item.hidden-items";
    public const string ShopListHeader    = "item.shop-list-header";
    public const string UserBuys          = "item.user-buys";        // "You just bought X for <price>." (any currency, incl. "nothing")
    public const string UserSells         = "item.user-sells";       // "You sold X for <price>."
    public const string UserBuyFailed     = "item.user-buy-failed";  // "You cannot afford X."
    // A `buy` that bought nothing for another reason: "You cannot buy X here!" (out
    // of stock), "X is not a known item.", "You cannot carry that much!" and "A
    // strange force stops you from getting this item." The last two name no item and
    // answer a `get` as well.
    public const string UserBuyRefused    = "item.user-buy-refused";
    public const string UserBuyNotInShop  = "item.user-buy-not-in-shop"; // "You cannot BUY if you are not in a shop!"
    public const string UserSellRefused   = "item.user-sell-refused";// "You cannot sell X here."

    // ----- Room light ----------------------------------------------------
    // The two "can't see" room-light lines drive auto-light to light the room.
    // The penalized lines (barely visible / dimly lit) still render room
    // contents and have no auto-action, so they're not seeded.
    // Confirm the exact wording against a live capture before relying on it.
    public const string RoomPitchBlack   = "light.room-pitch-black";   // "The room is pitch black"
    public const string RoomVeryDark     = "light.room-very-dark";     // "The room is very dark - you can't see anything"
    // "Your <light> flickers and goes out." — the readied light burned out (Stock
    // words it per item: "Your lamp runs out of oil, and goes out.", "<item> is no
    // longer lit!" and others). The inventory snapshot's ReadiedLight only refreshes
    // on the next `i` dump, so this line is auto-light's live signal that the lit
    // light is now gone, letting the next dark-room line re-ready a carried spare
    // instead of being blocked by a stale readied-light value.
    public const string LightBurnedOut   = "light.burned-out";

    // ----- Room & status -------------------------------------------------
    public const string RoomExits        = "room.exits";
    public const string StatusLine       = "status.line";
    public const string UserExperience   = "status.user-experience";
    public const string UserProfile      = "status.user-profile";
    public const string UserEncumbrance  = "status.user-encumbrance";

    // ----- Player presence ----------------------------------------------
    public const string PlayerDisconnects = "presence.player-disconnects";
    public const string PlayerHungUp      = "presence.player-hung-up";    // "X just hung up!!!" — clean logoff via in-game hangup command; some BBSes disable this line entirely
    public const string PlayerExits       = "presence.player-exits";
    // Anomaly: "<name> has rerolled and left the Realm." The character is deleted; the name may come back as another.
    public const string PlayerRerolled = "player.rerolled";
    public const string PlayerEnters      = "presence.player-enters";
    public const string RoomAlsoHere      = "presence.room-also-here";    // "Also here: A, B, and C." — per-room occupant list
    public const string PlayerTeleportsIn = "presence.player-teleports-in"; // "X appears in a blinding flash of light!" — another player materialising in our room (recall / party-splitting chime teleport)
    public const string PlayerLooksAtYou  = "presence.player-looks-at-you"; // "X is looking at you." — another player `look`ed at us; drives Settings → Talk reactive look-back
    public const string PartyInviteReceived = "presence.party-invite-received"; // "X has invited you to follow him/her." — incoming party invite from another player (Playpen-verified wording; MajorMUD player chars are male/female only)

    // ----- Party --------------------------------------------------------
    // Single-line membership signals. The `par` table itself is multi-line
    // and parsed via a small state machine in `PartyManager` (same shape
    // as `WhoListParser`), not by a one-line regex.
    public const string PartyFollowsYou     = "party.follows-you";       // "X started to follow you."
    public const string PartyYouFollowing   = "party.you-following";     // "You are now following X."  (we joined someone's party)
    public const string PartyParFollowing   = "party.par-following";     // "You are following X."      (first line of a follower's `par`)
    // " -- Following your Party leader <dir> --" — the game dragging us one room
    // in the leader's wake. A follower sends no movement bytes, so this line is
    // the ONLY movement signal for a dragged follower; FollowMoveObserver turns it
    // into a RoomTracker.NoteMoveSent so the map stays located instead of drifting
    // to Lost. Group 0 captures the long-form direction word.
    public const string PartyFollowMove     = "party.follow-move";
    // The character's `set follow` mode, as the game states it: the `pro` sheet's
    // "Follow Mode:        Blind|Normal" row and the two replies to `set follow`. In
    // Blind mode a follow move prints no room.
    public const string FollowModeRow       = "party.follow-mode-row";
    public const string FollowModeSetBlind  = "party.follow-mode-set-blind";   // "You will only see the fact that you have moved when following."
    public const string FollowModeSetNormal = "party.follow-mode-set-normal";  // "You will see your normal room descriptions when following."
    public const string PartyStopsFollowing = "party.stops-following";   // "X has stopped following you." / "X stops following you."
    public const string PartyLeftBehind     = "party.left-behind";       // "X is no longer following you." — leader's view of a follower who couldn't move with us (held / knocked down)
    public const string PartyYouInvited     = "party.you-invited";       // "You have invited X to follow you." — our own outbound invite confirmation
    public const string PartyHeader         = "party.par-header";        // "The following people are in your travel party:" — anchors the par-block state machine
    public const string PartyMemberDied     = "party.member-died";       // "X is dead." — the room's line for any player's death; consumers scope it to party members by roster match (see PartyDeathRosterCleanup)
    // "X drops to the ground!" — the room/party-side signal a player hit 0 HP
    // (mortally wounded, not yet dead). Seen by everyone present, including the
    // dropper (with their own name). AllyDroppedHandler scopes it to a party /
    // recently-partied ally (excluding self, whose self-drop PlayerDroppedGate
    // owns) and reacts with aid + name-targeted heal.
    public const string PartyMemberDropped  = "party.member-dropped";
    // "You have aided X, ..." — confirmation OUR `aid <name>` landed, so the
    // downed ally is back to positive HP and can act again. Gates the switch from
    // "aiding" to "keep healing by name / re-invite".
    public const string UserAidedAlly       = "party.user-aided-ally";
    // "<Leader> is dragging you around." — printed to a mortally-wounded
    // character on each move the dragger makes while hauling the downed body
    // around (a leader-issued `drag <name>`). A dropped character can't move on
    // its own, so this is the only signal that someone's relocating us while
    // we're down. Group 1 captures the dragger's given name; DraggedTracker keys
    // on it to answer "who's dragging me?" for the @join / @invite refusal reply.
    public const string PartyDraggedAround  = "party.dragged-around";
    // ----- Dissolution signals (Playpen-verified, 2026-06-01) ----------
    public const string PartyFollowerRemoved      = "party.follower-removed";       // "X has been removed from your followers." — leader's view of an uninvite
    public const string PartyYouNoLongerFollowing = "party.you-no-longer-following";// "You are no longer following X." — follower's view of leader's uninvite / our own unfollow
    public const string PartyDissolved            = "party.dissolved";              // "You are not in a party at the present time." — authoritative wipe
    // "You must be invited first!" — the game's answer to a `join` / `follow` of a
    // player whose member list we aren't on (Stock wording, from the DLL).
    public const string PartyMustBeInvited        = "party.must-be-invited";
    // Per-member rank-change observation — fires whenever someone in the
    // party reranks via `frontr` / `midr` / `backr`. Lets PartyManager
    // update PartyMember.Rank live instead of waiting for the next par poll.
    public const string PartyMemberRankChanged    = "party.member-rank-changed";    // "X just moved to the {front|back} rank in your group." / "X just moved to the middle of your group."
    public const string PartySelfRankChanged      = "party.self-rank-changed";      // "You have moved to the {front|middle|back} ranks of your group." — self's own rerank confirmation
    public const string PartyRankRefused          = "party.rank-refused";           // the game's refusals of a rank command (GAME_MECHANICS "Party ranks")
    // "X stops to rest." / "X kneels to meditate." — a party member (roster-scoped
    // by the handler) sat down to rest or meditate. Flips PartyMember.Resting /
    // Meditating the moment it's seen, ahead of the 5s par poll, so a follower can
    // join the party's rest immediately.
    public const string PartyMemberRestObserved     = "party.member-rest-observed";     // "X stops to rest."
    public const string PartyMemberMeditateObserved = "party.member-meditate-observed"; // "X kneels to meditate."

    // ----- Alignment -----------------------------------------------------
    // "A dark cloud passes over you" — MajorMUD's signal that the local
    // character's alignment just shifted toward evil (an evil-point gain). The
    // displayed alignment word doesn't update until the next `who`, so
    // AlignmentTracker flags it stale on this line and clears the flag once our
    // own row is re-observed.
    public const string AlignmentDarkCloud = "alignment.dark-cloud";
    // "Your <item> has been removed." — our alignment band changed and the game took off
    // gear the new band can't wear; "The gods have forgiven you for your action." — a
    // victim's `forgive` refunded evil points. Either way our recorded alignment is old.
    public const string AlignmentGearRemoved = "alignment.gear-removed";
    public const string AlignmentForgiven    = "alignment.forgiven";
    // Paradigm's `pro`: "EPs: -15.066666" (our exact evil points) and "Min. EPs: -199"
    // (the `set mineps` floor our drift toward good stops at; setting it replies
    // "Minimum EPs set to -199"). Stock's `pro` has neither.
    public const string AlignmentEvilPoints    = "alignment.evil-points";
    public const string AlignmentMinEvilPoints = "alignment.min-evil-points";

    // ----- Training ------------------------------------------------------
    // "You hand over <cost> and you receive training to attain level N." — the
    // server's confirmation that a `train` levelled the character up. Group 1
    // captures the attained level. Drives auto-train's level-up detection and the
    // Level Projection / CP-plan level sync.
    public const string TrainAttainLevel = "train.attain-level";

    // "You hand over <cost> to train to the next level!" — the Paradigm/ParaMud
    // train-success wording. Unlike the stock line it carries NO attained level
    // number, so auto-train infers the new level as current+1. Same effect
    // (a level was gained), different message.
    public const string TrainAttainNextLevel = "train.attain-next-level";

    // "You have progressed too far to use the training provided here." — the
    // trainer rejecting a `train` because the character has out-levelled this
    // trainer's band. A hard stop for the `@train` multi-level loop: no further
    // levels can be trained at this location.
    public const string TrainProgressedTooFar = "train.progressed-too-far";

    // "You do not have the money required for your training." — the trainer
    // rejecting a `train` for lack of coin. Also stops the `@train` loop (no
    // point re-sending until the purse is fixed).
    public const string TrainNoMoney = "train.no-money";

    // "Your stats are unnaturally altered!  You may not train stats now." — Stock
    // refusing `train stats` while a spell or item is altering a stat. The form
    // never opens (GAME_MECHANICS "Trainers: level band, class restriction, and
    // `train stats`").
    public const string TrainStatsAltered = "train.stats-altered";

    // The other refusals of `train stats` Stock prints, the form never opening:
    // "You may not train your stats here!" (no room, not a trainer, or a trainer
    // for another class) and "You may not do any training while in tournament
    // mode!" (GAME_MECHANICS "Trainers: level band, class restriction, and `train
    // stats`"). Paradigm's wording for these isn't recorded; a line it prints goes
    // in the same pattern list.
    public const string TrainStatsNotHere = "train.stats-not-here";
    public const string TrainStatsTournament = "train.stats-tournament";

    // ----- Main menu -----------------------------------------------------
    // BBSes customise the banner version + realm name + prompt text, but
    // the menu options themselves are stable across customisations.
    // The "Enter the Realm" row is the universal main-menu signature.
    public const string MainMenuEnterRealm = "menu.enter-realm";   // "[E] . Enter the Realm" — universal main-menu line

    // MajorMUD's realm-exit confirmation. Printed once the character is
    // safely out of the game after an exit command, regardless of which BBS
    // menu structure the door sits under — so it's a board-agnostic "we're
    // out of the realm" signal where the "[E] Enter the Realm" main-menu row
    // is not (boards that nest the realm behind extra door/games menus land
    // on a menu that never shows that row).
    public const string RealmExitSaved = "realm.exit-saved";      // "Your character has been saved." — realm-exit confirmation

    // The exit command's wait. Recognised so neither line is staged as an unknown
    // game line; nothing acts on them.
    public const string RealmExitMeditation = "realm.exit-meditation";   // "You will exit after a period of silent meditation."
    public const string RealmExitWaiting = "realm.exit-waiting";         // "You may not perform any commands while waiting to exit!"
    // "Your meditation has been interrupted - you may not exit now!" — the wait was
    // called off and the character is still in the game. CleanupLogoutOrchestrator
    // goes back to waiting for a safe room on it.
    public const string RealmExitInterrupted = "realm.exit-interrupted";
    public const string RealmExitDots = "realm.exit-dots";               // "..............." — the wait is counted out in dots, on both realms
    // "Last time you were on, you disconnected while playing." — Stock prints it,
    // with "The gods have punished you appropriately.", on the first entry after a
    // hang-up it didn't let go free (GAME_MECHANICS "Hang-up / lost carrier").
    // HangupItemRecheck takes its absence to mean a life wasn't lost to this hang-up.
    public const string HangupLoginNotice = "realm.hangup-login-notice";

    // ----- Trainer menu marker -------------------------------------------
    // The "train stats" trainer screen has a "Point Cost Chart" panel
    // header in the upper-right that doesn't appear in any other
    // game-mode output. Combined with outbound-`train stats` gating
    // in TrainerMenuTracker, this is our entry signal for the
    // re-invite-after-trainer-menu flow.
    public const string MenuTrainerStatsMarker = "menu.trainer-stats-marker";

    // ----- Suicide password flow -----------------------------------------
    // Drives the SuicidePasswordTracker state machine and the engine-
    // send gate. The whole point of pattern-matching these is to
    // (a) detect when we've entered a password-entry prompt and lock
    // out engine auto-sends so they don't pollute the input, and
    // (b) capture the password the user types so we can store it
    // encrypted on the profile for @suicide consumption.
    public const string SuicidePromptOldPassword = "suicide.prompt-old";   // "Enter the current password:"  (set-flow when password exists)
    public const string SuicidePromptNewPassword = "suicide.prompt-new";   // "Enter New Password:"          (set-flow new entry)
    public const string SuicidePromptUseSuicide  = "suicide.prompt-use";   // "Enter your suicide password:" (plain `suicide` command when password is set)
    public const string SuicideInvalidPassword   = "suicide.invalid";      // "Invalid password specified."  (wrong old password OR wrong use-suicide password)
    public const string SuicideNotSet            = "suicide.not-set";      // "You do not have a suicide password set."  (response to `pro`)
    public const string SuicidePasswordChanged   = "suicide.changed";      // "Password Changed"             (success commit)
    public const string SuicidePasswordNotChanged = "suicide.not-changed"; // "Password NOT changed"         (empty-CR into new-password prompt)
    public const string Reroll                   = "reroll";               // "After a LONG thought, you take your own life" (successful suicide → character rerolled)
    public const string LearnSpell               = "spell.learn";          // "You read <scroll> and learn the spell <name>." / a trainer's "You learn the spell <name>." (group 1 = spell Name)
    public const string LearnSpellAlreadyKnown   = "spell.learn.already-known"; // "You realize that you already know this scroll!" — a read of a scroll for a spell already in the book
    public const string LearnSpellFromItem       = "spell.learn.item";     // ParaMud: "You add <name> to your spellbook!" — learning from a teaching item via `read <item>` (group 1 = spell Name)

    // ----- Trap-disarm flow ----------------------------------------------
    // Drives TrapDisarmManager's search → disarm state machine. Failure
    // messages for the disarm phase are tracked in the per-realm
    // Messages catalogue today; once the canonical handler stabilises
    // they'll migrate here so the catalogue can prune its trap entries.
    public const string TrapFoundInSearch     = "trap.found-in-search";   // "You found a trap to the <dir>!"
    public const string TrapNoneInSearch      = "trap.none-in-search";    // "You notice nothing different to the <dir>."
    public const string TrapDisarmedSuccess   = "trap.disarmed-success";  // "You successfully disarmed the trap to the <dir>."
    public const string TrapDisarmTriggered   = "trap.disarm-triggered";  // a trap's own "disarm failed and set it off" line, e.g. "You try to disarm the trap, but instead trigger it!" (no direction)
    public const string TrapDisarmFailedAny   = "trap.disarm-failed-any"; // "You failed to disarm any trap to the <dir>." (Stock: failed OR no trap)
    public const string TrapAlreadyDisarmed   = "trap.already-disarmed";  // "The trap is already disarmed." (Paradigm; no direction)

    // Empty result of a room-wide `sea` — nothing concealed here. Lets AutoSearch
    // release its hold the instant an empty room's search comes back, instead of
    // idling out the settle window (a fruitful search surfaces the "You notice …
    // here." survey instead, which the get engines act on).
    public const string SearchRevealedNothing = "search.revealed-nothing"; // "Your search revealed nothing."

    // ----- Door open/bash/pick -------------------------------------------
    // Drives the walker's door FSM — covers the door / gate noun pair (some
    // realms render "gate" for the same lock state) and the bash / pick / open
    // verbs.
    public const string DoorBashSuccess       = "door.bash.success";       // "you bashed the door open" / "bashed the gate open"
    public const string DoorBashRefused       = "door.bash.refused";       // "you need a weapon to bash with" / "don't know the first thing about bashing"
    public const string DoorBashFailure       = "door.bash.failure";       // "your attempts to bash through fail"
    public const string DoorPickSuccess       = "door.pick.success";       // "you successfully unlocked the door" (also present-tense "unlock(s)")
    public const string DoorPickFailure       = "door.pick.failure";       // "your lockpicking skill fails you"
    public const string DoorPickNotLocked     = "door.pick.notlocked";     // "was not locked"
    public const string DoorOpenedNow         = "door.opened.now";         // "you open the door" (also "is now open") — after open
    public const string DoorAlreadyOpen       = "door.opened.already";     // "is already open"
    public const string DoorIsLocked          = "door.islocked";           // "is locked" (open hit a keyed door)
    public const string DoorKeyUnlockSuccess  = "door.key.unlocked";       // "successfully unlocked" (after use <key> <dir>)
    public const string DoorKeyUnknown        = "door.key.unknown";        // "have no <item>" / "you don't have" / "you do not have" (use <key> failed)
    public const string DoorKeyUsedUp         = "door.key.usedup";         // "The key breaks and crumbles apart." / "It's uses gone, <item> disappears…"

    // ----- Winch (gate-controlling) — drives WinchManager ----------------
    // A `pull winch` prerequisite that opens a gate a beat later. Success winds the
    // winch up (retry until it turns); the gate then opens on a delay with no line
    // of its own, so WinchManager polls the room's open-gate exit to confirm. A
    // drawbridge-type winch is the exception (CONFIRMED Paradigm 12/2123, report
    // paradigm-20260906-202008) — its exit is phrased "lowered drawbridge <dir>" in
    // the exits list, which never matches the door/gate open|closed wording the poll
    // looks for, so it would poll forever. It broadcasts its own explicit
    // confirmation line instead, which WinchManager treats as authoritative and
    // skips the poll for.
    public const string WinchTurned           = "winch.turned";            // "You heave mightily on the winch, and it begins to turn!"
    public const string WinchWontBudge        = "winch.wontbudge";         // "You heave mightily on the winch, but it does not budge."
    public const string WinchDrawbridgeLowered = "winch.drawbridge-lowered"; // "The wooden drawbridge lowers with a heavy thud!"
    // A winch's command line is `nomonsters 1981`: with any monster in the room the
    // pull is refused with this line and nothing turns (GAME_MECHANICS "Winch gates").
    public const string WinchEnemiesPresent   = "winch.enemies-present";   // "You cannot do that while there are enemies present!"

    // ----- Another player forcing a door (LeaderDoorAssistManager) -------
    // Observer-side line emitted when another in-room player fails to bash
    // a door: "You see <name> attempt to bash the door to the <dir>."
    // Captures the actor name + the direction word so we can pitch in on
    // the same door when the actor is our party leader.
    public const string PlayerDoorBashAttempt = "door.player.bashattempt";
}
