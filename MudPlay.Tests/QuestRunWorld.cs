using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MudPlay.Game;
using MudPlay.Game.Cash;
using MudPlay.Game.Inventory;
using MudPlay.Game.Map;
using MudPlay.Game.Quests;
using MudPlay.Game.Quests.Runner;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using MudPlay.Terminal;

namespace MudPlay.Tests;

// A quest run's world, wired as AppServices wires the runner: the quest graph and the
// quest crawl read from a small TBInfo set, the walker on a small map, the room search's
// quest placements, the inventory reading server text through ServerFeed, and the
// client's quest-flag reader (QuestFlagSyncManager) reading each fresh value the way the
// client does — an `abil <flag>` whose granted row the server answers through the feed,
// or on Stock the `sys god <name> abil` dump. Respond scripts what the server does when
// the run types a command.
//
//                     1/5 Rat Lair (rat king #7)    1/15 Hill ~go hole~ 1/16 Tunnel ─E─ 1/17 Outpost
//                      |N                          /NE
//   1/8 Quarters ─W─ 1/1 Square ─E─ 1/2 Hall (Annora #5) ─E─ 1/3 Lever Room (ghoul lord #8) ─E─ 1/4 Ring Shop ─E(vault key)─ 1/6 Vault
//   (Markus #9)        |S
//   1/14 Ossuary ─W─ 1/13 Crypt ─W(crypt key)─ 1/9 Gatehouse ─E─ 1/11 Monk Cells ─E─ 1/18 Monk Yard ─E─ 1/19 Bell Tower
//                                               |S (black serpent key [or 81 picklocks])
//                                              1/10 Study ─E─ 1/12 Inner Cloister
//   The doors want their key or 81 picklocks; the character has no picklocks.
//   Dark monk lairs: the Monk Cells (one slot, the monk alone), the Monk Yard (one slot,
//   the monk or a novice), the Bell Tower (two slots, the monk alone) and, behind the
//   serpent door, the Inner Cloister. The monk also wanders the Gatehouse, which is no lair.
//   The Hill's hole is a teleport, both ways; no automatic walk may use it unless a test
//   lists it (AutomaticTeleports).
//
// Flag 900, "The Silver Ring" (complete at 3):
//   to 1  `ask annora quest`  (gives the sealed letter)
//   to 2  `pull lever` in 1/3
//   to 3  `ask annora return`  takes the silver ring (sold at 1/4 for 25 copper)
// Flag 901, "Rat King" (complete at 1): the rat king's death runs the step.
// Flag 902, "Lost Note" (complete at 1): its one step traces to nothing a run can do.
// Flag 903, "Annora's Gift" (complete at 1): `ask annora gift`, with or without the ring.
// Flag 904, "The Vault" (complete at 1): `open chest` in the vault, behind a door only the
// vault key opens (nothing sells or hands it over).
// Flag 905, "Ghoul Lord" (complete at 1): the engine runs the step when the ghoul lord
// (#8, placed in the lever room, no death spell) dies — a kill hook. Only a red iron
// weapon hits him (ReqToHit 1, spell immunity 15), as with Anomaly's Pharaoh Rastep.
// Flag 906, "Devotion" (complete at 1): `pray` for class 1, `meditate` for class 2, in the square.
// Flag 907, "Oath" (complete at 1): `swear` in the square, or `convert` for one who holds
// the rat king's flag (a line checking another quest's progress).
// Flag 908, "Altar" (complete at 1): `kneel at altar` or `kneel`, two wordings of one script.
// Flag 909, "Gate" (complete at 3): `ring bell` (to 1), then `open gate` (drafted 1 to 3).
// Flag 910, "Toll Stone" (complete at 1): `place coin` in the square, taking a vault coin
// that only the shop inside the vault sells.
// Flag 911, "Tomb" (complete at 1): `touch sarcophagus` in 1/7, a room no exit leads to;
// SysGotos puts a goto landing there (the walker's own sys-goto planner reads it).
// Flag 912, "Markus Proof" (complete at 2), the shape of Anomaly's Evil 1st Alignment Quest:
//   to 1  `take oath` in the square;
//   Markus's death (#9, death spell 51 → endcast 52 → textblock 7131), at flag value 1,
//   hands over the severed head and the locked box, stopping at a failitem for either one
//   already carried;
//   to 2  `present proof` in the square takes both.
// Flag 913, "Ledger" (complete at 1): `read ledger` in the Study, behind the door whose
// black serpent key only dark monks drop (20%): their lair in the Monk Cells is on this
// side of the door, the Inner Cloister's behind it.
// Flag 914, "Crypt Candle" (complete at 1): `light candle` in the Crypt, behind the door
// whose crypt key only crypt ghouls drop (20%), and their only lair is behind that door.
// Flag 915, "Outpost Orders" (complete at 2), the shape of the walk from Balthazar to
// Commander Markus: `read orders` in the Study (to 1), then `ring gong` in the Outpost,
// which only the Hill's hole reaches.
//
// Off the map above: the Chapel (1/20, the Bishop #13) north of the Hall through an exit
// shut to a character past Seedy; the Den (1/21, the greasy thief #14) west of the
// Quarters; the Cellar (1/24) south of the Lever Room, behind an exit that wants the
// cellar pass; the Golem Pen (1/25, the cog golem #15) west of the Rat Lair; the Dock
// (1/28, the ferryman #16) north-west of the Square, with the Sewer (1/29, a sewer rat
// lair) west of it; and the Sky Dock (1/26) and Sky Hall (1/27), which no exit leads to.
// A short cut from the Square straight to the Lever Room wants an old token nothing
// supplies. A sentry (#18) stands in the Outpost.
//
// Flag 916, "Chalice" (complete at 2), the shape of Anomaly's Blood Champ: the golden
// chalice goes to the Bishop (`ask bishop return`, white gloves) or, for a character
// with 40 evil points or more, to the greasy thief (`ask greasy thief return`, a black
// potion). Each has a line for a character without the flag and one for it at 1.
// Flag 917, "Cellar" (complete at 1): `taste wine` in the Cellar; `search nest` in the
// Rat Lair hands the cellar pass over.
// Flag 918, "Great Gear" (complete at 1): `mount gear` in the Square takes a great gear,
// which `fit cogs` in the Lever Room makes of a bronze cog (the Ring Shop's, 10 copper)
// and an iron cog (the cog golem's, every time).
// Flag 919, "Sky Hall" (complete at 2): `ring chime` in the Square (to 1), then `touch
// orb` in the Sky Hall, which sends the character back to the Square. The ferryman's
// `passage` carries a neutral character whose flag stands at 1 or more to the Sky Dock.
// Flag 920, "Rat Tails" (complete at 1): `offer tails` in the Square takes three rat
// tails, which sewer rats drop (50%).
// Flag 921, "Ruby" (complete at 3): `move ruby` (to 1), `get ruby` (1 to 2), and `touch
// ruby`, which goes straight to 3 from anything up to 2.
// Flag 922, "Badge" (complete at 1): `pin badge` in the Square takes the sentry's badge
// (every time), and the sentry stands past the Hill's hole.
// Flag 923, "Loft" (complete at 1): `sweep loft` in the Gear Loft (1/30), south of the
// Ring Shop behind an exit that wants the great gear.
// Flag 924, "Watch" (complete at 1): `salute` in the Watch Room (1/31), north of the Den
// behind an exit that wants the sentry's badge.
// Flag 925, "Dust" (complete at 1): `scatter dust` in the Square takes wraith dust, which
// only the wraith drops (every time). The wraith stands nowhere: the death of the husk in
// the Barrow (1/32, west of the Sewer) brings it.
// Flag 926, "Mist" (complete at 2): `wade in` in the Square (to 1), then `offer pearl`
// there takes the mist pearl, which the bog mist's death hands over at flag value 1. The
// bog mist stands nowhere: `stir mire` in the Mire (1/33, south of the Barrow) brings it.
// Flag 927, "Pantry" (complete at 2): `knock twice` in the Square (to 1), then `salt
// stew` in the Pantry (1/34), which no exit leads into. `take salt` in the Rat Lair hands
// the salt over and casts a spell whose script sends the character to the Pantry.
// Flag 928, "Post" (complete at 1): `post letter` in the Square takes the sealed letter,
// which only the Silver Ring's first step hands over.
// Flag 930, "Serpent Key" (complete at 1): `show key` in the Square takes the black
// serpent key, which only dark monks drop (20%), in the lairs of the Monk Cells, the Monk
// Yard and the Bell Tower (and the Inner Cloister, behind the door that key opens).
// Flag 931, "Wolf Bounty" (complete at 6): `sign bounty` in the Square (to 1), a grey
// wolf's death for each of 2, 3 and 4 (the wolf roams five rooms and lairs in the Wolf Den,
// 1/60, and the Wolf Run, 1/61, north of the Ring Shop), a marsh adder's
// for 5, then `cash bounty` in the Square.
// Flag 932, "Feather" (complete at 2), the shape of Anomaly's Phoenix Feather from the
// magical rod to the necromancer: `ask annora rod` (to 1) hands over the quartz rod, and
// `dig vein` (to 2) is in the Amethyst Cave, whose only way in from the Square crosses
// three item gates: the Alchemist Hut (1/36, SW of the Square, the gnome alchemist #24)
// south to the Waterfall (1/37), down to the Cave Mouth (1/38) with the levitation potion,
// east to the Ruin (1/39) with the tin fork, east to the Amethyst Cave (1/40) with the
// rod. The alchemist's `potion` hands a potion over for 100 copper once the flag is at 1
// or more, a line no step takes the potion from; a test says where the fork comes from.
// Flag 933, "Riddle" (complete at 2), the shape of the start of Anomaly's Phoenix Feather
// Quest: `ask hermit riddle` in the Padded Cell (to 1), then `carve answer` in the Square.
// The cell (1/48) is inside a maze of random teleports shaped like the Warped Asylum: the
// Ward (1/45, down from the Square) has the one-way mouth, an east exit that casts the
// warp into the Warped Halls (1/46, 1/47), and no exit, command or spell leads back out.
// The game's way out is to leave the game.
// Flag 934, "Scroll" (complete at 2), the shape of the Sunstone quest's books: `study
// scroll` in the Square (to 1), then `study tome` there (1 to 2), whose line takes ten
// seconds (`adddelay 10`) and rolls against a skill before it moves the flag.
// Flag 935, "Chime" (complete at 2), the shape of the Sunstone quest's gated ways: `rap
// door` in the Square (to 1), then `ring chime` in the Belfry (1/49, up from the Square),
// whose exit lets through only a character whose flag 935 is at 1 or more.
// Flag 936, "Warden" (complete at 2), the shape of the Sunstone quest's end: the crypt
// warden's death (to 1) in the Crypt (1/52), then `carve name` in the Square. The Crypt
// is one step above the Summit (1/51), which no exit leads to: only the pyramid solver
// climbs there, from the Firepit (1/50, south of the Hall). No exit leads out of the
// Crypt; a test says where it throws whoever stands in it once it is empty.
// Flag 937, "Beads" (complete at 1): `offer bead` in the Square takes a prayer bead, which
// only the temple acolyte drops: a good monster that lairs in the Monk Cells and the Yard.
// Flag 938, "Crucible" (complete at 1), the shape of Anomaly's Apparatus Quest: `smash
// crucible` in the Workshop (1/54), which the room also words `attack crucible` and
// `break crucible`, down from the Hall through an exit that wants the greasy bracelet. Only the wererat envoy carries one, always, and it stands in one room
// of its own: the Guest Room (1/53), up from the Hall.
// Flag 939, "Candle" (complete at 1): `light candle` in the Shrine (1/56), north-east of
// the Hall through an exit that wants the bog charm, which the marsh hag in her Hut
// (1/55, north-west of the Hall) carries four times in ten. The Bog Stall (1/57) lies
// south-east of the Hall through an exit that wants a bronze cog (the Ring Shop's).
// Flag 940, "Lantern" (complete at 1): `light lantern` in the Lamp Room (1/58), which has
// two ways in and none open: south-west of the Hall through an exit that wants lamp oil,
// and, a step longer, south of the Hag's Hut through one that wants a lamp wick. Nothing
// gives either until a test puts one in a shop.
internal sealed class QuestRunWorld : IDisposable
{
    public static readonly RoomKey Square = new(1, 1);
    public static readonly RoomKey Hall = new(1, 2);
    public static readonly RoomKey LeverRoom = new(1, 3);
    public static readonly RoomKey RingShop = new(1, 4);
    public static readonly RoomKey Lair = new(1, 5);
    public static readonly RoomKey Vault = new(1, 6);

