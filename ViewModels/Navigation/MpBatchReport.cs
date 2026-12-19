namespace MudPlay.ViewModels.Navigation;

// What a batch of .mp files came to.
public sealed class MpBatchReport
{
    public int Files { get; init; }
    public int Paths { get; init; }
    public int Unreadable { get; init; }
    public int AlreadyHave { get; set; }
    public int StartsSkipped { get; set; }
    public int Saved { get; set; }
    public int NameSkipped { get; set; }
    public int NeedReview { get; set; }
    public int Reviewed { get; set; }

    public string Summary =>
        $"{Saved + Reviewed} loop(s) imported ({Reviewed} through the review) of {Files} file(s); "
        + $"{AlreadyHave} already in MudPlay, {Paths} path(s) refused, "
        + $"{NeedReview - Reviewed} with discrepancies left out, {StartsSkipped} unplaced start(s) skipped, "
        + $"{NameSkipped} name clash(es) skipped, {Unreadable} unreadable";
}
