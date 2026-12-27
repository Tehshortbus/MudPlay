using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace MudPlay.Controls;

// One member's frame in the Party & Healing window: a tall HP bar with the name and
// class / level drawn over it, the mana (or kai) bar under it, and the marker lines
// for the heal and wait thresholds. Text is outlined so it reads on any fill.
// A drop in HP leaves the lost stretch lit in the damage colour, with the amount
// shown over it, then shrinks it away; a rise just redraws.
public sealed class PartyFrameBar : Control
{
    public static readonly StyledProperty<PartyFramePalette> PaletteProperty =
        AvaloniaProperty.Register<PartyFrameBar, PartyFramePalette>(nameof(Palette), PartyFramePalette.Default);
    public static readonly StyledProperty<int> HpPercentProperty =
        AvaloniaProperty.Register<PartyFrameBar, int>(nameof(HpPercent));
    public static readonly StyledProperty<int> MpPercentProperty =
        AvaloniaProperty.Register<PartyFrameBar, int>(nameof(MpPercent));
    public static readonly StyledProperty<bool> HasManaProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(HasMana));
    public static readonly StyledProperty<bool> IsKaiProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(IsKai));
    public static readonly StyledProperty<string?> PlayerNameProperty =
        AvaloniaProperty.Register<PartyFrameBar, string?>(nameof(PlayerName));
    public static readonly StyledProperty<string?> SubtitleProperty =
        AvaloniaProperty.Register<PartyFrameBar, string?>(nameof(Subtitle));
    public static readonly StyledProperty<string?> HpTextProperty =
        AvaloniaProperty.Register<PartyFrameBar, string?>(nameof(HpText));
    public static readonly StyledProperty<string?> MpTextProperty =
        AvaloniaProperty.Register<PartyFrameBar, string?>(nameof(MpText));
    public static readonly StyledProperty<bool> ShowSubtitleProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(ShowSubtitle), true);
    public static readonly StyledProperty<bool> ShowHpNumbersProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(ShowHpNumbers), true);
    public static readonly StyledProperty<bool> ShowManaProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(ShowMana), true);
    public static readonly StyledProperty<bool> ShowManaNumbersProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(ShowManaNumbers), true);
    public static readonly StyledProperty<bool> ColourByBandsProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(ColourByBands), true);
    public static readonly StyledProperty<bool> AnimateHitsProperty =
        AvaloniaProperty.Register<PartyFrameBar, bool>(nameof(AnimateHits), true);
    public static readonly StyledProperty<int> BaselineHpProperty =
        AvaloniaProperty.Register<PartyFrameBar, int>(nameof(BaselineHp));

    // Marker lines and colour bands, as HP %; a negative value draws none.
    public static readonly StyledProperty<double> WaitLineProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(WaitLine), -1);
    public static readonly StyledProperty<double> MinorLineProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(MinorLine), -1);
    public static readonly StyledProperty<double> MajorLineProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(MajorLine), -1);
    public static readonly StyledProperty<double> EmergencyLineProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(EmergencyLine), -1);
    public static readonly StyledProperty<double> MinorBandProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(MinorBand), -1);
    public static readonly StyledProperty<double> MajorBandProperty =
        AvaloniaProperty.Register<PartyFrameBar, double>(nameof(MajorBand), -1);

    public PartyFramePalette Palette { get => GetValue(PaletteProperty); set => SetValue(PaletteProperty, value); }
    public int HpPercent { get => GetValue(HpPercentProperty); set => SetValue(HpPercentProperty, value); }
    public int MpPercent { get => GetValue(MpPercentProperty); set => SetValue(MpPercentProperty, value); }
    public bool HasMana { get => GetValue(HasManaProperty); set => SetValue(HasManaProperty, value); }
    public bool IsKai { get => GetValue(IsKaiProperty); set => SetValue(IsKaiProperty, value); }
    public string? PlayerName { get => GetValue(PlayerNameProperty); set => SetValue(PlayerNameProperty, value); }
    public string? Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string? HpText { get => GetValue(HpTextProperty); set => SetValue(HpTextProperty, value); }
    public string? MpText { get => GetValue(MpTextProperty); set => SetValue(MpTextProperty, value); }
    public bool ShowSubtitle { get => GetValue(ShowSubtitleProperty); set => SetValue(ShowSubtitleProperty, value); }
    public bool ShowHpNumbers { get => GetValue(ShowHpNumbersProperty); set => SetValue(ShowHpNumbersProperty, value); }
    public bool ShowMana { get => GetValue(ShowManaProperty); set => SetValue(ShowManaProperty, value); }
    public bool ShowManaNumbers { get => GetValue(ShowManaNumbersProperty); set => SetValue(ShowManaNumbersProperty, value); }
    public bool ColourByBands { get => GetValue(ColourByBandsProperty); set => SetValue(ColourByBandsProperty, value); }
    public bool AnimateHits { get => GetValue(AnimateHitsProperty); set => SetValue(AnimateHitsProperty, value); }
    public int BaselineHp { get => GetValue(BaselineHpProperty); set => SetValue(BaselineHpProperty, value); }
    public double WaitLine { get => GetValue(WaitLineProperty); set => SetValue(WaitLineProperty, value); }
    public double MinorLine { get => GetValue(MinorLineProperty); set => SetValue(MinorLineProperty, value); }
    public double MajorLine { get => GetValue(MajorLineProperty); set => SetValue(MajorLineProperty, value); }
    public double EmergencyLine { get => GetValue(EmergencyLineProperty); set => SetValue(EmergencyLineProperty, value); }
    public double MinorBand { get => GetValue(MinorBandProperty); set => SetValue(MinorBandProperty, value); }
    public double MajorBand { get => GetValue(MajorBandProperty); set => SetValue(MajorBandProperty, value); }

    // The damage strip: lit for Hold, then shrinks to the new HP over Shrink; the amount
    // stays up for Hold + Shrink.
    private static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(550);
    private static readonly TimeSpan Shrink = TimeSpan.FromMilliseconds(800);

    private double _ghostFrom = -1;
    private int _ghostLost;
    private DateTime _ghostAt;
    private DispatcherTimer? _timer;

    static PartyFrameBar()
    {
        AffectsRender<PartyFrameBar>(PaletteProperty, MpPercentProperty, IsKaiProperty, PlayerNameProperty,
            SubtitleProperty, HpTextProperty, MpTextProperty, WaitLineProperty, MinorLineProperty,
            MajorLineProperty, EmergencyLineProperty, MinorBandProperty, MajorBandProperty,
            ShowSubtitleProperty, ShowHpNumbersProperty, ColourByBandsProperty);
        AffectsMeasure<PartyFrameBar>(PaletteProperty, HasManaProperty, ShowManaProperty, ShowManaNumbersProperty);
        HpPercentProperty.Changed.AddClassHandler<PartyFrameBar>((c, e) =>
            c.OnHpChanged(e.GetOldValue<int>(), e.GetNewValue<int>()));
        AnimateHitsProperty.Changed.AddClassHandler<PartyFrameBar>((c, e) =>
        {
            if (e.GetNewValue<bool>()) return;
            c.StopGhost();
            c.InvalidateVisual();
        });
    }

    private double HpHeight => Math.Round(Palette.FontSize * 1.9);
    private bool ManaShown => HasMana && ShowMana;
    private double ManaHeight => ManaShown ? (ShowManaNumbers ? Math.Round(Palette.FontSize * 1.35) : 6) : 0;
    private const double Gap = 2;

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 160 : availableSize.Width;
        return new Size(width, HpHeight + (ManaShown ? Gap + ManaHeight : 0));
    }

    private void OnHpChanged(int before, int after)
    {
        int from = Math.Clamp(before, 0, 100), to = Math.Clamp(after, 0, 100);
        if (to < from && AnimateHits && IsAttachedToVisualTree())
        {
            // A second hit while the strip is still lit grows it from its old top.
            double top = _ghostFrom > from ? _ghostFrom : from;
            int lost = before - after;
            _ghostLost = _ghostFrom > from ? _ghostLost + lost : lost;
            _ghostFrom = top;
            _ghostAt = DateTime.UtcNow;
            _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Tick());
            _timer.Start();
        }
        else if (to >= _ghostFrom) StopGhost();
        InvalidateVisual();
    }

    private bool IsAttachedToVisualTree() => VisualRoot is not null;

    private void Tick()
    {
        if (DateTime.UtcNow - _ghostAt > Hold + Shrink) StopGhost();
        InvalidateVisual();
    }

    private void StopGhost()
    {
        _ghostFrom = -1;
        _ghostLost = 0;
        _timer?.Stop();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopGhost();
        base.OnDetachedFromVisualTree(e);
    }

    public override void Render(DrawingContext context)
    {
        PartyFramePalette p = Palette;
        double w = Bounds.Width;
        if (w <= 0) return;
        Rect hpRect = new(0, 0, w, HpHeight);
        int hp = Math.Clamp(HpPercent, 0, 100);

        context.DrawRectangle(p.Track, null, hpRect, 2, 2);
        IBrush fill = !ColourByBands ? p.HpHealthy
            : MajorBand >= 0 && HpPercent < MajorBand ? p.HpBelowMajor
            : MinorBand >= 0 && HpPercent < MinorBand ? p.HpBelowMinor
            : p.HpHealthy;
        if (hp > 0) context.DrawRectangle(fill, null, new Rect(0, 0, w * hp / 100.0, hpRect.Height), 2, 2);

        double ghost = GhostTop(hp);
        if (ghost > hp)
            context.DrawRectangle(p.Damage, null, new Rect(w * hp / 100.0, 0, w * (ghost - hp) / 100.0, hpRect.Height));

        Line(context, WaitLine, p.WaitLine, hpRect);
        Line(context, MinorLine, p.MinorLine, hpRect);
        Line(context, MajorLine, p.MajorLine, hpRect);
        Line(context, EmergencyLine, p.EmergencyLine, hpRect);

        double pad = 5;
        FormattedText name = Text(PlayerName ?? "", p.Typeface.Weight == FontWeight.Normal
            ? new Typeface(p.Typeface.FontFamily, p.Typeface.Style, FontWeight.SemiBold) : p.Typeface, p.FontSize, p.Name);
        double nameY = (hpRect.Height - name.Height) / 2;
        Outlined(context, name, new Point(pad, nameY), p.Outline);
        double x = pad + name.Width + 6;
        if (ShowSubtitle && !string.IsNullOrEmpty(Subtitle))
        {
            FormattedText sub = Text(Subtitle, p.Typeface, p.FontSize - 1, p.Class);
            Outlined(context, sub, new Point(x, (hpRect.Height - sub.Height) / 2), p.Outline);
        }
        double right = w - pad;
        if (ShowHpNumbers && !string.IsNullOrEmpty(HpText))
        {
            FormattedText nums = Text(HpText, p.Typeface, p.FontSize - 1, p.Numbers);
            double numsX = Math.Max(x, w - pad - nums.Width);
            Outlined(context, nums, new Point(numsX, (hpRect.Height - nums.Height) / 2), p.Outline);
            right = numsX - 6;
        }
        if (_ghostLost > 0)
        {
            string amount = BaselineHp > 0
                ? "−" + (BaselineHp * _ghostLost / 100).ToString(CultureInfo.InvariantCulture)
                : "−" + _ghostLost.ToString(CultureInfo.InvariantCulture) + "%";
            FormattedText dmg = Text(amount, p.Typeface, p.FontSize, p.DamageNumber);
            double at = w * Math.Max(hp, ghost) / 100.0 - dmg.Width - 3;
            // Kept left of the HP numbers: a hit near full HP would otherwise land on them.
            Outlined(context, dmg, new Point(Math.Clamp(at, x, Math.Max(x, right - dmg.Width)), (hpRect.Height - dmg.Height) / 2), p.Outline);
        }

        if (!ManaShown) return;
        Rect maRect = new(0, hpRect.Bottom + Gap, w, ManaHeight);
        context.DrawRectangle(p.Track, null, maRect, 2, 2);
        int mp = Math.Clamp(MpPercent, 0, 100);
        if (mp > 0) context.DrawRectangle(IsKai ? p.Kai : p.Mana, null, new Rect(0, maRect.Y, w * mp / 100.0, maRect.Height), 2, 2);
        if (ShowManaNumbers && !string.IsNullOrEmpty(MpText))
        {
            FormattedText nums = Text(MpText, p.Typeface, p.FontSize - 2, p.Numbers);
            Outlined(context, nums, new Point(w - pad - nums.Width, maRect.Y + (maRect.Height - nums.Height) / 2), p.Outline);
        }
    }

    // Where the damage strip's top sits now: held, then eased down to hp.
    private double GhostTop(int hp)
    {
        if (_ghostFrom < 0) return -1;
        TimeSpan age = DateTime.UtcNow - _ghostAt;
        if (age <= Hold) return _ghostFrom;
        double t = Math.Clamp((age - Hold) / Shrink, 0, 1);
        return _ghostFrom - (_ghostFrom - hp) * (1 - Math.Pow(1 - t, 2));
    }

    private static void Line(DrawingContext context, double percent, IBrush brush, Rect bar)
    {
        if (percent < 0 || percent > 100) return;
        double x = Math.Round(bar.Width * percent / 100.0) + 0.5;
        context.DrawLine(new Pen(brush, 2), new Point(x, bar.Top), new Point(x, bar.Bottom));
    }

    private static FormattedText Text(string text, Typeface face, double size, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, Math.Max(6, size), brush);

    private static void Outlined(DrawingContext context, FormattedText text, Point at, IBrush outline)
    {
        if (text.BuildGeometry(at) is { } geometry)
            context.DrawGeometry(null, new Pen(outline, 2.6, lineJoin: PenLineJoin.Round), geometry);
        context.DrawText(text, at);
    }
}
