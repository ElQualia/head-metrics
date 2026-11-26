using System;
using System.Collections.Generic;

namespace HeadMetrics.Core;

public enum PlayOutcome { Cleared, Failed }

public sealed class SessionMetadata
{
    public SessionMetadata(string? levelId, string? songName, string? difficulty, string? gameMode,
        string gameVersion, string modVersion)
    {
        LevelId = levelId;
        SongName = songName;
        Difficulty = difficulty;
        GameMode = gameMode;
        GameVersion = gameVersion;
        ModVersion = modVersion;
    }

    public Guid SessionId { get; } = Guid.NewGuid();
    public DateTimeOffset StartedAtUtc { get; } = DateTimeOffset.UtcNow;
    public string? LevelId { get; }
    public string? SongName { get; }
    public string? Difficulty { get; }
    public string? GameMode { get; }
    public string GameVersion { get; }
    public string ModVersion { get; }
}

public sealed class SessionResult
{
    internal SessionResult(SessionMetadata metadata, PlayOutcome outcome, double validSeconds,
        PoseStatistics statistics, SeriesPoint[] series, PositionHeatmap heatmap)
    {
        Metadata = metadata;
        Outcome = outcome;
        ValidSeconds = validSeconds;
        Statistics = statistics;
        Series = Array.AsReadOnly(series);
        Heatmap = heatmap;
    }

    public SessionMetadata Metadata { get; }
    public PlayOutcome Outcome { get; }
    public double ValidSeconds { get; }
    public int SampleCount => Series.Count;
    public PoseStatistics Statistics { get; }
    public IReadOnlyList<SeriesPoint> Series { get; }
    public PositionHeatmap Heatmap { get; }
}

public readonly struct SeriesPoint
{
    internal SeriesPoint(double seconds, int segment, HeadPose pose)
    {
        Seconds = seconds;
        Segment = segment;
        X = pose.X;
        Y = pose.Y;
        Z = pose.Z;
        (Roll, Pitch, Yaw) = Orientation.Angles(pose);
    }

    public double Seconds { get; }
    public int Segment { get; }
    public double X { get; }
    public double? Y { get; }
    public double Z { get; }
    public double? Roll { get; }
    public double Pitch { get; }
    public double? Yaw { get; }

    internal static double HalfInterval(SeriesPoint first, SeriesPoint second)
        => first.Segment == second.Segment ? (second.Seconds - first.Seconds) / 2 : 0;
}

public sealed class PositionHeatmap
{
    private const double DefaultCellSizeMeters = 0.05;
    private const double CellsPerMeter = 1 / DefaultCellSizeMeters;

    internal PositionHeatmap(HeatmapCell[] cells)
    {
        Cells = Array.AsReadOnly(cells);
    }

    public double CellSizeMeters => DefaultCellSizeMeters;
    public IReadOnlyList<HeatmapCell> Cells { get; }

    internal static bool CanIndex(double meters)
    {
        double index = meters * CellsPerMeter;
        return index >= int.MinValue && index < int.MaxValue + 1d;
    }

    internal static int CellIndex(double meters) => (int)Math.Floor(meters * CellsPerMeter);
}

public readonly struct HeatmapCell
{
    internal HeatmapCell(int x, int z, double seconds)
    {
        X = x;
        Z = z;
        Seconds = seconds;
    }

    public int X { get; }
    public int Z { get; }
    public double Seconds { get; }
}
