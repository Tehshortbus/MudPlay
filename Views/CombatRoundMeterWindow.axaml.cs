using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using MudPlay.Models.Profile;
using MudPlay.ViewModels;

namespace MudPlay.Views;

// The Combat Round Meter window (View → Combat Round Meter): one encounter's damage as
// bars. It sizes its height to the bars, so only its position is remembered, and it
// opens without taking focus from the terminal.
public partial class CombatRoundMeterWindow : Window
{
    public CombatRoundMeterWindow()
    {
        InitializeComponent();
        GlobalHotkeys.Attach(this);
        // The key the window had as Round Totals, so it opens where it was.
        MudPlay.Services.AppServices.Current.WindowLayouts.AttachWindow(this, "round-totals", autoSize: true);
        Closed += (_, _) => (DataContext as System.IDisposable)?.Dispose();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    // The ▼ picker, also opened by clicking the title: the encounter in progress, then
    // this character's history.
    private void OnPickClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || DataContext is not CombatRoundMeterViewModel vm) return;

        MenuFlyout menu = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
        menu.Items.Add(Pick("Current Encounter", !vm.IsHistory, () => vm.Show(null)));
        if (vm.History.Count > 0) menu.Items.Add(new Separator());
        foreach (CombatEncounter encounter in vm.History)
            menu.Items.Add(Pick(CombatRoundMeterViewModel.ChoiceLabel(encounter), ReferenceEquals(vm.Picked, encounter), () => vm.Show(encounter)));
        menu.ShowAt(button);
    }

    // The ☰ menu: this window's own options, each applying at once.
    private void OnOptionsClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || DataContext is not CombatRoundMeterViewModel vm) return;

        MenuFlyout menu = new();
        menu.Items.Add(Pick("Damage done", !vm.ShowTaken, () => vm.ShowTaken = false));
        menu.Items.Add(Pick("Damage taken", vm.ShowTaken, () => vm.ShowTaken = true));
        menu.Items.Add(new Separator());
        menu.Items.Add(Tick("Me", vm.ShowSelf, on => vm.ShowSelf = on));
        menu.Items.Add(Tick("Party", vm.ShowParty, on => vm.ShowParty = on));
        menu.Items.Add(Tick("Other players", vm.ShowPlayers, on => vm.ShowPlayers = on));
        menu.Items.Add(Tick("Monsters", vm.ShowMonsters, on => vm.ShowMonsters = on));
        menu.Items.Add(new Separator());
        menu.Items.Add(Tick("One row per monster", vm.EachMonster, on => vm.EachMonster = on));
        menu.Items.Add(Tick("Cap at monster HP", vm.CapAtMonsterHp, on => vm.CapAtMonsterHp = on));
        menu.Items.Add(Tick("Totals", vm.ShowTotals, on => vm.ShowTotals = on));
        menu.Items.Add(new Separator());
        menu.Items.Add(Pick("Keep every encounter", !vm.BossEncountersOnly, () => vm.BossEncountersOnly = false));
        menu.Items.Add(Pick("Keep boss encounters only", vm.BossEncountersOnly, () => vm.BossEncountersOnly = true));
        menu.Items.Add(new Separator());
        menu.Items.Add(TerminalTable(vm));
        menu.ShowAt(button);
    }

    // The terminal's round table, the same switches as Settings → Combat → Display.
    // Its rows only matter while it prints, so they grey out with it off, as there.
    private static MenuItem TerminalTable(CombatRoundMeterViewModel vm)
    {
        bool prints = vm.PrintsRounds;
        MenuItem table = new() { Header = "Terminal round table" };
        table.Items.Add(Tick("Print each round in the terminal", prints, on => vm.PrintsRounds = on));
        table.Items.Add(new Separator());
        table.Items.Add(Tick("Me", vm.PrintsSelf, on => vm.PrintsSelf = on, prints));
        table.Items.Add(Tick("Party", vm.PrintsParty, on => vm.PrintsParty = on, prints));
        table.Items.Add(Tick("Other players", vm.PrintsPlayers, on => vm.PrintsPlayers = on, prints));
        table.Items.Add(Tick("Monsters", vm.PrintsMonsters, on => vm.PrintsMonsters = on, prints));
        table.Items.Add(new Separator());
        table.Items.Add(Pick("Stack same-named monsters", !vm.PrintsEachMonster, () => vm.PrintsEachMonster = false, prints));
        table.Items.Add(Pick("One row per monster", vm.PrintsEachMonster, () => vm.PrintsEachMonster = true, prints));
        table.Items.Add(Tick("Cap at monster HP", vm.PrintsCapAtMonsterHp, on => vm.PrintsCapAtMonsterHp = on, prints));
        return table;
    }

    private static MenuItem Tick(string header, bool on, System.Action<bool> set, bool enabled = true)
    {
        MenuItem item = new() { Header = header, ToggleType = MenuItemToggleType.CheckBox, IsChecked = on, IsEnabled = enabled };
        item.Click += (_, _) => set(!on);
        return item;
    }

    private static MenuItem Pick(string header, bool on, System.Action pick, bool enabled = true)
    {
        MenuItem item = new() { Header = header, ToggleType = MenuItemToggleType.Radio, IsChecked = on, IsEnabled = enabled };
        item.Click += (_, _) => pick();
        return item;
    }
}
