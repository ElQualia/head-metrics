using System;
using System.Collections.Generic;
using System.Linq;

namespace HeadMetrics.Core;

public sealed class MeasurementSession
{
    private const double SampleInterval = 1.0 / 60;
    private const double ClockTolerance = 1e-7;

    private enum State { Recording, Paused, Ended }

    private readonly double _startSeconds;
    private readonly SessionMetadata _metadata;
    private readonly List<(double Seconds, int Segment, HeadPose Pose)> _samples = new(256);
    private double _lastObservation;
    private double _lastSample = double.NegativeInfinity;
    private double _nextSample;
    private State _state;
    private bool _segmentActive;
    private int _segment;

    public MeasurementSession(double startSeconds, SessionMetadata metadata)
    {
        if (!Numeric.IsFinite(startSeconds))
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        _startSeconds = startSeconds;
        _lastObservation = startSeconds;
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    public void Observe(double nowSeconds, HeadPose? pose)
    {
        if (_state != State.Recording)
            return;

        if (!Numeric.IsFinite(nowSeconds) || nowSeconds < _lastObservation)
        {
            _segmentActive = false;
            return;
        }

        _lastObservation = nowSeconds;
        if (!pose.HasValue || !pose.Value.IsValid)
        {
            _segmentActive = false;
            return;
        }

        if (nowSeconds <= _lastSample || (_segmentActive && nowSeconds + ClockTolerance < _nextSample))
            return;

        if (_segmentActive)
        {
            // Keep the 60 Hz clock phase while storing at most one pose per delivered frame.
            double intervals = Math.Floor((nowSeconds + ClockTolerance - _nextSample) / SampleInterval) + 1;
            _nextSample += intervals * SampleInterval;
        }
        else
        {
            if (_samples.Count > 0)
                _segment++;
            _segmentActive = true;
            _nextSample = nowSeconds + SampleInterval;
        }

        _samples.Add((nowSeconds - _startSeconds, _segment, pose.Value));
        _lastSample = nowSeconds;
    }

    public void Pause()
    {
        if (_state == State.Recording)
        {
            _state = State.Paused;
            _segmentActive = false;
        }
    }

    public void Resume()
    {
        if (_state == State.Paused)
            _state = State.Recording;
    }

    public void Discard()
    {
        _state = State.Ended;
        _samples.Clear();
    }

    public SessionResult? Complete(PlayOutcome outcome)
    {
        if (_state == State.Ended)
            return null;

        _state = State.Ended;
        var series = new SeriesPoint[_samples.Count];
        for (int i = 0; i < series.Length; i++)
        {
            var sample = _samples[i];
            series[i] = new SeriesPoint(sample.Seconds, sample.Segment, sample.Pose);
        }
        _samples.Clear();

        var occupancy = new Dictionary<(int X, int Z), double>();
        double validSeconds = 0;
        for (int i = 0; i < series.Length; i++)
        {
            SeriesPoint point = series[i];
            double seconds = i > 0 ? SeriesPoint.HalfInterval(series[i - 1], point) : 0;
            if (i + 1 < series.Length)
                seconds += SeriesPoint.HalfInterval(point, series[i + 1]);
            if (seconds <= 0)
                continue;

            var cell = (PositionHeatmap.CellIndex(point.X), PositionHeatmap.CellIndex(point.Z));
            occupancy.TryGetValue(cell, out double cellSeconds);
            occupancy[cell] = cellSeconds + seconds;
            validSeconds += seconds;
        }

        if (validSeconds <= 0)
            return null;

        HeatmapCell[] cells = occupancy.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Z)
            .Select(entry => new HeatmapCell(entry.Key.X, entry.Key.Z, entry.Value)).ToArray();
        return new SessionResult(_metadata, outcome, validSeconds, PoseStatistics.Calculate(series),
            series, new PositionHeatmap(cells));
    }
}
