namespace MudPlay.ViewModels.Navigation;

// What a batch of .mp files came to.
public sealed class MpBatchReport
{
    public int Files { get; init; }
    public int Paths { get; set; }
    public int Unreadable { get; set; }
    public int AlreadyHave { get; set; }
    public int StartsSkipped { get; set; }
    public int Saved { get; set; }
    public int Failed { get; set; }
    public int NameSkipped { get; set; }
    public int NeedReview { get; set; }
    public int Reviewed { get; set; }

    // Why the batch stopped before the end, or null when it ran through.
    public string? StoppedBecause { get; set; }

    public string Summary =>
        (StoppedBecause is { } why ? $"stopped, {why}: " : "")
        + $"{Saved + Reviewed} loop(s) imported ({Reviewed} through the review) of {Files} file(s); "
        + $"{AlreadyHave} already in MudPlay, {Paths} path(s) refused, "
        + $"{Math.Max(0, NeedReview - Reviewed)} with discrepancies left out, {StartsSkipped} unplaced start(s) skipped, "
        + $"{NameSkipped} name clash(es) skipped, {Unreadable} unreadable"
        + (Failed > 0 ? $", {Failed} couldn't be saved (see the program log)" : "");
}
