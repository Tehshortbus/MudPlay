using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MudPlay.Game.Map;

namespace MudPlay.ViewModels.CharacterWorkshop;

// What one part of a quest step is, and so how the step card shows it.
public enum QuestStepLinkKind
{
    None,   // plain prose
    Walk,   // a (map/room) coordinate: a chip with the room's name that walks there
    Send,   // a quoted command: a chip that types it at the game
    Needs,  // "(… required)": what the step needs on hand
    Gets,   // "(get …)": what the step hands over
    From,   // "(from …)": the chest an item comes out of
    Alignment, // "(alignment …)": the evil points the step admits
    KillLoop, // "(loops the 30 nearest of N rooms …)": a chip that shows those rooms on the map
}

// One part of a quest step row: prose, a room to walk to, a command to type, or an
// item it needs, gives or comes from. A room shows by name, with its coordinate in the
// tip and how far away it is once the step's quest is the one being read (MovesText).
// An item the game data knows opens its record, where its sources are.
public sealed partial class QuestStepSegmentViewModel : ObservableObject
{
    // What the part shows: the prose, the room's name, the command, or the items.
    public string Text { get; }

    // Non-null for a part that does something when clicked (Walk, Send, KillLoop).
    public IRelayCommand? Command { get; }

    public QuestStepLinkKind Kind { get; }

    // The room a Walk part goes to.
    public RoomKey? Room { get; }

    public string? Tip { get; }

    // What the chip shows on hover: an item chip's stats, else the plain hint.
    public object? HoverTip => StatsTip ?? (object?)Tip;
    public MudPlay.ViewModels.GameData.Edit.ItemStatsTip? StatsTip { get; }

    // How many moves the room is from where the character stands ("12 moves",
    // "here"), filled in for the quest being read; null until then.
    [ObservableProperty] private string? _movesText;

    public bool IsProse => Kind == QuestStepLinkKind.None;
    public bool IsWalk => Kind == QuestStepLinkKind.Walk;
    public bool IsSend => Kind == QuestStepLinkKind.Send;
    public bool IsNeeds => Kind == QuestStepLinkKind.Needs;
    public bool IsGets => Kind == QuestStepLinkKind.Gets;
    public bool IsAlignment => Kind == QuestStepLinkKind.Alignment;
    public bool IsKillLoop => Kind == QuestStepLinkKind.KillLoop;
    public bool IsItem => Kind is QuestStepLinkKind.Needs or QuestStepLinkKind.Gets or QuestStepLinkKind.From;
    public bool IsItemLink => IsItem && Command is not null;
    public bool IsItemPlain => IsItem && Command is null;

    // An item chip's label: "needs naga tail", "gets cloak", "from iron-banded chest".
    public string ChipText => Kind switch
    {
        QuestStepLinkKind.Needs => "needs " + Text,
        QuestStepLinkKind.Gets => "gets " + Text,
        QuestStepLinkKind.From => "from " + Text,
        _ => Text,
    };

    public QuestStepSegmentViewModel(string text, QuestStepLinkKind kind = QuestStepLinkKind.None)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Kind = kind;
    }

    public QuestStepSegmentViewModel(string text, IRelayCommand command, QuestStepLinkKind kind,
        RoomKey? room = null, string? tip = null, MudPlay.ViewModels.GameData.Edit.ItemStatsTip? statsTip = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(command);
        Text = text;
        Command = command;
        Kind = kind;
        Room = room;
        Tip = tip;
        StatsTip = statsTip;
    }
}
