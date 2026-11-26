using System;
using System.Collections;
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
        private Quaternion _defaultFacing;
        private float _nativeScale;
        private CanvasGroup? _previewOpacity;
        private RectTransform? _settingsScreen;
        private CurvedCanvasSettings? _settingsCurve;
        private PlacementGrip? _grip;
        private bool _holdingGrip;

        internal ResultsPanel(PluginConfig config) => _config = config;

        internal event Action? PlacementChanged;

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
            _defaultFacing = side.rotation;
            var curve = side.GetComponentInParent<CurvedCanvasSettings>();
            if (curve != null && curve.radius > 0f)
            {
                _topCenter = MenuScreenGeometry.Bend(curve, _topCenter, out var yaw);
                _defaultFacing = curve.transform.rotation * Quaternion.Euler(0f, yaw, 0f);
            }

            try
            {
                var size = new Vector2(ResultsPanelContent.Width, ResultsPanelContent.Height);
                _screen = FloatingScreen.CreateFloatingScreen(size, false, _topCenter, _defaultFacing, 0f, false);
                _screen.gameObject.name = preview ? "HeadMetricsPreview" : "HeadMetricsResults";
                _screen.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                _screen.GetComponent<BaseRaycaster>().enabled = false;
                if (preview)
                {
                    _settingsScreen = (RectTransform)system.mainScreen.transform;
                    _settingsCurve = _settingsScreen.GetComponentInParent<CurvedCanvasSettings>();
                    _previewOpacity = _screen.gameObject.AddComponent<CanvasGroup>();
                }
                UpdatePlacement();
                ResultsPanelContent.Draw((RectTransform)_screen.transform, result, preview);
                if (preview)
                {
                    SetHandleEnabled(_config.ShowPlacementHandle);
                    _screen.StartCoroutine(WatchPreviewOverlap());
                }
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

            var scale = _nativeScale * Mathf.Clamp(FiniteOr(_config.PanelScale, 1f), 0.7f, 1.3f);
            _screen.transform.localScale = Vector3.one * scale;
            if (!_holdingGrip)
            {
                var offset = new Vector3(FiniteOr(_config.PanelOffsetX), FiniteOr(_config.PanelOffsetY),
                    FiniteOr(_config.PanelOffsetZ));
                var position = DefaultCenter(scale) + _menuOrientation * offset;
                if (!IsFinite(position))
                    position = DefaultCenter(scale);
                var relative = Quaternion.Euler(FiniteOr(_config.PanelPitch) % 360f,
                    FiniteOr(_config.PanelYaw) % 360f, FiniteOr(_config.PanelRoll) % 360f);
                _screen.transform.SetPositionAndRotation(position, _defaultFacing * relative);
            }

            UpdatePreviewOpacity();
        }

        internal void SetHandleEnabled(bool enabled)
        {
            if (_screen == null || _previewOpacity == null)
                return;

            if (enabled && _grip == null)
            {
                _grip = PlacementGrip.TryCreate(_screen);
                if (_grip != null)
                {
                    _screen.HandleGrabbed += HandleGrabbed;
                    _screen.HandleReleased += HandleReleased;
                }
            }
            else if (!enabled && _grip != null)
            {
                RemoveGrip();
                SaveHeldPlacement();
            }
        }

        internal void ResetGrabPlacement()
        {
            if (_holdingGrip)
            {
                EndHeldPreview();
                RemoveGrip();
                SetHandleEnabled(_config.ShowPlacementHandle);
            }
            UpdatePlacement();
        }

        private Vector3 DefaultCenter(float scale) => _topCenter
            + _menuOrientation * Vector3.up * (4f * _nativeScale + ResultsPanelContent.Height * scale * 0.5f);

        private void UpdatePreviewOpacity()
        {
            if (_screen == null || _previewOpacity == null || _settingsScreen == null)
                return;

            var camera = Camera.main;
            var coversControls = camera != null && MenuScreenGeometry.Overlaps(
                (RectTransform)_screen.transform, _settingsScreen, _settingsCurve, camera.transform.position);
            _previewOpacity.alpha = coversControls ? 0.22f : 1f;
        }

        private void HandleGrabbed(object sender, FloatingScreenHandleEventArgs args)
        {
            if (_holdingGrip || _grip == null || _screen == null)
                return;

            _holdingGrip = true;
            _grip.SetHeld(true);
        }

        private IEnumerator WatchPreviewOverlap()
        {
            var camera = Camera.main;
            var lastEye = Vector3.positiveInfinity;
            while (_screen != null)
            {
                if (camera == null)
                    camera = Camera.main;
                if (camera != null && (_holdingGrip || camera.transform.position != lastEye))
                {
                    lastEye = camera.transform.position;
                    UpdatePreviewOpacity();
                }
                yield return null;
            }
        }

        private void HandleReleased(object sender, FloatingScreenHandleEventArgs args) => SaveHeldPlacement();

        private void EndHeldPreview()
        {
            _holdingGrip = false;
            _grip?.SetHeld(false);
        }

        private void SaveHeldPlacement()
        {
            if (!_holdingGrip)
                return;

            EndHeldPreview();
            if (_screen == null)
                return;

            var screen = _screen.transform;
            var offset = Quaternion.Inverse(_menuOrientation) * (screen.position - DefaultCenter(screen.localScale.y));
            var rotation = (Quaternion.Inverse(_defaultFacing) * screen.rotation).eulerAngles;
            if (IsFinite(offset) && IsFinite(rotation))
            {
                _config.PanelOffsetX = offset.x;
                _config.PanelOffsetY = offset.y;
                _config.PanelOffsetZ = offset.z;
                _config.PanelPitch = Mathf.DeltaAngle(0f, rotation.x);
                _config.PanelYaw = Mathf.DeltaAngle(0f, rotation.y);
                _config.PanelRoll = Mathf.DeltaAngle(0f, rotation.z);
                PlacementChanged?.Invoke();
            }

            UpdatePreviewOpacity();
        }

        private void RemoveGrip()
        {
            if (_grip == null)
                return;

            if (_screen != null)
            {
                _screen.HandleGrabbed -= HandleGrabbed;
                _screen.HandleReleased -= HandleReleased;
            }
            _grip.Dispose();
            _grip = null;
        }

        internal void Hide()
        {
            try
            {
                RemoveGrip();
                SaveHeldPlacement();
            }
            finally
            {
                if (_screen != null)
                {
                    _screen.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(_screen.gameObject);
                }
                _screen = null;
                _previewOpacity = null;
                _settingsScreen = null;
                _settingsCurve = null;
            }
        }

        private static bool IsFinite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static float FiniteOr(float value, float fallback = 0f) => IsFinite(value) ? value : fallback;
    }
}
