using System;
using System.Globalization;
using BeatSaberMarkupLanguage;
using HeadMetrics.Core;
using TMPro;
using UnityEngine;

namespace HeadMetrics.UI
{
    internal static class ResultsPanelContent
    {
        internal const float Width = 100f;
        internal const float Height = 65f;

        private const float Margin = 4f;
        private const float RightEdge = Width - Margin;
        private const float ColumnWidth = (Width - 2f * Margin) / 5f;
        private const float TrendLeft = 13f;
        private const float TrendWidth = 50f;
        private const float MapLeft = 73f;
        private const float MapWidth = 18f;

        private static readonly Color32 Background = new Color32(8, 12, 18, 98);
        private static readonly Color32 Surface = new Color32(0, 8, 17, 68);
        private static readonly Color32 Divider = new Color32(255, 255, 255, 64);
        internal static readonly Color32 Primary = new Color32(255, 255, 255, 255);
        internal static readonly Color32 Secondary = new Color32(215, 220, 226, 255);
        internal static readonly Color32 Accent = new Color32(84, 206, 249, 255);
        internal static readonly Color32 HeatmapLow = new Color32(30, 68, 88, 255);
        internal static readonly Color32 Reference = new Color32(138, 146, 155, 255);

        internal static void Draw(RectTransform root, SessionResult result, bool preview)
        {
            BackgroundBox(root, "PanelBackground", new Rect(0f, 0f, Width, Height), Background);
            Text(root, preview ? "HeadMetrics Preview" : "HeadMetrics",
                new Rect(Margin, 56.5f, 44f, 6f), 5f, Primary, bold: true);
            Text(root, $"{Format(result.ValidSeconds)} s valid  •  {result.SampleCount:N0} samples",
                new Rect(48f, 56.5f, 48f, 6f), 3f, Secondary, TextAlignmentOptions.MidlineRight);
            BackgroundBox(root, "HeaderDivider", new Rect(Margin, 55.5f, RightEdge - Margin, 0.22f), Divider);

            var pose = result.Statistics;
            Text(root, "Mean roll", new Rect(Margin, 50.5f, 26f, 4.3f), 3f, Secondary);
            Text(root, Direction(pose.Roll?.Mean, "left", "right", "°", "Level"),
                new Rect(Margin, 42.2f, 27f, 10f), 7f, Primary, bold: true);
            ResultsCharts.Headset(Mesh(root, "Headset", new Rect(32f, 41.3f, 20f, 15f)), pose.Roll?.Mean);
            Metric(root, 56f, 18f, 45f, "Mean absolute", Degrees(pose.Roll?.MeanAbsolute));
            Metric(root, 77f, 19f, 45f, "Roll deviation", Degrees(pose.Roll?.StandardDeviation));

            Metric(root, Margin, ColumnWidth, 35f, "Pitch",
                Direction(pose.Pitch?.Mean, "up", "down", "°", "Level"));
            Metric(root, Margin + ColumnWidth, ColumnWidth, 35f, "Yaw",
                Direction(pose.Yaw?.Mean, "left", "right", "°", "Forward"));
            Metric(root, Margin + ColumnWidth * 2f, ColumnWidth, 35f, "Left / right",
                Direction(pose.X?.Mean * 100d, "left", "right", " cm", "Center"));
            Metric(root, Margin + ColumnWidth * 3f, ColumnWidth, 35f, "HMD height",
                pose.Y?.Mean is double height ? Format(height * 100d) + " cm" : "Unavailable");
            Metric(root, Margin + ColumnWidth * 4f, ColumnWidth, 35f, "Front / back",
                Direction(pose.Z?.Mean * 100d, "back", "front", " cm", "Center"));
            BackgroundBox(root, "ChartsDivider", new Rect(Margin, 33.8f, RightEdge - Margin, 0.22f), Divider);

            DrawTrends(root, result);
            DrawHeatmap(root, result);
        }

        private static void Metric(RectTransform root, float x, float width, float y, string label, string value)
        {
            Text(root, label, new Rect(x + 0.5f, y + 5f, width - 1f, 4.3f), 3f, Secondary, TextAlignmentOptions.Center);
            Text(root, value, new Rect(x + 0.5f, y - 1f, width - 1f, 7f), 4.5f, Primary, TextAlignmentOptions.Center, bold: true);
        }

