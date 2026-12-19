namespace MudPlay.Game.Map.MpFile;

// Room is where the GOTO goes, or null when it couldn't be placed. Hint is the room
// the name's "-map room" hint gives, when that room is on the map, placed or not:
// a GOTO already shipped at either room is already there.
public sealed record MegaMudGotoPlacement(RoomKey? Room, RoomKey? Hint);
