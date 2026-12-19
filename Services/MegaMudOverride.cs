using System.Text.Json.Nodes;

namespace MudPlay.Services;

// One record's planned override: the fields that differ, where they go, and what
// the import says about it. NameDiffers marks a record the active game data names
// otherwise (or lacks): another version's numbering, which is left out.
public sealed record MegaMudOverride(
    MegaMudSettingsImport.Target Target, string Table, int Number, string Name, JsonObject Fields,
    bool NameDiffers, bool WasUnknown);
