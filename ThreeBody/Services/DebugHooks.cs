namespace ThreeBody.Services;

/// <summary>
/// DEBUG-only overrides read from environment variables named THREEBODY_&lt;NAME&gt;
/// (iOS simulator: pass SIMCTL_CHILD_THREEBODY_&lt;NAME&gt; to simctl launch).
/// SCENARIO=&lt;id&gt;, SEED=&lt;n&gt;, SPEED=&lt;x&gt;, SKIP=&lt;t&gt; (run ahead to time t), SETTINGS=1, PAUSED=1,
/// NO_INTRO=1 (skip the kosmilab intro), NO_MUSIC=1 (start without music), CAPTURE=&lt;seconds&gt; (save a screenshot of the page to the cache folder and log its path).
/// </summary>
public static class DebugHooks
{
    public static string? Get(string name)
    {
#if DEBUG
        var v = Environment.GetEnvironmentVariable("THREEBODY_" + name);
        return string.IsNullOrWhiteSpace(v) ? null : v;
#else
        return null;
#endif
    }
}