    public const int RingFlag = 900;
    public const int RatFlag = 901;
    public const int LostFlag = 902;
    public const int GiftFlag = 903;
    public const int VaultFlag = 904;
    public const int GhoulFlag = 905;
    public const int DevotionFlag = 906;
    public const int OathFlag = 907;
    public const int AltarFlag = 908;
    public const int GateFlag = 909;
    public const int TollFlag = 910;
    public const int TombFlag = 911;
    public const int MarkusFlag = 912;
    public const int LedgerFlag = 913;
    public const int CryptFlag = 914;
    public const int OrdersFlag = 915;
    public const int ChaliceFlag = 916;
    public const int CellarFlag = 917;
    public const int GearFlag = 918;
    public const int SkyFlag = 919;
    public const int TailsFlag = 920;
    public const int RubyFlag = 921;
    public const int BadgeFlag = 922;
    public const int LoftFlag = 923;
    public const int WatchFlag = 924;
    public const int DustFlag = 925;
    public const int MistFlag = 926;
    public const int PantryFlag = 927;
    public const int PostFlag = 928;
    public const int FangFlag = 929;
    public const int KeyFlag = 930;
    public const int BountyFlag = 931;
    public const int FeatherFlag = 932;
    public const int RiddleFlag = 933;
    public const int ScrollFlag = 934;
    public const int ChimeFlag = 935;
    public const int WardenFlag = 936;
    public const int BeadFlag = 937;
    public const int CrucibleFlag = 938;
    public const int CandleFlag = 939;
    public const int WereratEnvoy = 28;
    public const int MarshHag = 29;
    public const int Bracelet = 331;
    public const int BogCharm = 332;
    public const int LanternFlag = 940;
    public const int LampOil = 333;
    public const int LampWick = 334;
    public static readonly RoomKey LampRoom = new(1, 58);
    public static readonly RoomKey GuestRoom = new(1, 53);
    public static readonly RoomKey Workshop = new(1, 54);
    public static readonly RoomKey Shrine = new(1, 56);
    public static readonly RoomKey BogStall = new(1, 57);
    public const int CryptWarden = 26;
    public const int TempleAcolyte = 27;
    public static readonly RoomKey Belfry = new(1, 49);
    public static readonly RoomKey Firepit = new(1, 50);
    public static readonly RoomKey Summit = new(1, 51);
    public static readonly RoomKey Crypt = new(1, 52);
    // A maze of random teleports behind a one-way mouth, shaped like the Warped Asylum:
    // the Ward's east exit casts the warp, and nothing inside leads back out.
    public static readonly RoomKey Ward = new(1, 45);
    public static readonly RoomKey WarpedHall = new(1, 46);
    public static readonly RoomKey PaddedCell = new(1, 48);
    public const int Hermit = 25;
    public const int Fork = 325;
    public const int Potion = 326;
    public const int Rod = 327;
    public const int Alchemist = 24;
    public static readonly RoomKey AlchemistHut = new(1, 36);
    public static readonly RoomKey AmethystCave = new(1, 40);
    public const int GreyWolf = 23;
    public const int Husk = 19;
    public const int Wraith = 20;
    public const int BogMist = 21;
    public const int GhoulLord = 8;
    public const int Ring = 300;
    public const int Letter = 301;
    public const int VaultKey = 302;
    public const int VaultCoin = 303;
    public const int SeveredHead = 304;
    public const int LockedBox = 305;
    public const int SerpentKey = 306;
    public const int CryptKey = 307;
    public const int CellarPass = 311;
    public const int OldToken = 315;
    public const int CogGolem = 15;
    public const int Sentry = 18;
    public const int Annora = 5;
    public const int RatKing = 7;
    public const int Markus = 9;
    public static readonly RoomKey Quarters = new(1, 8);
    public static readonly RoomKey Gatehouse = new(1, 9);
    public static readonly RoomKey Study = new(1, 10);
    public static readonly RoomKey MonkCells = new(1, 11);
    public static readonly RoomKey MonkYard = new(1, 18);
    public static readonly RoomKey BellTower = new(1, 19);
    public static readonly RoomKey Hill = new(1, 15);
    public static readonly RoomKey Tunnel = new(1, 16);
    public static readonly RoomKey Outpost = new(1, 17);
    public const int DarkMonk = 10;
    public const string HoleTeleport = "Hill (1/15) ⇄ Tunnel (1/16)";
    public static readonly RoomKey Tomb = new(1, 7);
    public static readonly RoomKey Chapel = new(1, 20);
    public static readonly RoomKey Den = new(1, 21);
    public static readonly RoomKey Cellar = new(1, 24);
    public static readonly RoomKey GolemPen = new(1, 25);
    public static readonly RoomKey SkyDock = new(1, 26);
    public static readonly RoomKey SkyHall = new(1, 27);
    public static readonly RoomKey Dock = new(1, 28);
    public static readonly RoomKey Sewer = new(1, 29);
    public static readonly RoomKey Loft = new(1, 30);
    public static readonly RoomKey WatchRoom = new(1, 31);
    public static readonly RoomKey Barrow = new(1, 32);
    public static readonly RoomKey Mire = new(1, 33);
    public static readonly RoomKey Pantry = new(1, 34);
    public static readonly RoomKey ReedBed = new(1, 35);
    public static readonly RoomKey WolfDen = new(1, 60);
    public static readonly RoomKey WolfRun = new(1, 61);
    public const int MarshAdder = 22;
    public const int AdderFang = 324;
    public const int SewerRat = 17;
    public const int RatTail = 319;

