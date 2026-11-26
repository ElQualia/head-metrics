using System;
using HeadMetrics.Core;
using UnityEngine;

namespace HeadMetrics.UI
{
    internal static class PreviewResult
    {
        internal static SessionResult Create()
        {
            const int durationSeconds = 90;
            const int samplesPerSecond = 8;
            var modVersion = typeof(PreviewResult).Assembly.GetName().Version.ToString(3);
            var metadata = new SessionMetadata(null, null, null, null, Application.version, modVersion);
            var session = new MeasurementSession(0d, metadata);

            for (var frame = 0; frame <= durationSeconds * samplesPerSecond; frame++)
            {
                var time = (double)frame / samplesPerSecond;
                var rotation = Quaternion.Euler(
                    -4f + 9f * Mathf.Sin((float)time * 0.35f),
                    5f + 14f * Mathf.Sin((float)time * 0.24f),
                    -7f - 10f * Mathf.Sin((float)time * 0.53f));
                var x = 0.08d + 0.12d * Math.Sin(time * 0.45d) + 0.04d * Math.Sin(time * 0.13d);
                var y = 1.64d + 0.03d * Math.Sin(time * 0.8d);
                var z = -0.06d + 0.15d * Math.Sin(time * 0.31d);
                session.Observe(time, new HeadPose(x, y, z, rotation.x, rotation.y, rotation.z, rotation.w));
            }

            return session.Complete(PlayOutcome.Cleared) ?? throw new InvalidOperationException("Could not create the panel preview.");
        }
    }
}
