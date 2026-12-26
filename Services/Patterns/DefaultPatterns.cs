using System.Text.RegularExpressions;

namespace MudPlay.Services.Patterns;

// Registers the baseline MajorMUD pattern set against a MessageRouter. Each
// entry pairs a stable pattern id with the regex that recognises one shape of
// game output.
//
// Multi-line "batch" patterns (the who list, player-status) are not represented
// here — IMessagePattern operates one line at a time, so those have their own
// dedicated parsers.
//
// The user-emote line is also omitted: it's distinguished purely by ANSI colour
// bytes that the LineExtractor consumes before the line surfaces, so detecting
// it needs attribute-aware matching (the row's foreground is green) rather than
// a text regex.
public static class DefaultPatterns
{
    // The replies to a move a gated exit or room turned away, without anchors so
    // DirectionFailed and MovementRefusalDetector (which reverts the refused move)
    // share one list: level caps, permission, a spell / item / alignment / ability
    // / sysop-add-on gate, a timed exit, dragging a downed ally, a toll you can't
    // pay, and the refusals particular item and ability exits print in place of
    // the generic line (GAME_MECHANICS "Refused ("bonked") moves").
    public const string ExitGateRefusals =
        @"You have progressed too far for this room\."
        + @"|You have progressed too far to go through this exit!"
        + @"|You have not progressed far enough to go through this exit!"
        + @"|You are not permitted in that room!"
        + @"|You need to cast a spell to go that way!"
        + @"|You do not have the appropriate item to go that direction!"
        + @"|You may not go through this exit!"
        + @"|You are too (?:good|evil) to go through this exit!"
        + @"|You may not pass through that exit at this point in time\."
        + @"|You may not drag anyone through this exit\."
        + @"|Your sysop must purchase the .+ before you may move through this exit\."
        + @"|You do not have enough to cover the toll of \d+ .+\."
        + @"|A strange power holds you back!"
        + @"|That would be suicide without the proper equipment\."
        + @"|You walk into a shimmering wall!"
        + @"|You do not have a room ticket\."
        + @"|Nothing you have will allow you to scale the mountain face\."
        + @"|You can barely keep afloat in this water, much less swim!"
        + @"|You don't have a mine pass, so you can't enter the mines\."
        + @"|There is no way you can climb up without some assistance!"
        + @"|You are stopped by an invisible barrier!"
        + @"|A shimmering field blocks your passage!"
        + @"|The portal is shut!";

    // Populate router's known-patterns catalog. No handlers are attached — each
    // subsystem (ChatRouter, combat tracker, etc.) registers its own handlers by
    // id via MessageRouter.Subscribe.
    public static void Seed(MessageRouter router)
    {
        ArgumentNullException.ThrowIfNull(router);
        foreach (IMessagePattern pattern in BuildDefaultPatterns())
        {
            router.RegisterPattern(pattern);
        }
    }