    private const string Rooms = """
        [
          { "Map Number": 1, "Room Number": 1, "Name": "Square", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/5", "S": "1/9", "E": "1/2", "W": "1/8", "NE": "1/15", "NW": "1/28", "SE": "1/3 (Item: 315)", "SW": "1/36", "U": "1/49 (Ability: 935 w/value 1 to 999)", "D": "1/45" },
          { "Map Number": 1, "Room Number": 2, "Name": "Hall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 5,
            "N": "1/20 (Alignment: Saint to Seedy)", "S": "1/50", "E": "1/3", "W": "1/1", "NE": "1/56 (Item: 332)", "NW": "1/55", "SE": "1/57 (Item: 313)", "SW": "1/58 (Item: 333)", "U": "1/53", "D": "1/54 (Item: 331)" },
          { "Map Number": 1, "Room Number": 3, "Name": "Lever Room", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 8,
            "N": "0", "S": "1/24 (Item: 311)", "E": "1/4", "W": "1/2", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 4, "Name": "Ring Shop", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/60", "S": "1/30 (Item: 312)", "E": "1/6 (Item: 302)", "W": "1/3", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 5, "Name": "Rat Lair", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 7,
            "N": "0", "S": "1/1", "E": "0", "W": "1/25", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 6, "Name": "Vault", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "1/4", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 7, "Name": "Sealed Tomb", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 8, "Name": "Quarters", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 9,
            "N": "0", "S": "0", "E": "1/1", "W": "1/21", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 9, "Name": "Gatehouse", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/1", "S": "1/10 (Key: 306 [or 81 picklocks])", "E": "1/11", "W": "1/13 (Key: 307 [or 81 picklocks])",
            "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 10, "Name": "Study", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/9 (Key: 306 [or 31 picklocks])", "S": "0", "E": "1/12", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 11, "Name": "Monk Cells", "Light": 0, "Shop": 0, "Lair": "(Max 1): 10,[1-1-1-1]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "1/18", "W": "1/9", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 12, "Name": "Inner Cloister", "Light": 0, "Shop": 0, "Lair": "(Max 1): 10,[1-1-1-1]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "1/10", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 13, "Name": "Crypt", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "1/9 (Key: 307 [or 31 picklocks])", "W": "1/14", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 14, "Name": "Ossuary", "Light": 0, "Shop": 0, "Lair": "(Max 1): 11,[2-1-1-1]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "1/13", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 15, "Name": "Hill", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0, "CMD": 7200,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "1/1", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 16, "Name": "Tunnel", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0, "CMD": 7201,
            "N": "0", "S": "0", "E": "1/17", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 17, "Name": "Outpost", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 18,
            "N": "0", "S": "0", "E": "0", "W": "1/16", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 18, "Name": "Monk Yard", "Light": 0, "Shop": 0, "Lair": "(Max 1): 10,12,[1-1-2-1]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "1/19", "W": "1/11", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 19, "Name": "Bell Tower", "Light": 0, "Shop": 0, "Lair": "(Max 2): 10,[1-1-1-2]", "Delay": 3, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "1/18", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 20, "Name": "Chapel", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 13,
            "N": "0", "S": "1/2", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 21, "Name": "Den", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 14,
            "N": "1/31 (Item: 320)", "S": "0", "E": "1/8", "W": "1/35", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 35, "Name": "Reed Bed", "Light": 0, "Shop": 0, "Lair": "(Max 2): 22,[4-1-1-2]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "1/21", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 31, "Name": "Watch Room", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "1/21", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 24, "Name": "Cellar", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/3", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 25, "Name": "Golem Pen", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 15,
            "N": "0", "S": "0", "E": "1/5", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 26, "Name": "Sky Dock", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/27", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 27, "Name": "Sky Hall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "1/26", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 28, "Name": "Dock", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 16,
            "N": "0", "S": "0", "E": "0", "W": "1/29", "NE": "0", "NW": "0", "SE": "1/1", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 30, "Name": "Gear Loft", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/4", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 29, "Name": "Sewer", "Light": 0, "Shop": 0, "Lair": "(Max 2): 17,[3-1-1-2]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "0", "E": "1/28", "W": "1/32", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 32, "Name": "Barrow", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 19,
            "N": "0", "S": "1/33", "E": "1/29", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 33, "Name": "Mire", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/32", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 36, "Name": "Alchemist Hut", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 24,
            "N": "0", "S": "1/37", "E": "0", "W": "0", "NE": "1/1", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 37, "Name": "Waterfall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/36", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "1/38 (Item: 326)" },
          { "Map Number": 1, "Room Number": 38, "Name": "Cave Mouth", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "1/39 (Item: 325)", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "1/37", "D": "0" },
          { "Map Number": 1, "Room Number": 39, "Name": "Ruin", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "1/40 (Item: 327)", "W": "1/38", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 40, "Name": "Amethyst Cave", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "1/39", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 34, "Name": "Pantry", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "1/8", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 45, "Name": "Ward", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "1/46 (Cast: pre-0, post-64)", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "1/1", "D": "0" },
          { "Map Number": 1, "Room Number": 46, "Name": "Warped Hall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "1/48", "E": "1/47 (Cast: pre-0, post-64)", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 47, "Name": "Warped Hall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "1/46 (Cast: pre-0, post-64)", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 48, "Name": "Padded Cell", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 25,
            "N": "1/46", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 49, "Name": "Belfry", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "1/1" },
          { "Map Number": 1, "Room Number": 50, "Name": "Firepit", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/2", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 51, "Name": "Summit", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "1/52", "D": "0" },
          { "Map Number": 1, "Room Number": 52, "Name": "Crypt", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 26,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 53, "Name": "Guest Room", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 28,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "1/2" },
          { "Map Number": 1, "Room Number": 54, "Name": "Workshop", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "1/2", "D": "0" },
          { "Map Number": 1, "Room Number": 55, "Name": "Hag's Hut", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 29,
            "N": "0", "S": "1/58 (Item: 334)", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "1/2", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 56, "Name": "Shrine", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "1/2", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 57, "Name": "Bog Stall", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "0", "S": "0", "E": "0", "W": "0", "NE": "0", "NW": "1/2", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 58, "Name": "Lamp Room", "Light": 0, "Shop": 0, "Lair": "", "Delay": 0, "NPC": 0,
            "N": "1/55", "S": "0", "E": "0", "W": "0", "NE": "1/2", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 60, "Name": "Wolf Den", "Light": 0, "Shop": 0, "Lair": "(Max 1): 23,[5-1-1-1]", "Delay": 2, "NPC": 0,
            "N": "1/61", "S": "1/4", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" },
          { "Map Number": 1, "Room Number": 61, "Name": "Wolf Run", "Light": 0, "Shop": 0, "Lair": "(Max 1): 23,[5-1-1-1]", "Delay": 2, "NPC": 0,
            "N": "0", "S": "1/60", "E": "0", "W": "0", "NE": "0", "NW": "0", "SE": "0", "SW": "0", "U": "0", "D": "0" }
        ]
        """;

    private const string Monsters = """
        [ { "Number": 5, "Name": "Annora", "DeathSpell": 0 },
          { "Number": 7, "Name": "rat king", "DeathSpell": 50 },
          { "Number": 8, "Name": "ghoul lord", "DeathSpell": 0, "Abil-0": 158, "AbilVal-0": 1, "Abil-1": 139, "AbilVal-1": 15 },
          { "Number": 9, "Name": "Commander Markus", "Align": 4, "DeathSpell": 51 },
          { "Number": 10, "Name": "dark monk", "DeathSpell": 0, "DropItem-0": 306, "DropItem%-0": 20,
            "Summoned By": "Group: 1/9,Group(lair): 1/12,Group(lair): 1/11,Group(lair): 1/18,Group(lair): 1/19" },
          { "Number": 11, "Name": "crypt ghoul", "DeathSpell": 0, "DropItem-0": 307, "DropItem%-0": 20,
            "Summoned By": "Group(lair): 1/14" },
          { "Number": 12, "Name": "novice", "DeathSpell": 0, "Summoned By": "Group(lair): 1/18" },
          { "Number": 13, "Name": "Bishop", "DeathSpell": 0 },
          { "Number": 14, "Name": "greasy thief", "DeathSpell": 0 },
          { "Number": 15, "Name": "cog golem", "DeathSpell": 0, "DropItem-0": 314, "DropItem%-0": 100, "Summoned By": "Room 1/25" },
          { "Number": 16, "Name": "ferryman", "DeathSpell": 0, "GreetTXT": 7340 },
          { "Number": 17, "Name": "sewer rat", "DeathSpell": 0, "DropItem-0": 319, "DropItem%-0": 50,
            "Summoned By": "Group(lair): 1/29" },
          { "Number": 18, "Name": "sentry", "DeathSpell": 0, "DropItem-0": 320, "DropItem%-0": 100, "Summoned By": "Room 1/17" },
          { "Number": 19, "Name": "husk", "DeathSpell": 60, "Summoned By": "Room 1/32" },
          { "Number": 20, "Name": "wraith", "DeathSpell": 0, "DropItem-0": 321, "DropItem%-0": 100, "Summoned By": "Spell #60" },
          { "Number": 21, "Name": "bog mist", "DeathSpell": 61, "Summoned By": "Textblock #7401" },
          { "Number": 22, "Name": "marsh adder", "DeathSpell": 0, "DropItem-0": 324, "DropItem%-0": 5,
            "Summoned By": "Group(lair): 1/35" },
          { "Number": 23, "Name": "grey wolf", "DeathSpell": 0,
            "Summoned By": "Group: 1/2,Group: 1/3,Group: 1/4,Group: 1/8,Group: 1/5,Group(lair): 1/60,Group(lair): 1/61" },
          { "Number": 24, "Name": "gnome alchemist", "DeathSpell": 0, "Summoned By": "Room 1/36" },
          { "Number": 25, "Name": "hermit", "DeathSpell": 0, "Summoned By": "Room 1/48" },
          { "Number": 26, "Name": "crypt warden", "DeathSpell": 0 },
          { "Number": 27, "Name": "temple acolyte", "Align": 0, "DeathSpell": 0, "DropItem-0": 330, "DropItem%-0": 50,
            "Summoned By": "Group(lair): 1/11,Group(lair): 1/18" },
          { "Number": 28, "Name": "wererat envoy", "DeathSpell": 0, "DropItem-0": 331, "DropItem%-0": 100, "Summoned By": "Room 1/53" },
          { "Number": 29, "Name": "marsh hag", "DeathSpell": 0, "DropItem-0": 332, "DropItem%-0": 40, "Summoned By": "Room 1/55" } ]
        """;

