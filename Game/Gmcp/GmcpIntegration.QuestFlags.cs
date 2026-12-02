using System.Text.Json;
using MudPlay.Game.Quests;

namespace MudPlay.Game.Gmcp;

// The ability package as quest progress: each carried ability's granted part, handed
// to the quest-flag authority while the package is owned and taken back when it isn't
// (ApplyMilestone2). The granted part is what the game's quest checks read; the
// package's total also counts gear and spells. In Shadow the text read stays the
// source and nothing is handed over.
public sealed partial class GmcpIntegration
{
    private QuestFlagAuthority? _questFlags;

    public void BindQuestFlags(QuestFlagAuthority flags) => _questFlags = flags;

    // An Anomaly server in the game: its hello was understood and a session is open.
    public bool InAnomalySession => State.Compatible && State.InSession;

    // Ability → its granted value; null for one only gear or a spell carries.
    private static Dictionary<int, int?> GrantedValues(JsonElement value)
    {
        Dictionary<int, int?> granted = new();
        foreach (JsonElement row in value.GetProperty("abilities").EnumerateArray())
        {
            JsonElement own = row.GetProperty("sources").GetProperty("granted");
            granted[row.GetProperty("id").GetInt32()] = own.ValueKind == JsonValueKind.Null ? null : own.GetInt32();
        }
        return granted;
    }
}
