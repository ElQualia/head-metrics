using System;
using System.Reflection;

namespace HeadMetrics.Integration;

internal static class ReplayDetection
{
    private static readonly bool AutoPlay = Array.IndexOf(Environment.GetCommandLineArgs(), "--auto_play") >= 0;
    private static readonly Lazy<Func<bool>?> BeatLeaderFlag = new(FindBeatLeaderFlag);

    public static bool IsReplay(string? gameMode)
    {
        return AutoPlay
            || string.Equals(gameMode, "Replay", StringComparison.OrdinalIgnoreCase)
            || BeatLeaderFlag.Value?.Invoke() == true;
    }

    private static Func<bool>? FindBeatLeaderFlag()
    {
        // BeatLeader reuses the Solo mode; its public replay flag is optional at runtime.
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name != "BeatLeader")
                continue;

            var launcher = assembly.GetType("BeatLeader.Replayer.ReplayerLauncher", throwOnError: false);
            var flag = launcher?.GetProperty("IsStartedAsReplay", BindingFlags.Public | BindingFlags.Static);
            var getter = flag?.GetGetMethod();
            if (getter is not null && getter.ReturnType == typeof(bool))
                return (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), getter);
        }

        return null;
    }
}