    private const string Spells = """
        [ { "Number": 50, "Name": "rat king death", "Targets": 1, "Abil-0": 148, "AbilVal-0": 7020 },
          { "Number": 51, "Name": "Markus temp", "Targets": 12, "Abil-0": 151, "AbilVal-0": 52 },
          { "Number": 52, "Name": "markus text", "Targets": 1, "Abil-0": 148, "AbilVal-0": 7131 },
          { "Number": 60, "Name": "summon wraith", "Targets": 1, "MinBase": 20, "MaxBase": 20, "Abil-0": 12 },
          { "Number": 61, "Name": "mist temp", "Targets": 12, "Abil-0": 151, "AbilVal-0": 62 },
          { "Number": 62, "Name": "mist text", "Targets": 1, "Abil-0": 148, "AbilVal-0": 7400 },
          { "Number": 63, "Name": "pantry jump", "Targets": 13, "Abil-0": 148, "AbilVal-0": 7411 },
          { "Number": 64, "Name": "warp", "Targets": 1, "MinBase": 46, "MaxBase": 47, "Abil-0": 140, "AbilVal-0": 0, "Abil-1": 141, "AbilVal-1": 1 } ]
        """;

    private const string Items = """
        [ { "Number": 300, "Name": "silver ring" },
          { "Number": 301, "Name": "sealed letter" },
          { "Number": 302, "Name": "vault key" },
          { "Number": 303, "Name": "vault coin" },
          { "Number": 304, "Name": "severed head" },
          { "Number": 305, "Name": "locked box" },
          { "Number": 306, "Name": "black serpent key" },
          { "Number": 307, "Name": "crypt key" },
          { "Number": 311, "Name": "cellar pass" },
          { "Number": 312, "Name": "great gear" },
          { "Number": 313, "Name": "bronze cog" },
          { "Number": 314, "Name": "iron cog" },
          { "Number": 315, "Name": "old token" },
          { "Number": 316, "Name": "golden chalice" },
          { "Number": 317, "Name": "white gloves" },
          { "Number": 318, "Name": "black potion" },
          { "Number": 319, "Name": "rat tail" },
          { "Number": 320, "Name": "sentry badge" },
          { "Number": 321, "Name": "wraith dust" },
          { "Number": 322, "Name": "mist pearl" },
          { "Number": 323, "Name": "pantry salt" },
          { "Number": 324, "Name": "adder fang" },
          { "Number": 325, "Name": "tin fork" },
          { "Number": 326, "Name": "levitation potion" },
          { "Number": 327, "Name": "quartz rod" },
          { "Number": 328, "Name": "red iron hammer", "ItemType": 1, "Abil-0": 1101, "AbilVal-0": 1 },
          { "Number": 329, "Name": "red iron dagger", "ItemType": 1, "Abil-0": 1101, "AbilVal-0": 1 },
          { "Number": 330, "Name": "prayer bead" },
          { "Number": 331, "Name": "greasy bracelet" },
          { "Number": 332, "Name": "bog charm" },
          { "Number": 333, "Name": "lamp oil" },
          { "Number": 334, "Name": "lamp wick" } ]
        """;

    // Annora's keywords dispatch from 7000; each reply block calls the step block below it.
    private static readonly (int Number, string Action, string CalledFrom)[] TextBlocks =
    {
        (7000, "quest:7001\nreturn:7003\ngift:7041\nrod:7461", "Monster #5"),
        (7001, "text 7002", "Textblock #7000"),
        (7002, "failability 900:giveability 900 1:giveitem 301", "Textblock #7001"),
        (7003, "text 7004", "Textblock #7000"),
        (7004, "checkability 900 2:checkitem 300:takeitem 300:giveability 900 3:addexp 100", "Textblock #7003"),
        (7010, "pull lever:checkability 900 1:giveability 900 2", "Room 1/3"),
        (7020, "failability 901:giveability 901 1", "Spell #50"),
        // Called from a block the set doesn't have: nothing traces what sets it off.
        (7030, "failability 902:giveability 902 1", "Textblock #7031"),
        // Two lines behind one keyword, both landing on 1: the game runs the first whose
        // checks pass, so the ring is taken only by a character who has one.
        (7041, "text 7042", "Textblock #7000"),
        (7042, "failability 903:checkitem 300:takeitem 300:giveability 903 1\nfailability 903:giveability 903 1", "Textblock #7041"),
        (7050, "open chest:failability 904:giveability 904 1", "Room 1/6"),
        (7060, "failability 905:giveability 905 1", "Monster #8"),
        (7070, "pray:class 1:failability 906:giveability 906 1\nmeditate:class 2:failability 906:giveability 906 1", "Room 1/1"),
        (7080, "swear:failability 907:giveability 907 1\nconvert:checkability 901 1:failability 907:giveability 907 1", "Room 1/1"),
        (7090, "kneel at altar:failability 908:giveability 908 1\nkneel:failability 908:giveability 908 1", "Room 1/1"),
        (7100, "ring bell:failability 909:giveability 909 1\nopen gate:checkability 909 1:giveability 909 3", "Room 1/1"),
        (7110, "place coin:checkitem 303:takeitem 303:failability 910:giveability 910 1", "Room 1/1"),
        (7120, "touch sarcophagus:failability 911:giveability 911 1", "Room 1/7"),
        (7130, "take oath:failability 912:giveability 912 1", "Room 1/1"),
        (7131, "minlevel 1:testability 912 1:checkability 912 1:failitem 304:giveitem 304:failitem 305:giveitem 305", "Spell #52"),
        (7132, "present proof:checkability 912 1:testability 912 1:checkitem 304:checkitem 305:takeitem 304:takeitem 305:giveability 912 2", "Room 1/1"),
        (7140, "read ledger:failability 913:giveability 913 1", "Room 1/10"),
        (7150, "light candle:failability 914:giveability 914 1", "Room 1/13"),
        (7160, "read orders:failability 915:giveability 915 1", "Room 1/10"),
        (7161, "ring gong:checkability 915 1:giveability 915 2", "Room 1/17"),
        // The chalice: the Bishop's lines ask nothing of alignment, the thief's ask 40 evil points.
        (7300, "return:7301", "Monster #13"),
        (7301, "text 7302", "Textblock #7300"),
        (7302, "failability 916:checkitem 316:takeitem 316:giveability 916 2:giveitem 317\n"
            + "checkability 916 1:testability 916 1:checkitem 316:takeitem 316:giveability 916 2:giveitem 317", "Textblock #7301"),
        (7310, "return:7311", "Monster #14"),
        (7311, "text 7312", "Textblock #7310"),
        (7312, "evilaligned 40:failability 916:checkitem 316:takeitem 316:giveability 916 2:giveitem 318\n"
            + "evilaligned 40:checkability 916 1:testability 916 1:checkitem 316:takeitem 316:giveability 916 2:giveitem 318", "Textblock #7311"),
        (7320, "search nest:giveitem 311", "Room 1/5"),
        (7321, "taste wine:failability 917:giveability 917 1", "Room 1/24"),
        (7330, "mount gear:checkitem 312:takeitem 312:failability 918:giveability 918 1", "Room 1/1"),
        (7331, "fit cogs:takeitem 313:takeitem 314:giveitem 312", "Room 1/3"),
        // The ferryman's keyword checks alignment and the flag, then teleports.
        (7340, "passage:7341", "Monster #16"),
        (7341, "evilaligned -50 7345:goodaligned 29 7345:checkability 919 1:teleport 26 1:text 7342", "Textblock #7340"),
        (7343, "ring chime:failability 919:giveability 919 1", "Room 1/1"),
        (7344, "touch orb:checkability 919 1:giveability 919 2:teleport 1 1", "Room 1/27"),
        (7350, "offer tails:checkitem 319:takeitem 319:takeitem 319:takeitem 319:failability 920:giveability 920 1", "Room 1/1"),
        (7360, "move ruby:failability 921:giveability 921 1\nget ruby:checkability 921 1:testability 921 1:giveability 921 2\n"
            + "touch ruby:testability 921 2:giveability 921 3", "Room 1/1"),
        (7370, "pin badge:checkitem 320:takeitem 320:failability 922:giveability 922 1", "Room 1/1"),
        (7380, "sweep loft:failability 923:giveability 923 1", "Room 1/30"),
        (7390, "salute:failability 924:giveability 924 1", "Room 1/31"),
        (7392, "scatter dust:checkitem 321:takeitem 321:failability 925:giveability 925 1", "Room 1/1"),
        // The bog mist's death runs 7400 through its death spell's EndCast; `stir mire` brings it.
        (7400, "testability 926 1:checkability 926 1:failitem 322:giveitem 322", "Spell #62"),
        (7401, "stir mire:summon 21", "Room 1/33"),
        (7402, "wade in:failability 926:giveability 926 1\n"
            + "offer pearl:checkability 926 1:checkitem 322:takeitem 322:giveability 926 2", "Room 1/1"),
        // `take salt` casts the pantry jump, whose own script opens with the teleport.
        (7410, "take salt:testability 927 1:checkability 927 1:failitem 323:giveitem 323:cast 63", "Room 1/5"),
        (7411, "text 7412:teleport 34 1:checkability 927 1", "Spell #63"),
        (7413, "knock twice:failability 927:giveability 927 1", "Room 1/1"),
        (7414, "salt stew:checkability 927 1:checkitem 323:takeitem 323:giveability 927 2", "Room 1/34"),
        (7420, "post letter:checkitem 301:takeitem 301:failability 928:giveability 928 1", "Room 1/1"),
        (7430, "mount fang:checkitem 324:takeitem 324:failability 929:giveability 929 1", "Room 1/1"),
        (7440, "show key:checkitem 306:takeitem 306:failability 930:giveability 930 1", "Room 1/1"),
        // A counting quest: each grey wolf's death moves the flag one, from 1 to 4.
        (7450, "sign bounty:failability 931:giveability 931 1\n"
            + "cash bounty:checkability 931 5:testability 931 5:giveability 931 6", "Room 1/1"),
        (7452, "checkability 931 4:testability 931 4:giveability 931 5", "Monster #22"),
        (7451, "checkability 931 1:testability 931 1:giveability 931 2\n"
            + "checkability 931 2:testability 931 2:giveability 931 3\n"
            + "checkability 931 3:testability 931 3:giveability 931 4", "Monster #23"),
        (7461, "text 7462", "Textblock #7000"),
        (7462, "failability 932:giveability 932 1:giveitem 327", "Textblock #7461"),
        (7470, "potion:7471", "Monster #24"),
        (7471, "text 7472", "Textblock #7470"),
        (7472, "checkability 932 1:message 7473:price 100 7474:giveitem 326", "Textblock #7471"),
        (7480, "dig vein:checkability 932 1:giveability 932 2", "Room 1/40"),
        // The hermit sits in the maze's cell; the answer is carved in the Square.
        (7490, "riddle:7491", "Monster #25"),
        (7491, "text 7492", "Textblock #7490"),
        (7492, "failability 933:giveability 933 1", "Textblock #7491"),
        (7493, "carve answer:checkability 933 1:giveability 933 2\n"
            + "study scroll:failability 934:giveability 934 1\n"
            + "study tome:checkability 934 1:adddelay 10:testskill intellect 30 7494:giveability 934 2", "Room 1/1"),
        (7495, "rap door:failability 935:giveability 935 1\n"
            + "carve name:checkability 936 1:giveability 936 2\n"
            + "offer bead:checkitem 330:takeitem 330:failability 937:giveability 937 1", "Room 1/1"),
        (7496, "ring chime:checkability 935 1:giveability 935 2", "Room 1/49"),
        (7497, "failability 936:giveability 936 1", "Monster #26"),
        (7498, "attack crucible:failability 938:giveability 938 1\nbreak crucible:failability 938:giveability 938 1\n"
            + "smash crucible:failability 938:giveability 938 1", "Room 1/54"),
        (7499, "light candle:failability 939:giveability 939 1", "Room 1/56"),
        (7500, "light lantern:failability 940:giveability 940 1", "Room 1/58"),
        // The Hill's hole and the Tunnel's way back up: room commands that teleport.
        (7200, "go hole:teleport 16 1", "Room 1/15"),
        (7201, "go hole:teleport 15 1", "Room 1/16"),
    };

