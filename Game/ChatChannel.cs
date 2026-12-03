namespace MudPlay.Game;

// Channels recognised by ChatRouter. Drives the ConversationWindow filter
// toggles and the Trigger UI's "scope" dropdown (chat-only / specific channel).
public enum ChatChannel
{
    // "X gossips: …" — realm-wide gossip channel.
    Gossip,

    // "X says ..." in the current room.
    Local,

    // Incoming telepath: "X telepaths: …".
    TelepathIncoming,

    // Outgoing telepath echo: "--- Telepath sent to X ---".
    TelepathOutgoing,

    // "X gangpaths: …" — gang/guild channel.
    Gangpath,

    // "Broadcast from X …" — the numbered channel players `join` and speak on with `br`.
    Broadcast,

    // "X yells …" — room-shouted message, audible across nearby rooms.
    Yell,

    // Player entrance / exit / disconnect notices.
    RealmEvent,

    // Server-authored announcements: Paradigm's PvP notices, every one
    // prefixed "Server PvP Message: …" (a kill, "X just killed Y!", is one
    // form; realm-gated at the router), and Anomaly's "REALM FIRST! <boss> has
    // been slain!" and daily maintenance notices.
    Server,

    // BBS actions / emotes (MUD socials from the customizable `action list`) —
    // a full green line, room-local. Own POV starts "You …"; others' POV starts
    // with a room player's name. Grouped under the Local ("say") filter and chip
    // in the Conversation window, but the message text renders green. See
    // Game.ActionEmoteClassifier for detection.
    Social,

    // Synthetic separator inserted by ChatHistoryStore when the wall-clock date
    // rolls over mid-session. Not produced by ChatRouter; the Conversation
    // window renders these as a horizontal rule. ChatLogEntry.Message carries
    // the ISO date string ("2026-05-08").
    DaySeparator,
    // Structured party chat shares the local conversation filter.
    Party,
}
