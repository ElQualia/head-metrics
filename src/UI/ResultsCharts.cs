using System;
using System.Collections.Generic;
using HeadMetrics.Core;
using UnityEngine;

namespace HeadMetrics.UI
{
    internal static class ResultsCharts
    {
        private const int TrendBinCount = 120;
        private const int MaxHeatmapCellsPerSide = 64;

        internal static void Headset(PlotGraphic graphic, double? roll)
        {
            if (!roll.HasValue)
                return;

            var center = graphic.Size * 0.5f;
            graphic.Line(new Vector2(0.6f, center.y), new Vector2(graphic.Size.x - 0.6f, center.y),
                0.18f, ResultsPanelContent.Reference);
            var rotation = Quaternion.Euler(0f, 0f, -(float)roll.Value);
            Vector2 Rotate(float x, float y) => center + (Vector2)(rotation * new Vector3(x, y, 0f));

            var outline = new[]
            {
                Rotate(-5.4f, -1.5f), Rotate(-4.4f, -2.6f), Rotate(-1.7f, -2.6f), Rotate(0f, -1.9f),
                Rotate(1.7f, -2.6f), Rotate(4.4f, -2.6f), Rotate(5.4f, -1.5f), Rotate(5.4f, 1.5f),
                Rotate(4.3f, 2.6f), Rotate(-4.3f, 2.6f), Rotate(-5.4f, 1.5f), Rotate(-5.4f, -1.5f)
            };
            for (var index = 1; index < outline.Length; index++)
                graphic.Line(outline[index - 1], outline[index], 0.35f, ResultsPanelContent.Accent);

            graphic.Line(Rotate(-4.0f, 0.5f), Rotate(4.0f, 0.5f), 0.23f, ResultsPanelContent.Accent);
            graphic.Line(Rotate(-7.0f, 0.4f), Rotate(-5.4f, 0.4f), 0.40f, ResultsPanelContent.Accent);
            graphic.Line(Rotate(5.4f, 0.4f), Rotate(7.0f, 0.4f), 0.40f, ResultsPanelContent.Accent);
            graphic.SetVerticesDirty();
        }

        internal static double Trend(PlotGraphic graphic, IReadOnlyList<SeriesPoint> series,
            Func<SeriesPoint, double?> angle, double? mean)
        {
            var maxAbs = Math.Abs(mean.GetValueOrDefault());
            var duration = series.Count == 0 ? 0d : series[series.Count - 1].Seconds;
            var bins = new TrendBin[TrendBinCount];
            for (var index = 0; index < series.Count; index++)
            {
                var point = series[index];
                var value = angle(point);
                if (!value.HasValue)
                    continue;

                maxAbs = Math.Max(maxAbs, Math.Abs(value.Value));
                var bin = duration > 0d ? Math.Min(TrendBinCount - 1, (int)(point.Seconds / duration * TrendBinCount)) : 0;
                bins[bin].Add(index, value.Value, series, angle);
            }

            var range = Math.Max(10d, Math.Ceiling(maxAbs / 10d) * 10d);
            var size = graphic.Size;
            float Y(double value) => Mathf.Lerp(0.4f, size.y - 0.4f, (float)(0.5d + value / (2d * range)));
            Vector2 Position(int index) => new Vector2(
                duration > 0d ? Mathf.Lerp(0.3f, size.x - 0.3f, (float)(series[index].Seconds / duration)) : 0.3f,
                Y(angle(series[index]).GetValueOrDefault()));

            graphic.Line(new Vector2(0f, Y(0d)), new Vector2(size.x, Y(0d)), 0.16f, ResultsPanelContent.Reference);
            if (mean.HasValue)
            {
                var y = Y(mean.Value);
                for (var x = 0f; x < size.x; x += 2f)
                    graphic.Line(new Vector2(x, y), new Vector2(Mathf.Min(x + 1f, size.x), y), 0.22f, ResultsPanelContent.Secondary);
            }

            var previous = -1;
            var indices = new int[4];
            foreach (var bin in bins)
            {
                if (!bin.HasValue)
                    continue;

                var joinsPrevious = CanJoin(previous, bin.First, series, angle);
                if (joinsPrevious)
                    graphic.Line(Position(previous), Position(bin.First), 0.23f, ResultsPanelContent.Accent);

                indices[0] = bin.First;
                indices[1] = bin.Low;
                indices[2] = bin.High;
                indices[3] = bin.Last;
                Array.Sort(indices);
                for (var index = 0; index < indices.Length; index++)
                {
                    if (index > 0 && indices[index] == indices[index - 1])
                        continue;

                    var position = Position(indices[index]);
                    if (index > 0 && bin.Continuous)
                        graphic.Line(Position(indices[index - 1]), position, 0.23f, ResultsPanelContent.Accent);
                    else if (!bin.Continuous || (bin.First == bin.Last && !joinsPrevious))
                        graphic.Diamond(position, 0.18f, ResultsPanelContent.Accent);
                }

                previous = bin.Last;
            }

            graphic.SetVerticesDirty();
            return range;
        }

