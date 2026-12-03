namespace MudPlay.Terminal;

// What happens to a row once every reader has had it. Hold leaves it on the screen
// until a later row settles whether it goes: a line whose meaning hangs on the one
// after it can't be judged when it ends.
public enum RowFate
{
    Show,
    Hide,
    Hold,
}
