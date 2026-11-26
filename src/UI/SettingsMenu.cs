using System;
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Settings;
using HeadMetrics.Configuration;

namespace HeadMetrics.UI
{
    internal sealed class SettingsMenu : IDisposable
    {
        private static readonly Func<BSMLSettings> GetSettings = CreateSettingsGetter();
        private static readonly Func<Task>? WaitForMainMenu =
            (Func<Task>?)typeof(BSMLSettings).Assembly.GetType("BeatSaberMarkupLanguage.Util.MainMenuAwaiter")
                ?.GetMethod("WaitForMainMenuAsync", BindingFlags.Public | BindingFlags.Static)
                ?.CreateDelegate(typeof(Func<Task>));
        private readonly PluginConfig _config;
        private BSMLSettings? _registeredWith;

        internal SettingsMenu(PluginConfig config)
        {
            _config = config;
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
                settings.AddSettingsMenu("HeadMetrics", "HeadMetrics.UI.Settings.bsml", this);
                _registeredWith = settings;
            }

            return true;
        }

        public void Dispose()
        {
            _registeredWith?.RemoveSettingsMenu(this);
            _registeredWith = null;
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
            set => _config.PanelOffsetX = value;
        }

        [UIValue("panel-y")]
        private float PanelY
        {
            get => _config.PanelOffsetY;
            set => _config.PanelOffsetY = value;
        }

        [UIValue("panel-z")]
        private float PanelZ
        {
            get => _config.PanelOffsetZ;
            set => _config.PanelOffsetZ = value;
        }

        [UIValue("panel-scale")]
        private float PanelScale
        {
            get => _config.PanelScale;
            set => _config.PanelScale = value;
        }

        [UIAction("as-meters")]
        private static string AsMeters(float value) => value.ToString("0.0 'm'", CultureInfo.InvariantCulture);

        [UIAction("as-percent")]
        private static string AsPercent(float value) => value.ToString("0%", CultureInfo.InvariantCulture);
    }
}
