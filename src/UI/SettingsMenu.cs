using System;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.Settings;
using HeadMetrics.Configuration;
using HeadMetrics.Core;
using HMUI;
using UnityEngine;

namespace HeadMetrics.UI
{
    internal sealed class SettingsMenu : IDisposable
    {
        private static readonly Func<BSMLSettings> GetSettings = CreateSettingsGetter();
        // Refresh BSML's last-value cache after a programmatic slider change so returning to the
        // previous value still emits a change.
        private static readonly Action<RangeValuesTextSlider, TextSlider, float> NotifySliderChanged =
            (Action<RangeValuesTextSlider, TextSlider, float>)typeof(RangeValuesTextSlider)
                .GetMethod("HandleNormalizedValueDidChange", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .CreateDelegate(typeof(Action<RangeValuesTextSlider, TextSlider, float>));
        private static readonly Func<Task>? WaitForMainMenu =
            (Func<Task>?)typeof(BSMLSettings).Assembly.GetType("BeatSaberMarkupLanguage.Util.MainMenuAwaiter")
                ?.GetMethod("WaitForMainMenuAsync", BindingFlags.Public | BindingFlags.Static)
                ?.CreateDelegate(typeof(Func<Task>));
        private readonly PluginConfig _config;
        private readonly ResultsPanel _preview;
        private BSMLSettings? _registeredWith;
        private ViewController? _view;
        private ViewController? _placementView;
        private ViewController? _activeView;
        private bool _syncingPlacementSliders;
        private SessionResult? _sample;

        [UIObject("settings-content")]
        private GameObject? _content = null;

        [UIObject("placement-content")]
        private GameObject? _placementContent = null;

        [UIComponent("position-x")]
        private SliderSetting? _positionX = null;

        [UIComponent("position-y")]
        private SliderSetting? _positionY = null;

        [UIComponent("position-z")]
        private SliderSetting? _positionZ = null;

        internal SettingsMenu(PluginConfig config)
        {
            _config = config;
            _preview = new ResultsPanel(config);
            _preview.PlacementChanged += SynchronizePlacementSliders;
        }

        internal bool Refresh()
        {
            if (WaitForMainMenu != null && !WaitForMainMenu().IsCompleted)
                return false;

            BSMLSettings settings;
            try
            {
                settings = GetSettings();
            }
            catch (InvalidOperationException)
            {
                // Newer BSML versions expose settings after menu installation.
                return false;
            }

            if (!ReferenceEquals(settings, _registeredWith))
            {
                DetachPreview();
                settings.AddSettingsMenu("HeadMetrics", "HeadMetrics.UI.Settings.bsml", this);
                _registeredWith = settings;
            }

            return true;
        }

        public void Dispose()
        {
            _preview.PlacementChanged -= SynchronizePlacementSliders;
            DetachPreview();
            _registeredWith?.RemoveSettingsMenu(this);
            _registeredWith = null;
        }

        [UIAction("#post-parse")]
        private void AttachPreview()
        {
            DetachPreview();
            _view = _content?.transform.parent.GetComponent<ViewController>();
            _placementView = _placementContent?.transform.parent.GetComponent<ViewController>();
            if (_view != null)
            {
                _view.didActivateEvent += OnViewActivated;
                _view.didDeactivateEvent += OnViewDeactivated;
            }
            if (_placementView != null)
            {
                _placementView.didActivateEvent += OnPlacementActivated;
                _placementView.didDeactivateEvent += OnPlacementDeactivated;
            }
        }

        private void DetachPreview()
        {
            if (_view != null)
            {
                _view.didActivateEvent -= OnViewActivated;
                _view.didDeactivateEvent -= OnViewDeactivated;
            }

            if (_placementView != null)
            {
                _placementView.didActivateEvent -= OnPlacementActivated;
                _placementView.didDeactivateEvent -= OnPlacementDeactivated;
            }

            _view = null;
            _placementView = null;
            _activeView = null;
            _preview.Hide();
        }

        private void OnViewActivated(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
            => ShowPreview(_view);

        private void OnPlacementActivated(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
            => ShowPreview(_placementView);

        private void ShowPreview(ViewController? view)
        {
            if (view == null || _activeView == view)
                return;

            _activeView = view;
            try
            {
                _preview.ShowPreview(view.transform, _sample ??= PreviewResult.Create());
                SynchronizePlacementSliders();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void OnViewDeactivated(bool removedFromHierarchy, bool screenSystemDisabling) => HidePreview(_view);

        private void OnPlacementDeactivated(bool removedFromHierarchy, bool screenSystemDisabling) => HidePreview(_placementView);

        private void HidePreview(ViewController? view)
        {
            if (_activeView != view)
                return;
            _activeView = null;
            _preview.Hide();
        }

        [UIAction("reset-placement")]
        private void ResetPlacement()
        {
            _config.PanelOffsetX = 0f;
            _config.PanelOffsetY = 0f;
            _config.PanelOffsetZ = 0f;
            _config.PanelPitch = 0f;
            _config.PanelYaw = 0f;
            _config.PanelRoll = 0f;
            _config.PanelScale = 1f;
            _preview.ResetGrabPlacement();
            SynchronizePlacementSliders();
            _preview.UpdatePlacement();
        }

        private void SynchronizePlacementSliders()
        {
            if (_placementView == null || _activeView != _placementView)
                return;

            _syncingPlacementSliders = true;
            try
            {
                ExpandPositionRange(_positionX, PanelX, -4f, 4f);
                ExpandPositionRange(_positionY, PanelY, -2.8f, 1f);
                ExpandPositionRange(_positionZ, PanelZ, -0.7f, 0.7f);
                foreach (var slider in _placementView.GetComponentsInChildren<SliderSetting>())
                {
                    slider.ReceiveValue();
                    var control = slider.GetComponentInChildren<RangeValuesTextSlider>();
                    NotifySliderChanged(control, control, control.normalizedValue);
                }
            }
            finally
            {
                _syncingPlacementSliders = false;
            }
        }

        private static void ExpandPositionRange(SliderSetting? slider, float position, float min, float max)
        {
            if (slider == null)
                return;

            var control = slider.GetComponentInChildren<RangeValuesTextSlider>();
            // Leave five more increments past a newly placed position for fine adjustments.
            control.minValue = position < min ? Mathf.Floor(position * 10f) * 0.1f - 0.5f : min;
            control.maxValue = position > max ? Mathf.Ceil(position * 10f) * 0.1f + 0.5f : max;
            control.numberOfSteps = Mathf.RoundToInt(Mathf.Min((control.maxValue - control.minValue) * 10f, 10000f)) + 1;
        }

        private static Func<BSMLSettings> CreateSettingsGetter()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            var type = typeof(BSMLSettings);
            var property = type.GetProperty("Instance", flags) ?? type.GetProperty("instance", flags);
            var getter = property?.GetMethod ?? throw new MissingMemberException(type.FullName, "Instance");
            return (Func<BSMLSettings>)getter.CreateDelegate(typeof(Func<BSMLSettings>));
        }

        [UIValue("enabled")]
        private bool Enabled
        {
            get => _config.Enabled;
            set => _config.Enabled = value;
        }

        [UIValue("show-panel")]
        private bool ShowPanel
        {
            get => _config.ShowPanel;
            set => _config.ShowPanel = value;
        }

        [UIValue("save-results")]
        private bool SaveResults
        {
            get => _config.SaveResults;
            set => _config.SaveResults = value;
        }

        [UIValue("show-handle")]
        private bool ShowHandle
        {
            get => _config.ShowPlacementHandle;
            set
            {
                _config.ShowPlacementHandle = value;
                _preview.SetHandleEnabled(value);
            }
        }

        [UIValue("panel-x")]
        private float PanelX
        {
            get => FiniteOrZero(_config.PanelOffsetX);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelOffsetX = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-y")]
        private float PanelY
        {
            get => FiniteOrZero(_config.PanelOffsetY);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelOffsetY = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-z")]
        private float PanelZ
        {
            get => FiniteOrZero(_config.PanelOffsetZ);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelOffsetZ = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-pitch")]
        private float PanelPitch
        {
            get => FiniteOrZero(_config.PanelPitch);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelPitch = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-yaw")]
        private float PanelYaw
        {
            get => FiniteOrZero(_config.PanelYaw);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelYaw = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-roll")]
        private float PanelRoll
        {
            get => FiniteOrZero(_config.PanelRoll);
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelRoll = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-scale")]
        private float PanelScale
        {
            get => _config.PanelScale;
            set
            {
                if (_syncingPlacementSliders) return;
                _config.PanelScale = value;
                _preview.UpdatePlacement();
            }
        }

        [UIAction("as-meters")]
        private static string AsMeters(float value) => value.ToString("0.0 'm'", CultureInfo.InvariantCulture);

        [UIAction("as-degrees")]
        private static string AsDegrees(float value) => value.ToString("0'°'", CultureInfo.InvariantCulture);

        [UIAction("as-percent")]
        private static string AsPercent(float value) => value.ToString("0%", CultureInfo.InvariantCulture);

        private static float FiniteOrZero(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }
}