    // Enumerate every default pattern instance.
    public static IEnumerable<IMessagePattern> BuildDefaultPatterns()
    {
        // ----- Stealth ---------------------------------------------------
        yield return new RegexPattern(KnownPatterns.UserSneaking,      @"^Sneaking\.\.\.");
        yield return new RegexPattern(KnownPatterns.UserNotSneaking,   @"^You make a sound as you enter the room!");
        yield return new RegexPattern(KnownPatterns.UserSneakFailed,   @"^Attempting to sneak\.\.\.You don't think you're sneaking\.");
        yield return new RegexPattern(KnownPatterns.UserSneakInitiate, @"^Attempting to sneak\.\.\.$");
        yield return new RegexPattern(KnownPatterns.UserCantSneak,     @"^You may not sneak right now!");
        // UserHideFailed carries the suffix; UserHideInitiate is $-anchored so it
        // only matches the bare (outcome-ambiguous) attempt line. Stock prints a
        // space before the failure suffix; the optional space covers both realms.
        yield return new RegexPattern(KnownPatterns.UserHideFailed,     @"^Attempting to hide\.\.\. ?You don't think you are hidden\.");
        yield return new RegexPattern(KnownPatterns.UserHideInitiate,   @"^Attempting to hide\.\.\.$");
        // The Stock engine's own wording for a hide refused outright, and its wait
        // refusal (GAME_MECHANICS "Hiding — sneak vs hide, the hide state machine, and
        // search reveals").
        yield return new RegexPattern(KnownPatterns.UserHideRefused,
            @"^You (?:can't seem to move anywhere to hide|are too stunned to move anywhere to hide)!");
        yield return new RegexPattern(KnownPatterns.UserMustWait,       @"^You must wait before you may do that!");

        // ----- Room light ------------------------------------------------
        // Only the two "can't see" lines; prefix-anchored so trailing
        // punctuation / dash variants don't break the match.
        yield return new RegexPattern(KnownPatterns.RoomPitchBlack, @"^The room is pitch black");
        yield return new RegexPattern(KnownPatterns.RoomVeryDark,   @"^The room is very dark");
        // A readied light burning out. Anchored to "Your ... flickers and goes
        // out." so it can't collide with a quoted chat echo (which starts with a
        // speaker/quote, never "Your"). The item name is captured but unused — the
        // engine re-readies whatever spare it carries, not the same item by name.
        // Stock words the line per item: the torch flickers, a lantern or lamp runs
        // out of oil, the moon-lamp and the light ball have their own, and a light
        // with no message of its own answers "<item> is no longer lit!"
        // (GAME_MECHANICS "Light sources").
        yield return new RegexPattern(KnownPatterns.LightBurnedOut,
            @"^(?:Your .+ flickers and goes out\."
            + @"|Your lamp runs out of oil, and goes out\."
            + @"|The light in the moon-lamp flickers, and goes out\."
            + @"|Your light ball disappears out of existance\."
            + @"|[\w' -]+ is no longer lit!)$");

        // ----- Movement --------------------------------------------------
        // Every "you didn't move" reply folded into one alternation: the no-exit
        // line, the closed door/gate line, and ExitGateRefusals — among them the
        // three lines a level-capped room answers with, two level-cap phrasings
        // (room-scoped and exit-scoped) plus the permission refusal, which arrives
        // alongside the room-scoped one.
        //
        // These caps are realm-custom and absent from the stock 1.11p data, so
        // routing cannot know about them in advance — the client only ever learns
        // by being told. Without them the walker never learned the step failed and
        // simply stopped, stranding a return-to-loop at the gated exit (report
        // stock-20260913-233911). Deliberately distinct from the trainer's
        // "...too far to USE THE TRAINING provided here", which is not a move.
        //
        // The Stock engine's other exit refusals are in ExitGateRefusals. The engine
        // capitalises "Closed" when the door or gate is merely shut and prints
        // "closed" when it is locked (GAME_MECHANICS "Refused ("bonked") moves").
        yield return new RegexPattern(KnownPatterns.DirectionFailed,
            @"^(?:There is no exit in that direction!"
            + @"|The (?:door|gate) is [Cc]losed(?: in that direction)?!"
            + @"|There is a closed door in that direction!"
            + @"|" + ExitGateRefusals + ")");
        yield return new RegexPattern(KnownPatterns.BashFailed,
            @"^Your attempts to bash through fail!$");
        yield return new RegexPattern(KnownPatterns.HeardMovement,
            @"^You hear movement to the (?<direction>\w+)\.");
        // Left-behind disambiguators. "You can't seem to move anywhere!" fires
        // when a prevents-movement gamedata flag blocks us; "...too heavy to
        // move" fires when over-encumbered. A stunned follower gets "You are too
        // stunned to move anywhere!" before the same "no longer following" line
        // on Stock (GAME_MECHANICS "A follower who can't move is left behind").
        // The heavy form is anchored ^[^"]* so a quoted chat line (all
        // MajorMUD player chat is quoted) carrying the phrase can never
        // match — only the unquoted system line does.
        yield return new RegexPattern(KnownPatterns.MovementFailedStuck,
            @"^You (?:can't seem|are too stunned) to move anywhere!");
        // Rest / meditate refusals: poisoned (you can't rest or meditate while
        // poisoned), and meditating with mana already full.
        yield return new RegexPattern(KnownPatterns.RestRefusedSick,
            @"^You are too sick to (?:rest|meditate)!");
        yield return new RegexPattern(KnownPatterns.MeditateNotNeeded,
            @"^Meditation will not help at this time\.");
        // A roost keeper refusing a flight (GAME_MECHANICS "Gryphon roost flights"). The lines
        // open on the quote itself, where a player's speech opens on their name.
        yield return new RegexPattern(KnownPatterns.RoostNeverStood,
            @"^""You've never stood on that roost,"" the keeper says\.");
        yield return new RegexPattern(KnownPatterns.RoostFareShort,
            @"^""Twenty platinum,"" the keeper says, holding out a hand\.");
        // Anomaly's talk throttle (GAME_MECHANICS "Command rate limit (typing/sending too
        // fast)"): the line it turns away is never said.
        yield return new RegexPattern(KnownPatterns.TalkTooFast,
            @"^You are talking too fast\. Please wait a moment\.\s*$");
        // The game's own line only. Our telepath echo ("[HP=…]:/Boss @wait (too heavy
        // to move)") and a party member's unquoted telepath carry the phrase too, and
        // read as a refusal they restarted the wait each time it was sent, a flood
        // (report paradigm-20261028-190625).
        yield return new RegexPattern(KnownPatterns.MovementFailedHeavy,
            @"^You are too heavy to move(?: anywhere)?[.!]?\s*$");
        // Fully anchored to the standalone period form — a move made while
        // blind renders exactly this line and nothing else. The exclamation
        // onset ("You are blind!") ends in '!' so it can't match, and the
        // full-line anchor keeps a quoted chat echo of the phrase out.
        yield return new RegexPattern(KnownPatterns.BlindMoveStarved,
            @"^You are blind\.$");
        // Paradigm `rm` reply — "Location:      1,1729". The label is padded to a
        // column, so allow leading + inter-token whitespace; the trailing $ keeps
        // the "Regen Time:" / "Room Illu:" siblings (and any quoted chat echo) out.
        // Groups: [0]=map, [1]=room.
        yield return new RegexPattern(KnownPatterns.ParadigmLocation,
            @"^\s*Location:\s+(?<map>\d+),(?<room>\d+)\s*$");

        // ----- Failures --------------------------------------------------
        yield return new RegexPattern(KnownPatterns.CommandNoEffect, @"^Your command had no effect\.$");
        yield return new RegexPattern(KnownPatterns.NotADoorOrGate,  @"^That is not a door or a gate!");
        yield return new RegexPattern(KnownPatterns.CommandIgnored,  @"^You are typing too quickly - command ignored");
        yield return new RegexPattern(KnownPatterns.SlowDown,        @"^Why don't you slow down for a few seconds\?");

        // ----- Searching -------------------------------------------------
        // Failure wording differs by axis: cardinals use "to the <dir>"
        // ("north" / "northeast" / …); up/down instead say "above you" /
        // "below you" — no "to the", no direction word. The handler only
        // needs to know the search missed so it can retry, so this just has
        // to match; it captures nothing. (Both vertical forms confirmed on the
        // wire — report paradigm-20260714-121106 + user.) Miss the vertical
        // forms and up/down searches never retry.
        yield return new RegexPattern(KnownPatterns.UserSearchFailed,
            @"^You notice nothing different (?:to the \w+|above you|below you)");
        // Success wording also differs by axis: cardinals say "to the <dir>",
        // up/down say "upwards" / "downwards". The optional "to the " lets one
        // capture group hold the direction word either way.
        yield return new RegexPattern(KnownPatterns.UserSearchSucceeded,
            @"^You found an exit (?:to the )?(?<direction>\w+)!");
        // GAME_MECHANICS "Door and gate barriers in the room display". Duplicates
        // MovementRefusalDetector.ExitToDirectionChanged (same shape) because that
        // reads the line extractor directly, outside the router.
        yield return new RegexPattern(KnownPatterns.RoomExitOpenedOrClosed,
            @"^\s*The exit to the (?<direction>\w+) just (?<what>opened|closed)[.!]?\s*$",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.RoomConcealedPassageOpened,
            @"^\s*A concealed passage opens to the (?<direction>\w+)\.\s*$",
            options: RegexOptions.IgnoreCase);
        // A room-wide `sea` that turns up nothing concealed. AutoSearch releases
        // its walker hold on this instead of waiting out the settle window; a
        // fruitful search surfaces "You notice … here." (the room survey) instead.
        yield return new RegexPattern(KnownPatterns.SearchRevealedNothing,
            @"^Your search revealed nothing\.?\s*$");

        // ----- Combat ----------------------------------------------------
        yield return new RegexPattern(KnownPatterns.CombatStatus,
            @"^\*Combat (?<status>Engaged|Off)\*");
        // Target's character class includes an apostrophe — a spell-cast attack
        // phrase ("summon god's wrath upon <target>") sits inside this same
        // capture (the pattern only splits source/verb/target/damage, not
        // spell-name-vs-monster-name), and without it "You summon god's wrath
        // upon whale shark for 121 damage!" (the gwra alt-attack spell) never
        // matched at all — silently invisible to every UserHits subscriber
        // (round/monster-observation stats, the idle-stall watchdog's activity
        // clock, attack-cast confirmation) for the whole fight. Report
        // paradigm-20260914-055853: that blind spot, stacked with a round whose
        // monster line also went unrecognized (see MobAttacksYou below), read as
        // 6s of total silence and force-cleared a live combat gate.
        yield return new RegexPattern(KnownPatterns.UserHits,
            @"^(?<source>[\w]+) (?:critically )?(?:\w+) (?<target>[\w'\- ]+) for (?<damage>\d+) damage!");
        // Trailing punctuation varies per realm — real output uses ".", "!",
        // ",", and ";" depending on whether the miss line continues with a
        // dodge / parry / "but misses!" follow-up. Use a word boundary after
        // "you" so any non-letter delimiter classifies. A miss is worded per
        // attack: most swing "at you", a touch attack "reaches for you". Without
        // the second form a room of spirits that only missed never woke the
        // re-engage or the empty-room refresh (reports paradigm-20261003-194358,
        // paradigm-20261003-201253).
        yield return new RegexPattern(KnownPatterns.MobMisses,
            @"^The (?<target>[\w -]+) \w+ (?:at|for) you\b");
        yield return new RegexPattern(KnownPatterns.MobHits,
            @"^The (?<target>[\w -]+) \w+ you for (?<damage>\d+) damage!");
        // Their wordings are the set's; AppServices sets them once the set is known.
        yield return new RealmLinePattern(KnownPatterns.MobHitsNoDamage);
        yield return new RealmLinePattern(KnownPatterns.MobHitsOtherNoDamage);
        // Broad "the mob just attacked us" activity signal — see
        // KnownPatterns.MobAttacksYou. Matches "The <mob> <verb> you..." with any
        // (or no) tail, so a fight whose swings are armour-deflected or carry no
        // damage number still registers as combat activity for the idle-stall
        // watchdog. Not used for stats; deliberately broader than MobHits/MobMisses.
        // Keep "The " REQUIRED here — dropping it (tried for report
        // paradigm-20260914-055853) makes this match ordinary non-combat "<name>
        // <verb> you" lines too (party gives/tells/follows/thanks, and even the
        // player's own "A shimmering golden mist descends over you!" self-buff
        // line — all confirmed matches against real session logs), which
        // OnAnyCombatLine takes as proof combat is live: it force-sets InCombat
        // (blocking rest) and keeps the idle-stall watchdog's clock fed
        // indefinitely off unrelated chat, defeating the watchdog entirely.
        // KnownPatterns.UserDodges below is the correctly-scoped fix for the
        // no-article, blank-verb dodge shape that motivated this.
        yield return new RegexPattern(KnownPatterns.MobAttacksYou,
            @"^The [\w -]+ \w+ you\b");
        // Damage landing on US, article-optional so a monster with a proper name
        // counts — see KnownPatterns.IncomingDamage.
        yield return new RegexPattern(KnownPatterns.IncomingDamage,
            @"^(?!You )(?<source>.*?)\byou for (?<damage>\d+) damage!");
        // Something swinging at us, hit or miss, with the article optional so a
        // named monster counts — see KnownPatterns.IncomingAttack. Loose on
        // purpose and NOT safe alone. `source` captures a PREFIX of the
        // attacker ("bugbear" out of "bugbear captain swings at you"): name and
        // verb cannot be told apart here, and the consumer only compares it
        // with itself to spot a repeat, so a stable prefix is enough.
        yield return new RegexPattern(KnownPatterns.IncomingAttack,
            @"^(?!You )(?:The )?(?<source>[\w' -]+?) [\w' ]*?\bat you\b");
        yield return new RegexPattern(KnownPatterns.UserGainExperience,
            @"^You gain (?<exp>\d+) experience\.");
        // The local player's own swing missing. On the live realm a whiff
        // renders as the SAME first-person swing skeleton as a hit
        // ("You punch acid slime!") but WITHOUT the "for N damage" tail — there
        // is no literal word "miss". So we match a "You <verb> <target>!" line
        // and exclude the hit form with a negative look-ahead for "for N damage"
        // (which UserHits owns). [^!] body so the swing terminates at its own
        // "!". This shape also matches the older explicit wording
        // ("You swing at the kobold, but miss!"). It will additionally match
        // self-emotes that end in "!" ("You feel much better!"), so
        // CombatSessionTracker only counts a UserMisses line while combat is
        // engaged — see its CombatStatus gate.
        // "You negate <monster>'s cast of <spell>!" is Paradigm's line for shrugging
        // off a MONSTER's spell. It names our target and ends in "!", so it read as
        // our own swing: a miss in the stats, and a confirmed cast of our attack
        // spell toward its cast cap (report paradigm-20261003-194358). Excluded on
        // the "'s cast of" phrase, which no swing of ours carries.
        // Our own cast that its target negated or resisted is a miss of ours and a
        // cast toward its cap (user, 2026-10-17: "Count resists too"). Paradigm's
        // "You attempt to cast <spell> at <name>, but it's negated!" already fits the
        // "!" skeleton; Stock's resist line ends in "." and needs its own branch:
        // "You attempt to cast %s at %s, but the spell is resisted." Such a line about
        // a buff on a party member is not a miss; the trackers skip it.
        yield return new RegexPattern(KnownPatterns.UserMisses,
            @"^You (?:attempt to cast .+ at [\w' -]+, but the spell is resisted\.$|(?![^\n]*\bfor \d+ damage\b)(?![^\n]*'s cast of )[^!]+!)");
        // Local player dodges an incoming mob attack. The dodge line ("The
        // kobold thief lunges at you, but you dodge!") also
        // satisfies MobMisses, so CombatSessionTracker de-dupes by skipping
        // a MobMisses line that carries "dodge". Keyed on the "you dodge"
        // phrase, which is unique to a successful dodge.
        // "The " is optional: Paradigm's full-dodge wording drops the article
        // AND blanks the attack-verb slot entirely — "whale shark  at you, but
        // you dodge out of the way!" (confirmed on the wire across a couple
        // dozen distinct monster names, report paradigm-20260914-055853) — so
        // the source group alone has to carry the match. The mandatory "you
        // dodge" substring keeps this narrowly scoped to real dodges; unlike
        // KnownPatterns.MobAttacksYou (which stays "The "-required — see its
        // comment), dropping the article here doesn't open it up to ordinary
        // chat, since "you dodge" isn't something a tell/gossip/gives line says.
        yield return new RegexPattern(KnownPatterns.UserDodges,
            @"^(?:The )?(?<source>[\w -]+?) .*\byou dodge\b");

        // Third-party physical attacks — see KnownPatterns.OtherAttacksWithWeapon for
        // why these exist and why they stay narrow.
        //
        // Naming the weapon or body part the blow was made with is the reliable
        // physical marker ("with its teeth", "with their broadsword", "with their
        // shortbow"), and it's what keeps a projectile SPELL aimed at a partymate out
        // of this pattern — a spell line has no such tail. The optional middle group
        // carries a ranged attack's ammunition ("shoots an arrow at …").
        yield return new RegexPattern(KnownPatterns.OtherAttacksWithWeapon,
            @"^(?:The )?[\w' -]+? \w+(?: [\w' -]+?)? at [\w' -]+ with (?:its|their|his|her|the|an?) [\w' -]+[.!,;]");
        // A bare swing with no weapon named and nothing after the target ("Raijin
        // swipes at dark goblin archer!"). Anchored at end-of-line so it can't reach
        // into a longer line whose tail we haven't accounted for.
        yield return new RegexPattern(KnownPatterns.OtherSwingsAtTarget,
            @"^(?:The )?[\w' -]+? \w+s at [\w' -]+[.!]\s*$");
        // A monster's blow that names its weapon and its victim — see
        // KnownPatterns.MonsterWeaponBlow. "The " leads, as a monster's line does (a
        // player's never). The victim is "you" or a capitalized name, captured; the
        // pattern can't tell a party member's name from a stranger's, so its reader
        // (CombatManager) checks it against the party. No line with the word "at" is
        // taken: a swing "at you" is MobMisses', and "at <name> with …" is
        // OtherAttacksWithWeapon's. A damage line is MobHits' / UserHits'.
        yield return new RegexPattern(KnownPatterns.MonsterWeaponBlow,
            @"^The (?![^\n]*\bat\b)(?![^\n]*\bfor \d+ damage\b)[\w' -]+? \w+ (?<victim>you|[A-Z][\w']*) "
          + @"with (?:its|their|his|her) [\w' -]+[.!]\s*$");

        // Local-player death: the victim's own line for every death by damage,
        // the last life's included (GAME_MECHANICS "Death lines & the
        // miracle-save"). It names no killer. A suicide doesn't print it.
        yield return new RegexPattern(KnownPatterns.UserKilled,
            @"^You have been killed!\s*$");

        // "You don't see <X> here!" — target-gone signal. Trailing punctuation
        // tolerant — "!" canonical but some realms emit ".".
        // BOTH SPELLINGS. The realm prints "You do not see <X> here!" as well as
        // "You don't see <X> here!"; missing the first leaves CombatManager holding
        // a target the server denies, and DarkRoomCombatWatcher's AlreadyPresent
        // check then suppresses every reveal for that room. The same line answers a
        // cast at a hiding party member, so consumers check <X> with
        // RoomEntityClassifier.RefusalNamesMonster before acting.
        yield return new RegexPattern(KnownPatterns.TargetNotHere,
            @"^You do(?:n't| not) see (?<target>.+?) here[.!]\s*$");

        // Weapon-no-effect signals.
        yield return new RegexPattern(KnownPatterns.WeaponNoEffect,
            @"^Your weapon has no effect against this monster!");
        yield return new RegexPattern(KnownPatterns.FistsNoEffect,
            @"^Your (?:fists|feet) have no effect against this monster!");

        // ----- Spellcasting failures ------------------------------------
        // Cast outcomes that block further casts for the current round.
        // CastCoordinator subscribes to flag the engine's _castBlocked latch;
        // CastingDirector waits for the next CombatTick before retrying.
        yield return new RegexPattern(KnownPatterns.CastFizzled,
            @"^You attempt to cast (?<spell>.+?), but fail\.");
        // Somebody else's fizzle. Recognized only so it isn't staged as an
        // unrecognized line — nothing subscribes, because another player's failed
        // cast doesn't gate anything we do.
        yield return new RegexPattern(KnownPatterns.OtherCastFizzled,
            @"^[\w' -]+ attempted to cast (?<spell>.+?), but failed\.");
        yield return new RegexPattern(KnownPatterns.CastNoMana,
            @"^You do not have enough mana to cast that spell\.");
        yield return new RegexPattern(KnownPatterns.CastAlreadyThisRound,
            @"^You have already cast a spell this round!");
        yield return new RegexPattern(KnownPatterns.CastInterrupted,
            @"^You lost your concentration on the spell!");

        // Attack-spell immunity. Non-greedy capture stops at the first period
        // (no `$` — Multiline `$` won't match before `\r`). CombatManager marks
        // the species attack-spell-immune so the chooser skips the primary
        // attack spell.
        yield return new RegexPattern(KnownPatterns.SpellNoEffect,
            @"^Your spell has no effect on (?<target>.+?)\.");
        // The room-wide refusal names no target, so the pattern above never sees it.
        yield return new RegexPattern(KnownPatterns.SpellNoEffectInRoom,
            @"^Your spell has no effect in this room!");
        yield return new RegexPattern(KnownPatterns.BossEngageRefused,
            @"^You cannot engage (?:the )?(?<monster>.+?) again so soon! \((?<time>[\dsmhd ]+) remaining\)");
        yield return new RegexPattern(KnownPatterns.BossHealingBlocked,
            @"^A dark force prevents your healing magic here!");
        // The three room-facing fumble wordings on record; a confusion source with
        // its own message prints another, which joins this list once it's captured.
        yield return new RegexPattern(KnownPatterns.OtherFumbled,
            @"^(?<who>[\w' -]+?) (?:retches uncontrollably|fumbles about dazedly|looks around stupidly and foams at the mouth)!");

        // ----- Cash ----------------------------------------------------
        // Stock MajorMUD wording for cash on the ground. Singular form
        // (1 coin) drops the count entirely ("There is a gold piece
        // here."). Plural carries the count + currency word. Currency
        // word capture so CashManager can dispatch per-currency policy
        // without per-currency regexes.
        yield return new RegexPattern(KnownPatterns.CashOnGround,
            @"^There (?:is a (?<currency>\w+) piece|are (?<count>\d+) (?<currency2>\w+) pieces) here\.");
        // Pickup / drop / stash confirmations. The coin is named in full —
        // "copper farthings", "silver nobles", "gold crowns", "platinum
        // pieces", "runic coins" — NOT a generic "pieces", and the pickup line
        // carries no trailing period. The leading currency word is captured as
        // `\w+` (not a fixed keyword list) because a board can rename the runic
        // word per-BBS ("quatloos coins"); the denomination is actually pinned
        // by the trailing coin NOUN, so anchoring on the specific noun set
        // (farthing|noble|crown|piece|coin) is what keeps a shared-verb item
        // line ("You dropped a silver key.") from being misread as coin — item
        // pickups use "You took", but item drops / hides share the verb.
        // CurrencyNaming.Canonicalize maps the captured word back to a
        // denomination downstream. Coin nouns mirror InventoryManager's
        // currency regexes; the plural `s?` covers count==1 singulars
        // ("1 silver noble"). "piece" stays in the noun set so synthetic
        // "N gold pieces" fixtures still resolve.
        yield return new RegexPattern(KnownPatterns.CashPickedUp,
            @"^You pick(?:ed)? up (?:a (?<currency>\w+)|(?<count>\d+) (?<currency2>\w+)) (?:farthing|noble|crown|piece|coin)s?\b");
        yield return new RegexPattern(KnownPatterns.CashDropped,
            @"^You drop(?:ped)? (?:a (?<currency>\w+)|(?<count>\d+) (?<currency2>\w+)) (?:farthing|noble|crown|piece|coin)s?\b");
        yield return new RegexPattern(KnownPatterns.CashDropRefused,
            @"^You don't have (?:a (?<currency>\w+)|(?<count>\d+) (?<currency2>\w+)) (?:farthing|noble|crown|piece|coin)s? to (?:drop|hide)!");
        yield return new RegexPattern(KnownPatterns.CashHidden,
            @"^You hid (?:a (?<currency>\w+)|(?<count>\d+) (?<currency2>\w+)) (?:farthing|noble|crown|piece|coin)s?\b");
        // Corpse loot — "N <currency> drop to the ground." emitted
        // after the kill announce. Verb agreement is `drop` for plural
        // counts; tolerating `drops?` covers any singular-1 variant
        // the server might emit. CashFromKill is a separate pattern
        // (vs reusing CashOnGround) so each line shape stays
        // observable / documented; the CashManager handler funnels
        // both into the same policy dispatch.
        yield return new RegexPattern(KnownPatterns.CashFromKill,
            @"^(?<count>\d+) (?<currency>\w+) drops? to the ground\.");
        // Another player grabbing ground cash — "<Name> picks up some <coin>".
        // Count-less and NOT period-terminated, so it can't collide with the
        // period-terminated PlayerGets item line ("Bob picks up a sword."). The
        // coin group is the full plural ("gold crowns"); CashManager keys off the
        // leading denomination word and ignores non-cash "some <item>" matches.
        yield return new RegexPattern(KnownPatterns.CashPickedUpByOther,
            @"^(?<player>\w+) picks up some (?<coin>.+)$");

        // Realm-specific room survey — "You notice <list> here." with
        // cash entries (always first) + items. The single-line case
        // is matched here; multi-line wraps stitch back through
        // CashManager.AttachLineExtractor.
        yield return new RegexPattern(KnownPatterns.YouNoticeRoom,
            @"^You notice (?<list>.+?) here\.\s*$");

        // Party / room attack announce. Tolerates the bracketed-prompt prefix
        // ("[HP=100/MA=50]:") OR a bare colon prefix that some realms emit
        // before the name. Captures the announcer's name + the target.
        yield return new RegexPattern(KnownPatterns.PartyAttackAnnounce,
            @"^(?:\[[^\]]*\]:|:)*(?<player>\w+) moves to attack (?<target>.+?)\.");

        // Caster round action — "X moves to cast <spell> upon Y." The spell name is
        // skipped (non-capturing) and the target after "upon" is captured, so the
        // announcer + target stay positional like the melee form. Attack-last treats
        // this as an equivalent per-member "gone this round" announce.
        yield return new RegexPattern(KnownPatterns.PartyCastAnnounce,
            @"^(?:\[[^\]]*\]:|:)*(?<player>\w+) moves to cast .+? upon (?<target>.+?)\.");

        // Paradigm-only "already-active roomer" announce, seen on room entry when a
        // party member is mid-room-spell. Only the announcer is captured — there is no
        // target (a room commit hits everything). Attack-last treats it as a room commit.
        yield return new RegexPattern(KnownPatterns.PartyRoomPoised,
            @"^(?:\[[^\]]*\]:|:)*(?<player>\w+) is poised to assault the room!");

        // Another player attacking us. Ends in "!" where the announce for a monster
        // target ends in ".", so PartyAttackAnnounce never takes it for a target
        // named "you".
        yield return new RegexPattern(KnownPatterns.PlayerAttacksYou,
            @"^(?:\[[^\]]*\]:|:)*(?<player>\w+) moves to attack you!");

        yield return new RegexPattern(KnownPatterns.EvilWarningsRefusal,
            @"^To do this action, you must turn off your evil warnings\.");
        yield return new RegexPattern(KnownPatterns.PlayerAttackRefused,
            @"^(?<why>You have progressed too far to the evil side to do this action\."
          + @"|You have chosen a way of life which does not allow this action\."
          + @"|Such an attack would result in a very unbalanced combat round\.)");
        yield return new RegexPattern(KnownPatterns.RequiredToHitRefusal,
            @"^You are not using the required (?<kind>weapon|spell) to hit this monster!");
        yield return new RegexPattern(KnownPatterns.TrackWentFromHere,
            @"^(?<name>\w+) went (?<direction>[\w-]+) from here\.");
        yield return new RegexPattern(KnownPatterns.TrackFailed,
            @"^Your tracking skills fail you this time\.");

        // Guard/redirect announce — "<guard> moves to protect <protected>." A
        // guarded monster can't be attacked while a guard is present; the server
        // redirects the swing to the guard and emits this. Both names are monsters
        // (multi-word), so unlike the player "moves to attack" form the guard
        // capture is .+? not \w+. The line carries no trailing period in observed
        // output, so the terminator is optional.
        yield return new RegexPattern(KnownPatterns.MonsterMovesToProtect,
            @"^(?:\[[^\]]*\]:|:)*(?<guard>.+?) moves to protect (?<protected>.+?)\.?\s*$");

        // Room-entry arrival. Anchored on "in… from <dir>"
        // so a wide alternation of verbs (crawls, walks, slithers, lumbers,
        // teleports, materialises, …) is folded into a single \w+ capture.
        // Direction tolerates hyphens for "north-east" variants alongside the
        // canonical cardinals + "nowhere" (script spawn).
        // Tolerated phrasing variants, all verified in server output:
        //  • Preposition `in` or `into` — slow-creep verbs ("creeps in the
        //    room from nowhere.") use the locative `in` rather than `into`.
        //  • Optional " the room" — most lines carry it, but per-monster greet
        //    text (the GreetTXT field) drops it: "A cave bear lumbers in from
        //    the south!".
        //  • Optional "the " before the direction — greet-text arrivals say
        //    "from the south" where canonical lines say bare "from east".
        //  • Terminator `.` or `!` — greet-text arrivals end on a bang.
        // The leading (?!You notice ) guard keeps the sneak-arrival notice
        // ("You notice <name> sneaking in from the <dir>.") out of this pattern:
        // its greedy name capture would swallow "You notice <name>" and the
        // wire's monster hue would tag the sneaker a null-numbered Monster that
        // strands the Combat gate. SneakArrivalNotice handles that line instead.
        // Also the server's two generic arrivals, sent for a monster with no movement
        // sentence of its own: "<mob> moves into the from the <dir>." (the compass
        // form really does drop "room" — its "from above." / "from below." siblings
        // don't) and "<mob> just arrived from <dir|nowhere>.". Missed, the monster
        // never reached the roster; a lit room caught up on its next "Also here:",
        // a dark room never re-displays, so auto-combat never engaged it. "<name>
        // just arrived from …" is also a chat shape ("Bob just arrived from the
        // store."), so that branch requires a real direction word.
        // Some monsters "enter" instead: "A giant black ooze enters from north.", "A
        // giant war dog enters the room from the south.".
        yield return new RegexPattern(KnownPatterns.RoomEntryArrival,
            @"^(?!You notice )(?<name>.+?) (?:(?:\w+ in(?:to)?(?: the(?: room)?)?|enters(?: the room)?) from (?:the )?"
          + @"|just arrived from (?:the )?(?=(?:northeast|northwest|southeast|southwest|north|south|east|west|upwards|downwards|up|down|above|below|nowhere)[.!]))"
          + @"(?<direction>[\w-]+)[.!]\s*$");

        // Directionless spawn arrival — a monster bursting in with per-monster flavor
        // text and NO "from <dir>", e.g. "A slimeworm crashes through the ground into
        // the room!". The middle verb phrase is arbitrary and multi-word, so the name
        // can't be lifted out reliably; the only stable marker is the trailing "into
        // the room". Anchored to a leading article (how monster arrivals lead) + that
        // ending so it can't collide with the directional RoomEntryArrival above (which
        // ends in "from <dir>") or with chat / room-title lines. CombatManager keys a
        // room-refresh off it; no name group because nothing consumes one. The other
        // endings are the Stock monsters' own appear lines that carry neither "into the
        // room" nor a direction ("A shade materializes in the room.", "A dragon flies
        // down from above!", "A barrow wight steps out of the shadows!"), plus the
        // shade's follow line. Exact phrases, so a spell's flavour can't match.
        // A named monster — usually one on a regen timer — arrives without an article:
        // "Commander Markus walks into the room.". Any capitalized lead is taken for
        // that ending, bar our own "You …" and anything quoted or channel-prefixed.
        // The greater hellion's arrival is worded as the Champion of Blood's death.
        // Paradigm's Manaspring Source prints "A figure materializes from within the
        // swirling mana!" as its room spell summons; a mana wraith brought that way
        // has no arrival line of its own (report paradigm-20261022-174021).
        // Last, the monsters' own appear lines none of the shapes above read, taken
        // from the message table ("A mist of gold appears in front of you!", report
        // paradigm-20261025-011825): MonsterAppearLines.
        yield return new RegexPattern(KnownPatterns.RoomSpawnArrival,
            @"^(?:(?!You )[A-Z][^:""]* into the room"
          + @"|As the Champion of Blood falls, a tower of fire whirls about his body"
          + @"|(?:A|An|The) .+ (?:into the area"
          + @"|materializes (?:in the room|from the shadows|with a metallic shriek|soundlessly beside you|out of the shadows next to you"
          + @"|from within the swirling mana)"
          + @"|appears (?:in a blinding flash|in flash of light|in a burst of flame|from the waters|right behind you)"
          + @"|(?:flies|flaps) down from above|crashes through the wall|burrows in from the cavern wall"
          + @"|crawls out of the .+ corpse|steps out of the shadows|slithers out of the dark pool"
          + @"|arises from its place of rest|rises from its rest"
          // A monster that followed us in: "A sand worm crawls after you!".
          + @"|\w+ after you(?:[ ,].+)?))[.!]\s*$"
          + "|" + MonsterAppearLines.Alternation);

        // Reactive look-back — another player `look`ed at us. Wording is
        // user-confirmed (not in any imported game-data table); keyed on the
        // exact "<name> is looking at you." phrase. Name is a bare word (players
        // are single-token on the wire here). PlayerLookManager sends
        // `look <name>` back when Settings → Talk enables it.
        yield return new RegexPattern(KnownPatterns.PlayerLooksAtYou,
            @"^(?<name>\w+) is looking at you[.!]?\s*$");

        // Sneak-arrival notice — a player who failed a sneak into our room.
        // Monsters never emit this; RoomEntryWatcher classifies it Player
        // unconditionally (the line's wire colour is the monster hue and can't
        // be trusted here). The Stock engine words it "sneak in from the <dir>." /
        // "sneak in from above." / "from below.", with " (Dragging <name>)" before
        // the full stop when the sneaker drags someone; "sneaking in from" is the
        // wording on record, so both are read (GAME_MECHANICS "Observing another
        // player's failed sneak into your room").
        yield return new RegexPattern(KnownPatterns.SneakArrivalNotice,
            @"^You notice (?<name>\w+) sneak(?:ing)? in from (?:the )?(?<direction>[\w-]+)(?: \(Dragging [^)]+\))?[.!]\s*$");

        // Room-exit departure. Two confirmed shapes, both ending "… to <dir>":
        //  • Player drag-out — a fleeing player drags an engaged mob out of our
        //    room: "The orc rogue walks out of the room to the above!" / "dark
        //    goblin archer exits the room to the northeast." (verb + "the room").
        //  • Monster self-flee — an engaged mob breaks off and flees on its own:
        //    "The big forest spider scuttles out to the west!" ("<verb> out", no
        //    "the room"). Without this the Combat gate the fled mob held never
        //    drops and the "fighting" state sticks while the client swings at air.
        // The self-flee verb varies per monster (scuttles / skitters / slithers …),
        // so it's folded into \w+ exactly like the arrival line's verb capture —
        // the "out to <dir>" structure is the reliable anchor. Add alternates to
        // the drag-out branch if the game emits other "the room" verbs.
        // And the generic departure, the arrival's mirror: "<mob> just left to the
        // <dir>." / "just left upwards." / "just left downwards." (no "to the" on the
        // vertical pair). Missed, the engine kept swinging at a monster that had gone.
        // Same real-direction requirement — "I just left downtown." is chat.
        // Many monsters leave another way: "<verb> out of the room to <dir>." (creeps,
        // crawls, oozes, sneaks …), "<verb> off to the <dir>." (stomps, walks, flies,
        // "drags itself off"), "leaves to", "exits to", "follows a web to the". The
        // "off to" family reads like chat too ("Bob wanders off to the store."), so it
        // needs a real direction as well.
        yield return new RegexPattern(KnownPatterns.RoomEntryDeparture,
            @"^(?<name>.+?) (?:(?:\w+ out of the room|exits the room|\w+ out) to (?:the )?"
          + @"|(?:\w+ (?:itself )?off|leaves|exits|follows a web) to (?:the )?(?=(?:northeast|northwest|southeast|southwest|north|south|east|west|upwards|downwards|up|down|above|below)[.!])"
          + @"|just left (?:to (?:the )?)?(?=(?:northeast|northwest|southeast|southwest|north|south|east|west|upwards|downwards|up|down|above|below|nowhere)[.!]))"
          + @"(?<direction>[\w-]+)[.!]\s*$");

        // ----- Conversation ---------------------------------------------
        // Auction lines share gossip's shape ("X auctions: ...") and the user
        // wants them filtered under the same Gossip toggle in the Conversation
        // window, so we classify both under one id via alternation on the verb.
        yield return new RegexPattern(KnownPatterns.ConversationGossip,
            @"^(?<player>\w+) (?:gossips|auctions): (?<message>.+)");
        yield return new RegexPattern(KnownPatterns.ConversationBroadcast,
            @"^Broadcast from (?<player>\w+) ""(?<message>.+)""");
        yield return new RegexPattern(KnownPatterns.ConversationGangpath,
            @"^(?<player>\w+) gangpaths: (?<message>.+)");
        // Telepath: incoming + outgoing have different shapes — split into two ids.
        yield return new RegexPattern(KnownPatterns.ConversationTelepathIn,
            @"^(?<player>\w+) telepaths: (?<message>.+)");
        // The verb's capitalization varies between BBSes — some realms emit
        // "Sent". Use IgnoreCase so both spellings classify; we don't assume a
        // realm.
        yield return new RegexPattern(KnownPatterns.ConversationTelepathOut,
            @"^--- Telepath sent to (?<player>\w+) ---$",
            options: System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Yell: own + every form others' yells reach us in, as one regex; player group
        // empty for "You yell". Same room: `From X (Yelling): "…"`. A room away the
        // yeller is not named (`Someone yells from above|below|the <dir> "…"`) so the
        // game's own word "Someone" is the speaker (never null, which means us) and
        // `from` holds the game's words for where it came from ("above", "the north").
        // The bare "X yells" form is kept. Groups: [0] player, [1] from, [2] message.
        yield return new RegexPattern(KnownPatterns.ConversationYell,
            @"^(?:(?<player>\w+) yells|You yell|From (?<player>\w+) \(Yelling\):"
          + @"|(?<player>Someone) yells from (?<from>above|below|the \S+)) ""(?<message>.+)""");
        // Combined own + others, mirroring Yell: a third party emits
        // "X says ""…""" (player captured); the local character's own echo
        // is "You say ""…""" (player group empty → self). Splitting the
        // verb forms keeps "You" out of the player group so downstream
        // consumers (notably RemoteCommandManager) never treat the local
        // character's own speech as an inbound @-command.
        // A directed say inserts a "(to you)" / "(to Name)" clause between the
        // verb and the quote ("Tristian says (to you) ""…"""); the optional
        // non-capturing group swallows it so the directed reply still lands in
        // the say channel (and a directed @-command still routes) instead of
        // being dropped entirely.
        // Say, incl. the DIRECTED form `X says (to Target) "msg"` (a directed say is
        // seen by the target AND any third party in the room) — capture the target so
        // the conversation window can show `X (to Target): msg`.
        yield return new RegexPattern(KnownPatterns.ConversationLocal,
            @"^(?:(?<player>\w+) says|You say)(?: \(to (?<directed>[^)]+)\))? ""(?<message>.+)""");
        // Our OWN outgoing directed say — the server confirms only the target
        // (`--- Message Directed to X ---`), never the message; ChatRouter pairs it
        // with the typed `>X message` line to log `You (to X): message`.
        yield return new RegexPattern(KnownPatterns.ConversationDirectedSayOut,
            @"^--- Message Directed to (?<player>\w+) ---$",
            options: System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Paradigm's server PvP announcements. Every one leads with the
        // paradigm-specific "Server PvP Message: " literal — a kill is one form
        // ("X just killed Y!") but there are others — so match the prefix and
        // capture whatever body follows rather than the kill wording alone. The
        // prefix can't false-fire on stock realms; ChatRouter still realm-gates
        // it. The SERVER channel badge supplies the "who", so we drop the
        // redundant prefix and keep only the body.
        yield return new RegexPattern(KnownPatterns.ConversationServerPvp,
            @"^Server PvP Message: (?<message>.+)$");
        // Anomaly's own announcements: a boss's first kill in the realm, and the start
        // and end of its daily maintenance (its live cleanup). They come as game text,
        // not on the server's chat feed, and no player line starts with them.
        // The Stock engine's line for a sysop's message to one player (its `sys god`
        // commands); no player line starts with it.
        yield return new RegexPattern(KnownPatterns.ConversationGodsTell,
            @"^The gods tell you: (?<message>.+)$");
        yield return new RegexPattern(KnownPatterns.ConversationAnomalyNotice,
            @"^(?<message>REALM FIRST! .+ has been slain!|Daily maintenance is starting\.\.\.|Daily maintenance complete\.)$");
        // user-emote is distinguished purely by ANSI colour bytes the
        // LineExtractor strips, so it's omitted until attribute-aware matching
        // ships — see the class summary above.

        // ----- Action / Items -------------------------------------------
        yield return new RegexPattern(KnownPatterns.UserHides,
            @"^You hid (?<item>.*)\.");
        // PlayerGets: combined own + others via alternation. "You took N damage."
        // is the engine's damage report, not a pickup.
        yield return new RegexPattern(KnownPatterns.PlayerGets,
            @"^(?:(?<player>\w+) picks up|You took(?! \d+ damage[.!])) (?<item>.*)\.");
        yield return new RegexPattern(KnownPatterns.PlayerDrops,
            @"^(?:(?<player>\w+) drops|You dropped) (?<item>.*)\.");
        // Room-capacity refusal on a drop. Carries the item's FULL canonical name
        // even when the command abbreviated it (`drop pend` → "amethyst pendant"),
        // so it resolves against a pending drop the same way the confirmation does.
        yield return new RegexPattern(KnownPatterns.RoomDropRefused,
            @"^There is no room to drop (?<item>.*) here\.");
        // The same refusal for a `hide`: a room's hidden items have a cap of their
        // own, apart from the visible floor's.
        yield return new RegexPattern(KnownPatterns.RoomHideRefused,
            @"^There is no room to hide (?<item>.*) here\.");
        // Item names carry hyphens, apostrophes and full stops as well as letters
        // (half-plate corselet, scroll of god's wrath, scroll of prot. from evil).
        yield return new RegexPattern(KnownPatterns.UserEquipped,
            @"^(?:You are now wearing|You lit the) (?<item>[\w' .-]+)\.$");
        yield return new RegexPattern(KnownPatterns.UserEquipFailed,
            @"^You may not wear that item!$");
        yield return new RegexPattern(KnownPatterns.UserWieldFailed,
            @"^You may not use that weapon\.$");
        // The Stock engine's two other wear refusals: the item has no wear slot, or
        // every worn slot is in use. Neither is about who may wear the item, so they
        // are kept apart from UserEquipFailed, whose handler reads alignment into a
        // refusal. Group [0] is the item the first line names, empty for the second.
        yield return new RegexPattern(KnownPatterns.UserEquipCannotBeWorn,
            @"^(?:(?<item>[\w' .-]+) may not be worn!|You have no more room to wear that item!)$");
        yield return new RegexPattern(KnownPatterns.UserRemoved,
            @"^You have removed (?<item>[\w' .-]+?)(?: and extinguished it)?\.$");
        // Two more answers to a wear that put nothing on: no unworn copy of the item
        // is in the pack (the game echoes the name typed), and the piece in its place
        // is cursed (the game names that piece, not the one being put on).
        yield return new RegexPattern(KnownPatterns.UserEquipNotInPack,
            @"^You do not have (?<item>[\w' .-]+) left unequipped\.$");
        yield return new RegexPattern(KnownPatterns.UserEquipOccupantStuck,
            @"^You are already wearing (?<item>[\w' .-]+) and it may not be removed\.$");
        yield return new RegexPattern(KnownPatterns.HiddenItems,
            @"^You notice (?<items>.*)(?:\r\n| )");
        yield return new RegexPattern(KnownPatterns.ShopListHeader,
            @"^The following items are for sale here:$");
        // Buy / sell result lines (any currency, or "nothing"/"0 copper farthings").
        // The auto-buy / auto-sell engines advance their per-item transaction
        // pumps off these; the price tail is captured but the engines gate on the
        // live result, not a predicted price.
        yield return new RegexPattern(KnownPatterns.UserBuys,
            @"^You (?:just )?bought (?:(?<qty>\d+) )?(?<item>.+?) for (?<price>.+)\.$");
        yield return new RegexPattern(KnownPatterns.UserSells,
            @"^You (?:just )?sold (?<item>.+?) for (?<price>.+)\.$");
        yield return new RegexPattern(KnownPatterns.UserBuyFailed,
            @"^You cannot afford (?<item>.+)\.$");
        // The Stock engine's other answers to a `buy` that bought nothing: the
        // ware is out of stock, the shop has no such ware, and the two lines of
        // an item that can't be taken (more than can be carried, and the
        // engine's own refusal). The last two also answer a `get`, so a consumer
        // reads them only while a buy of its own is out (GAME_MECHANICS "Buy /
        // sell result lines"). Groups: [0] the ware named as out of stock, [1]
        // the words echoed as unknown; both empty for the two nameless lines.
        yield return new RegexPattern(KnownPatterns.UserBuyRefused,
            @"^(?:You cannot buy (?<item>.+) here!"
            + @"|(?<typed>.+) is not a known item\."
            + @"|You cannot carry that much!"
            + @"|A strange force stops you from getting this item\.)$");
        // A `buy` sent in a room that is no shop (and has no command of its own
        // for the word).
        yield return new RegexPattern(KnownPatterns.UserBuyNotInShop,
            @"^You cannot BUY if you are not in a shop!$");
        yield return new RegexPattern(KnownPatterns.UserSellRefused,
            @"^You cannot sell (?<item>.+) here\.$");

        // ----- Room -----------------------------------------------------
        // Room-parser consumer: before splitting `exits` on comma, strip the
        // [A-Z]\b. artifact — BBSes embed direction-shortcut overstrike that
        // survives the emulator.
        yield return new RegexPattern(KnownPatterns.RoomExits,
            @"^Obvious exits: [\w, ]+");

        // ----- Status ---------------------------------------------------
        // HP is signed so the prompt still matches while mortally wounded
        // ([HP=-4/MA=31]:) — a dropped character's prompt must not go unrecognised.
        yield return new RegexPattern(KnownPatterns.StatusLine,
            @"^\[HP=(?<hp>-?\d{1,4})(?:\/(?<type>MA|KAI)=(?<mana>\d{1,4}))?(?:\s\((?<statea>Resting|Meditating)\)\s)?\]:(?:\s\((?<stateb>Resting|Meditating)\))?");
        yield return new RegexPattern(KnownPatterns.UserExperience,
            @"^Exp: (?<exp>\d+) Level: (?<level>\d+) Exp needed for next level: (?<need>\d+) \((?<req>\d+)\) \[(?<percent>\d+)%\]");
        yield return new RegexPattern(KnownPatterns.UserProfile,
            @"^(?:Recent Deaths:|Location:)");
        yield return new RegexPattern(KnownPatterns.UserEncumbrance,
            @"^Encumbrance:\s+\d+");

        // ----- Player presence ------------------------------------------
        yield return new RegexPattern(KnownPatterns.PlayerDisconnects,
            @"^(?<player>\w+) just disconnected!!!\.");
        // Clean logoff via the in-game hangup command. Distinct from the
        // BBS-level "[Account] logs OFF" signal — that one's account-name
        // keyed and we have no reliable account→character mapping at the
        // observation layer, so we deliberately don't pattern-match it
        // here. The "just hung up" line is the player-name-keyed form we
        // can act on; some BBSes disable it but when it's on we use it.
        yield return new RegexPattern(KnownPatterns.PlayerHungUp,
            @"^(?<player>\w+) just hung up!!!\.?");
        // Anomaly prints "<name> has rerolled and left the Realm." when a player deletes
        // the character; it is a departure like any other, and PlayerRerolled reads it
        // as the character being gone too.
        yield return new RegexPattern(KnownPatterns.PlayerExits,
            @"^(?<player>\w+) (?:just|has rerolled and) left the Realm\.");
        yield return new RegexPattern(KnownPatterns.PlayerRerolled,
            @"^(?<player>\w+) has rerolled and left the Realm\.");
        yield return new RegexPattern(KnownPatterns.PlayerEnters,
            @"^(?<player>\w+) just entered the Realm\.");
        // Another player materialising in our room by teleport — a recall
        // spell or a party-splitting chime/CMD teleport. Distinct from the
        // directional "walks in" arrival: teleport arrivals carry no
        // direction, so a party reform waiting on a member's arrival keys off
        // this line to time its re-invite (inviting before the member has
        // flashed in draws "You don't see X here!" and the invite is lost).
        yield return new RegexPattern(KnownPatterns.PlayerTeleportsIn,
            @"^(?<player>\w+) appears in a blinding flash of light!");

        // Room-occupant list — fires on every room render that includes
        // visible non-mob players. Single capture group holds the full
        // comma-separated list (with optional "and" Oxford-comma form);
        // the consumer (AutoPartyManager) splits the list itself so we
        // don't have to express alternation N-ways in the regex.
        // Examples observed: "Also here: Raijin." (single),
        // "Also here: Foo, Bar." (two), "Also here: Foo, Bar and Baz."
        // (three with Oxford-and).
        yield return new RegexPattern(KnownPatterns.RoomAlsoHere,
            @"^Also here: (?<players>.+?)\.\s*$");

        // Incoming party invite from another player. Real Playpen BBS
        // wording (verified live, 2026-06-01): "MudPlay has invited you
        // to follow him."
        //
        // MajorMUD gender vocabulary — apply consistently when adding
        // future patterns that involve subject/object pronouns:
        //   * Player characters: male | female (him / her only).
        //   * Monsters: male | female | neuter (him / her / it).
        // Party invites are always player→player so the alternation
        // here is just him/her. Monster-flavour patterns (combat
        // misses, mob taunts, etc.) need the third arm.
        yield return new RegexPattern(KnownPatterns.PartyInviteReceived,
            @"^(?<player>\w+) has invited you to follow (?:him|her)\.?\s*$");

        // ----- Party ----------------------------------------------------
        // Real-BBS-verified patterns. Two distinct follow-direction signals:
        //   - "X started to follow you."     ⇒ X joined OUR party (we lead)
        //   - "You are now following X."     ⇒ WE joined X's party (X leads)
        // Stop-following alternation covers both observed wordings.
        yield return new RegexPattern(KnownPatterns.PartyFollowsYou,
            @"^(?<player>\w+) started to follow you\.");
        yield return new RegexPattern(KnownPatterns.PartyYouFollowing,
            @"^You are now following (?<player>\w+)\.?$");
        // The line a follower's `par` opens with, ahead of the roster header: the
        // game's own word that we follow someone (GAME_MECHANICS "`par` output
        // block"). A player who follows nobody isn't printed it.
        yield return new RegexPattern(KnownPatterns.PartyParFollowing,
            @"^You are following (?<player>[A-Z]\w*)\.\s*$");
        // Party-follow drag — the game moved us one room in the leader's wake and
        // prints " -- Following your Party leader <dir> --" just before the new
        // room display. Longest direction alternatives first so "northeast" can't
        // be shortened to "north". Captures the direction so FollowMoveObserver can
        // feed it to RoomTracker as the move a dragged follower never typed.
        yield return new RegexPattern(KnownPatterns.PartyFollowMove,
            @"^\s*--\s*Following your Party leader\s+(?<dir>northeast|northwest|southeast|southwest|north|south|east|west|up|down)\s*--\s*$");
        // `set follow`, read off the `pro` sheet's row and the command's two replies.
        yield return new RegexPattern(KnownPatterns.FollowModeRow,
            @"^Follow Mode:\s+(?<mode>Blind|Normal)\s*$");
        yield return new RegexPattern(KnownPatterns.FollowModeSetBlind,
            @"^You will only see the fact that you have moved when following\.");
        yield return new RegexPattern(KnownPatterns.FollowModeSetNormal,
            @"^You will see your normal room descriptions when following\.");
        yield return new RegexPattern(KnownPatterns.PartyStopsFollowing,
            @"^(?<player>\w+) (?:stops following you|has stopped following you)\.?");
        yield return new RegexPattern(KnownPatterns.PartyLeftBehind,
            @"^(?<player>\w+) is no longer following you\.?\s*$");
        // Outbound-invite confirmation — the server echoes this every
        // time we (or AutoPartyManager / RemoteCommandManager invite
        // handler) sends `invite X` on the wire. PartyManager adds an
        // IsInvited row for X on this line so the user sees the
        // pending invitee in PartyWindow before they accept.
        yield return new RegexPattern(KnownPatterns.PartyYouInvited,
            @"^You have invited (?<player>\w+) to follow you\.?$");
        // par-header — MajorMUD actually labels it "The following people
        // are in your travel party:" (not "Party Status:" which was my
        // earlier guess). Anchors PartyManager's stateful row parser.
        yield return new RegexPattern(KnownPatterns.PartyHeader,
            @"^The following people are in your travel party:");
        // "<Name> is dead." — what everyone else in the room sees when a player
        // dies, party member or not (GAME_MECHANICS "Death lines & the
        // miracle-save"). No line names the killer, and no other third-person
        // death line exists. It is not party-specific, so every consumer scopes it
        // to a name on our roster; a monster's own death sentence that ends the
        // same way ("…, and is dead.") has more than one word ahead of it and
        // isn't read as a name.
        yield return new RegexPattern(KnownPatterns.PartyMemberDied,
            @"^(?<player>\w+) is dead\.\s*$");
        // "<Name> drops to the ground!" — a player hit 0 HP and is mortally
        // wounded (down, bleeding out, not yet dead). Room/party-side signal;
        // everyone present sees it, the dropper with their own name. Distinct
        // from the corpse-cash "N silver drop to the ground." (two leading tokens,
        // verb "drop", trailing period) so the two never collide. AllyDroppedHandler
        // scopes the reaction to a party / recently-partied ally.
        yield return new RegexPattern(KnownPatterns.PartyMemberDropped,
            @"^(?<player>\w+) drops to the ground!");
        // "You have aided <Name>, ..." — our first-aid landed on a downed ally;
        // they're back to positive HP. Group 1 captures the aided ally's name.
        yield return new RegexPattern(KnownPatterns.UserAidedAlly,
            @"^You have aided (?<player>\w+),");
        // "<Leader> is dragging you around." — the dragged (mortally-wounded)
        // character's per-move view of being hauled around by a party member's
        // `drag <name>`. Group 1 = the dragger's given name.
        yield return new RegexPattern(KnownPatterns.PartyDraggedAround,
            @"^(?<leader>\w+) is dragging you around\.?\s*$");

        // ----- Party dissolution (Playpen-verified, 2026-06-01) ---------
        // Three signals that should evict members / wipe the party.
        // Verified live by uninviting Raijin from MudPlay's party — the
        // game emits the first two from the leader's side and the
        // third + "no longer following" from the follower's side.
        //
        //   "Raijin has been removed from your followers."
        //     ⇒ leader's view of an uninvite (or self-leave). Remove X.
        //   "You are no longer following MudPlay."
        //     ⇒ follower's view of the leader uninviting us, OR our own
        //        `unfollow` command. Remove X from the roster.
        //   "You are not in a party at the present time."
        //     ⇒ authoritative dissolution — wipe the whole party.
        yield return new RegexPattern(KnownPatterns.PartyFollowerRemoved,
            @"^(?<player>\w+) has been removed from your followers\.?\s*$");
        yield return new RegexPattern(KnownPatterns.PartyYouNoLongerFollowing,
            @"^You are no longer following (?<player>\w+)\.?\s*$");
        yield return new RegexPattern(KnownPatterns.PartyDissolved,
            @"^You are not in a party at the present time\.?\s*$");
        yield return new RegexPattern(KnownPatterns.PartyMustBeInvited,
            @"^You must be invited first!\s*$");

        // ----- Per-member rank changes (Playpen-verified, 2026-06-02) ---
        // When another party member reranks, the game prints one of three
        // phrasings depending on which rank they moved to. The "middle"
        // form drops the word "rank" ("...to the middle of your group");
        // the "front"/"back" forms keep it ("...to the front rank in your
        // group" / "...to the back rank in your group"). Capture the rank
        // word so PartyManager can update PartyMember.Rank live without
        // waiting for the next par poll.
        //
        // Player name is given/first only — matches PartyManager's
        // GivenNameOf roster matching.
        yield return new RegexPattern(KnownPatterns.PartyMemberRankChanged,
            @"^(?<player>\w+) just moved to the (?<rank>front|middle|back) (?:rank in|of) your group\.?\s*$");
        // Self's own rerank confirmation. No name to capture — applies to
        // the local character row. Phrasing is consistently "ranks of"
        // across all three (front/middle/back).
        yield return new RegexPattern(KnownPatterns.PartySelfRankChanged,
            @"^You have moved to the (?<rank>front|middle|back) ranks of your group\.?\s*$");
        // The game turning a rank command down, as the Stock DLL words it. The
        // two-space gap after "rank." is the game's; any run of spaces matches.
        yield return new RegexPattern(KnownPatterns.PartyRankRefused,
            @"^(?:You may not enter the backrank of your own party\.|You may not leave your current rank in your own party\."
            + @"|You are the only one in the (?:front|back) rank\.\s+You may not leave\."
            + @"|There would not be enough people left in the frontrank if you did that\.)\s*$");
        // "X stops to rest." — third-person rest observation. Given-name only
        // (matches roster matching); the handler scopes it to party members.
        // Self's own action reads "You stop to rest." (different verb), so this
        // never matches our own row.
        yield return new RegexPattern(KnownPatterns.PartyMemberRestObserved,
            @"^(?<player>\w+) stops to rest\.?\s*$");
        // "X kneels to meditate." — the meditate counterpart, same shape and scoping.
        yield return new RegexPattern(KnownPatterns.PartyMemberMeditateObserved,
            @"^(?<player>\w+) kneels to meditate\.?\s*$");

        // ----- Main menu (BBS-customisable but options are stable) -----
        // The "Enter the Realm" row is the universal signature — every
        // BBS keeps the [E] option on the main menu even when banners,
        // version strings and prompt text differ. The bracket-letter-
        // period-space-text format is unique to the main menu (in-game
        // status lines, room descriptions, chat etc. don't share it).
        yield return new RegexPattern(KnownPatterns.MainMenuEnterRealm,
            @"^\[E\]\s*\.\s*Enter the Realm\b");

        // Realm-exit confirmation — MajorMUD prints this the moment the
        // character is saved and out of the game on exit. Anchored on the
        // stable prefix only; boards customise the trailing "leave comments
        // in E-mail to Sysop" tail. This is the CleanupLogoutOrchestrator's
        // "we're safely out — drop the carrier" signal, robust to whatever
        // door/BBS menu the exit lands on afterward.
        yield return new RegexPattern(KnownPatterns.RealmExitSaved,
            @"^Your character has been saved\b");

        // The exit command's wait, and what the game answers a command sent during
        // it (GAME_MECHANICS "Realm exit / logoff sequence").
        yield return new RegexPattern(KnownPatterns.RealmExitMeditation,
            @"^You will exit after a period of silent meditation\.");
        yield return new RegexPattern(KnownPatterns.RealmExitWaiting,
            @"^You may not perform any commands while waiting to exit!");
        // An attack (or, on Stock, `break`) called the wait off: still in the game.
        // The wait's dots are printed without a line end, so with nothing typed
        // during the wait the line can arrive on the end of their row.
        yield return new RegexPattern(KnownPatterns.RealmExitInterrupted,
            @"^\.*Your meditation has been interrupted - you may not exit now!");
        // The first of the two lines a Stock board prints on the entry after a
        // hang-up it didn't let go free.
        yield return new RegexPattern(KnownPatterns.HangupLoginNotice,
            @"^Last time you were on, you disconnected while playing\.");
        // The wait is counted out as a row of dots, built up one at a time, on both
        // realms.
        yield return new RegexPattern(KnownPatterns.RealmExitDots, @"^\.{2,}$");

        // Marker for the train-stats menu's "Point Cost Chart" panel
        // header. NOT anchored to line start/end — the panel sits in the
        // upper-right of the menu and shares its terminal row with the
        // left-side "MAJOR MUD Character Creation" box, so the
        // LineExtractor emits a single row containing BOTH titles plus
        // box-drawing chrome. Anchored matching missed entirely. The
        // outbound-`train stats` gate in TrainerMenuTracker is the real
        // defence against chat false positives — a chat line embedding
        // "Point Cost Chart" within 5 s of someone sending `train stats`
        // is essentially impossible in practice.
        yield return new RegexPattern(KnownPatterns.MenuTrainerStatsMarker,
            @"Point Cost Chart");

        // ----- Suicide password flow patterns -----------------------------
        // All anchored to the line start so a chat / gossip line embedding
        // the phrase can't trigger them. SuicidePasswordTracker layers
        // additional context on top — it only acts on these when it knows
        // we're actively in a flow (user just sent `set s*` or `suicide`).
        yield return new RegexPattern(KnownPatterns.SuicidePromptOldPassword,
            @"^Enter the current password:");
        yield return new RegexPattern(KnownPatterns.SuicidePromptNewPassword,
            @"^Enter New Password:");
        yield return new RegexPattern(KnownPatterns.SuicidePromptUseSuicide,
            @"^Enter your suicide password:");
        // Two observed variants of the rejection line on Playpen:
        //   "Invalid password specified."  — `suicide` use-form with wrong password
        //   "Invalid password!"            — `set suicide` with wrong CURRENT password
        // Match anything starting with "Invalid password" followed by a
        // non-word boundary so any future realm variant
        // ("Invalid password?" / "Invalid password — try again" / etc.)
        // still disarms the sniffer + unlocks the gate.
        yield return new RegexPattern(KnownPatterns.SuicideInvalidPassword,
            @"(?i)^Invalid password\b");
        yield return new RegexPattern(KnownPatterns.SuicideNotSet,
            @"^You do not have a suicide password set\.");
        // Playpen renders the success line as "Password changed"
        // (lowercase 'c'); previous regex required capital C and
        // silently failed to match, so the encrypted blob never landed
        // on the profile and the Settings → BBS suicide-password row
        // stayed hidden. Use the case-insensitive inline flag so any
        // realm variant ("Password CHANGED" / "Password Changed" /
        // "Password changed") commits the captured candidate.
        yield return new RegexPattern(KnownPatterns.SuicidePasswordChanged,
            @"(?i)^Password Changed\b");
        // Same tolerance for the negative form — the existing literal
        // happened to match Playpen's casing, but a future realm
        // tweak shouldn't break commit suppression silently.
        yield return new RegexPattern(KnownPatterns.SuicidePasswordNotChanged,
            @"(?i)^Password NOT changed\b");
        // Successful suicide → the character is rerolled (deleted, recreated
        // fresh at level 1). The realm's own suicide password dies with the
        // old character, so we wipe our stored copy; the Spell Book's
        // obtained set is cleared too (a fresh character has learned nothing).
        yield return new RegexPattern(KnownPatterns.Reroll,
            @"(?i)^After a LONG thought, you take your own life");
        // Learn-scroll signal — reading a spell scroll teaches its spell. A
        // trainer teaches through a textblock's `learnspell`, whose line is the
        // same sentence without the "read <scroll> and" part ("You learn the
        // spell chaos shield."). Group 1 is the spell's full Name ("harm"), NOT
        // the short cast code, so it resolves through
        // SpellbookState.MarkObtainedByName. Lazy capture so the terminating
        // period isn't swallowed.
        yield return new RegexPattern(KnownPatterns.LearnSpell,
            @"(?i)^You (?:read .+ and )?learn the spell (.+?)\.\s*$");
        // ParaMud's teaching-item wording — `read <item>` on a spellbook item
        // confirms with "You add <name> to your spellbook!". Same signal as the
        // learn-scroll line; group 1 is the full Name (resolved through
        // MarkObtainedByName). Requiring "to your spellbook" keeps unrelated
        // "You add <x> to your pack." lines from matching.
        yield return new RegexPattern(KnownPatterns.LearnSpellFromItem,
            @"(?i)^You add (.+?) to your spellbook!?\s*$");
        // Reading a scroll for a spell already known. It names neither the scroll
        // nor the spell, so only whoever sent the `read` can say which it was.
        yield return new RegexPattern(KnownPatterns.LearnSpellAlreadyKnown,
            @"(?i)^You realize that you already know this scroll!\s*$");

        // ----- Trap-disarm flow ------------------------------------------
        // Direction capture is the LONG form (north / northeast / up /
        // etc.) since that's what the game's first-person output uses.
        // TrapDisarmManager normalises both sides to short form ("n",
        // "ne", "u") for the matching key.
        yield return new RegexPattern(KnownPatterns.TrapFoundInSearch,
            @"^You found a trap to the (?<dir>\w+)!?\s*$");
        yield return new RegexPattern(KnownPatterns.TrapNoneInSearch,
            @"^You notice nothing different to the (?<dir>\w+)\.?\s*$");
        yield return new RegexPattern(KnownPatterns.TrapDisarmedSuccess,
            @"^You successfully disarmed the trap to the (?<dir>\w+)\.?\s*$");
        // A failed disarm sets the trap off (and hurts). Each trapped exit names
        // its own failure message in the map data, and the imported rooms don't
        // carry that link, so every wording the Stock 1.11p map uses is listed
        // here; they apply on both realms. None names a direction:
        // TrapDisarmManager only reads them while its own disarm is pending.
        yield return new RegexPattern(KnownPatterns.TrapDisarmTriggered,
            @"^(?:You try to disarm the trap, but instead trigger it"
            + @"|You try and disarm the trap, but trigger it"
            + @"|You attempt to disarm the trap, but trigger it instead"
            + @"|Your attempts to disarm the trap trigger it instead"
            + @"|Your hands fail you at disarming the trap and you trigger it instead"
            + @"|Your sloppy attempts at disarming the trap fail, an axe slices into you"
            + @"|You fail to disarm the trap, and blades sweep out and slice you"
            + @"|You fail to disarm the hidden release, and spikes stab into you"
            + @"|You attempt to disarm the trap, and a huge stone block crushes you"
            + @"|As you fiddle with the wire, large stones pound down on you from above"
            + @"|You cut the wrong wire and a log slams into you"
            + @"|You trigger the trap, and a large spear shoots out"
            + @"|You trigger the trap, and two stone slabs spring out and crush you"
            + @"|You trip a hidden wire, and a huge spear shoots out and stabs you"
            + @"|Spikes jut out and stab you as you trigger the trap"
            + @"|Spikes shoot out of the wall and stab you viciously"
            + @"|An arrow shoots out of the wall and strikes you)!?\s*$");
        // Stock's one disarm-failure line, which also answers a direction with no
        // trap — see TrapDisarmManager.OnDisarmFailedAny.
        yield return new RegexPattern(KnownPatterns.TrapDisarmFailedAny,
            @"^You failed to disarm any trap to the (?<dir>\w+)\.?\s*$");
        // Paradigm's answer for a trap that's already down. Names no direction, so
        // TrapDisarmManager only reads it while its own disarm is pending.
        yield return new RegexPattern(KnownPatterns.TrapAlreadyDisarmed,
            @"^The trap is already disarmed\.?\s*$");

        // ----- Door handling --------------------------------------------
        // Single-shot match — DoorOpenManager runs one request at a time,
        // so we don't need direction capture in the match. Both "door"
        // and "gate" nouns covered.
        yield return new RegexPattern(KnownPatterns.DoorBashSuccess,
            @"\bbashed the (?:door|gate) open\b");
        yield return new RegexPattern(KnownPatterns.DoorBashFailure,
            @"\battempts? to bash through fails?\b");
        // The server won't let us bash at all (Stock DLL _cmd_bash): no weapon in
        // hand, or no bash ability. Retrying can't help.
        yield return new RegexPattern(KnownPatterns.DoorBashRefused,
            @"^You (?:need a weapon to bash with|don't know the first thing about bashing)!$");
        // Picklock success. The live stock wording is PAST tense —
        // "You successfully unlocked the door." — which is the same phrasing the
        // use-key path emits (DoorKeyUnlockSuccess). Both patterns match that
        // line and the FSM disambiguates by state (OnPickSuccess acts only in
        // WaitingPick, OnKeyUnlockSuccess only in WaitingUseKey). Present-tense
        // "unlock(s)" is kept for realms that phrase it that way. Matching only
        // present tense left the pick success unseen, stranding the FSM in
        // WaitingPick (report stock-20260730-182812).
        yield return new RegexPattern(KnownPatterns.DoorPickSuccess,
            @"\bsuccessfully unlock(?:s|ed)? the (?:door|gate)\b",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.DoorPickFailure,
            @"\b(?:lockpicking )?skill fails you\b");
        yield return new RegexPattern(KnownPatterns.DoorPickNotLocked,
            @"\b(?:door|gate|exit|passage) (?:was|is) not locked\b");
        // Open confirmation. The live stock reply to `open <dir>` is
        // "You open the door." — NOT "The door is now open." (kept as an
        // alternative for realms/contexts that phrase it that way). Without the
        // "you open the" form the FSM stalled in WaitingOpen after a pick/key
        // unlock, since the open was never confirmed (report
        // stock-20260730-182812).
        yield return new RegexPattern(KnownPatterns.DoorOpenedNow,
            @"\byou open the (?:door|gate)\b|\b(?:door|gate) is now open\b",
            options: RegexOptions.IgnoreCase);
        // Both tenses. `open <dir>` on a door someone already opened answers "The
        // door WAS already open." — past tense — and matching only "is already open"
        // left that reply unrecognised, so the FSM sat in WaitingOpen until it timed
        // out and failed the step with "door open failed" on a door that was plainly
        // open (report stock-20260913-232235).
        yield return new RegexPattern(KnownPatterns.DoorAlreadyOpen,
            @"\b(?:door|gate) (?:is|was) already open\b",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.DoorIsLocked,
            @"\b(?:door|gate) is locked\b");
        // "You successfully unlocked the door/gate" — after `use <key> <dir>`.
        // Distinct id from DoorPickSuccess so the FSM can branch on which
        // verb produced the unlock (pick goes to open; use-key also goes
        // to open, but the source state determines the next step).
        yield return new RegexPattern(KnownPatterns.DoorKeyUnlockSuccess,
            @"\bsuccessfully unlocked the (?:door|gate)\b",
            options: RegexOptions.IgnoreCase);
        // A `use <key> <dir>` that found no key: Stock's `You don't have %s.` and
        // Paradigm's `You do not have green metal key.` (report
        // paradigm-20261018-192819), plus older coarse forms; or the wrong key,
        // `The %s doesn't seem to fit that lock.`. The manager only consults it
        // during WaitingUseKey, and takes a "have" form only when it names the key.
        yield return new RegexPattern(KnownPatterns.DoorKeyUnknown,
            @"^(?:You have no |You don'?t have |You do not have |Nothing happens)|^The .+ doesn't seem to fit that lock\.?$",
            options: RegexOptions.IgnoreCase);
        // A key's last charge spent: the key's own message, which is
        // `The key breaks and crumbles apart.` for most keys, or the engine's
        // fallback naming the item (GAME_MECHANICS "Item charges (`Uses` /
        // `UseCount`)"). Either way the key has left the pack.
        yield return new RegexPattern(KnownPatterns.DoorKeyUsedUp,
            @"^(?:The key breaks and crumbles apart\.|It's uses gone, .+ disappears from your inventory!)$");

        // Winch pull results (CONFIRMED Paradigm wording). Success = the winch winds
        // up ("...and it begins to turn!"); the gate it controls opens a beat later.
        // Failure = "...but it does not budge." — a retry, not a give-up.
        yield return new RegexPattern(KnownPatterns.WinchTurned,
            @"\bwinch\b.*\bbegins to turn\b",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.WinchWontBudge,
            @"\bwinch\b.*\bdoes(?:n'?t| not) budge\b",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.WinchDrawbridgeLowered,
            @"\bdrawbridge lowers\b",
            options: RegexOptions.IgnoreCase);
        yield return new RegexPattern(KnownPatterns.WinchEnemiesPresent,
            @"^\s*You cannot do that while there are enemies present!\s*$",
            options: RegexOptions.IgnoreCase);

        // "You see <name> attempt to bash the door to the <dir>." — another
        // player (possibly our party leader) failing to force a door. Name
        // is the actor's given name; direction is the full word.
        yield return new RegexPattern(KnownPatterns.PlayerDoorBashAttempt,
            @"^You see (?<name>.+?) attempt to bash the door to the (?<dir>north|south|east|west|northeast|northwest|southeast|southwest|up|down)\.");

        // ----- Alignment -------------------------------------------------
        // "A dark cloud passes over you" — the local character's alignment
        // shifted toward evil (an evil-point gain). Prefix-anchored so a
        // quoted chat line carrying the phrase can't trigger it.
        // AlignmentTracker flags the Character Workshop's alignment stale
        // until the next `who` refresh.
        yield return new RegexPattern(KnownPatterns.AlignmentDarkCloud,
            @"^A dark cloud passes over you");
        // The band changed and the game stripped gear it can't wear, one line per
        // item; and a victim's `forgive` refunding evil points. Both mean our
        // recorded alignment is out of date (GAME_MECHANICS "How your alignment
        // moves during play").
        yield return new RegexPattern(KnownPatterns.AlignmentGearRemoved,
            @"^Your (?<item>.+) has been removed\.\s*$");
        yield return new RegexPattern(KnownPatterns.AlignmentForgiven,
            @"^The gods have forgiven you for your action\.");
        // Paradigm's `pro` rows: our exact evil points and the `set mineps` floor.
        yield return new RegexPattern(KnownPatterns.AlignmentEvilPoints,
            @"^EPs:\s+(?<ep>-?\d+(?:\.\d+)?)\s*$");
        yield return new RegexPattern(KnownPatterns.AlignmentMinEvilPoints,
            @"^(?:Min\. EPs:\s+|Minimum EPs set to\s+)(?<min>-?\d+(?:\.\d+)?)\s*$");

        // ----- Training --------------------------------------------------
        // "You hand over 1 gold crown and you receive training to attain
        // level 3." — `train` level-up confirmation; group 1 = attained level.
        // Auto-train uses this to detect the level-up + drive the CP plan.
        yield return new RegexPattern(KnownPatterns.TrainAttainLevel,
            @"^You hand over .+ and you receive training to attain level (?<level>\d+)");

        // Paradigm/ParaMud variant: "You hand over 350 copper farthings to train
        // to the next level!" — a successful train with NO attained-level number.
        // Mutually exclusive with the stock line above (that one says "and you
        // receive training to attain level N"); auto-train infers current+1.
        yield return new RegexPattern(KnownPatterns.TrainAttainNextLevel,
            @"^You hand over .+ to train to the next level");

        // Trainer rejections that stop the @train multi-level loop. The first
        // means we've out-levelled this trainer (more levels may remain, but not
        // here); the second means we can't afford the next level's fee.
        yield return new RegexPattern(KnownPatterns.TrainProgressedTooFar,
            @"^You have progressed too far to use the training provided here\.");
        yield return new RegexPattern(KnownPatterns.TrainNoMoney,
            @"^You do not have the money required for your training\.");
        yield return new RegexPattern(KnownPatterns.TrainStatsAltered,
            @"^Your stats are unnaturally altered!\s+You may not train stats now\.");
        yield return new RegexPattern(KnownPatterns.TrainStatsNotHere,
            @"^You may not train your stats here!$");
        yield return new RegexPattern(KnownPatterns.TrainStatsTournament,
            @"^You may not do any training while in tournament mode!$");
    }

}