        private static void DrawTrends(RectTransform root, SessionResult result)
        {
            Text(root, "Head angles", new Rect(Margin, 28.5f, 29f, 4.7f), 3.8f, Primary, bold: true);
            var legend = Mesh(root, "HeadAngleLegend", new Rect(37f, 28.5f, 26f, 4.7f));
            legend.Line(new Vector2(0f, 2.25f), new Vector2(1.05f, 2.25f), 0.24f, Secondary);
            legend.Line(new Vector2(1.6f, 2.25f), new Vector2(2.65f, 2.25f), 0.24f, Secondary);
            legend.Line(new Vector2(14f, 2.25f), new Vector2(16.65f, 2.25f), 0.18f, Reference);
            legend.SetVerticesDirty();
            Text(root, "Mean", new Rect(40.5f, 28.5f, 8.5f, 4.7f), 2.8f, Secondary);
            Text(root, "Zero", new Rect(54.5f, 28.5f, 8.5f, 4.7f), 2.8f, Secondary);

            var pose = result.Statistics;
            Trend(root, result, 20.8f, "Roll", pose.Roll?.Mean, point => point.Roll);
            Trend(root, result, 13.9f, "Pitch", pose.Pitch?.Mean, point => point.Pitch);
            Trend(root, result, 7f, "Yaw", pose.Yaw?.Mean, point => point.Yaw);
            Text(root, "0 s", new Rect(TrendLeft, 2.5f, 8f, 4.2f), 2.8f, Secondary);
            var last = result.Series.Count == 0 ? 0d : result.Series[result.Series.Count - 1].Seconds;
            Text(root, Format(last) + " s", new Rect(TrendLeft + TrendWidth - 19f, 2.5f, 19f, 4.2f), 2.8f,
                Secondary, TextAlignmentOptions.MidlineRight);
        }

        private static void Trend(RectTransform root, SessionResult result, float y, string label, double? mean,
            Func<SeriesPoint, double?> angle)
        {
            Text(root, label, new Rect(Margin, y + 2.25f, 8f, 4.5f), 3f, Primary);
            var rect = new Rect(TrendLeft, y, TrendWidth, 5.9f);
            BackgroundBox(root, label + "Background", rect, Surface);
            var range = ResultsCharts.Trend(Mesh(root, label + "Series", rect), result.Series, angle, mean);
            Text(root, $"±{range:0}°", new Rect(Margin, y - 0.75f, 8f, 4.3f), 2.8f, Secondary);
        }

        private static void DrawHeatmap(RectTransform root, SessionResult result)
        {
            const float columnLeft = 67f;
            const float columnWidth = RightEdge - columnLeft;
            Text(root, "Position heatmap", new Rect(columnLeft, 28.5f, columnWidth, 4.7f), 3.8f, Primary, bold: true);
            Text(root, "Forward", new Rect(MapLeft, 25.3f, MapWidth, 3.5f), 2.8f, Secondary, TextAlignmentOptions.Center);
            var rect = new Rect(MapLeft, 7f, MapWidth, MapWidth);
            BackgroundBox(root, "MapBackground", rect, Surface);
            var pose = result.Statistics;
            var span = ResultsCharts.Heatmap(Mesh(root, "DwellTime", rect), result.Heatmap, pose.X?.Mean, pose.Z?.Mean);
            Text(root, "Left", new Rect(columnLeft - 1f, 14.1f, 6.7f, 3.8f), 2.8f, Secondary);
            Text(root, "Right", new Rect(MapLeft + MapWidth + 0.5f, 14.1f, 6.3f, 3.8f),
                2.8f, Secondary, TextAlignmentOptions.MidlineRight);
            Text(root, $"{Format(span * 100d)} cm wide", new Rect(MapLeft, 3.8f, MapWidth, 3.4f),
                2.8f, Secondary, TextAlignmentOptions.Center);
            Text(root, "+ Center    ◆ Mean", new Rect(columnLeft, 0.7f, columnWidth, 3.4f),
                2.8f, Secondary, TextAlignmentOptions.Center);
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
            text.fontSizeMin = Mathf.Max(2.6f, size * 0.7f);
            text.fontSizeMax = size;
            text.overflowMode = TextOverflowModes.Overflow;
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
    }
}
