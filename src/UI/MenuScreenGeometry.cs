using UnityEngine;
using HMUI;

namespace HeadMetrics.UI
{
    internal static class MenuScreenGeometry
    {
        // Used synchronously by the menu, including while the handle is being held.
        private static readonly Vector3[] PanelCorners = new Vector3[4];
        private static readonly Vector3[] SettingsCorners = new Vector3[4];

        // Native RectTransforms describe the menu before HMUI bends it around the viewer.
        internal static Vector3 Bend(CurvedCanvasSettings curve, Vector3 position, out float yaw)
        {
            var frame = curve.transform;
            var flat = frame.InverseTransformPoint(position);
            var radius = curve.radius;
            var angle = flat.x / radius;
            yaw = angle * Mathf.Rad2Deg;
            return frame.TransformPoint(new Vector3(Mathf.Sin(angle) * (radius + flat.z), flat.y,
                Mathf.Cos(angle) * (radius + flat.z) - radius));
        }

        internal static bool Overlaps(RectTransform panel, RectTransform settingsScreen,
            CurvedCanvasSettings? curve, Vector3 eye)
        {
            panel.GetWorldCorners(PanelCorners);
            settingsScreen.GetWorldCorners(SettingsCorners);
            if (curve != null && curve.radius > 0f)
                for (var i = 0; i < 4; i++)
                    SettingsCorners[i] = Bend(curve, SettingsCorners[i], out _);

            // Each settings edge and the viewer define one side of its viewing cone.
            for (var i = 0; i < 4; i++)
            {
                var edge = new Plane(eye, SettingsCorners[i], SettingsCorners[(i + 1) % 4]);
                var inside = edge.GetSide(SettingsCorners[(i + 2) % 4]);
                var corner = 0;
                while (corner < 4 && edge.GetSide(PanelCorners[corner]) != inside)
                    corner++;
                if (corner == 4)
                    return false;
            }
            return true;
        }
    }
}
