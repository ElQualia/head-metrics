using System;
using System.Globalization;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.FloatingScreen;
using HeadMetrics.Configuration;
using HeadMetrics.Core;
using HMUI;
using TMPro;
using UnityEngine;

namespace HeadMetrics.UI
{
    internal sealed class ResultsPanel
    {
        private const float Width = 74f;
        private const float Height = 82f;
        private const float CanvasScale = 0.018f;

        private static readonly Color32 Background = new Color32(17, 23, 24, 255);
        private static readonly Color32 Surface = new Color32(27, 36, 37, 255);
        private static readonly Color32 Primary = new Color32(243, 248, 247, 255);
        internal static readonly Color32 Secondary = new Color32(174, 194, 192, 255);
        internal static readonly Color32 Accent = new Color32(143, 215, 169, 255);
        internal static readonly Color32 Reference = new Color32(109, 136, 132, 255);

        private readonly PluginConfig _config;
        private FloatingScreen? _screen;

        internal ResultsPanel(PluginConfig config)
        {
            _config = config;
        }

        internal void Show(Transform anchor, SessionResult result)
        {
            Hide();
            if (!_config.Enabled || !_config.ShowPanel)
                return;

            // The screen stays in place while the game's view controller transitions.
            var scoreScreen = anchor.GetComponent<ViewController>()?.screen;
            var reference = scoreScreen != null ? scoreScreen.transform : anchor;
            var scoreRect = reference as RectTransform;
            var center = scoreRect != null ? reference.TransformPoint(scoreRect.rect.center) : reference.position;
            var scoreHalfWidth = scoreRect != null
                ? scoreRect.rect.width * Mathf.Abs(reference.lossyScale.x) * 0.5f
                : 0f;
            var scale = CanvasScale * Clamp(_config.PanelScale, 0.7f, 1.3f, 1f);
            var horizontalOffset = Clamp(_config.PanelOffsetX, -4f, 4f, 0f);
            var verticalOffset = Clamp(_config.PanelOffsetY, -1f, 1f, 0f);
            var depthOffset = Clamp(_config.PanelOffsetZ, -0.7f, 0.7f, 0f);
            var right = Mathf.Max(scoreHalfWidth, 0.6f) + 0.12f + Width * scale * 0.5f + horizontalOffset;
            var position = center + reference.rotation * new Vector3(right, verticalOffset, depthOffset);
            var rotation = reference.rotation * Quaternion.Euler(0f, Mathf.Clamp(right * 15f, -30f, 30f), 0f);

            try
            {
                _screen = FloatingScreen.CreateFloatingScreen(new Vector2(Width, Height), false, position, rotation, 0f, false);
                _screen.gameObject.name = "HeadMetricsResults";
                _screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                _screen.transform.localScale = Vector3.one * scale;
                Draw((RectTransform)_screen.transform, result);
            }
            catch
            {
                Hide();
                throw;
            }
        }

        internal void Hide()
        {
            if (_screen != null)
            {
                _screen.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_screen.gameObject);
            }

            _screen = null;
        }

