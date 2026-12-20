using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MudPlay.Services;
using MudPlay.ViewModels;

namespace MudPlay.Views;

// Modeless Conversation panel. Bound to ConversationViewModel;
// code-behind handles Enter-to-send in the input field and scroll-to-newest
// when AutoScroll is on.
public partial class ConversationWindow : Window, MudPlay.Services.IShowsNoGameData
{
    private ListBox? _rowsList;
    private ScrollViewer? _rowsScroll;

    // Auto-scroll follows the newest line only while the view is at the bottom. Once
    // the user scrolls or drags up to read, a new line must not yank the view back
    // down — pinning on every line made a thumb drag jump around as chat arrived. It
    // re-engages when they scroll back to the bottom. _pinning marks our own
    // ScrollToEnd so it isn't read as the user moving.
    private bool _followTail = true;
    private bool _pinning;
    private const double BottomSlack = 8;

    // Whether the user is the one moving the view right now: a scrollbar grab / track
    // click held, or a wheel / navigation key within the last UserScrollWindow. Only a
    // user scroll may take the view OFF follow (see OnRowsScrollChanged).
    private bool _scrollBarHeld;
    private DateTimeOffset _userScrollUntil = DateTimeOffset.MinValue;
    private static readonly TimeSpan UserScrollWindow = TimeSpan.FromMilliseconds(600);

    // Per-window Tab-completion cursor over the input box, mirroring the
    // terminal's own (Controls.TerminalControl._autoComplete) — cycling state
    // is per-widget, the on/off setting (AppServices.InventoryTabCompleteEnabled)
    // is shared.
    private readonly MudPlay.Services.InventoryAutoCompleter _autoComplete = new();

    // Click-drag selection paint: on press we pick a direction (select an unselected row,
    // deselect a selected one) and dragging over further rows applies that same state.
    private bool _dragging;
    private bool _dragValue;
    private int _dragLastIndex = -1;

