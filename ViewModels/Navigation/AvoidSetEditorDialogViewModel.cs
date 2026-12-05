using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;
using MudPlay.Services;

namespace MudPlay.ViewModels.Navigation;

// Create / edit sets… (Navigation's AVOID / STASH ROOMS): the avoided-room sets the
// chips put on (user, 2026-12-04). Pick a set on the left to load it, or New; type rooms
// or click them on the Navigation map, name it and Save, which makes or updates its chip.
// Delete drops a set, built-in ones too, and Restore built-in sets puts those back. An
// area set (every way into the Black Wasteland) shows the rooms the game data gives it,
// and turns into a list of its own once a room is added or removed.
public sealed partial class AvoidSetEditorDialogViewModel : ObservableObject, IDialogViewModel<bool>, IDisposable
{
    public event Action<bool>? CloseRequested;

    private readonly AvoidRoomSets _sets;
    private readonly RoomGraphManager _graph;
    // Asks the player a yes/no question (title, body, the yes button's label).
    private readonly Func<string, string, string, Task<bool>> _confirm;
    // The set loaded, by its saved name; null for a new one.
    private string? _editing;
    private bool _loading;

    public AvoidSetEditorDialogViewModel(AvoidRoomSets sets, RoomGraphManager graph, Func<string, string, string, Task<bool>> confirm)
    {
        _sets = sets ?? throw new ArgumentNullException(nameof(sets));
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
        _sets.Store.Changed += RefreshNames;
        RefreshNames();
    }

    public ObservableCollection<string> SetNames { get; } = new();

    // Picking a set in the list loads it.
    [ObservableProperty] private string? _selectedSetName;

    partial void OnSelectedSetNameChanged(string? value)
    {
        if (!_loading && value is not null) Load(value);
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _name = string.Empty;

    public ObservableCollection<AvoidSetRoomRow> Rooms { get; } = new();

    // The area whose ways in the set avoids while its rooms are left as the data gives them.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AreaNote))]
    [NotifyPropertyChangedFor(nameof(HasAreaNote))]
    private string? _area;

    public string AreaNote => Area is { } area
        ? $"Every way into the {area}, worked out from the game data. Adding or removing a room makes it a list of its own."
        : string.Empty;

    public bool HasAreaNote => Area is not null;

    // Left-clicks on the Navigation map add a room, or take it out when it's in the set.
    [ObservableProperty] private bool _pickOnMap = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddNamePreview))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private string _addMap = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddNamePreview))]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    private string _addRoom = string.Empty;

    public string AddNamePreview => !AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key) ? string.Empty
        : _graph.GetRoom(key)?.DisplayName ?? $"no room {key} in this game data";

    public bool CanAdd => AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key) && _graph.GetRoom(key) is not null
        && Rooms.All(r => r.Key != key);

    // What the last Save, Delete or Restore did, or why it didn't.
    [ObservableProperty] private string _status = string.Empty;

    public bool CanDelete => _editing is not null;

    // Loads the named set; a name no set has leaves the editor as it is.
    public void Load(string name)
    {
        if (_sets.All.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } set) return;
        _editing = set.Name;
        Name = set.Name;
        Area = set.Area;
        Rooms.Clear();
        foreach (RoomKey key in set.Area is null ? set.Rooms : set.RoomsIn(_graph)) Rooms.Add(Row(key));
        Status = string.Empty;
        Select(set.Name);
        OnPropertyChanged(nameof(CanDelete));
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void New()
    {
        _editing = null;
        Name = string.Empty;
        Area = null;
        Rooms.Clear();
        Status = string.Empty;
        Select(null);
        OnPropertyChanged(nameof(CanDelete));
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void Add()
    {
        if (!CanAdd || !AvoidRoomRow.TryParseKey(AddMap, AddRoom, out RoomKey key)) return;
        AddKey(key);
        AddMap = string.Empty;
        AddRoom = string.Empty;
    }

    [RelayCommand]
    private void RemoveRoom(AvoidSetRoomRow? row)
    {
        if (row is null) return;
        Rooms.Remove(row);
        Edited();
    }

    // A left-click on the Navigation map while this editor is open (AppServices.
    // TryCaptureMapRoom): adds the room, or takes it out when it's already in the set.
    // False, leaving the click to the map, while map picking is off.
    public bool OnMapRoomPicked(RoomKey key)
    {
        if (!PickOnMap || _graph.GetRoom(key) is null) return false;
        if (Rooms.FirstOrDefault(r => r.Key == key) is { } row)
        {
            Rooms.Remove(row);
            Edited();
        }
        else AddKey(key);
        return true;
    }

    private bool CanSave => Name.Trim().Length > 0 && (Rooms.Count > 0 || Area is not null);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        string name = Name.Trim();
        string? error = _sets.Store.Save(new AvoidRoomSet(name, Rooms.Select(r => r.Key).ToList(), Area), _editing);
        if (error is not null)
        {
            Status = $"Not saved: {error}.";
            return;
        }
        Status = _editing is null ? $"\"{name}\" saved: its chip is in AVOID / STASH ROOMS." : $"\"{name}\" saved.";
        Guides.GuideActions.Report(Guides.GuideActions.AvoidSetSaved);
        _editing = name;
        Select(name);
        OnPropertyChanged(nameof(CanDelete));
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_editing is not { } name) return;
        if (!await _confirm("Delete set", $"Delete the \"{name}\" set? Rooms it put on stay avoided until you remove them.", "Delete")
                .ConfigureAwait(true)) return;
        _sets.Store.Delete(name);
        New();
        Status = $"\"{name}\" deleted.";
    }

    [RelayCommand]
    private void RestoreBuiltIns()
    {
        int back = _sets.Store.RestoreBuiltIns();
        Status = back == 0 ? "Every built-in set is here already." : $"{back} built-in set(s) put back.";
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(true);

    private void AddKey(RoomKey key)
    {
        if (Rooms.Any(r => r.Key == key)) return;
        Rooms.Add(Row(key));
        Edited();
        Guides.GuideActions.Report(Guides.GuideActions.AvoidSetRoomAdded);
    }

    // The rooms are the player's now: an area set becomes a list of its own.
    private void Edited()
    {
        Area = null;
        OnPropertyChanged(nameof(CanAdd));
        SaveCommand.NotifyCanExecuteChanged();
    }

    private AvoidSetRoomRow Row(RoomKey key) => new(key, _graph.GetRoom(key)?.DisplayName ?? "???");

    private void RefreshNames()
    {
        _loading = true;
        SetNames.Clear();
        foreach (AvoidRoomSet set in _sets.All) SetNames.Add(set.Name);
        SelectedSetName = _editing is { } editing ? SetNames.FirstOrDefault(n => n.Equals(editing, StringComparison.OrdinalIgnoreCase)) : null;
        _loading = false;
    }

    private void Select(string? name)
    {
        _loading = true;
        SelectedSetName = name is null ? null : SetNames.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
        _loading = false;
    }

    public void Dispose() => _sets.Store.Changed -= RefreshNames;
}
