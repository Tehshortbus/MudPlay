using MudPlay.Models.Profile;
using MudPlay.Services;
using Xunit;

namespace MudPlay.Tests;

// A MegaMUD BBS.INI read as a new MudPlay BBS: what comes across, and what's listed
// as left behind.
public sealed class MegaMudBbsIniTests
{
    private const string Ini = """
        [Paradigm Game 1 PVE]
        TelnetAddr=paramud.mudinfo.net
        TelnetPort=2323
        LogonPrompt0=Please enter your username or "new":
        LogonPrompt1=Please enter your password:
        LogonPrompt2=P : Paradigm
        LogonPrompt3=--Unused--
        LogonReply0={userid}^M
        LogonReply1={pswd}^M
        LogonReply2=p^M
        LogonReply3=
        MenuPrompt=[PARADIGM]:
        LogoffCmd==x
        PvPLevel=0
        RunicName=runic coin
        """;

    [Fact]
    public void Read_CarriesTheAddressLogonStepsExitAndRunicWord()
    {
        MegaMudBbsRead read = MegaMudBbsIni.Read(MegaMudIni.Parse(Ini), "Paradigm Game 1 PVE");

        Assert.Equal(("Paradigm Game 1 PVE", "paramud.mudinfo.net", 2323), (read.Board.Name, read.Board.Host, read.Board.Port));
        Assert.Equal(
            new[]
            {
                ("Please enter your username or \"new\":", "{userid}"),
                ("Please enter your password:", "{pswd}"),
                ("P : Paradigm", "p"),
            },
            read.Board.LogonSteps!.Select((MenuStep s) => (s.WaitForPattern, s.Send)));
        Assert.Equal(("=x", "runic"), (read.Board.Realms[0].GameExitCommand, read.Board.Realms[0].RunicCurrencyName));
    }

    [Fact]
    public void Read_ListsWhatHasNoMudPlaySetting()
    {
        MegaMudBbsRead read = MegaMudBbsIni.Read(MegaMudIni.Parse(Ini), "Paradigm Game 1 PVE");

        Assert.Equal(new[] { "MenuPrompt", "PvPLevel" }, read.LeftBehind);
    }
}
