namespace MudPlay.Game.Quests.Runner;

// What a quest run does to set off one step of a flag quest.
public enum QuestRunStepKind
{
    // `ask <npc> <keyword>` with the NPC in the room.
    Ask,
    // A room command, typed as written in the room whose script runs it.
    RoomCommand,
    // A monster whose death runs the step's script; the existing combat engine fights it.
    Kill,
    // A step the data doesn't trace to anything a run can do. The run pauses on it.
    Unsupported,
}
