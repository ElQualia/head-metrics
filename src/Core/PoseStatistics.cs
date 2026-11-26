using System;

namespace HeadMetrics.Core;

public sealed class PoseStatistics
{
    private PoseStatistics(SeriesPoint[] series)
    {
        var values = new WeightedValue[series.Length];
        X = Summarize(series, values, point => point.X);
        Y = Summarize(series, values, point => point.Y);
        Z = Summarize(series, values, point => point.Z);
        Roll = Summarize(series, values, point => point.Roll, absolute: true, circular: true);
        Pitch = Summarize(series, values, point => point.Pitch, absolute: true);
        Yaw = Summarize(series, values, point => point.Yaw, absolute: true, circular: true);
    }

    public AxisStatistics? X { get; }
    public AxisStatistics? Y { get; }
    public AxisStatistics? Z { get; }
    public AxisStatistics? Roll { get; }
    public AxisStatistics? Pitch { get; }
    public AxisStatistics? Yaw { get; }

    internal static PoseStatistics Calculate(SeriesPoint[] series) => new(series);

    private static AxisStatistics? Summarize(SeriesPoint[] series, WeightedValue[] values,
        Func<SeriesPoint, double?> select, bool absolute = false, bool circular = false)
    {
        int count = 0;
        double totalWeight = 0;
        double sum = 0;
        double absoluteSum = 0;
        double sinSum = 0;
        double cosSum = 0;
        for (int i = 0; i < series.Length; i++)
        {
            double? selected = select(series[i]);
            if (!selected.HasValue)
                continue;

            // Each interval contributes half its duration to each endpoint, when both are known.
            double weight = 0;
            if (i > 0 && select(series[i - 1]).HasValue)
                weight += SeriesPoint.HalfInterval(series[i - 1], series[i]);
            if (i + 1 < series.Length && select(series[i + 1]).HasValue)
                weight += SeriesPoint.HalfInterval(series[i], series[i + 1]);
            if (weight <= 0)
                continue;

            double value = selected.Value;
            values[count++] = new WeightedValue(value, weight);
            totalWeight += weight;
            if (absolute)
                absoluteSum += Math.Abs(value) * weight;
            if (circular)
            {
                double radians = value * Numeric.RadiansPerDegree;
                sinSum += Math.Sin(radians) * weight;
                cosSum += Math.Cos(radians) * weight;
            }
            else
            {
                sum += value * weight;
            }
        }

        if (count == 0)
            return null;

        double? mean;
        double? deviation;
        if (circular)
        {
            double resultant = Math.Sqrt(sinSum * sinSum + cosSum * cosSum) / totalWeight;
            mean = resultant > 1e-12
                ? Numeric.WrapDegrees(Math.Atan2(sinSum, cosSum) / Numeric.RadiansPerDegree)
                : null;
            deviation = resultant > 1e-12
                ? Math.Sqrt(-2 * Math.Log(Math.Min(1, resultant))) / Numeric.RadiansPerDegree
                : null;

            // Order the interval around the mean so the seam does not split a cluster.
            if (mean.HasValue)
            {
                for (int i = 0; i < count; i++)
                    values[i].Value = Numeric.WrapDegrees(values[i].Value - mean.Value);
            }
        }
        else
        {
            double center = sum / totalWeight;
            mean = center;
            double squaredSum = 0;
            for (int i = 0; i < count; i++)
            {
                double difference = values[i].Value - center;
                squaredSum += difference * difference * values[i].Weight;
            }

            deviation = Math.Sqrt(squaredSum / totalWeight);
        }

        Array.Sort(values, 0, count);
        double minimum = values[0].Value;
        double maximum = values[count - 1].Value;
        double percentile5 = Percentile(values, count, 0.05 * totalWeight);
        double percentile95 = Percentile(values, count, 0.95 * totalWeight);
        if (circular && mean.HasValue)
        {
            minimum = Numeric.WrapDegrees(mean.Value + minimum);
            maximum = Numeric.WrapDegrees(mean.Value + maximum);
            percentile5 = Numeric.WrapDegrees(mean.Value + percentile5);
            percentile95 = Numeric.WrapDegrees(mean.Value + percentile95);
        }

        return new AxisStatistics(mean, deviation, minimum, maximum, percentile5, percentile95,
            absolute ? absoluteSum / totalWeight : null);
    }

    private static double Percentile(WeightedValue[] values, int count, double targetWeight)
    {
        double accumulatedWeight = 0;
        for (int i = 0; i < count; i++)
        {
            accumulatedWeight += values[i].Weight;
            if (accumulatedWeight >= targetWeight)
                return values[i].Value;
        }

        return values[count - 1].Value;
    }

    private struct WeightedValue : IComparable<WeightedValue>
    {
        public WeightedValue(double value, double weight)
        {
            Value = value;
            Weight = weight;
        }

        public double Value;
        public readonly double Weight;

        public readonly int CompareTo(WeightedValue other) => Value.CompareTo(other.Value);
    }
}

public sealed class AxisStatistics
{
    internal AxisStatistics(double? mean, double? standardDeviation, double minimum, double maximum,
        double percentile5, double percentile95, double? meanAbsolute)
    {
        Mean = mean;
        StandardDeviation = standardDeviation;
        Minimum = minimum;
        Maximum = maximum;
        Percentile5 = percentile5;
        Percentile95 = percentile95;
        MeanAbsolute = meanAbsolute;
    }

    public double? Mean { get; }
    public double? StandardDeviation { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public double Percentile5 { get; }
    public double Percentile95 { get; }
    public double? MeanAbsolute { get; }
}
