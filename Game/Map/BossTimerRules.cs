namespace MudPlay.Game.Map;

// Whose boss respawn windows apply (GAME_MECHANICS "Boss monsters"): Stock's 87.5%,
// Paradigm's last 20% of the timer, or Anomaly's 70% (timers of 3 hours or less) or 50%
// (longer). RealmType is the formula family and calls Anomaly Paradigm; this tells them
// apart (GameDataCache.ActiveSetIsAnomaly).
public enum BossTimerRules
{
    Stock,
    Paradigm,
    Anomaly,
}
