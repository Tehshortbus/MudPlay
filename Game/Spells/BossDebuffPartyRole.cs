namespace MudPlay.Game.Spells;

// How the Debuff Watchdog's cycle stands to a party: none, its leader (disbands first,
// re-invites after) or a follower (asks its leader for a re-invite after).
public enum BossDebuffPartyRole
{
    None,
    Leader,
    Follower,
}
