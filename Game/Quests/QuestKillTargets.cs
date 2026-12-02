using MudPlay.Services;

namespace MudPlay.Game.Quests;

// The monsters whose death runs a drafted step: the ones a spell in its Called-From reaches
// through a death-spell chain or whose death script it is (QuestDeathSpells), then its kill
// hooks (QuestStep.KillHooks), each once. Only a step with no command is a kill — a step
// that carries one is typed or asked, whatever its Called-From names.
internal static class QuestKillTargets
{
    public static List<int> Of(GameDataCache cache, QuestStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (!string.IsNullOrWhiteSpace(step.Command)) return new List<int>();

        List<int> targets = QuestDeathSpells.KilledAt(cache, step);
        if (step.KillHooks is not null)
            foreach (int monster in step.KillHooks)
                if (!targets.Contains(monster)) targets.Add(monster);
        return targets;
    }
}
