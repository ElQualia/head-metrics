using System;
using System.Linq;
using System.Numerics;
using HeadMetrics.Core;

internal static class Program
{
    private static int Main()
    {
        Action[] tests =
        {
            PoseAngles,
            VerticalAngles,
            SignedAndAbsoluteMeans,
            CircularSeams,
            AntipodalDirections,
            IrregularIntervals,
            WeightedPercentiles,
            FloorAvailability,
            HeatmapOccupancy,
            FrameCadence,
            PauseAndTrackingLoss,
            InvalidPosesBreakContinuity,
            RetryAndDiscard
        };

        int failures = 0;
        foreach (Action test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Method.Name}: {error.Message}");
            }
        }

        Console.WriteLine($"{tests.Length - failures}/{tests.Length} checks passed.");
        return failures == 0 ? 0 : 1;
    }

    private static void PoseAngles()
    {
        var neutral = Orientation.Angles(Pose());
        Near(neutral.Roll, 0, "Neutral roll");
        Near(neutral.Pitch, 0, "Neutral pitch");
        Near(neutral.Yaw, 0, "Neutral yaw");

        var right = Orientation.Angles(Pose(roll: 13, pitch: 29, yaw: 107));
        Near(right.Roll, 13, "Right roll at nonzero pitch and yaw");
        Near(right.Pitch, 29, "Downward pitch");
        Near(right.Yaw, 107, "Rightward yaw");

        var left = Orientation.Angles(Pose(roll: -13, pitch: -37, yaw: -128));
        Near(left.Roll, -13, "Left roll at nonzero pitch and yaw");
        Near(left.Pitch, -37, "Upward pitch");
        Near(left.Yaw, -128, "Leftward yaw");

        HeadPose pose = Pose(roll: 13);
        var scaled = new HeadPose(pose.X, pose.Y, pose.Z, -2 * pose.QuaternionX, -2 * pose.QuaternionY,
            -2 * pose.QuaternionZ, -2 * pose.QuaternionW);
        Near(Orientation.Angles(scaled).Roll, 13, "Scaled quaternion with reversed sign");
    }

    private static void VerticalAngles()
    {
        foreach (double pitch in new[] { -90d, 90d })
        {
            var vertical = Orientation.Angles(Pose(roll: 49, pitch: pitch, yaw: 135));
            Near(vertical.Pitch, pitch, "Vertical pitch");
            Check(!vertical.Roll.HasValue && !vertical.Yaw.HasValue, "Vertical roll and yaw are undefined.");
        }

        SessionResult result = Measure((0, Pose(roll: 25)), (1, Pose(pitch: 90)), (2, Pose(roll: 25)));
        Check(result.Statistics.Roll == null && result.Statistics.Yaw == null,
            "Angular weights must not bridge a vertical pose.");
        Near(result.Statistics.Pitch?.Mean, 45, "Pitch retains the valid interval");
        Near(result.ValidSeconds, 2, "Vertical poses retain valid tracking time");
    }

    private static void SignedAndAbsoluteMeans()
    {
        SessionResult result = Measure((0, Pose(roll: -8, pitch: -6)), (1, Pose(roll: 8, pitch: 6)));
        Near(result.Statistics.Roll?.Mean, 0, "Symmetric signed roll");
        Near(result.Statistics.Roll?.MeanAbsolute, 8, "Absolute roll");
        Near(result.Statistics.Roll?.StandardDeviation, CircularDeviation(8), "Circular roll deviation");
        Near(result.Statistics.Pitch?.Mean, 0, "Symmetric signed pitch");
        Near(result.Statistics.Pitch?.MeanAbsolute, 6, "Absolute pitch");
        Near(result.Statistics.Pitch?.StandardDeviation, 6, "Linear pitch deviation");
    }

    private static void CircularSeams()
    {
        SessionResult wrapped = Measure((0, Pose(roll: 178, yaw: 179)), (1, Pose(roll: -178, yaw: -179)));
        AxisStatistics yaw = wrapped.Statistics.Yaw ?? throw new InvalidOperationException("Yaw is missing.");
        Near(Math.Abs(wrapped.Statistics.Roll?.Mean ?? 0), 180, "Roll across the inversion seam");
        Near(Math.Abs(yaw.Mean ?? 0), 180, "Yaw across the rear seam");
        Near(yaw.StandardDeviation, CircularDeviation(1), "Circular yaw spread across the seam");
        Near(yaw.Minimum, 179, "Circular range start");
        Near(yaw.Maximum, -179, "Circular range end");
        Near(yaw.Percentile5, 179, "Circular lower percentile");
        Near(yaw.Percentile95, -179, "Circular upper percentile");
        Near(yaw.MeanAbsolute, 179, "Absolute yaw across the seam");

        SessionResult aroundZero = Measure((0, Pose(roll: 358, yaw: 358)), (1, Pose(roll: 2, yaw: 2)));
        Near(aroundZero.Statistics.Roll?.Mean, 0, "Roll across zero");
        Near(aroundZero.Statistics.Yaw?.Mean, 0, "Yaw across zero");
    }

    private static void AntipodalDirections()
    {
        var backward = new HeadPose(0, 1.7, 0, 0, 1, 0, 0);
        AxisStatistics? yaw = Measure((0, Pose()), (1, backward)).Statistics.Yaw;
        Check(yaw != null && !yaw.Mean.HasValue && !yaw.StandardDeviation.HasValue,
            "Opposing directions have no preferred circular mean or finite circular deviation.");
        Near(yaw?.MeanAbsolute, 90, "Absolute yaw remains meaningful");
    }

    private static void IrregularIntervals()
    {
        SessionResult result = Measure((0, Pose(x: 2)), (1, Pose(x: 10)), (4, Pose(x: 6)));
        Near(result.ValidSeconds, 4, "Measured duration");
        Check(result.SampleCount == 3, "Samples reflect distinct delivered frames.");
        Near(result.Statistics.X?.Mean, 7.5, "Weighted mean");
        Near(result.Statistics.X?.StandardDeviation, Math.Sqrt(7.75), "Weighted population deviation");
        Near(result.Statistics.X?.Minimum, 2, "Minimum X");
        Near(result.Statistics.X?.Maximum, 10, "Maximum X");
        Check(result.Statistics.X?.MeanAbsolute == null, "Mean absolute is reserved for angles.");
    }

    private static void WeightedPercentiles()
    {
        var session = Start();
        session.Observe(0, Pose(x: 2));
        session.Observe(100, Pose(x: 2));
        session.Observe(101, null);
        session.Observe(102, Pose(x: -100));
        session.Observe(103, Pose(x: 100));
        SessionResult result = Finish(session);

        Near(result.Statistics.X?.Percentile5, 2, "A brief minimum has little percentile weight");
        Near(result.Statistics.X?.Percentile95, 2, "A brief maximum has little percentile weight");
        Near(result.Statistics.X?.Minimum, -100, "Minimum still covers a brief tracked position");
        Near(result.Statistics.X?.Maximum, 100, "Maximum still covers a brief tracked position");
    }

    private static void FloorAvailability()
    {
        SessionResult result = Measure((0, Pose(y: 1.65)), (1, Pose(y: null)), (2, Pose(y: 1.8)), (3, Pose(y: 1.9)));
        Near(result.Statistics.Y?.Mean, 1.85, "Only intervals with known heights contribute to Y");
        Check(!result.Series[1].Y.HasValue, "Unknown height is preserved in the series.");
        Near(result.ValidSeconds, 3, "Unknown height retains valid horizontal and rotation time");

        result = Measure((0, Pose(y: null)), (1, Pose(y: null)));
        Check(result.Statistics.Y == null, "An unknown floor makes height statistics unavailable.");
    }

    private static void HeatmapOccupancy()
    {
        SessionResult result = Measure((0, Pose(x: -0.001, z: -0.05)), (2, Pose(x: 0.15, z: 6.9)),
            (3, Pose(x: 0.15, z: 6.9)));
        Near(result.Heatmap.CellSizeMeters, 0.05, "Heatmap cell size");
        Check(result.Heatmap.Cells.Count == 2, "Both occupied cells are present.");
        HeatmapCell near = result.Heatmap.Cells.Single(cell => cell.X == -1 && cell.Z == -1);
        HeatmapCell far = result.Heatmap.Cells.Single(cell => cell.X == 3 && cell.Z == 138);
        Near(near.Seconds, 1, "Occupancy in a negative cell");
        Near(far.Seconds, 2, "Occupancy outside a typical play-area range");
        Near(result.Heatmap.Cells.Sum(cell => cell.Seconds), result.ValidSeconds, "Occupancy conserves duration");
    }

    private static void FrameCadence()
    {
        foreach (int frameRate in new[] { 30, 45, 59, 60, 72, 90, 120, 144 })
        {
            var session = Start();
            for (int frame = 0; frame <= frameRate; frame++)
            {
                double timestamp = (double)frame / frameRate;
                session.Observe(timestamp, Pose());
                session.Observe(timestamp, Pose());
            }

            SessionResult result = Finish(session);
            int expected = Math.Min(frameRate, 60) + 1;
            Check(result.SampleCount == expected,
                $"{frameRate} fps for one second produced {result.SampleCount} samples. Expected {expected}.");
            Near(result.ValidSeconds, 1, $"Measured duration at {frameRate} fps");
        }
    }

    private static void PauseAndTrackingLoss()
    {
        var session = Start(100);
        session.Observe(100, Pose());
        session.Observe(100.02, Pose());
        session.Pause();
        session.Observe(104, Pose(x: 50));
        session.Resume();
        session.Observe(107, Pose(x: 10));
        session.Observe(107.005, null);
        session.Observe(107.01, Pose(x: 1));
        session.Observe(107.05, Pose(x: 1));
        SessionResult result = Finish(session, PlayOutcome.Failed);

        Check(result.Outcome == PlayOutcome.Failed, "A failed play produces results.");
        Near(result.ValidSeconds, 0.06, "Pauses and tracking loss do not contribute duration");
        Near(result.Statistics.X?.Mean, 2d / 3, "An isolated pose has no duration weight");
        Check(result.Series.Select(point => point.Segment).SequenceEqual(new[] { 0, 0, 1, 2, 2 }),
            "Pausing and tracking loss separately break the time series, including on a frame between samples.");
        Near(result.Series[2].Seconds, 7, "The series uses elapsed time from the session start");
    }

    private static void InvalidPosesBreakContinuity()
    {
        var session = Start();
        session.Observe(0, Pose());
        session.Observe(0.01, default(HeadPose));
        session.Observe(0.02, Pose());
        session.Observe(0.03, Pose(x: double.NaN));
        session.Observe(0.04, Pose());
        session.Observe(0.035, Pose());
        session.Observe(0.05, Pose());
        Check(session.Complete(PlayOutcome.Cleared) == null, "Invalid poses and backward time cannot join segments.");
    }

    private static void RetryAndDiscard()
    {
        var first = Start();
        first.Observe(0, Pose(x: 5));
        first.Observe(1, Pose(x: 5));
        SessionResult failed = Finish(first, PlayOutcome.Failed);
        first.Resume();
        first.Observe(2, Pose());
        Check(first.Complete(PlayOutcome.Cleared) == null, "A completed session can only produce one result.");

        SessionResult retried = Measure((0, Pose(x: 1)), (1, Pose(x: 1)));
        Check(failed.Metadata.SessionId != retried.Metadata.SessionId && retried.Series[0].Segment == 0,
            "A retry has its own session identity and initial segment.");
        Near(retried.Statistics.X?.Mean, 1, "A retry has its own statistics");

        var aborted = Start();
        aborted.Observe(0, Pose());
        aborted.Observe(1, Pose());
        aborted.Discard();
        Check(aborted.Complete(PlayOutcome.Cleared) == null, "An aborted session cannot produce results.");
    }

    private static double CircularDeviation(double degrees)
        => Math.Sqrt(-2 * Math.Log(Math.Cos(Math.PI * degrees / 180))) * 180 / Math.PI;

    private static HeadPose Pose(double x = 0, double? y = 1.7, double z = 0, double roll = 0, double pitch = 0, double yaw = 0)
    {
        const float radians = (float)Math.PI / 180;
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll((float)yaw * radians,
            (float)pitch * radians, -(float)roll * radians);
        return new HeadPose(x, y, z, rotation.X, rotation.Y, rotation.Z, rotation.W);
    }

    private static MeasurementSession Start(double startSeconds = 0)
        => new(startSeconds, new SessionMetadata("song-id", "Song", "Expert", "Standard", "1.40.8", "0.1.0"));

    private static SessionResult Measure(params (double Seconds, HeadPose Pose)[] observations)
    {
        MeasurementSession session = Start();
        foreach (var observation in observations)
            session.Observe(observation.Seconds, observation.Pose);
        return Finish(session);
    }

    private static SessionResult Finish(MeasurementSession session, PlayOutcome outcome = PlayOutcome.Cleared)
        => session.Complete(outcome) ?? throw new InvalidOperationException("Expected a session result.");

    private static void Near(double? actual, double expected, string metric)
    {
        Check(actual.HasValue && Math.Abs(actual.Value - expected) < 3e-5,
            $"{metric}: expected {expected}, got {actual?.ToString() ?? "unavailable"}.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
