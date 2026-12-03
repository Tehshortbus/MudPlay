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
}

// One part of a quest step row: prose, a room to walk to, a command to type, or the
// items it needs or gives. A room shows by name, with its coordinate in the tip and
// how far away it is once the step's quest is the one being read (MovesText).
public sealed partial class QuestStepSegmentViewModel : ObservableObject
{
    // What the part shows: the prose, the room's name, the command, or the items.
    public string Text { get; }

    // Non-null for a part that does something when clicked (Walk, Send).
    public IRelayCommand? Command { get; }

    public QuestStepLinkKind Kind { get; }

    // The room a Walk part goes to.
    public RoomKey? Room { get; }

    public string? Tip { get; }

    // How many moves the room is from where the character stands ("12 moves",
    // "here"), filled in for the quest being read; null until then.
    [ObservableProperty] private string? _movesText;

    public bool IsProse => Kind == QuestStepLinkKind.None;
    public bool IsWalk => Kind == QuestStepLinkKind.Walk;
    public bool IsSend => Kind == QuestStepLinkKind.Send;
    public bool IsNeeds => Kind == QuestStepLinkKind.Needs;
    public bool IsGets => Kind == QuestStepLinkKind.Gets;

    public QuestStepSegmentViewModel(string text, QuestStepLinkKind kind = QuestStepLinkKind.None)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Kind = kind;
    }

    public QuestStepSegmentViewModel(string text, IRelayCommand command, QuestStepLinkKind kind,
        RoomKey? room = null, string? tip = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(command);
        Text = text;
        Command = command;
        Kind = kind;
        Room = room;
        Tip = tip;
    }
}
