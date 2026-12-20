namespace MudPlay.Controls;

// A window whose Esc must not simply close it, because it holds edits that are
// not yet saved (EscapeClosesWindow).
public interface IClosesOnEscape
{
    void CloseOnEscape();
}
