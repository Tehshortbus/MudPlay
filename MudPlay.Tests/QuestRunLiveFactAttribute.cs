using Xunit;

namespace MudPlay.Tests;

// A quest-run scenario against a scratch Anomaly realm: skipped unless the realm's
// address is in the environment (MUDPLAY_QUESTRUN_HOST), with the throwaway characters'
// credentials beside it. Nothing about the realm or its accounts lives in the repo.
public sealed class QuestRunLiveFactAttribute : FactAttribute
{
    public QuestRunLiveFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MUDPLAY_QUESTRUN_HOST")))
            Skip = "Requires a scratch Anomaly realm and its throwaway quest-run characters.";
    }
}