    private readonly string _root;
    private readonly ServerFeed _server;
    private readonly List<IDisposable> _dispose = new();

    public GameDataCache Cache { get; }
    public RoomGraphManager Graph { get; }
    public BfsMapper Bfs { get; }
    public RoomTracker Tracker { get; }
    public MovementCoordinator Coordinator { get; } = new();
    public AutoWalkManager Walker { get; }
    public ProfileService Profile { get; } = TestProfiles.Loaded();
    // The walker's gates read the pack, as the client's do.
    public MovementFilter Filter { get; }
    public RoomSearchService RoomSearch { get; }
    public bool LairsKnown { get; set; } = true;
    public MessageRouter Router { get; } = new();
    public GroundItemTracker Ground { get; }
    public MonsterDropIndex Drops { get; }
    public ItemSourceIndex Givers { get; }
    public TeleportMazeIndex Mazes { get; }
    // The maze rooms the walker's maze solver was asked to take the character to, and
    // why a solve under way was stopped. The solver is stood in for, as the combat
    // engine is: it takes the walk over from the walker, which goes idle for it, and a
    // test ends the solve as the solver does, through the walker (SolveMaze, FailMaze).
    public List<RoomKey> MazeSolves { get; } = new();
    public List<string> MazeSolvesStopped { get; } = new();
    // Settings → Other's "Enable the asylum (random-teleport maze) solver".
    public bool MazeSolverOn { get; set; } = true;
    // In a party as a follower, and how often the run sent the party it leads `@relog`.
    public bool Following { get; set; }
    public int PartyRelogs { get; private set; }
    // The climbs the walker handed to the pyramid solver, by the room each was for.
    public List<RoomKey> Climbs { get; } = new();
    public bool ClimbOn { get; set; } = true;
    // Where a room throws whoever stands in it once it holds no monster.
    public Dictionary<RoomKey, RoomKey> Emptied { get; } = new();
    // How often the run sent the game's exit with the client's entry armed, and why the
    // client wouldn't (its entry held back after a hang-up).
    public int Leaves { get; private set; }
    public string? LeaveRefusal { get; set; }
    private readonly SolverStandIn _solver;
    // Where the character's evil points can lie; null: not known.
    public (double Lo, double Hi)? EvilPoints { get; set; }
    public InventoryManager Inventory { get; } = new();
    public QuestFlagProbe Probe { get; }
    public QuestFlagSyncManager Flags { get; }
    // Stock's quest responses, recorded on the quest log as the client records them.
    public StockQuestResponseWatcher StockResponses { get; }
    // The ring quest's responses: the first line each of its steps prints on Stock.
    public static readonly (string Line, IReadOnlyList<(int Flag, int Value)> Steps)[] Responses =
    {
        ("Annora unfolds a map and points to the lever room.", new[] { (RingFlag, 1) }),
        ("The lever groans and a vault door rumbles open.", new[] { (RingFlag, 2) }),
        ("Annora slips the silver ring onto her finger and smiles.", new[] { (RingFlag, 3) }),
    };
    public ManualTimers Timers { get; } = new();
    public QuestRunner Runner { get; }
    public LogService Log { get; } = new();

