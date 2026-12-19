namespace MudPlay.Services;

// An item's options as MegaMUD's Item Details dialog shows them. MinToKeep 0 is the
// dialog's "None" and MaxToGet 0 its "All".
public sealed record MegaMudItemOptions(
    int Number, string Name, int MinToKeep, int MaxToGet,
    bool AutoCollect, bool AutoBuy, bool AutoSell, bool AutoFind, bool CannotBeTaken,
    bool MustHaveMinimum, bool AutoDiscard, bool AutoOpen, bool LoyalItem);