    public ConversationWindow()
    {
        InitializeComponent();
        GlobalHotkeys.Attach(this);
        MudPlay.Services.AppServices.Current.WindowLayouts.AttachWindow(this, "conversation");
        Opened += OnOpened;
        Closed += OnClosed;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _rowsList = this.FindControl<ListBox>("RowsList");
        if (_rowsList is not null)
        {
            // Tunnel the press so we set the selection ourselves (and suppress the
            // ListBox's own click-toggle) before it acts; capture drives the move/release
            // even when the pointer leaves a row's bounds mid-drag.
            _rowsList.AddHandler(InputElement.PointerPressedEvent, OnRowsPointerPressed,
                RoutingStrategies.Tunnel);
            _rowsList.AddHandler(InputElement.PointerMovedEvent, OnRowsPointerMoved,
                RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            _rowsList.AddHandler(InputElement.PointerReleasedEvent, OnRowsPointerReleased,
                RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
            _rowsList.AddHandler(ScrollViewer.ScrollChangedEvent, OnRowsScrollChanged);
            _rowsList.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => NoteUserScroll(),
                RoutingStrategies.Tunnel, handledEventsToo: true);
            _rowsList.AddHandler(InputElement.KeyDownEvent, OnRowsNavigationKey,
                RoutingStrategies.Tunnel, handledEventsToo: true);
        }
        if (DataContext is ConversationViewModel vm)
        {
            vm.ScrollToRowRequested += OnScrollToRow;
            vm.PropertyChanged += OnViewModelPropertyChanged;
            // Following the newest line: the pin moves the view to the end while the
            // list is still 0 high, then gives it its height back, so the first rows
            // built are the newest. Otherwise the list opens at the top as it lays out.
            //
            // Never ScrollIntoView here. Asked for the last row while the panel still
            // holds the 0-high viewport of that first layout, the virtualizing panel
            // realized every row from it back to the first and threw all but a
            // screenful away: 2,000 rows, 4 s and 570 MB on an open with a full
            // history (Hang-20261026-215238 froze 8.8 s).
            if (vm.Rows.Count > 0 && vm.AutoScroll) PinToBottomOnOpen();
            else _rowsList?.ClearValue(Layoutable.MaxHeightProperty);
            this.FindControl<TextBox>("InputBox")?.Focus();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (DataContext is ConversationViewModel vm)
        {
            vm.ScrollToRowRequested -= OnScrollToRow;
            vm.PropertyChanged -= OnViewModelPropertyChanged;
            vm.Dispose();
        }
    }

    // The ⋯ menu's Clear All opens the confirm on the same button. Posted so the menu
    // has finished closing before the confirm opens over it.
    private void OnClearAllRequested(object? sender, RoutedEventArgs e)
        => Dispatcher.UIThread.Post(() => FlyoutBase.ShowAttachedFlyout(MoreButton));

    private void OnClearAllConfirmed(object? sender, RoutedEventArgs e)
    {
        FlyoutBase.GetAttachedFlyout(MoreButton)?.Hide();
        if (DataContext is ConversationViewModel vm) vm.ClearAllCommand.Execute(null);
    }

    // Click a picker suggestion → splice it in (the click already selected it).
    private void OnEmoteSuggestionClicked(object? sender, PointerReleasedEventArgs e)
    {
        if (DataContext is not ConversationViewModel vm) return;
        if (this.FindControl<TextBox>("InputBox") is not { } box) return;
        if (vm.AcceptEmote(box.Text, box.CaretIndex) is { } acc)
        {
            vm.InputText = acc.Text;
            box.CaretIndex = acc.Caret;
            box.Focus();
        }
    }

    private void OnRecallSelected(object? sender, SelectionChangedEventArgs e)
    {
        // Dropdown pick fills the box, then hands focus back to the input
        // with the caret at the end so the user can edit / Enter at once.
        if (sender is not ListBox { SelectedItem: string command } list) return;
        if (DataContext is ConversationViewModel vm) vm.InputText = command;
        // Clear the selection so the same entry can be re-picked next open.
        list.SelectedIndex = -1;
        this.FindControl<Button>("RecallButton")?.Flyout?.Hide();
        if (this.FindControl<TextBox>("InputBox") is { } box)
        {
            box.Focus();
            box.CaretIndex = box.Text?.Length ?? 0;
        }
    }

    // Asked once per added row, but every ask is for the newest row, so one queued
    // scroll serves a burst: it goes to whatever row is newest when it runs. A scroll
    // per row jumped the list to each of them in turn, re-creating the rows there.
    private bool _scrollQueued;

    private void OnScrollToRow(ConversationRowViewModel _)
    {
        if (_rowsList is null || _scrollQueued) return;
        if (DataContext is not ConversationViewModel { AutoScroll: true }) return;
        if (!_followTail) return;   // reading history — leave the view where it is
        _scrollQueued = true;
        // Defer the scroll. Calling ScrollIntoView synchronously while the
        // virtualizing panel is mid-update (a chat line arriving as the row is
        // added, or the panel still materialising on open) re-enters the layout
        // pass before the new container is measured and throws "Invalid Arrange
        // rectangle" — the same crash that hit the log pane. Posting lets the
        // panel finish its layout first.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _scrollQueued = false;
            if (!_followTail) return;   // the user scrolled up while this was queued
            if (DataContext is not ConversationViewModel { Rows: [.., ConversationRowViewModel row] }) return;
            _pinning = true;
            _rowsList?.ScrollIntoView(row);
            // ScrollIntoView only scrolls far enough to reveal the row, leaving
            // the ListBox's bottom padding (and any extent growth from a line
            // that landed mid-layout) between the last message and the viewport
            // edge — so "auto-scroll" visibly stopped short of the true bottom.
            // Pin the inner viewport to its end to close that gap.
            ResolveRowsScroll()?.ScrollToEnd();
            Dispatcher.UIThread.Post(() => _pinning = false, DispatcherPriority.Background);
        });
    }

