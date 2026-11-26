using System;

namespace HeadMetrics.Core;

public readonly struct HeadPose
{
    public HeadPose(double metersX, double? metersY, double metersZ,
        double quaternionX, double quaternionY, double quaternionZ, double quaternionW)
    {
        X = metersX;
        Y = metersY;
        Z = metersZ;
        QuaternionX = quaternionX;
        QuaternionY = quaternionY;
        QuaternionZ = quaternionZ;
        QuaternionW = quaternionW;
    }

    public double X { get; }
    public double? Y { get; }
    public double Z { get; }
    public double QuaternionX { get; }
    public double QuaternionY { get; }
    public double QuaternionZ { get; }
    public double QuaternionW { get; }

    internal bool IsValid
    {
        get
        {
            double rotationLengthSquared = RotationLengthSquared;
            return PositionHeatmap.CanIndex(X) && PositionHeatmap.CanIndex(Z)
                && (!Y.HasValue || Numeric.IsFinite(Y.Value))
                && Numeric.IsFinite(rotationLengthSquared) && rotationLengthSquared > 1e-12;
        }
    }

    internal double RotationLengthSquared => QuaternionX * QuaternionX + QuaternionY * QuaternionY
        + QuaternionZ * QuaternionZ + QuaternionW * QuaternionW;
}

internal static class Numeric
{
    public const double RadiansPerDegree = Math.PI / 180;

    public static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    public static double WrapDegrees(double value)
    {
        double wrapped = value % 360;
        if (wrapped >= 180)
            return wrapped - 360;
        if (wrapped < -180)
            return wrapped + 360;
        return wrapped;
    }
}

internal static class Orientation
{
    public static (double? Roll, double Pitch, double? Yaw) Angles(HeadPose pose)
    {
        double inverseLength = 1 / Math.Sqrt(pose.RotationLengthSquared);
        double x = pose.QuaternionX * inverseLength;
        double y = pose.QuaternionY * inverseLength;
        double z = pose.QuaternionZ * inverseLength;
        double w = pose.QuaternionW * inverseLength;

        double forwardX = 2 * (x * z + w * y);
        double forwardY = 2 * (y * z - w * x);
        double forwardZ = 1 - 2 * (x * x + y * y);
        double horizontalLength = Math.Sqrt(forwardX * forwardX + forwardZ * forwardZ);
        double pitch = Math.Atan2(-forwardY, horizontalLength) / Numeric.RadiansPerDegree;
        if (horizontalLength < 1e-6)
            return (null, pitch, null);

        double upX = 2 * (x * y - w * z);
        double upY = 1 - 2 * (x * x + z * z);
        double upZ = 2 * (y * z + w * x);

        // Right lies in the horizon. Forward crossed with right is the leveled up reference.
        double rightX = forwardZ / horizontalLength;
        double rightZ = -forwardX / horizontalLength;
        double rollSin = upX * rightX + upZ * rightZ;
        double rollCos = upX * forwardY * rightZ + upY * horizontalLength - upZ * forwardY * rightX;
        double roll = Numeric.WrapDegrees(Math.Atan2(rollSin, rollCos) / Numeric.RadiansPerDegree);
        double yaw = Numeric.WrapDegrees(Math.Atan2(forwardX, forwardZ) / Numeric.RadiansPerDegree);
        return (roll, pitch, yaw);
    }
}
