using System.Collections.Generic;

namespace MudPlay.Game.Quests;

// One auto-drafted, followable step in a quest, produced by QuestStepGraph from a
// TBInfo chain that advances the quest flag. This is the baseline checklist a user
// refines into QuestDefinition.Steps markdown — it surfaces the action the game data
// records (where, the command, what changes hands), ordered by the quest's own
// give-step, but not the prose the user adds.
//
// Fields:
//   Order — the chain's give-step, the quest's own progress counter, used to
//     sequence the checklist into a faithful walk order.
//   Command — the player command that fires the step (e.g. "sit throne", "go hole")
//     when the chain leads with a verb; null when the chain is guard-led (reached
//     by dialogue branch), in which case Location is the anchor.
//   Location — provenance from CalledFrom (e.g. "Room 10/245", "Monster #61"); null
//     when absent.
//   RequiredItems — checkitem ids the player must be carrying.
//   TurnInItems — takeitem ids the step takes from the player.
//   GrantedItems — giveitem ids the step hands the player.
//   Gathers — true for a step that only fetches an item a later step of the quest
//     asks for, advancing no flag: a line gated on the flag that hands the item over
//     (the Conquest hands a monster's death gives while the quest is open), or, when
//     nothing in the quest's own lines yields it, where the set gives or drops it
//     (QuestItemGathering). Its Order is that of the step that needs the item, and it
//     sorts just ahead of it.
//   Droppers — the monsters a gather step's item drops from (a kill for the item);
//     null otherwise.
//   Note — a gather step's source as the data names it ("from silverwood chest",
//     "turn in orc-head"); null otherwise.
//   ClassId — the class the line's `class N` guard admits; null when it has none. A
//     per-class hand-in (Good 4's cloak, one line per class) is one step per class.
//   Block — the textblock the line sits in; 0 when unknown. QuestDeathSpells reads a
//     block that hangs straight off a monster other than as its dialogue as that
//     monster's death script.
//   EvilAtLeast / EvilAtMost — the evil points the line's `evilaligned N` / `goodaligned N`
//     guards admit (at least N / at most N); null when it has no such guard.
//   StraightAskFrom — for an ask Command read off an NPC keyword block that names the
//     step's own textblock with no block between, the step's Called-From before the
//     ask re-anchored it; null otherwise. Drafts before that ask was read had no
//     command there, so the step-tick migration rebuilds their lines from it.
//   KillHooks — the monsters whose death the engine runs the step's script for, when its
//     textblock hangs straight off the monster (`Monster #N`) yet that monster's greeting
//     and ask keywords never reach it (QuestKillHooks); null for any other step. Kills
//     told from a death spell are not listed here (QuestKillTargets.Of reads both).
//   Script — the ':'-separated TBInfo line the step was built from, without the space
//     round it (QuestScriptLine.Raw), so a step can be told from one that lands the flag
//     the same way for another class, race or flag; null for a gather step QuestItemGathering
//     draws from the set's indexes.
public sealed record QuestStep(
    int Order,
    string? Command,
    string? Location,
    IReadOnlyList<int> RequiredItems,
    IReadOnlyList<int> TurnInItems,
    IReadOnlyList<int> GrantedItems,
    bool Gathers = false,
    IReadOnlyList<int>? Droppers = null,
    string? Note = null,
    int? ClassId = null,
    string? StraightAskFrom = null,
    int Block = 0,
    int? EvilAtLeast = null,
    int? EvilAtMost = null,
    IReadOnlyList<int>? KillHooks = null,
    string? Script = null)
{
    // The step's place among the lines of its textblock (Block), -1 when not known (a
    // gather step drawn from the set's indexes). The engine tries a block's lines in order
    // and runs the first whose checks pass, so which line a character gets depends on the
    // lines above it (QuestRunPlanner).
    internal int Line { get; init; } = -1;

    // The other ways the data words Command, null when it has one: an NPC answers
    // `favour` and `favor` with the same reply, so either asks the step.
    internal IReadOnlyList<string>? OtherCommands { get; init; }
}
