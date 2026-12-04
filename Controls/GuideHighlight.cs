using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace MudPlay.Controls;

// Visual Guides: a control in any window names the guide target it is
// (GuideHighlight.Key, one of GuideTargets), and Show rings the targets the
// guide's current step wants clicked. The ring is an adorner, so it draws on any
// control whatever its template, takes no layout room and never catches a click.
// A control that comes on screen later (a window opened, a menu dropped down, a
// list row realised) is ringed as it attaches.
public static class GuideHighlight
{
    public static readonly AttachedProperty<string?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Key", typeof(GuideHighlight));

    public static string? GetKey(Control control) => control.GetValue(KeyProperty);
    public static void SetKey(Control control, string? value) => control.SetValue(KeyProperty, value);

    // Weak, so a closed window's controls aren't kept alive by having been tagged.
    private static readonly List<WeakReference<Control>> Tagged = new();
    private static HashSet<string> _shown = new(StringComparer.Ordinal);

    static GuideHighlight() => KeyProperty.Changed.AddClassHandler<Control>(OnKeyChanged);

    // Ring exactly these targets, everywhere; an empty set clears every ring.
    public static void Show(IEnumerable<string> keys)
    {
        HashSet<string> now = new(keys, StringComparer.Ordinal);
        if (now.SetEquals(_shown)) return;
        _shown = now;
        Tagged.RemoveAll(r => !r.TryGetTarget(out _));
        foreach (WeakReference<Control> r in Tagged)
            if (r.TryGetTarget(out Control? c)) Apply(c);
    }

    private static void OnKeyChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.OldValue is null)
        {
            Tagged.Add(new WeakReference<Control>(control));
            control.AttachedToVisualTree += (_, _) => Apply(control);
        }
        Apply(control);
    }

    private static void Apply(Control control)
    {
        bool on = GetKey(control) is { } key && _shown.Contains(key);
        Control? ring = AdornerLayer.GetAdorner(control);
        if (on && ring is null) AdornerLayer.SetAdorner(control, NewRing());
        else if (!on && ring is not null) AdornerLayer.SetAdorner(control, null);
    }

    private static Border NewRing()
    {
        Border ring = new()
        {
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(4),
            Margin = new Thickness(-3),
            IsHitTestVisible = false,
        };
        // Follows the app theme, like the main window's menu ring.
        ring.Bind(Border.BorderBrushProperty, ring.GetResourceObservable("AccentYellowBrush"));
        return ring;
    }
}