    // Track whether the view follows the newest line. Only a change that moved the
    // offset counts, and not one we made: a new line only grows the extent (offset
    // unchanged), which must not read as "scrolled away" before its pin lands.
    //
    // Reaching the bottom by any means re-engages follow, but only a USER scroll can
    // disengage it. The list also moves the offset on its own — anchoring while the
    // history cap trims the oldest row just after a new one is added, or correcting its
    // height estimate as rows realize — and reading that as "scrolled up" dropped
    // follow before the new line's queued pin ran, so the pin bailed and auto-scroll
    // quietly stopped until the user scrolled down by hand (report
    // paradigm-20260925-115129).
    private void OnRowsScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_pinning || e.OffsetDelta.Y == 0) return;
        if (ResolveRowsScroll() is not { } sv) return;
        bool atBottom = sv.Offset.Y + sv.Viewport.Height >= sv.Extent.Height - BottomSlack;
        bool userScrolling = _scrollBarHeld || DateTimeOffset.Now < _userScrollUntil;
        if (atBottom == _followTail || (!atBottom && !userScrolling)) return;
        _followTail = atBottom;
        MudPlay.Services.AppServices.Current.Log.Debug("Conversation",
            atBottom ? "auto-scroll following again (back at the bottom)"
                     : "auto-scroll paused — scrolled up to read");
    }

    private void NoteUserScroll() => _userScrollUntil = DateTimeOffset.Now + UserScrollWindow;

    private void OnRowsNavigationKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
            NoteUserScroll();
    }

    // Ticking Auto-scroll back on means "take me to the newest line": follow again.
    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ConversationViewModel.AutoScroll)) return;
        if (sender is not ConversationViewModel { AutoScroll: true } vm || vm.Rows.Count == 0) return;
        _followTail = true;
        OnScrollToRow(vm.Rows[^1]);
    }

    private ScrollViewer? ResolveRowsScroll()
        => _rowsScroll ??= _rowsList?.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();

    // Scroll-to-bottom on open. Unlike a live update (where the rows are already
    // realized so one ScrollToEnd lands true), on first open the virtualizing
    // panel only measures the handful of visible rows and estimates the rest, so
    // its extent keeps growing as the bottom rows realize — a single ScrollToEnd
    // stops short. Re-pin across the following layout passes until the offset
    // stops moving (or a small safety cap), so the newest line ends flush at the
    // viewport bottom every time the window opens.
    //
    // The first pass also lifts the list's MaxHeight 0 (see OnOpened): moved to the
    // end of the estimated extent first, the panel's first full-height layout builds
    // the rows at that end and none at the top.
    private void PinToBottomOnOpen()
    {
        int attempts = 0;
        void Pin()
        {
            using PerformanceMonitor.Scope? scope =
                AppServices.CurrentOrNull?.Performance.Measure("conversation window: pin to the newest line");
            ScrollViewer? sv = ResolveRowsScroll();
            if (sv is null)
            {
                _rowsList?.ClearValue(Layoutable.MaxHeightProperty);
                return;
            }
            double before = sv.Offset.Y;
            _pinning = true;
            sv.ScrollToEnd();
            // The pass that lifts the height always runs again: the list has not been
            // laid out at full height yet.
            bool lifting = attempts == 0;
            if (lifting) _rowsList?.ClearValue(Layoutable.MaxHeightProperty);
            // Offset unchanged → extent settled, we're truly at the bottom.
            // Otherwise the extent grew this pass; try once more next pass.
            if ((!lifting && System.Math.Abs(sv.Offset.Y - before) < 0.5) || attempts++ >= 8)
            {
                Dispatcher.UIThread.Post(() => _pinning = false, DispatcherPriority.Background);
                return;
            }
            Dispatcher.UIThread.Post(Pin, DispatcherPriority.Background);
        }

        // First pass at Loaded priority: runs after the initial layout so the
        // ScrollViewer exists and has an estimated extent to pin against.
        Dispatcher.UIThread.Post(Pin, DispatcherPriority.Loaded);
    }

    // Recompute the ":" emote picker as the text / caret changes.
    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (DataContext is ConversationViewModel vm && sender is TextBox tb)
            vm.UpdateEmotePicker(tb.Text, tb.CaretIndex);
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        // The ":" emote picker owns the navigation keys while open, before macro
        // dispatch or recall get them.
        if (DataContext is ConversationViewModel pvm && pvm.IsEmotePickerOpen && sender is TextBox pbox)
        {
            switch (e.Key)
            {
                case Key.Down: pvm.MoveEmoteSelection(1); e.Handled = true; return;
                case Key.Up:   pvm.MoveEmoteSelection(-1); e.Handled = true; return;
                case Key.Escape: pvm.CloseEmotePicker(); e.Handled = true; return;
                case Key.Enter: case Key.Tab:
                    if (pvm.AcceptEmote(pbox.Text, pbox.CaretIndex) is { } acc)
                    {
                        pvm.InputText = acc.Text;
                        pbox.CaretIndex = acc.Caret;
                    }
                    e.Handled = true;
                    return;
            }
        }

        // Macro lookup first — same dispatch path the terminal canvas
        // uses, so a user-bound chord (F1, numpad direction, Ctrl+letter)
        // fires its command at the wire instead of typing characters
        // into this input field.
        if (MudPlay.Services.AppServices.Current.MacroDispatcher
                .TryHandleKey(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            return;
        }

        if (DataContext is not ConversationViewModel vm) return;

        // Up / Down recall previously-sent commands into the box, same as
        // the terminal canvas. The input is single-line, so the arrows
        // have no native job here to clobber.
        if (e.Key == Key.Up || e.Key == Key.Down)
        {
            if (e.Key == Key.Up) vm.RecallPrevious();
            else vm.RecallNext();
            if (sender is TextBox tb) tb.CaretIndex = tb.Text?.Length ?? 0;
            e.Handled = true;
            return;
        }

        // Tab / Shift+Tab: complete the word at the caret against carried,
        // worn, and key-ring item names, same as the terminal canvas
        // (Controls.TerminalControl) — this box sends straight to the game
        // like the terminal does, not to a specific chat channel, so the same
        // completion is just as useful here. Gated on TrainerMenu.MenuOwnsKeyboard
        // (the same signal that drives the terminal's own LocalInputBuffer.
        // CharacterMode during a full-screen form like the trainer stats
        // screen): while a form owns the keyboard, Tab must not be
        // intercepted here either — left unhandled it does its normal
        // TextBox job (shift focus) instead of risking any interference with
        // the character-mode input the form needs. Unlike the terminal there
        // is no raw-byte fallback to protect here, so a no-match press is
        // simply left unhandled too.
        if (e.Key == Key.Tab
            && MudPlay.Services.AppServices.Current.InventoryTabCompleteEnabled
            && !MudPlay.Services.AppServices.Current.TrainerMenu.MenuOwnsKeyboard
            && sender is TextBox inputBox)
        {
            bool forward = !e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            MudPlay.Services.InventoryAutoCompleter.Completion? completed = forward
                ? _autoComplete.Next(vm.InputText, inputBox.CaretIndex,
                    MudPlay.Services.AppServices.Current.Inventory.Snapshot)
                : _autoComplete.Previous(vm.InputText, inputBox.CaretIndex,
                    MudPlay.Services.AppServices.Current.Inventory.Snapshot);
            if (completed is { } c)
            {
                vm.InputText = c.Text;
                inputBox.CaretIndex = c.CaretIndex;
                e.Handled = true;
            }
            return;
        }

        if (e.Key != Key.Enter && e.Key != Key.Return) return;
        if (vm.SendInputCommand.CanExecute(null))
        {
            vm.SendInputCommand.Execute(null);
            e.Handled = true;
        }
    }

    // Row-list keys: Escape clears the selection (so a clicked line doesn't stay
    // highlighted until it scrolls off), Ctrl+C / Cmd+C copies the selected line(s)
    // as text. With nothing selected, Escape is left to close the window.
    private void OnRowsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _rowsList?.SelectedItems?.Count > 0)
        {
            _rowsList?.UnselectAll();
            e.Handled = true;
            return;
        }
        // Accept Meta (Cmd) as well as Control so the native macOS copy chord works
        // here, not just Ctrl+C.
        if (e.Key == Key.C &&
            (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
        {
            CopyRows(SelectedRows());
            e.Handled = true;
        }
    }

    // Press a line to begin a drag-select: pick a direction from the pressed row (select
    // it if it wasn't, deselect it if it was) and paint that state across every row the
    // drag passes over. Suppresses the list's own click-toggle so there's no double flip.
    private void OnRowsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_rowsList is null) return;
        if (!e.GetCurrentPoint(_rowsList).Properties.IsLeftButtonPressed) return;   // left only
        // A press on an inline link (or any button) activates it — don't hijack for a drag.
        if (e.Source is Visual src && src.FindAncestorOfType<Button>(includeSelf: true) is not null) return;
        // Nor a press on the scrollbar: the theme overlays it on the rows, so the row
        // hit-test below finds the row UNDER the thumb and swallowed the press — the
        // thumb couldn't be grabbed wherever a row sat beneath it.
        if (e.Source is Visual onBar && onBar.FindAncestorOfType<ScrollBar>(includeSelf: true) is not null)
        {
            _scrollBarHeld = true;   // a thumb drag / track click is the user scrolling
            return;
        }

        ListBoxItem? container = ContainerAt(e.GetPosition(_rowsList));
        if (container is null) return;   // background press — leave it to the list
        int index = _rowsList.IndexFromContainer(container);
        if (index < 0 || index >= _rowsList.Items.Count) return;

        object? row = _rowsList.Items[index];
        bool selected = row is not null && (_rowsList.SelectedItems?.Contains(row) ?? false);
        _dragValue = !selected;
        SetSelected(row, _dragValue);
        _dragging = true;
        _dragLastIndex = index;
        e.Pointer.Capture(_rowsList);
        _rowsList.Focus();               // so Ctrl+C copies the selection
        e.Handled = true;                // suppress the list's own click-toggle
    }

    private void OnRowsPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_dragging || _rowsList is null) return;
        ListBoxItem? container = ContainerAt(e.GetPosition(_rowsList));
        if (container is null) return;
        int index = _rowsList.IndexFromContainer(container);
        if (index < 0 || index == _dragLastIndex) return;
        // Fill rows skipped between the last hit and this one so a fast drag leaves no gaps.
        int lo = Math.Min(index, _dragLastIndex), hi = Math.Max(index, _dragLastIndex);
        for (int i = lo; i <= hi; i++)
            if (i >= 0 && i < _rowsList.Items.Count) SetSelected(_rowsList.Items[i], _dragValue);
        _dragLastIndex = index;
    }

    private void OnRowsPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _scrollBarHeld = false;
        if (!_dragging) return;
        _dragging = false;
        _dragLastIndex = -1;
        e.Pointer.Capture(null);
    }

    private ListBoxItem? ContainerAt(Point p)
    {
        if (_rowsList is null) return null;
        foreach (Visual v in _rowsList.GetVisualsAt(p))
            if (v.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } item)
                return item;
        return null;
    }

    private void SetSelected(object? row, bool value)
    {
        if (row is null || _rowsList?.SelectedItems is not { } sel) return;
        if (value) { if (!sel.Contains(row)) sel.Add(row); }
        else sel.Remove(row);
    }

    // Right-click → Copy. Copies the whole selection when the clicked row is part of
    // it, else just the row under the cursor — the intuitive "copy what I clicked".
    private void OnCopyRow(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: ConversationRowViewModel row }) return;
        List<ConversationRowViewModel> selected = SelectedRows().ToList();
        CopyRows(selected.Contains(row) ? selected : new List<ConversationRowViewModel> { row });
    }

    private IEnumerable<ConversationRowViewModel> SelectedRows()
        => _rowsList?.SelectedItems?.OfType<ConversationRowViewModel>()
           ?? Enumerable.Empty<ConversationRowViewModel>();

    // Copy rows in on-screen order (oldest first), not SelectedItems' click order
    // — one line per entry.
    private void CopyRows(IEnumerable<ConversationRowViewModel> rows)
    {
        if (DataContext is not ConversationViewModel vm) return;
        List<ConversationRowViewModel> ordered = rows.Distinct().OrderBy(vm.Rows.IndexOf).ToList();
        if (ordered.Count == 0) return;
        string text = string.Join(System.Environment.NewLine, ordered.Select(r => r.CopyText));
        if (text.Length == 0) return;

        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top?.Clipboard is not { } cb)
        {
            MudPlay.Services.AppServices.Current.Log.Warn("Conversation",
                "Clipboard unavailable; nothing copied.");
            return;
        }
        _ = CopyAsync(cb, text);
    }

    private static async Task CopyAsync(Avalonia.Input.Platform.IClipboard cb, string text)
    {
        try
        {
            await cb.SetTextAsync(text).ConfigureAwait(false);
        }
        catch (System.Exception ex)
        {
            MudPlay.Services.AppServices.Current.Log.Warn("Conversation",
                $"Clipboard copy failed: {ex.Message}");
        }
    }
}
