using BeatSaberMarkupLanguage.FloatingScreen;
using HeadMetrics.Configuration;
using HeadMetrics.Core;
using HMUI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HeadMetrics.UI
{
    internal sealed class ResultsPanel
    {
        private readonly PluginConfig _config;
        private FloatingScreen? _screen;
        private Vector3 _topCenter;
        private Quaternion _menuOrientation;
        private float _nativeScale;
        private CanvasGroup? _previewOpacity;
        private RectTransform? _settingsScreen;

        internal ResultsPanel(PluginConfig config) => _config = config;

        internal void Show(Transform anchor, SessionResult result)
        {
            if (_config.Enabled && _config.ShowPanel)
                Open(anchor, result, preview: false);
            else
                Hide();
        }

        internal void ShowPreview(Transform anchor, SessionResult result) => Open(anchor, result, preview: true);

        private void Open(Transform anchor, SessionResult result, bool preview)
        {
            Hide();
            var viewScreen = anchor.GetComponent<ViewController>()?.screen;
            var reference = viewScreen != null ? viewScreen.transform : anchor;
            var system = reference.GetComponentInParent<ScreenSystem>();
            if (system == null || system.rightScreen == null)
                return;

            // BeatSaviorUI presents its score graph on this native screen.
            var side = (RectTransform)system.rightScreen.transform;
            var bounds = side.rect;
            _topCenter = side.TransformPoint(new Vector3(bounds.center.x, bounds.yMax));
            _menuOrientation = system.mainScreen.transform.rotation;
            _nativeScale = Mathf.Abs(side.lossyScale.y);
            var facing = side.rotation;
            var curve = side.GetComponentInParent<CurvedCanvasSettings>();
            if (curve != null && curve.radius > 0f)
            {
                // HMUI's RectTransforms describe a flat canvas. Locate the visible native screen once.
                var frame = curve.transform;
                var flat = frame.InverseTransformPoint(_topCenter);
                var radius = curve.radius;
                var angle = flat.x / radius;
                _topCenter = frame.TransformPoint(new Vector3(Mathf.Sin(angle) * (radius + flat.z), flat.y,
                    Mathf.Cos(angle) * (radius + flat.z) - radius));
                facing = frame.rotation * Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }

            try
            {
                var size = new Vector2(ResultsPanelContent.Width, ResultsPanelContent.Height);
                _screen = FloatingScreen.CreateFloatingScreen(size, false, _topCenter, facing, 0f, false);
                _screen.gameObject.name = preview ? "HeadMetricsPreview" : "HeadMetricsResults";
                _screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                _screen.GetComponent<BaseRaycaster>().enabled = false;
                if (preview)
                {
                    _settingsScreen = (RectTransform)system.mainScreen.transform;
                    _previewOpacity = _screen.gameObject.AddComponent<CanvasGroup>();
                }
                UpdatePlacement();
                ResultsPanelContent.Draw((RectTransform)_screen.transform, result, preview);
            }
            catch
            {
                Hide();
                throw;
            }
        }

        internal void UpdatePlacement()
        {
            if (_screen == null)
                return;

            var scale = _nativeScale * Clamp(_config.PanelScale, 0.7f, 1.3f, 1f);
            var across = Clamp(_config.PanelOffsetX, -4f, 4f, 0f);
            var up = Clamp(_config.PanelOffsetY, -2.8f, 1f, 0f);
            var depth = Clamp(_config.PanelOffsetZ, -0.7f, 0.7f, 0f);

            var halfHeight = ResultsPanelContent.Height * scale * 0.5f;
            _screen.transform.position = _topCenter
                + _menuOrientation * new Vector3(across, 4f * _nativeScale + halfHeight + up, depth);
            _screen.transform.localScale = Vector3.one * scale;
            if (_previewOpacity != null && _settingsScreen != null)
            {
                var camera = Camera.main;
                var coversControls = camera != null && RectTransformUtility.RectangleContainsScreenPoint(
                    _settingsScreen, camera.WorldToScreenPoint(_screen.transform.position), camera);
                _previewOpacity.alpha = coversControls ? 0.22f : 1f;
            }
        }

        internal void Hide()
        {
            if (_screen != null)
            {
                _screen.gameObject.SetActive(false);
                Object.Destroy(_screen.gameObject);
            }

            _screen = null;
            _previewOpacity = null;
            _settingsScreen = null;
        }

        private static float Clamp(float value, float min, float max, float fallback)
            => float.IsNaN(value) ? fallback : Mathf.Clamp(value, min, max);
    }
}
