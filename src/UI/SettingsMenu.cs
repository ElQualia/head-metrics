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
        // Setting a slider value programmatically is silent. Use HMUI's change notification
        // after a reset so BSML can accept the same value the user selected before resetting.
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
        private SessionResult? _sample;

        [UIObject("settings-content")]
        private GameObject? _content = null;

        internal SettingsMenu(PluginConfig config)
        {
            _config = config;
            _preview = new ResultsPanel(config);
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
            DetachPreview();
            _registeredWith?.RemoveSettingsMenu(this);
            _registeredWith = null;
        }

        [UIAction("#post-parse")]
        private void AttachPreview()
        {
            DetachPreview();
            _view = _content?.transform.parent.GetComponent<ViewController>();
            if (_view == null)
                return;

            _view.didActivateEvent += OnViewActivated;
            _view.didDeactivateEvent += OnViewDeactivated;
        }

        private void DetachPreview()
        {
            if (_view != null)
            {
                _view.didActivateEvent -= OnViewActivated;
                _view.didDeactivateEvent -= OnViewDeactivated;
            }

            _view = null;
            _preview.Hide();
        }

        private void OnViewActivated(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            if (_view == null)
                return;

            try
            {
                _preview.ShowPreview(_view.transform, _sample ??= PreviewResult.Create());
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        private void OnViewDeactivated(bool removedFromHierarchy, bool screenSystemDisabling) => _preview.Hide();

        [UIAction("reset-placement")]
        private void ResetPlacement()
        {
            if (_view == null)
                return;

            _config.PanelOffsetX = 0f;
            _config.PanelOffsetY = 0f;
            _config.PanelOffsetZ = 0f;
            _config.PanelScale = 1f;
            foreach (var slider in _view.GetComponentsInChildren<SliderSetting>())
            {
                slider.ReceiveValue();
                var control = slider.GetComponentInChildren<RangeValuesTextSlider>();
                NotifySliderChanged(control, control, control.normalizedValue);
            }
            _preview.UpdatePlacement();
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

        [UIValue("panel-x")]
        private float PanelX
        {
            get => _config.PanelOffsetX;
            set
            {
                _config.PanelOffsetX = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-y")]
        private float PanelY
        {
            get => _config.PanelOffsetY;
            set
            {
                _config.PanelOffsetY = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-z")]
        private float PanelZ
        {
            get => _config.PanelOffsetZ;
            set
            {
                _config.PanelOffsetZ = value;
                _preview.UpdatePlacement();
            }
        }

        [UIValue("panel-scale")]
        private float PanelScale
        {
            get => _config.PanelScale;
            set
            {
                _config.PanelScale = value;
                _preview.UpdatePlacement();
            }
        }

        [UIAction("as-meters")]
        private static string AsMeters(float value) => value.ToString("0.0 'm'", CultureInfo.InvariantCulture);

        [UIAction("as-percent")]
        private static string AsPercent(float value) => value.ToString("0%", CultureInfo.InvariantCulture);
    }
}
