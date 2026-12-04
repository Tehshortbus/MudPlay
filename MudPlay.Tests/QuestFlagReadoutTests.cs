using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using MudPlay.Game;
using MudPlay.Game.Quests;
using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// A quest flag read off any `abil` the game answers, not only the client's own sync:
// what the user typed is picked up for a short window, a Stock dump only when it names
// this character, and the reads are kept on the character for the quest cards.
public sealed class QuestFlagReadoutTests : IDisposable
{
    private readonly ServerFeed _feed = new();
    private readonly List<IReadOnlyDictionary<int, int>> _reads = new();
    private DateTimeOffset _now = new(2026, 11, 2, 13, 0, 0, TimeSpan.Zero);
    private bool _clientReading;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mudplay-flagreadout-" + Path.GetRandomFileName());

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* best-effort cleanup of a temp folder */ }
    }

    private QuestFlagReadout Readout()
    {
        QuestFlagReadout r = new(() => "Masta Blaster", () => _clientReading, _reads.Add, () => _now);
        r.AttachLineExtractor(_feed.Lines);
        return r;
    }

    private static void Send(QuestFlagReadout r, string command) => r.ObserveOutbound(Encoding.Latin1.GetBytes(command + "\r"));

    [Fact]
    public void TypedAbil_ReplyIsRead()
    {
        QuestFlagReadout r = Readout();
        Send(r, "abil 126");
        _feed.Line("GoodQuest(126)             8");
        Assert.Equal(8, Assert.Single(_reads)[126]);
    }

    [Fact]
    public void TypedAnomalyAbilityReplies_ReadGrantedRowsAndIgnoreOtherSources()
    {
        // Anomaly realm: controlled values exercise the source rows; they are not a live capture.
        QuestFlagReadout r = Readout();
        Send(r, "abil 32");
        _feed.Rows([
            "granted: Smash(32)             0001",
            "worn:    Smash(32)             0007",
            "spells:  Smash(32)             0009",
            "not an ability reply",
        ]);
        Send(r, "abil 186");
        _feed.Rows([
            "granted: PerfectStealth(186)   0000",
            "worn:    PerfectStealth(186)   0015",
            "spells:  PerfectStealth(186)   0006",
        ]);
        Send(r, "abil 187");
        _feed.Line("granted: Meditate(187)        0005");
        Send(r, "abil 126");
        _feed.Line("GoodQuest(126)             8");
        Send(r, "abil 145");
        _feed.Rows([
            "granted: ManaRegen(145)             0005",
            "worn:    ManaRegen(145)             0350",
            "spells:  ManaRegen(145)             -063",
        ]);

        Assert.Equal(5, _reads.Count);
        Assert.Equal(1, _reads[0][32]);
        Assert.Equal(0, _reads[1][186]);
        Assert.Equal(5, _reads[2][187]);
        Assert.Equal(8, _reads[3][126]);
        Assert.Equal(5, _reads[4][145]);
        Assert.All(_reads, read => Assert.Single(read));
    }

    [Fact]
    public void TypedAnomalyAbilityReplyWithoutGrantedRow_IsNotRead()
    {
        // Anomaly realm source-row shape; a missing grant must stay missing.
        QuestFlagReadout r = Readout();
        Send(r, "abil 32");
        _feed.Rows([
            "worn:    Smash(32)             0007",
            "spells:  Smash(32)             0009",
        ]);

        Assert.Empty(_reads);
    }

    [Fact]
    public void TypedAnomalyAbilityListing_ReadsOnlyCharacterOwnedSections()
    {
        // Anomaly realm bare-abil listing: section headings precede unlabelled rows.
        QuestFlagReadout r = Readout();
        Send(r, "abil");
        _feed.Rows([
            "Class",
            "Smash(32)                  1",
            "Worn Items",
            "Smash(32)                  7",
            "SeeHidden(57)              1",
            "Spell effects",
            "Smash(32)                  9",
            "GrantedAbilities",
            "GoodQuest(126)             8",
        ]);

        Assert.Equal(2, _reads.Count);
        Assert.Equal(1, _reads[0][32]);
        Assert.Equal(8, _reads[1][126]);
        Assert.All(_reads, read => Assert.False(read.ContainsKey(57)));
    }

    [Fact]
    public void TypedAnomalyAbilityListing_WornOnlyDoesNotRead()
    {
        // Anomaly realm bare-abil listing with no character-owned section.
        QuestFlagReadout r = Readout();
        Send(r, "abil");
        _feed.Rows([
            "Worn Items",
            "Smash(32)                  7",
        ]);

        Assert.Empty(_reads);
    }

    [Fact]
    public void TypedFlagReadAfterListing_ResetsSectionContext()
    {
        // Anomaly realm listing followed by a legacy unlabelled single-flag reply.
        QuestFlagReadout r = Readout();
        Send(r, "abil");
        _feed.Rows([
            "Worn Items",
            "Smash(32)                  7",
        ]);
        _reads.Clear();

        Send(r, "abil 126");
        _feed.Line("GoodQuest(126)             8");

        Assert.Equal(8, Assert.Single(_reads)[126]);
    }

    [Fact]
    public void ReplyShape_WithNoAbilSent_OrPastTheWindow_IsNotRead()
    {
        QuestFlagReadout r = Readout();
        _feed.Line("GoodQuest(126)             8");
        Send(r, "abil 126");
        _now += QuestFlagReadout.ReplyWindow + TimeSpan.FromSeconds(1);
        _feed.Line("GoodQuest(126)             8");
        Assert.Empty(_reads);
    }

    [Fact]
    public void StockDump_IsReadOnlyWhenItNamesThisCharacter()
    {
        QuestFlagReadout r = Readout();
        Send(r, "sys god bob abil");
        _feed.Line("User abilities: 126(17) 2(1)");
        Assert.Empty(_reads);

        Send(r, "sys god masta abil");
        _feed.Line("User abilities: 126(17) 2(1)");
        IReadOnlyDictionary<int, int> read = Assert.Single(_reads);
        Assert.Equal(17, read[126]);
        Assert.Equal(1, read[2]);
    }

    [Fact]
    public void ClientsOwnRead_KeepsItsLines()
    {
        QuestFlagReadout r = Readout();
        _clientReading = true;
        Send(r, "abil 126");
        _feed.Line("GoodQuest(126)             8");
        Assert.Empty(_reads);
    }

    // What a typed `abil <flag>` leaves on the character is its granted row: the read the
    // quest card shows, the flag value the checklist ticks to, and the mark. The worn and
    // spells rows after it change none of them, and a reply with no granted row writes
    // nothing at all.
    [Fact]
    public void TypedAbil_LeavesTheGrantedRowsValueOnTheCharacter()
    {
        string dir = Path.Combine(_root, "typed-set");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(new[]
        {
            new Dictionary<string, object> { ["Action"] = "giveability 500 3" },
            new Dictionary<string, object> { ["Action"] = "giveability 501 2" },
        }));
        GameDataCache cache = new(_root);
        cache.SwitchSet("typed-set");
        ProfileService profile = TestProfiles.Loaded();
        QuestFlagSyncManager sync = new(
            cache, profile, new QuestStore(), new QuestFlagProbe(_ => { }),
            realm: () => RealmType.ParaMud, hasSysopPowers: () => false, characterName: () => "Masta",
            classId: () => null, enabled: () => false, isInRealm: () => true, reannounce: () => { },
            availableQuests: () => Array.Empty<QuestAvailabilityInfo>(), now: () => _now);
        QuestFlagReadout r = new(() => "Masta Blaster", () => false, values => sync.MarkObserved(values), () => _now);
        r.AttachLineExtractor(_feed.Lines);
        CharacterProfile character = profile.Current!;

        // Granted 2 of the 3 the quest completes at; gear and a spell carry it past 3.
        Send(r, "abil 500");
        _feed.Rows([
            "granted: Quest500(500)         0002",
            "worn:    Quest500(500)         0007",
            "spells:  Quest500(500)         0009",
        ]);

        Assert.Equal(2, character.QuestFlagReads![500].Value);
        QuestProgress quest = Assert.Single(character.QuestLog!, q => q.Flag == 500);
        Assert.Equal(2, quest.FlagValue);
        Assert.False(quest.Complete);

        Send(r, "abil 501");
        _feed.Rows([
            "worn:    Quest501(501)         0007",
            "spells:  Quest501(501)         0009",
        ]);

        Assert.False(character.QuestFlagReads.ContainsKey(501));
        Assert.DoesNotContain(character.QuestLog!, q => q.Flag == 501);

        Send(r, "abil 500");
        _feed.Rows([
            "granted: Quest500(500)         0003",
            "worn:    Quest500(500)         0000",
            "spells:  Quest500(500)         0000",
        ]);

        Assert.Equal(3, character.QuestFlagReads[500].Value);
        Assert.True(character.QuestLog!.Single(q => q.Flag == 500).Complete);
    }

    // Every read of a quest's flag is kept with its time, a read of 0 included, and an
    // ability no quest uses is not.
    [Fact]
    public void LiveRead_KeepsEachQuestFlagsValue()
    {
        string dir = Path.Combine(_root, "test-set");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "TBInfo.json"), JsonSerializer.Serialize(new[]
        {
            new Dictionary<string, object> { ["Action"] = "giveability 500 3" },
            new Dictionary<string, object> { ["Action"] = "giveability 501 2" },
        }));
        GameDataCache cache = new(_root);
        cache.SwitchSet("test-set");
        ProfileService profile = TestProfiles.Loaded();
        QuestFlagSyncManager sync = new(
            cache, profile, new QuestStore(), new QuestFlagProbe(_ => { }),
            realm: () => RealmType.ParaMud, hasSysopPowers: () => false, characterName: () => "Masta",
            classId: () => null, enabled: () => false, isInRealm: () => true, reannounce: () => { },
            availableQuests: () => Array.Empty<QuestAvailabilityInfo>(), now: () => _now);
        int synced = 0;
        sync.Synced += () => synced++;

        sync.MarkObserved(new Dictionary<int, int> { [500] = 0, [501] = 1, [2] = 780 });

        Dictionary<int, QuestFlagRead> reads = profile.Current!.QuestFlagReads!;
        Assert.Equal(new[] { 500, 501 }, reads.Keys.Order());
        Assert.Equal(0, reads[500].Value);
        Assert.Equal(1, reads[501].Value);
        Assert.Equal(_now, reads[501].At);
        Assert.Equal(1, synced);
    }
}
