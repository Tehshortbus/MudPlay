using System.IO;
using System.Linq;
using System.Text;
using MudPlay.Game;
using MudPlay.Game.Conditions;
using MudPlay.Game.GameData;
using MudPlay.Game.Map;
using MudPlay.Game.Spells;
using MudPlay.Models.GameData;
using MudPlay.Models.Profile;
using MudPlay.Services;
using MudPlay.Services.Patterns;
using Xunit;

namespace MudPlay.Tests;

// Paradigm and Anomaly have two disease cures, cure disease (cdes) and cure major
// disease (gdes), and each removes its own disease spells. The client
// picks the one that ends the disease on us or a party member: by the line that told
// us, else by what the room's monsters can give, and a cure that landed with the
// disease still on gives way to the other. A party member whose disease a cure didn't
// end says '.@diseased' again, so the curer's chip lights and it tries the other cure.
public sealed class DiseaseCureTests
{
    // The removal lists as Paradigm 1.9 and Anomaly v1.14.2 have them, cut down: cure
    // disease removes "disease" #445 and plague #992, cure major disease plagued touch
    // #5551; both remove plague #1024.
    private static readonly Dictionary<string, IReadOnlySet<int>> Removes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cdes"] = new HashSet<int> { 445, 992, 1024 },
        ["gdes"] = new HashSet<int> { 5551, 1024 },
    };

    private static IReadOnlySet<int> RemovedBy(string code) =>
        Removes.TryGetValue(code.Trim(), out IReadOnlySet<int>? set) ? set : new HashSet<int>();

    // ----- the choice --------------------------------------------------

    [Theory]
    [InlineData("cdes", "",     "",            null,   "cdes")]   // one cure set: that one
    [InlineData("",     "gdes", "445",         null,   "gdes")]
    [InlineData("cdes", "gdes", "",            null,   "cdes")]   // nothing tells: cure disease
    [InlineData("cdes", "gdes", "445",         null,   "cdes")]   // a lesser disease
    [InlineData("cdes", "gdes", "5551",        null,   "gdes")]   // a major one
    [InlineData("cdes", "gdes", "1024",        null,   "cdes")]   // on both lists: cure disease
    [InlineData("cdes", "gdes", "5551,1024",   null,   "gdes")]   // the major removes more of them
    [InlineData("cdes", "gdes", "445",         "cdes", "gdes")]   // landed and stayed: the other
    [InlineData("cdes", "gdes", "5551",        "gdes", "cdes")]
    public void TheCureThatEndsTheDisease_IsPicked(string regular, string major, string candidates, string? stayed, string expected)
    {
        HashSet<int> may = candidates.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();

        DiseaseCureChoice.Choice? choice = DiseaseCureChoice.Pick(regular, major, RemovedBy, may, stayed);

        Assert.Equal(expected, choice?.Spell);
    }

    [Fact]
    public void NoDiseaseCureSet_PicksNothing() =>
        Assert.Null(DiseaseCureChoice.Pick(null, " ", RemovedBy, new HashSet<int> { 445 }, null));

    // ----- curing ourselves ---------------------------------------------

    private sealed class SelfHarness : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public LogService Log { get; } = new();
        public PlayerState State { get; } = new();
        public MessageStore Messages { get; } = new();
        public ServerFeed Server { get; }
        public CastCoordinator Cast { get; }
        public ConditionTracker Conditions { get; }
        public CastingDirector Director { get; }
        public List<string> CastsSent { get; } = new();
        public SpellsSettings Spells { get; } = new();
        public HealingSettings Healing { get; } = new() { CureDiseaseSpell = "cdes", CureMajorDiseaseSpell = "gdes" };
        public HashSet<int> RoomDiseases { get; } = new();
        public DateTime Now { get; set; } = new(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);

        public SelfHarness()
        {
            DefaultPatterns.Seed(Router);
            Server = new ServerFeed(Router);
            Cast = new CastCoordinator(Router, Log);
            Cast.SetWireSender(_ => { });
            Cast.CastSent += CastsSent.Add;
            Conditions = new ConditionTracker(Messages, Log);
            Conditions.AttachLineExtractor(Server.Lines);
            Director = new CastingDirector(State, Cast, Conditions,
                readSpells: () => Spells,
                readHealth: () => new HealthSettings(),
                readHealing: () => Healing,
                isEnabled: () => true,
                log: Log,
                now: () => Now);
            Director.SetDiseaseCureSources(RemovedBy, () => RoomDiseases);
            State.MaxHp = 200;
            State.Hp = 200;
            State.HasPromptData = true;
        }

        // A disease's message record, linked to its spell when spell is given.
        public void Disease(string applied, int? spell = null, string ends = "") =>
            Messages.Messages.Add(new MessageRecord(
                Id: MessageRecord.ComputeId("disease", "", "", "", applied, ends),
                Name: "disease",
                Flags: MessageFlags.Diseased,
                RawFlagsHex: (ushort)MessageFlags.Diseased,
                CasterMessage: "",
                TargetMessage: "",
                WitnessMessage: "",
                AppliedMessage: applied,
                AppliedEndsWith: ends,
                Links: spell is { } n ? new[] { new GameDataLink("Spells", n) } : null));

        // The next round, its cast slot free again.
        public void NextRound(TimeSpan after)
        {
            Now += after;
            Cast.OnCombatTick();
            Director.NotifyRoundComplete();
            Director.Evaluate();
        }

        public void Dispose()
        {
            Director.Dispose();
            Cast.Dispose();
            Conditions.Dispose();
        }
    }

    [Fact]
    public void ALesserDiseasesLine_CastsCureDisease()
    {
        using SelfHarness h = new();
        h.Disease("You are diseased", spell: 445);
        h.RoomDiseases.Add(5551);

        h.Server.Line("You are diseased!");

        Assert.Equal(new[] { "cdes" }, h.CastsSent);
    }

    // A line linked to no spell tells nothing; a monster in the room that gives
    // plagued touch does.
    [Fact]
    public void AMonsterThatGivesAMajorDisease_CastsCureMajorDisease()
    {
        using SelfHarness h = new();
        h.Disease("You are plagued");
        h.RoomDiseases.Add(5551);

        h.Server.Line("You are plagued!");

        Assert.Equal(new[] { "gdes" }, h.CastsSent);
    }

    // What the room's monsters can give is kept while we stay diseased, so a cure held
    // to the fight's end still knows once the monster is dead.
    [Fact]
    public void TheMonsterGone_ItsDiseaseStillPicksTheCure()
    {
        using SelfHarness h = new();
        h.Healing.CureMajorDiseaseAfterCombat = true;
        h.Disease("You are plagued");
        h.RoomDiseases.Add(5551);
        h.State.InCombat = true;

        h.Server.Line("You are plagued!");
        Assert.Empty(h.CastsSent);
        h.RoomDiseases.Clear();
        h.State.InCombat = false;

        Assert.Equal(new[] { "gdes" }, h.CastsSent);
    }

    // Each disease cure has its own After combat box: the major cure held to the fight's
    // end doesn't hold the lesser one back.
    [Fact]
    public void EachDiseaseCure_KeepsItsOwnAfterCombatBox()
    {
        using SelfHarness h = new();
        h.Healing.CureMajorDiseaseAfterCombat = true;
        h.Disease("You are plagued");
        h.State.InCombat = true;

        h.Server.Line("You are plagued!");

        Assert.Equal(new[] { "cdes" }, h.CastsSent);
    }

    [Fact]
    public void ACureThatLandsAndLeavesTheDisease_GivesWayToTheOther()
    {
        using SelfHarness h = new();
        h.Disease("You are plagued");

        h.Server.Line("You are plagued!");
        Assert.Equal(new[] { "cdes" }, h.CastsSent);

        h.NextRound(TimeSpan.FromSeconds(5));

        Assert.Equal(new[] { "cdes", "gdes" }, h.CastsSent);
    }

    // A cure that ended our disease tells nothing about the next one, however soon.
    [Fact]
    public void ACureThatEndedOurDisease_LeavesTheNextOneToTheRoom()
    {
        using SelfHarness h = new();
        h.Disease("You are plagued", ends: "The plague leaves you");
        h.Server.Line("You are plagued!");
        h.Server.Line("The plague leaves you.");
        Assert.Equal(new[] { "cdes" }, h.CastsSent);
        h.NextRound(TimeSpan.FromSeconds(5));

        h.Server.Line("You are plagued!");
        h.NextRound(TimeSpan.FromSeconds(11));

        Assert.Equal(new[] { "cdes", "cdes" }, h.CastsSent);
    }

    // A refused cast never landed, so it says nothing about the disease: the same cure
    // goes again (after its retry window), not the other.
    [Fact]
    public void ARefusedCure_IsCastAgain_NotTheOther()
    {
        using SelfHarness h = new();
        h.Disease("You are plagued");

        h.Server.Line("You are plagued!");
        h.Server.Line("You attempt to cast cure disease, but fail.");
        h.NextRound(TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { "cdes" }, h.CastsSent);

        h.NextRound(TimeSpan.FromSeconds(11));

        Assert.Equal(new[] { "cdes", "cdes" }, h.CastsSent);
    }

    // ----- curing a party member ----------------------------------------

    private sealed class PartyHarness : IDisposable
    {
        public MessageRouter Router { get; } = new();
        public LogService Log { get; } = new();
        public PlayerState State { get; } = new();
        public PartyState Party { get; } = new();
        public CastCoordinator Cast { get; }
        public CastingDirector Director { get; }
        public List<string> CastsSent { get; } = new();
        public SpellsSettings Spells { get; } = new();
        public HealingSettings Healing { get; } = new() { CureDiseaseSpell = "cdes", CureMajorDiseaseSpell = "gdes" };
        public HashSet<int> RoomDiseases { get; } = new();
        public DateTime Now { get; set; } = new(2026, 12, 25, 0, 0, 0, DateTimeKind.Utc);
        public PartyMember Mage { get; }

        public PartyHarness()
        {
            DefaultPatterns.Seed(Router);
            Cast = new CastCoordinator(Router, Log);
            Cast.SetWireSender(_ => { });
            Cast.CastSent += CastsSent.Add;
            Director = new CastingDirector(State, Cast,
                conditions: null, party: Party,
                readSpells: () => Spells,
                readHealth: () => new HealthSettings(),
                readHealing: () => Healing,
                isEnabled: () => true,
                log: Log,
                now: () => Now);
            Director.SetDiseaseCureSources(RemovedBy, () => RoomDiseases);
            State.MaxHp = 200;
            State.Hp = 200;
            State.MaxMa = 100;
            State.Ma = 100;
            State.HasPromptData = true;
            Mage = new PartyMember { Name = "Mage", BaselineHp = 100, HpPercent = 100, BaselineMp = 100, MpPercent = 100 };
            Party.Members.Add(Mage);
            Party.IsInParty = true;
        }

        public void NextRound(TimeSpan after)
        {
            Now += after;
            Cast.OnCombatTick();
            Director.NotifyRoundComplete();
            Director.Evaluate();
        }

        public void Dispose()
        {
            Director.Dispose();
            Cast.Dispose();
        }
    }

    [Fact]
    public void AMemberDiseasedByAMonsterThatGivesAMajorDisease_GetsCureMajorDisease()
    {
        using PartyHarness h = new();
        h.RoomDiseases.Add(5551);
        h.Mage.Diseased = true;

        h.Director.Evaluate();

        Assert.Equal(new[] { "gdes Mage" }, h.CastsSent);
    }

    // The cure's cast line clears the member's chip; their client says '.@diseased'
    // again a second later when the disease stayed, and the other cure goes.
    [Fact]
    public void AMemberStillDiseasedAfterTheCure_GetsTheOther()
    {
        using PartyHarness h = new();
        h.Mage.Diseased = true;
        h.Director.Evaluate();
        Assert.Equal(new[] { "cdes Mage" }, h.CastsSent);

        h.Mage.Diseased = false;
        h.NextRound(TimeSpan.FromSeconds(1));
        h.Mage.Diseased = true;
        h.NextRound(TimeSpan.FromSeconds(4));

        Assert.Equal(new[] { "cdes Mage", "gdes Mage" }, h.CastsSent);
    }

    // A member cured for good and diseased again later starts over at the room's pick.
    [Fact]
    public void AMemberCuredForGood_StartsOverOnTheNextDisease()
    {
        using PartyHarness h = new();
        h.Mage.Diseased = true;
        h.Director.Evaluate();

        h.Mage.Diseased = false;
        h.NextRound(TimeSpan.FromSeconds(20));
        h.Mage.Diseased = true;
        h.NextRound(TimeSpan.FromSeconds(5));

        Assert.Equal(new[] { "cdes Mage", "cdes Mage" }, h.CastsSent);
    }

    // ----- the member's own client ---------------------------------------

    private static readonly string Rooms = TrackerWireRig.Rooms(new[]
    {
        TrackerWireRig.Room(1, 1, "Gate", ("N", "1/2")),
        TrackerWireRig.Room(1, 2, "Yard", ("S", "1/1")),
    });

    // Cure disease (#150) as the Paradigm 1.9 Spells table has it, cut to one removal.
    private const string Spells = """
        [
          { "Number": 150, "Name": "cure disease", "Short": "cdes", "Abil-0": 122, "AbilVal-0": 445 }
        ]
        """;

    private sealed class MemberWorld : IDisposable
    {
        private readonly string _root;
        private readonly SelfAilmentProof _proof;
        public TrackerWireRig Rig { get; }
        public MessageStore Messages { get; } = new();
        public ConditionTracker Conditions { get; }
        public PartyState Party { get; } = new();
        public PartyRestSync Rest { get; }
        public AilmentSyncEngine Sync { get; }
        public ManualTimers Timers { get; } = new();
        public List<string> Say { get; } = new();

        public MemberWorld()
        {
            Messages.Messages.Add(new MessageRecord(
                Id: MessageRecord.ComputeId("plagued touch", "", "", "", "You are plagued", "The plague leaves you"),
                Name: "plagued touch", Flags: MessageFlags.Diseased, RawFlagsHex: (ushort)MessageFlags.Diseased,
                CasterMessage: "", TargetMessage: "", WitnessMessage: "",
                AppliedMessage: "You are plagued", AppliedEndsWith: "The plague leaves you"));

            // The cure confirmations as the client builds them: from the Spells table
            // and the shipped Paradigm message records.
            _root = Path.Combine(Path.GetTempPath(), "mudplay-disease-cure-" + Path.GetRandomFileName());
            Directory.CreateDirectory(Path.Combine(_root, "alpha"));
            File.WriteAllText(Path.Combine(_root, "alpha", "Spells.json"), Spells);
            GameDataCache cache = new(_root);
            cache.SwitchSet("alpha");
            string seeds = Path.Combine(_root, "seeds");
            AppPaths.ExtractEmbeddedSeeds(seeds);
            List<MessageRecord> shipped =
                JsonStore.Load<List<MessageRecord>>(Path.Combine(seeds, "Messages.paradigm.seed.json"))!;
            IReadOnlyList<CureCastMatcher> cures = CureCastMatcherBuilder.Build(
                new CureSpellIndex(cache, () => new HashSet<int> { 445 }).AllCures(),
                (number, _) => shipped.Find(r => r.Links is { } links && links.Any(l => l.Table == "Spells" && l.Number == number)));

            Rig = new TrackerWireRig(Rooms, prompt: "[HP=100/MA=50]:") { Position = new RoomKey(1, 1) };
            Conditions = new ConditionTracker(Messages, Rig.Log);
            Conditions.AttachLineExtractor(Rig.Lines);
            _proof = new SelfAilmentProof(Rig.Tracker, Conditions, Rig.Router, () => cures, () => "Francisco Sanders");
            Rest = new PartyRestSync(Party);
            Rest.SetWireSender(_ => { });
            Party.IsInParty = true;
            Party.LeaderName = "Kenwood";
            Sync = new AilmentSyncEngine(Conditions, Rest, () => new SpellsSettings(),
                isInParty: () => Party.IsInParty,
                hasCureConfigured: _ => false,
                schedule: Timers.Arm);
            Sync.SetWireSender(b => Say.Add(Encoding.Latin1.GetString(b)));
            _proof.CureLandedOnUs += Sync.NoteCureLanded;
            Rig.ShowRoom();
        }

        public void Dispose()
        {
            _proof.Dispose();
            Sync.Dispose();
            Rest.Dispose();
            Conditions.Dispose();
            Rig.Dispose();
            try { Directory.Delete(_root, recursive: true); }
            catch (IOException) { /* best-effort temp cleanup */ }
        }
    }

    [Fact]
    public void ACureThatLeftOurDiseaseOn_IsAnsweredWithDiseasedAgain()
    {
        using MemberWorld w = new();
        w.Rig.Show("You are plagued!");
        Assert.Equal(new[] { ".@diseased\r" }, w.Say);

        w.Rig.Show("Kenwood casts cure disease upon you!");
        w.Timers.Advance(AilmentSyncEngine.CureSettle);

        Assert.Equal(new[] { ".@diseased\r", ".@diseased\r" }, w.Say);
    }

    [Fact]
    public void ACureThatEndedOurDisease_SaysNothingMore()
    {
        using MemberWorld w = new();
        w.Rig.Show("You are plagued!");

        w.Rig.Show("Kenwood casts cure disease upon you!");
        w.Rig.Show("The plague leaves you.");
        w.Timers.Advance(AilmentSyncEngine.CureSettle);

        Assert.Equal(new[] { ".@diseased\r" }, w.Say);
    }
}
