using System;
using System.Collections;
using System.IO;
using HeadMetrics.Configuration;
using HeadMetrics.Integration;
using HeadMetrics.Persistence;
using HeadMetrics.UI;
using IPA;
using IPA.Config;
using IPA.Config.Stores;
using IPA.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;
using Logger = IPA.Logging.Logger;

namespace HeadMetrics
{
    [Plugin(RuntimeOptions.SingleStartInit)]
    public sealed class Plugin
    {
        private readonly PluginConfig config;
        private readonly Logger log;
        private GameIntegration? game;
        private ResultsPanel? panel;
        private ResultStore? store;
        private MenuRegistration? menus;

        [Init]
        public Plugin(Config config, Logger logger)
        {
            this.config = config.Generated<PluginConfig>();
            log = logger;
        }

        [OnStart]
        public void Start()
        {
            try
            {
                panel = new ResultsPanel(config);
                store = new ResultStore(Path.Combine(UnityGame.UserDataPath, "HeadMetrics"), message => log.Warn(message));
                string version = typeof(Plugin).Assembly.GetName().Version.ToString(3);
                game = new GameIntegration(() => config.Enabled, Application.version, version,
                    (anchor, result) => { if (config.Enabled && config.ShowPanel) panel.Show(anchor, result); },
                    panel.Hide, result => { if (config.SaveResults) store.Enqueue(result); }, message => log.Warn(message));
                game.Install();
                var host = new GameObject("HeadMetrics.Settings");
                UnityEngine.Object.DontDestroyOnLoad(host);
                menus = host.AddComponent<MenuRegistration>();
                menus.Initialize(new SettingsMenu(config), log);
            }
            catch (Exception ex)
            {
                log.Error($"Could not initialize HeadMetrics: {ex}");
                Stop();
            }
        }

        [OnExit]
        public void Stop()
        {
            game?.Dispose();
            game = null;
            if (menus != null) UnityEngine.Object.Destroy(menus.gameObject);
            panel?.Hide();
            store?.Flush();
        }
    }

    internal sealed class MenuRegistration : MonoBehaviour
    {
        private SettingsMenu? settings;
        private Logger? log;
        private Coroutine? registration;

        internal void Initialize(SettingsMenu menu, Logger logger)
        {
            settings = menu;
            log = logger;
            SceneManager.sceneLoaded += SceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                SceneLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu") return;
            if (registration != null) StopCoroutine(registration);
            registration = StartCoroutine(Register(scene));
        }

        private IEnumerator Register(Scene scene)
        {
            var retry = new WaitForSecondsRealtime(0.25f);
            while (scene.isLoaded)
            {
                bool done;
                try { done = settings!.Refresh(); }
                catch (Exception ex)
                {
                    log!.Warn($"Could not register HeadMetrics settings: {ex}");
                    yield break;
                }
                if (done) yield break;
                yield return retry;
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            settings?.Dispose();
        }
    }
}
