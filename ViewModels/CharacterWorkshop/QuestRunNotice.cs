using MudPlay.Game.Quests.Runner;

namespace MudPlay.ViewModels.CharacterWorkshop;

// The terminal's word on a quest run: one bracketed line when the run starts, each time
// the server confirms a value of the quest's flag (the first reading included), and when
// it pauses, resumes or ends, so what it is about shows with the Workshop closed. Nothing
// for a change of what it is doing this moment: that is the Quest Status strip's to show.
public static class QuestRunNotice
{
    // The line for the move from one status to the next, or null when the move is not
    // one to announce. Error: the run ended because it could not go on.
    public static (string Text, bool Error)? For(QuestRunStatus? before, QuestRunStatus now)
    {
        ArgumentNullException.ThrowIfNull(now);
        QuestRunState was = before?.State ?? QuestRunState.Idle;
        bool sameState = was == now.State;
        string quest = now.QuestName.Length > 0 ? now.QuestName : "the quest";
        string reason = now.Reason ?? string.Empty;
        string confirmed = now.Progress.Length == 0 ? string.Empty : $"{now.Progress} ({now.ProgressSource})";
        bool moved = before is not null && now.Progress.Length > 0 && now.Progress != before.Progress;

        switch (now.State)
        {
            case QuestRunState.Idle:
                // A Start that was refused leaves the run idle with the reason.
                return reason.Length > 0 && reason != (before?.Reason ?? string.Empty)
                    ? ($"[Quest run not started: {reason}]", false) : null;
            case QuestRunState.Starting:
                return sameState ? null : ($"[Quest run started: {quest}]", false);
            case QuestRunState.Running:
                if (was == QuestRunState.Paused) return ($"[Quest run resumed: {quest}]", false);
                if (was is not (QuestRunState.Starting or QuestRunState.Running)) return ($"[Quest run started: {quest}]", false);
                return moved ? ($"[Quest run: {quest} confirmed at {confirmed}]", false) : null;
            case QuestRunState.Paused:
                return sameState && reason == (before?.Reason ?? string.Empty)
                    ? null : ($"[Quest run paused: {reason}]", false);
            case QuestRunState.Completed:
                return sameState ? null
                    : (confirmed.Length > 0 ? $"[Quest run complete: {quest}, {confirmed}]" : $"[Quest run complete: {quest}]", false);
            case QuestRunState.Stopped:
                return sameState ? null : ($"[Quest run stopped: {reason}]", false);
            default:
                return sameState ? null : ($"[Quest run failed: {reason}]", true);
        }
    }
}