    // ----- The server and the character, as a test sets them --------------------
    public Dictionary<int, int> ServerFlags { get; } = new();
    // The server answers `abil` with no granted row: the read comes back Unknown.
    public bool ReadsUnknown { get; set; }
    // The realm the flag is read on: `abil` on Paradigm and Anomaly (ParaMud), the god
    // dump on Stock, which takes sys-god powers.
    public RealmType Realm { get; set; } = RealmType.ParaMud;
    public bool SysGodPowers { get; set; }
    // Flag reads the client sent.
    public int Reads { get; private set; }
    // command → what the server does when the run types it.
    public Dictionary<string, Action> Respond { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Sent { get; } = new();
    public HashSet<int> Present { get; } = new();
    public List<string> Engaged { get; } = new();
    public string? SurvivalBusy { get; set; }
    // The combat engine has a fight (in the client this also makes SurvivalBusy "in combat").
    public bool Fighting { get; set; }
    // The weapon in the character's hand, as the inventory names it; null with none.
    public string? Wielded { get; set; }
    // The monsters the player's Game Data keeps as a Friend or a Neutral.
    public HashSet<int> KeptOutOfFights { get; } = new();
    // The trades the game data has for an item nothing else gives, by item.
    public Dictionary<int, List<QuestItemSource>> Trades { get; } = new();
    public string? MovementBusy { get; set; }
    // The movement holding the character is the player's own loop, Auto-Lair or walk,
    // which a run they start takes back; what it took.
    public bool MovementIsThePlayers { get; set; }
    public List<string> MovementTaken { get; } = new();
    public bool AutoCombatOn { get; set; } = true;
    public bool InGame { get; set; } = true;
    public string? Identity { get; set; } = "Test BBS/Realm/Ermias";
    public int InventoryRefreshes { get; private set; }
    // shop room → (shop name, price per copy) for each item a shop sells.
    public Dictionary<int, List<(RoomKey Room, string Shop, long Price)>> Shops { get; } = new()
    {
        [Ring] = new() { (RingShop, "Ring Shop", 25) },
        [VaultCoin] = new() { (Vault, "Vault Shop", 5) },
        [313] = new() { (RingShop, "Ring Shop", 10) },
    };
    // What the run's walks asked the path-item engines for on their way: (item, copies),
    // and the walks planned through the gates those items open.
    public List<(int Item, int Copies)> WalkFetches { get; } = new();
    public List<RoomKey> WalksThroughGates { get; } = new();
    // The gate items each of those walks was told to go round, by where it was going.
    public Dictionary<RoomKey, int[]> WalksRound { get; } = new();
    // A quest's written guide (Quest Status' checklist), by flag.
    public Dictionary<int, string> Guides { get; } = new();
    // The farms the run started (a loop's, or Auto-Lair's over lairs), why each ended, and
    // a refusal to start one. The engines themselves are stood in for, as the combat
    // engine is.
    public List<QuestRunHunt> Hunts { get; } = new();
    public List<string> HuntsStopped { get; } = new();
    public string? HuntRefusal { get; set; }
    // Settings → Teleports' list: the teleports an automatic walk may use. Empty, as a
    // profile starts.
    public HashSet<(RoomKey From, RoomKey To)> AutomaticTeleports { get; } = new();
    // The boss rooms marked "stop before entering": the walker ends a walk to one a room short.
    public HashSet<RoomKey> StopBeforeRooms { get; } = new();
    // Each walk the run asked for, and whether it was told to go into a stop-before room.
    public List<(RoomKey Room, bool Enter)> WalkEnters { get; } = new();
    // The board's goto table, for a character with the sys goto power; the jumps fired.
    public List<SysopGotoLocation> SysGotos { get; } = new();
    public List<string> SysGotosFired { get; } = new();
    public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 20, 0, 0, TimeSpan.Zero);
    // The loop library: a loop's name → the rooms of its circuit.
    public Dictionary<string, RoomKey[]> Loops { get; } = new(StringComparer.OrdinalIgnoreCase);
    // This character and the members following it; 1 alone.
    public int Party { get; set; } = 1;
    // Where the quest flag stands for each party member who answers `@quest`, and the
    // members who give no step: what the PartyFlags port reports.
    public Dictionary<string, int> MemberFlags { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> SilentMembers { get; } = new();
    // The character's skill values by roll word, as the RollSkill port reports them.
    public Dictionary<string, int> Skills { get; } = new(StringComparer.OrdinalIgnoreCase);

    // asksAlignment binds the run's `who` (QuestRunPorts.AskAlignment), as AppServices does:
    // a test answers it through Respond. Left unbound, a run goes by EvilPoints as set.
    public QuestRunWorld(bool asksAlignment = false)
    {
        _root = Path.Combine(Path.GetTempPath(), "mudplay-questrun-" + Path.GetRandomFileName());
        string set = Path.Combine(_root, "alpha");
        Directory.CreateDirectory(set);
        File.WriteAllText(Path.Combine(set, "Rooms.json"), Rooms);
        File.WriteAllText(Path.Combine(set, "Monsters.json"), Monsters);
        File.WriteAllText(Path.Combine(set, "Spells.json"), Spells);
        File.WriteAllText(Path.Combine(set, "Items.json"), Items);
        File.WriteAllText(Path.Combine(set, "Lairs.json"), "[]");
        File.WriteAllText(Path.Combine(set, "TBInfo.json"), JsonSerializer.Serialize(TextBlocks.Select(b =>
            new Dictionary<string, object> { ["Number"] = b.Number, ["Action"] = b.Action, ["Called From"] = b.CalledFrom })));

        Cache = new GameDataCache(_root);
        Cache.SwitchSet("alpha");
        TBInfoStore textblocks = new(Cache);
        textblocks.OnActiveSetChanged("alpha");
        // With the spell catalog, as AppServices builds it: a cast-on-walk exit whose spell
        // teleports at random is no route, and a pocket behind one is a maze.
        Graph = new RoomGraphManager(Cache, log: null, textblocks, new MudPlay.Game.Spells.KnownSpellCatalog(Cache));
        Graph.OnActiveSetChanged("alpha");
        Mazes = new TeleportMazeIndex(Graph);
        Bfs = new BfsMapper(Graph);
        Tracker = new RoomTracker(Graph);
        Filter = new MovementFilter(Profile)
        {
            InventoryReadyProbe = () => Inventory.IsLoaded,
            // As AppServices binds them: while a plan is laid out before Start, what the
            // plan holds and the flag's value by the step looked at; else what is carried
            // and the value a run under way has read.
            ItemCarriedProbe = id => Runner?.HeldOnPaper(id) ?? Carried(id) > 0,
            AbilityValueProvider = ability => Runner?.StageOnPaper(ability) ?? Runner?.StageOf(ability),
            // As on Anomaly, whose engine holds a character to an exit cell's window.
            AbilityCellsEnforcedProvider = () => true,
            // A character with no picklocks: the gatehouse doors open with their key alone.
            StrengthProvider = () => 100,
            PicklocksProvider = () => 0,
            MaxBashableStrengthProvider = () => 100,
        };
        Walker = new AutoWalkManager(Graph, Bfs, Tracker, Coordinator, Filter);
        Walker.SetWireSender(_ => { });
        // The client's sys-goto shortcut planner on the walker, over the goto table a test
        // fills (empty: no goto power) and a known level, as AppServices wires it.
        Walker.SetSysGotoPlanner(new SysopGotoRoutePlanner(Graph, Bfs, () => SysGotos, () => 50),
            loc => SysGotosFired.Add(loc.Name));
        // Teleports as AppServices wires them: the automatic-walk list, the lines of the
        // Settings → Teleports tab, and what is typed to take one.
        Walker.SetAutomaticWalkTeleports(() => AutomaticTeleports);
        Walker.SetBossStopRooms(() => StopBeforeRooms);
        _solver = new SolverStandIn(this);
        Walker.SetMazeSolver(_solver);
        Walker.SetPyramidSolver(_solver);
        IReadOnlyList<TeleportChoice> teleportLines = TeleportCatalog.Build(Graph, (_, _) => "go hole");
        Walker.SetTeleportChoices(() => teleportLines);
        Walker.SetTeleportResolver((_, _) => "go hole");
        RoomSearch = new RoomSearchService(Graph, Cache, Bfs, new RoomBlacklistStore());

        DefaultPatterns.Seed(Router);
        _server = new ServerFeed(Router);
        Ground = new GroundItemTracker(Router, new CurrencyNaming());
        Ground.AttachLineExtractor(_server.Lines);
        _dispose.Add(Ground);
        Drops = new MonsterDropIndex(Cache);
        Drops.OnActiveSetChanged("alpha");
        Givers = new ItemSourceIndex(Cache, textblocks);
        Inventory.AttachLineExtractor(_server.Lines);
        _dispose.Add(Inventory);

        Probe = new QuestFlagProbe(AnswerAbil) { PerFlagPace = TimeSpan.Zero, SettleWindow = TimeSpan.Zero };
        Probe.AttachLineExtractor(_server.Lines);
        _dispose.Add(Probe);
        Flags = new QuestFlagSyncManager(Cache, Profile, new QuestStore(), Probe,
            realm: () => Realm, hasSysopPowers: () => SysGodPowers, characterName: () => "Ermias",
            classId: () => ClassId, enabled: () => false, isInRealm: () => InGame, reannounce: () => { },
            availableQuests: () => Array.Empty<QuestAvailabilityInfo>(), now: () => Now);
        StockResponses = new StockQuestResponseWatcher(new QuestResponseTable(Responses),
            onStock: () => Realm == RealmType.Stock, record: values => Flags.MarkObserved(values), log: Log);
        StockResponses.AttachLineExtractor(_server.Lines);

        Runner = new QuestRunner(new QuestRunPorts
        {
            GameData = Cache,
            QuestFor = (flag, step) => QuestCrawler.Crawl(Cache, null).FirstOrDefault(q => q.Flag == flag && q.Step == step) is { } q
                ? new QuestRunTarget(q, QuestName(flag),
                    q.CompleteValue, ClassId)
                : null,
            Ineligible = q => QuestEligibilityResolver.IsIneligible(q, ClassId, null, null, true, true, true)
                ? "the quest is for another class" : null,
            MonsterRooms = MonsterRooms,
            EvilPoints = () => EvilPoints,
            AskAlignment = asksAlignment ? () => Send("who") : null,
            ReadFresh = ReadFresh,
            Epoch = () => Flags.Epoch,
            CannotRead = Flags.CannotRead,
            ExpectResponse = StockResponses.Expect,
            RecordGuide = (flag, value) => Flags.MarkObserved(new Dictionary<int, int> { [flag] = value }),
            Identity = () => Identity,
            CurrentRoom = () => Tracker.State.CurrentRoom?.Key,
            Distance = (a, b) => Bfs.DistanceBetween(a, b, Walker.AutomaticWalkFilter()),
            Distances = (from, rooms) =>
            {
                IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(from, rooms, Walker.AutomaticWalkFilter());
                return rooms.Where(found.ContainsKey).Distinct().ToDictionary(r => r, r => found[r]);
            },
            SysGotoWay = (a, b) => Walker.SysGotoCardPlan(a, b, stepsToBeat: null) is { } jump
                ? (jump.Location.Name, jump.LandHops) : null,
            // The walk AppServices makes; what it asks the path-item engines for on its way
            // is recorded, and a test hands it over (or not) itself.
            WalkTo = (key, fetch, goesRound, enterBossRoom) =>
            {
                WalkEnters.Add((key, enterBossRoom));
                foreach ((int item, int copies) in fetch) WalkFetches.Add((item, copies));
                if (goesRound is not null)
                {
                    WalksThroughGates.Add(key);
                    WalksRound[key] = goesRound.ToArray();
                }
                return QuestRunWalkStart.Start(Walker,
                    () => Walker.WalkTo(key, planThroughAcquirableGates: goesRound is not null,
                        keepGatesClosedFor: goesRound is { Count: > 0 } ? goesRound : null),
                    enterBossRoom ? key : null);
            },
            // The Bosses tab's mark, the boss named by the monster placed in the room.
            StopBeforeBoss = room => !StopBeforeRooms.Contains(room) ? null
                : Graph.GetRoom(room) is { Npc: > 0 } marked ? Cache.FindNameByNumber("Monsters", marked.Npc) ?? "a boss" : "a boss",
            // As AppServices binds them: while the maze solver has the walk, the room the
            // solve is for is where the walk is going, a stop ends the solve, and
            // movement is the solver's (MovementController counts a solve as running).
            WalkDestination = () => _solver.Goal ?? Walker.Destination,
            WalkJourney = () => Walker.Journey?.Destination,
            StopWalk = reason =>
            {
                Walker.Stop(reason);
                StopMazeSolve(reason);
            },
            MovementBusy = () => MovementBusy ?? (_solver.Goal is null ? null : "a loop or walk under way"),
            TakeMovement = () =>
            {
                if (!MovementIsThePlayers || MovementBusy is not { } held) return null;
                MovementBusy = null;
                MovementTaken.Add(held);
                return held;
            },
            MazeMouth = room => Mazes.TryGetEntrance(room, out RoomKey mouth, out _) ? mouth : null,
            MazeSolverOn = () => MazeSolverOn,
            Following = () => Following,
            RelogParty = () => PartyRelogs++,
            // As AppServices finds it for the Pharaoh's tomb: the firepit from anywhere
            // outside the climb, its top from the firepit, nothing at the top itself.
            ClimbTo = (here, to) => ClimbOn && to == Crypt && here != Summit ? here == Firepit ? Summit : Firepit : null,
            EmptiedRoomLanding = room => Emptied.TryGetValue(room, out RoomKey thrown) ? thrown : null,
            LeaveAndEnterGame = () =>
            {
                if (LeaveRefusal is null) Leaves++;
                return LeaveRefusal;
            },
            // A shop is a certain source here; the loops, lairs and gates as AppServices finds them.
            HasCertainSource = id => Shops.ContainsKey(id),
            FarmLoop = item => Cache.FindNameByNumber("Items", item) is { } name
                ? QuestFarmLoop.Find(name, Loops.Select(l => (l.Key, (IReadOnlyList<RoomKey>)l.Value)),
                    Drops.DroppersOf(item).Where(d => d.DropPercent > 0)
                        .Select(d => (d.MonsterName, d.DropPercent, (IReadOnlyCollection<RoomKey>)Drops.SpawnRoomsOf(d.MonsterId))).ToList())
                    .FirstOrDefault()?.Name
                : null,
            DropperLairs = DropperLairs,
            // As AppServices binds it, while LairsKnown: a test of the tour a monster with no
            // lair is farmed on turns it off.
            LairRooms = id => LairsKnown ? RoomSearch.LairRooms(id) : Array.Empty<RoomKey>(),
            Droppers = id => Drops.DroppersOf(id).Where(d => d.DropPercent > 0).Select(d => d.MonsterId).Distinct().ToList(),
            // As AppServices finds them: a dropper's own room, or a lair.
            DropKills = id => Drops.DroppersOf(id).Where(d => d.DropPercent > 0)
                .SelectMany(d => Drops.SpawnRoomsOf(d.MonsterId)
                    .Where(r => Graph.GetRoom(r) is { } room && (room.Npc == d.MonsterId || room.HasLair))
                    .Select(r => new MonsterDropSpawn(r, d.MonsterId, d.MonsterName, d.DropPercent)))
                .ToList(),
            ItemOnFloor = id => Cache.FindNameByNumber("Items", id) is { } name
                && Ground.Items.Any(entry => entry.Contains(name, StringComparison.OrdinalIgnoreCase)),
            KeptOutOfFights = KeptOutOfFights.Contains,
            GateWays = (from, to) => RouteChoicePlanner.Evaluate(Bfs, Filter, Graph, from, to) is { HasFreeRoute: false } route
                ? QuestRunGates.Ways(route, id => Shops.ContainsKey(id))
                : Array.Empty<QuestRunWay>(),
            Trades = id => Trades.TryGetValue(id, out List<QuestItemSource>? trades) ? trades : Array.Empty<QuestItemSource>(),
            // The shop a walk would turn aside to for an item is the first that sells it:
            // the run goes there first when no walk reaches it as things stand.
            FetchFirst = (item, from, _) => Shops.TryGetValue(item, out List<(RoomKey Room, string Shop, long Price)>? sold)
                && sold[0].Room != from && Bfs.DistanceBetween(from, sold[0].Room, Walker.AutomaticWalkFilter()) is null
                ? sold[0].Room : null,
            NoRouteReason = Walker.RefusedTeleportReason,
            // The quest's written guide, read for its waits as AppServices reads it.
            GuideWaits = q => Guides.TryGetValue(q.Flag, out string? guide)
                ? ViewModels.CharacterWorkshop.QuestChecklistProofs.OfWritten(guide,
                    ViewModels.CharacterWorkshop.QuestTextFormatter.DraftLines(Cache, q, RoomSearch.QuestKillRooms(), Givers, Drops)).Waits
                : new Dictionary<int, TimeSpan>(),
            PartyCopies = () => Party,
            PartyFlags = (_, _) => Task.FromResult(new Game.Remote.PartyQuestProbe.Result<int>(
                new Dictionary<string, int>(MemberFlags, StringComparer.OrdinalIgnoreCase), SilentMembers.ToList())),
            RollSkill = skill => Skills.TryGetValue(skill, out int value) ? value : null,
            StartHunt = hunt =>
            {
                if (HuntRefusal is { } why) return why;
                Hunts.Add(hunt);
                return null;
            },
            StopHunt = reason => HuntsStopped.Add(reason),
            SurvivalBusy = () => SurvivalBusy,
            Fighting = () => Fighting,
            AutoCombatOn = () => AutoCombatOn,
            MonsterHere = id => Present.Contains(id) ? Cache.FindNameByNumber("Monsters", id) : null,
            Engage = name => Engaged.Add(name),
            WieldedWeapon = () => Wielded,
            Send = Send,
            CarriedCount = Carried,
            InventoryLoaded = () => Inventory.IsLoaded,
            RefreshInventory = () => InventoryRefreshes++,
            ItemName = id => Cache.FindNameByNumber("Items", id),
            ArmTimer = Timers.Schedule,
            Now = () => Now,
            Log = Log,
        });
        Walker.Event += Runner.OnWalkEvent;
        Inventory.Changed += Runner.OnInventoryChanged;
        Inventory.FullInventoryParsed += Runner.OnFullInventoryParsed;
        Router.Subscribe(KnownPatterns.EvilWarningsRefusal, m => Runner.OnAttackRefused(m.Text));
        Router.Subscribe(KnownPatterns.PlayerAttackRefused, m => Runner.OnAttackRefused(m.Text));
        Router.Subscribe(KnownPatterns.RequiredToHitRefusal, m => Runner.OnWeaponRefused(m.Text));
        Router.Subscribe(KnownPatterns.RealmExitInterrupted, _ => Runner.OnExitCalledOff());
        Ground.SurveyUpdated += Runner.OnFloorSurveyed;

        Tracker.SetLocated(Square);
        Carry();
    }

    public int? ClassId { get; set; }

    // Stands in for both of the walker's puzzle solvers: the maze solver for a room of
    // the maze, and the pyramid solver for the Summit, which it climbs to only from the
    // Firepit, as the real one starts only from the firepit or a floor.
    private sealed class SolverStandIn(QuestRunWorld world) : IMazeSolver, IPyramidSolver
    {
        // The room the solve under way is for; null with none.
        public RoomKey? Goal { get; private set; }

        public bool CanSolve(RoomKey destination) => Goal is null && (IsMaze(destination) || IsClimb(destination));

        private bool IsMaze(RoomKey destination) => world.MazeSolverOn && world.Mazes.IsMazeRoom(destination);

        private bool IsClimb(RoomKey destination) =>
            world.ClimbOn && destination == Summit && world.Tracker.State.CurrentRoom?.Key == Firepit;

        public bool TryBegin(RoomKey destination)
        {
            if (!CanSolve(destination)) return false;
            Goal = destination;
            (IsClimb(destination) ? world.Climbs : world.MazeSolves).Add(destination);
            return true;
        }

        // The solve is over: as AppServices tells the run when the solver goes inactive.
        public RoomKey End()
        {
            RoomKey goal = Goal ?? throw new InvalidOperationException("no maze solve under way");
            Goal = null;
            world.Runner.OnSolveEnded();
            return goal;
        }
    }

    // The maze solver brought the character to the room it was asked for: it ends, then
    // says so through the walker.
    public void SolveMaze()
    {
        Land(_solver.Goal ?? throw new InvalidOperationException("no maze solve under way"));
        Walker.ReportMazeSolveSucceeded(_solver.End());
    }

    // The pyramid solver brought the character to the Summit.
    public void Climb()
    {
        Land(_solver.Goal ?? throw new InvalidOperationException("no climb under way"));
        Walker.ReportPyramidSolveSucceeded(_solver.End());
    }

    // The maze solver gave the solve up, with its reason.
    public void FailMaze(string reason) => Walker.ReportMazeSolveFailed(_solver.End(), reason);

    // The solve was stopped where it stood (the toolbar's Stop, Reset States, the run's
    // own stop): it ends with no word through the walker.
    public void StopMazeSolve(string reason)
    {
        if (_solver.Goal is null) return;
        MazeSolvesStopped.Add(reason);
        _solver.End();
    }

    public IReadOnlyList<RoomKey> MonsterRooms(int id) =>
        RoomSearch.QuestKillRooms().TryGetValue(id, out IReadOnlyList<RoomKey>? rooms) ? rooms : Array.Empty<RoomKey>();

    public int Carried(int itemId) =>
        Cache.FindNameByNumber("Items", itemId) is { } name ? Inventory.Snapshot.PackCount(name) : 0;

    // The server's answer to `abil <flag>`: the granted row, `0000` for a flag it grants
    // nothing for. On Stock, the god dump: every flag held, as `flag(value)` pairs.
    private void AnswerAbil(string command)
    {
        Reads++;
        if (command.StartsWith("sys god ", StringComparison.Ordinal))
        {
            Line("User abilities: 2(1) " + string.Join(' ', ServerFlags.Where(kv => kv.Value != 0)
                .Select(kv => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{kv.Key}({kv.Value})"))));
            return;
        }
        int flag = int.Parse(command["abil ".Length..], System.Globalization.CultureInfo.InvariantCulture);
        if (ReadsUnknown)
        {
            Line("worn: QuestFlag(" + flag + ")             0002");
            return;
        }
        int value = ServerFlags.TryGetValue(flag, out int v) ? v : 0;
        Line($"granted: QuestFlag({flag})             {value:0000}");
    }

    // HoldReads keeps each fresh read out until ReleaseRead: the read is in flight while
    // the test stops, pauses or disconnects the run. A held read cancelled meanwhile comes
    // back Unknown, as the reader's own does.
    public bool HoldReads { get; set; }
    private readonly List<(int Flag, TaskCompletionSource<QuestFlagReading> Read)> _held = new();
    public int HeldReads => _held.Count;

    private Task<QuestFlagReading> ReadFresh(int flag, CancellationToken ct)
    {
        if (!HoldReads) return Flags.ReadAsync(flag, ct);
        TaskCompletionSource<QuestFlagReading> read = new();
        ct.Register(() => read.TrySetResult(QuestFlagReading.Unknown(flag, Now)));
        _held.Add((flag, read));
        return read.Task;
    }

    public async Task ReleaseRead()
    {
        (int flag, TaskCompletionSource<QuestFlagReading> read) = _held[0];
        _held.RemoveAt(0);
        read.TrySetResult(await Flags.ReadAsync(flag));
    }

    // The connection dropped and came back: what was read is set aside, as the client
    // sets it aside.
    public void Reconnect() => Flags.Invalidate("the test's reconnect");

    private void Send(string command)
    {
        Sent.Add(command);
        if (Respond.TryGetValue(command, out Action? respond)) respond();
    }

    private static string QuestName(int flag) => flag switch
    {
        RingFlag => "The Silver Ring", RatFlag => "Rat King", GiftFlag => "Annora's Gift", VaultFlag => "The Vault",
        GhoulFlag => "Ghoul Lord", DevotionFlag => "Devotion", OathFlag => "Oath", AltarFlag => "Altar",
        GateFlag => "Gate", TollFlag => "Toll Stone", TombFlag => "Tomb", MarkusFlag => "Markus Proof",
        LedgerFlag => "Ledger", CryptFlag => "Crypt Candle", OrdersFlag => "Outpost Orders",
        ChaliceFlag => "Chalice", CellarFlag => "Cellar", GearFlag => "Great Gear", SkyFlag => "Sky Hall",
        TailsFlag => "Rat Tails", RubyFlag => "Ruby", BadgeFlag => "Badge", LoftFlag => "Loft",
        WatchFlag => "Watch", DustFlag => "Dust", MistFlag => "Mist", PantryFlag => "Pantry",
        PostFlag => "Post", FangFlag => "Fang", KeyFlag => "Serpent Key", BountyFlag => "Wolf Bounty",
        FeatherFlag => "Feather", RiddleFlag => "Riddle", ScrollFlag => "Scroll",
        ChimeFlag => "Chime", WardenFlag => "Warden", BeadFlag => "Beads",
        CrucibleFlag => "Crucible", CandleFlag => "Candle", LanternFlag => "Lantern",
        _ => "Lost Note",
    };

    public QuestRunStatus Status => Runner.Status;

    // The lairs an item's droppers spawn in that an automatic walk reaches, nearest
    // first, as AppServices finds them.
    public IReadOnlyList<RoomKey> DropperLairs(int itemId)
    {
        HashSet<RoomKey> lairs = Drops.DroppersOf(itemId).Where(d => d.DropPercent > 0)
            .SelectMany(d => Drops.SpawnRoomsOf(d.MonsterId))
            .Where(r => Graph.GetRoom(r) is { HasLair: true })
            .ToHashSet();
        if (lairs.Count == 0 || Tracker.State.CurrentRoom?.Key is not { } here) return Array.Empty<RoomKey>();
        IReadOnlyDictionary<RoomKey, int> found = Bfs.ComputeDistancesTo(here, lairs, Walker.AutomaticWalkFilter());
        return lairs.Where(found.ContainsKey).OrderBy(r => found[r]).ToList();
    }

    // The game shows the room: the step into it lands. A teleport is no exit the room
    // display lists.
    public void Arrive(RoomKey key)
    {
        Room r = Graph.GetRoom(key)!;
        Tracker.NoteRoomObserved(new RoomObservation(r.Name,
            new HashSet<Direction>(r.Exits.Keys.Where(d => d != Direction.Teleport))));
    }

    // A sys goto landed: the client re-anchors the position there (SysopGotoManager's resync).
    public void Land(RoomKey key) => Tracker.SetLocated(key);

    // This character killed a monster: it is gone from the room, and the run hears of the
    // death as the client's death watcher tells it.
    public void Kill(int monster)
    {
        Present.Remove(monster);
        Runner.OnMonsterKilled(new[] { monster });
    }

    // Walk the walker's route to its destination, one room at a time.
    public void WalkThere()
    {
        RoomKey dest = Walker.Destination ?? throw new InvalidOperationException("no walk under way");
        IReadOnlyList<RoomKey> route = Walker.TryComputeRouteKeys(Tracker.State.CurrentRoom!.Key, dest)
            ?? throw new InvalidOperationException($"no route to {dest}");
        foreach (RoomKey room in route.Where(r => !r.Equals(Tracker.State.CurrentRoom?.Key))) Arrive(room);
    }

    // Time passes on the run's timers.
    public void Wait(TimeSpan by)
    {
        Now += by;
        Timers.Advance(by);
    }

    // Every timer the run left armed comes due, and nothing more is sent or changes: no
    // wait polls on, no command repeats. A tick of finished work is a no-op.
    public void AssertNothingMoreHappens()
    {
        int sent = Sent.Count;
        int engaged = Engaged.Count;
        QuestRunStatus status = Runner.Status;
        for (int round = 0; round < 10 && Timers.Pending > 0; round++)
        {
            Now += TimeSpan.FromHours(1);
            Timers.RunAll();
        }
        Xunit.Assert.Equal(0, Timers.Pending);
        Xunit.Assert.Equal(sent, Sent.Count);
        Xunit.Assert.Equal(engaged, Engaged.Count);
        Xunit.Assert.Equal(status, Runner.Status);
    }

    public void Line(string text) => _server.Line(text);

    // A full `i`: the items carried and the copper.
    public void Carry(params string[] items) => CarryWith(500, items);

    public void CarryWith(long copper, params string[] items)
    {
        string pack = items.Length == 0 ? "" : string.Join(", ", items) + ", ";
        Line($"You are carrying {pack}{copper} copper farthings.");
        Line("You have no keys.");
        Line($"Wealth:    {copper} copper farthings");
        Line("Encumbrance:    36/2880  -  Light  [1%]");
        Line("[HP=100/MA=50]:");
    }

    public void Dispose()
    {
        foreach (IDisposable d in Enumerable.Reverse(_dispose)) d.Dispose();
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort */ }
    }
}