        private static void Draw(RectTransform root, SessionResult result)
        {
            BackgroundBox(root, "PanelBackground", new Rect(0f, 0f, Width, Height), Background);
            Text(root, "HeadMetrics", new Rect(3f, 74f, 29f, 6f), 4.4f, Primary, bold: true);
            Text(root, $"{Format(result.ValidSeconds)} s valid  ·  {result.SampleCount:N0} samples",
                new Rect(33f, 74f, 38f, 6f), 2.6f, Secondary, TextAlignmentOptions.MidlineRight);

            var pose = result.Statistics;
            BackgroundBox(root, "RollSummary", new Rect(3f, 52f, 68f, 21f), Surface);
            Text(root, "Mean roll", new Rect(6f, 67f, 42f, 4f), 2.9f, Secondary);
            Text(root, Direction(pose.Roll?.Mean, "left", "right", "°", "Level"),
                new Rect(6f, 58f, 45f, 9f), 7.0f, Accent, bold: true);
            Text(root, $"Mean absolute {Degrees(pose.Roll?.MeanAbsolute)}     SD {Degrees(pose.Roll?.StandardDeviation)}",
                new Rect(6f, 53f, 43f, 5f), 2.7f, Secondary);
            var illustration = Mesh(root, "Headset", new Rect(49f, 55f, 20f, 15f));
            ResultsCharts.Headset(illustration, pose.Roll?.Mean);

            Metric(root, 3f, "Pitch", Direction(pose.Pitch?.Mean, "up", "down", "°", "Level"));
            Metric(root, 16.6f, "Yaw", Direction(pose.Yaw?.Mean, "left", "right", "°", "Forward"));
            Metric(root, 30.2f, "Left / right", Direction(pose.X?.Mean * 100d, "left", "right", " cm", "Center"));
            Metric(root, 43.8f, "HMD height", pose.Y?.Mean is double height ? Format(height * 100d) + " cm" : "Unavailable");
            Metric(root, 57.4f, "Front / back", Direction(pose.Z?.Mean * 100d, "back", "front", " cm", "Center"));

            Text(root, "Head angles", new Rect(3f, 35f, 39f, 5f), 3.5f, Primary, bold: true);
            Trend(root, result, 25f, "Roll", pose.Roll?.Mean, point => point.Roll);
            Trend(root, result, 16f, "Pitch", pose.Pitch?.Mean, point => point.Pitch);
            Trend(root, result, 7f, "Yaw", pose.Yaw?.Mean, point => point.Yaw);
            Text(root, "0 s", new Rect(13f, 3f, 8f, 4f), 2.5f, Secondary);
            var last = result.Series.Count == 0 ? 0d : result.Series[result.Series.Count - 1].Seconds;
            Text(root, Format(last) + " s", new Rect(31f, 3f, 12f, 4f), 2.5f, Secondary, TextAlignmentOptions.MidlineRight);
            var legend = Mesh(root, "HeadAngleLegend", new Rect(13f, 0.4f, 30f, 3.2f));
            legend.Line(new Vector2(0f, 1.6f), new Vector2(0.9f, 1.6f), 0.22f, Secondary);
            legend.Line(new Vector2(1.4f, 1.6f), new Vector2(2.3f, 1.6f), 0.22f, Secondary);
            legend.Line(new Vector2(14.5f, 1.6f), new Vector2(17f, 1.6f), 0.16f, Reference);
            legend.SetVerticesDirty();
            Text(root, "Mean", new Rect(16.5f, 0.4f, 10f, 3.2f), 2.5f, Secondary);
            Text(root, "Zero", new Rect(31.2f, 0.4f, 10f, 3.2f), 2.5f, Secondary);

            Text(root, "Position heatmap", new Rect(46f, 35f, 25f, 5f), 3.5f, Primary, bold: true);
            Text(root, "Forward", new Rect(46f, 31.5f, 25f, 3.5f), 2.5f, Secondary, TextAlignmentOptions.Center);
            BackgroundBox(root, "MapBackground", new Rect(47f, 8f, 23f, 23f), Surface);
            var heatmap = Mesh(root, "DwellTime", new Rect(47f, 8f, 23f, 23f));
            var span = ResultsCharts.Heatmap(heatmap, result.Heatmap, pose.X?.Mean, pose.Z?.Mean);
            Text(root, "Left", new Rect(47f, 4.4f, 7f, 3.5f), 2.5f, Secondary);
            Text(root, "Right", new Rect(63f, 4.4f, 7f, 3.5f), 2.5f, Secondary, TextAlignmentOptions.MidlineRight);
            Text(root, $"{Format(span * 100d)} cm wide", new Rect(52f, 4.4f, 13f, 3.5f), 2.3f, Secondary, TextAlignmentOptions.Center);
            Text(root, "+ Center     ◆ Mean", new Rect(46f, 0.4f, 25f, 3.2f), 2.5f, Secondary, TextAlignmentOptions.Center);
        }

        private static void Metric(RectTransform root, float x, string label, string value)
        {
            Text(root, label, new Rect(x, 46.5f, 13.6f, 4f), 2.7f, Secondary, TextAlignmentOptions.Center);
            Text(root, value, new Rect(x, 41f, 13.6f, 5.5f), 3.2f, Primary, TextAlignmentOptions.Center, bold: true);
        }

        private static void Trend(RectTransform root, SessionResult result, float y, string label, double? mean,
            Func<SeriesPoint, double?> angle)
        {
            Text(root, label, new Rect(3f, y + 4f, 10f, 4f), 3f, Primary);
            var rect = new Rect(13f, y, 30f, 8f);
            BackgroundBox(root, label + "Background", rect, Surface);
            var range = ResultsCharts.Trend(Mesh(root, label + "Series", rect), result.Series, angle, mean);
            Text(root, $"±{range:0}°", new Rect(3f, y, 10f, 3.6f), 2.4f, Secondary);
        }

        private static PlotGraphic Mesh(RectTransform parent, string name, Rect bounds)
        {
            var graphic = new GameObject(name, typeof(RectTransform)).AddComponent<PlotGraphic>();
            Place(graphic.rectTransform, parent, bounds);
            graphic.raycastTarget = false;
            return graphic;
        }

        private static void BackgroundBox(RectTransform parent, string name, Rect bounds, Color32 color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
            Place(image.rectTransform, parent, bounds);
            image.color = color;
            image.raycastTarget = false;
        }

        private static void Text(RectTransform parent, string value, Rect bounds, float size, Color32 color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = false)
        {
            var text = BeatSaberUI.CreateText(parent, value, Vector2.zero, bounds.size);
            text.gameObject.name = value;
            Place(text.rectTransform, parent, bounds);
            text.fontSize = size;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.8f;
            text.fontSizeMax = size;
            text.raycastTarget = false;
        }

        private static void Place(RectTransform element, RectTransform parent, Rect bounds)
        {
            element.SetParent(parent, false);
            element.gameObject.layer = parent.gameObject.layer;
            element.anchorMin = Vector2.zero;
            element.anchorMax = Vector2.zero;
            element.pivot = Vector2.zero;
            element.anchoredPosition = bounds.position;
            element.sizeDelta = bounds.size;
        }

        private static string Format(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

        private static string Degrees(double? value) => value is double number ? Format(number) + "°" : "—";

        private static string Direction(double? value, string negative, string positive, string unit, string zero)
        {
            if (!value.HasValue)
                return "—";

            return Math.Abs(value.Value) < 0.05d
                ? $"0.0{unit} {zero.ToLowerInvariant()}"
                : $"{Format(Math.Abs(value.Value))}{unit} {(value.Value > 0d ? positive : negative)}";
        }

        private static float Clamp(float value, float min, float max, float fallback)
            => float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
    }
}