        private static bool CanJoin(int left, int right, IReadOnlyList<SeriesPoint> series,
            Func<SeriesPoint, double?> angle)
            => left >= 0 && right == left + 1 && series[left].Segment == series[right].Segment
                && Math.Abs(angle(series[right]).GetValueOrDefault() - angle(series[left]).GetValueOrDefault()) <= 180d;

        internal static double Heatmap(PlotGraphic graphic, PositionHeatmap map, double? meanX, double? meanZ)
        {
            var minX = 0L;
            var minZ = 0L;
            var maxX = 1L;
            var maxZ = 1L;
            foreach (var cell in map.Cells)
            {
                minX = Math.Min(minX, cell.X);
                minZ = Math.Min(minZ, cell.Z);
                maxX = Math.Max(maxX, (long)cell.X + 1);
                maxZ = Math.Max(maxZ, (long)cell.Z + 1);
            }

            var span = Math.Max(maxX - minX, maxZ - minZ);
            var side = span + 2d * Math.Max(1d, span * 0.08d);
            var left = (minX + maxX - side) / 2d;
            var bottom = (minZ + maxZ - side) / 2d;
            var size = graphic.Size;
            Vector2 Position(double x, double z) => new Vector2((float)((x - left) / side) * size.x,
                (float)((z - bottom) / side) * size.y);

            // Wider distributions use larger display bins while retaining each cell's dwell time.
            var stride = Math.Max(1L, (span + MaxHeatmapCellsPerSide - 1) / MaxHeatmapCellsPerSide);
            var displayed = new Dictionary<(long X, long Z), double>();
            var longest = 0d;
            foreach (var cell in map.Cells)
            {
                var key = ((cell.X - minX) / stride, (cell.Z - minZ) / stride);
                displayed.TryGetValue(key, out var seconds);
                seconds += cell.Seconds;
                displayed[key] = seconds;
                longest = Math.Max(longest, seconds);
            }

            foreach (var entry in displayed)
            {
                var x = minX + entry.Key.X * stride;
                var z = minZ + entry.Key.Z * stride;
                var from = Position(x, z);
                var to = Position(Math.Min(x + stride, maxX), Math.Min(z + stride, maxZ));
                var intensity = (float)Math.Sqrt(entry.Value / longest);
                graphic.Box(from.x, from.y, to.x - from.x, to.y - from.y,
                    Color32.Lerp(ResultsPanelContent.HeatmapLow, ResultsPanelContent.Accent, intensity));
            }

            var center = Position(0d, 0d);
            graphic.Line(center - Vector2.right * 0.75f, center + Vector2.right * 0.75f, 0.20f, ResultsPanelContent.Secondary);
            graphic.Line(center - Vector2.up * 0.75f, center + Vector2.up * 0.75f, 0.20f, ResultsPanelContent.Secondary);
            if (meanX.HasValue && meanZ.HasValue)
            {
                var mean = Position(meanX.Value / map.CellSizeMeters, meanZ.Value / map.CellSizeMeters);
                graphic.Diamond(mean, 0.58f, new Color32(17, 23, 24, 255));
                graphic.Diamond(mean, 0.41f, ResultsPanelContent.Primary);
            }

            graphic.SetVerticesDirty();
            return side * map.CellSizeMeters;
        }

        private struct TrendBin
        {
            internal int First;
            internal int Last;
            internal int Low;
            internal int High;
            internal bool HasValue;
            internal bool Continuous;

            internal void Add(int index, double value, IReadOnlyList<SeriesPoint> series, Func<SeriesPoint, double?> angle)
            {
                if (!HasValue)
                {
                    AtFirstPoint(index);
                    return;
                }

                Continuous = Continuous && CanJoin(Last, index, series, angle);
                if (value < angle(series[Low]).GetValueOrDefault())
                    Low = index;
                if (value > angle(series[High]).GetValueOrDefault())
                    High = index;
                Last = index;
            }

            private void AtFirstPoint(int index)
            {
                First = index;
                Last = index;
                Low = index;
                High = index;
                HasValue = true;
                Continuous = true;
            }
        }
    }
}
