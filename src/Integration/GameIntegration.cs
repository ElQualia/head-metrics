using System;
using System.Diagnostics;
using HeadMetrics.Core;
using HeadMetrics.Tracking;
using HarmonyLib;
using HMUI;
using UnityEngine;

namespace HeadMetrics.Integration;

internal sealed class GameIntegration : IDisposable
{
    private const string HarmonyId = "HeadMetrics.GameIntegration";
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static GameIntegration? _active;

    private readonly Harmony _harmony = new(HarmonyId);
    private readonly Func<bool> _isEnabled;
    private readonly string _gameVersion;
    private readonly string _modVersion;
    private readonly Action<Transform, SessionResult> _show;
    private readonly Action _hide;
    private readonly Action<SessionResult> _onCompleted;
    private readonly Action<string> _warn;

    private LevelScenesTransitionSetupDataSO? _transition;
    private MonoBehaviour? _gameplay;
    private PauseController? _pauseController;
    private MeasurementSession? _session;
    private HeadTracker? _tracker;
    private GameplaySampling? _sampling;
    private bool _paused;
    private bool _ended;
    private LevelCompletionResults? _gameResult;
    private SessionResult? _result;
    private ViewController? _resultsView;

    public GameIntegration(
        Func<bool> isEnabled,
        string gameVersion,
        string modVersion,
        Action<Transform, SessionResult> show,
        Action hide,
        Action<SessionResult> onCompleted,
        Action<string> warn)
    {
        _isEnabled = isEnabled;
        _gameVersion = gameVersion;
        _modVersion = modVersion;
        _show = show;
        _hide = hide;
        _onCompleted = onCompleted;
        _warn = warn;
    }

    public void Install()
    {
        if (_active is not null)
            throw new InvalidOperationException("HeadMetrics gameplay hooks are already installed.");

        try
        {
            Patch(typeof(ScenesTransitionSetupDataSO), "InstallBindings", postfix: nameof(SceneBindingsInstalled));
            foreach (var gameplayType in new[] { typeof(StandardLevelGameplayManager), typeof(MissionLevelGameplayManager) })
            {
                Patch(gameplayType, "Start", prefix: nameof(GameplayStarting));
                Patch(gameplayType, "OnDestroy", prefix: nameof(GameplayDestroying));
            }

            Patch(typeof(StandardLevelScenesTransitionSetupDataSO), nameof(StandardLevelScenesTransitionSetupDataSO.Finish),
                prefix: nameof(LevelFinishing));
            Patch(typeof(MissionLevelScenesTransitionSetupDataSO), nameof(MissionLevelScenesTransitionSetupDataSO.Finish),
                prefix: nameof(MissionFinishing));
            Patch(typeof(ResultsViewController), "DidActivate", postfix: nameof(ResultsActivated));
            Patch(typeof(ResultsViewController), "DidDeactivate", postfix: nameof(ResultsDeactivated));
            Patch(typeof(MissionResultsViewController), "DidActivate", postfix: nameof(MissionResultsActivated));
            Patch(typeof(MissionResultsViewController), "DidDeactivate", postfix: nameof(ResultsDeactivated));
            _active = this;
        }
        catch
        {
            _harmony.UnpatchSelf();
            throw;
        }
    }

    public void Dispose()
    {
        if (!ReferenceEquals(_active, this))
            return;

        _active = null;
        _harmony.UnpatchSelf();
        ResetForTransition(null);
    }

    private void Patch(Type target, string name, string? prefix = null, string? postfix = null)
    {
        var method = AccessTools.DeclaredMethod(target, name) ?? throw new MissingMethodException(target.FullName, name);
        _harmony.Patch(method,
            prefix: prefix is null ? null : new HarmonyMethod(typeof(GameIntegration), prefix),
            postfix: postfix is null ? null : new HarmonyMethod(typeof(GameIntegration), postfix));
    }

    private static void SceneBindingsInstalled(ScenesTransitionSetupDataSO __instance)
    {
        var integration = _active;
        if (integration is not null && __instance is StandardLevelScenesTransitionSetupDataSO or MissionLevelScenesTransitionSetupDataSO)
            integration.Guard(() => integration.ResetForTransition((LevelScenesTransitionSetupDataSO)__instance));
    }

    private static void GameplayStarting(MonoBehaviour __instance, PauseController ____pauseController)
    {
        var integration = _active;
        if (integration is not null)
            integration.Guard(() => integration.AttachGameplay(__instance, ____pauseController));
    }

    private static void GameplayDestroying(MonoBehaviour __instance)
    {
        var integration = _active;
        if (integration is not null && ReferenceEquals(__instance, integration._gameplay))
        {
            integration._transition = null;
            integration.Guard(integration.DetachGameplay);
        }
    }

    private static void LevelFinishing(StandardLevelScenesTransitionSetupDataSO __instance, LevelCompletionResults __0)
    {
        var integration = _active;
        if (integration is not null && ReferenceEquals(__instance, integration._transition))
            integration.Guard(() => integration.Complete(__0));
    }

    private static void MissionFinishing(MissionLevelScenesTransitionSetupDataSO __instance, MissionCompletionResults __0)
    {
        var integration = _active;
        if (integration is not null && ReferenceEquals(__instance, integration._transition))
            integration.Guard(() => integration.Complete(__0.levelCompletionResults, __0.IsMissionComplete));
    }

    private static void ResultsActivated(ResultsViewController __instance, LevelCompletionResults ____levelCompletionResults)
    {
        var integration = _active;
        if (integration is not null)
            integration.Guard(() => integration.ShowResults(__instance, ____levelCompletionResults));
    }

    private static void MissionResultsActivated(MissionResultsViewController __instance, MissionCompletionResults ____missionCompletionResults)
    {
        var integration = _active;
        if (integration is not null)
            integration.Guard(() => integration.ShowResults(__instance, ____missionCompletionResults.levelCompletionResults));
    }

    private static void ResultsDeactivated(ViewController __instance, bool __0)
    {
        var integration = _active;
        if (integration is not null && ReferenceEquals(__instance, integration._resultsView))
            integration.Guard(() => integration.HideResults(__0));
    }

    private void ResetForTransition(LevelScenesTransitionSetupDataSO? transition)
    {
        DetachGameplay();
        _transition = transition;
        HideResults(clear: true);
    }

    private void AttachGameplay(MonoBehaviour gameplay, PauseController pauseController)
    {
        if (_transition == null || (_transition is MissionLevelScenesTransitionSetupDataSO) != (gameplay is MissionLevelGameplayManager))
            return;

        if (!_isEnabled() || ReplayDetection.IsReplay((_transition as StandardLevelScenesTransitionSetupDataSO)?.gameMode))
        {
            _transition = null;
            return;
        }

        DetachGameplay();
        _gameplay = gameplay;
        _pauseController = pauseController;
        ((ILevelStartController)gameplay).levelDidStartEvent += OnLevelStarted;
        ((ILevelEndActions)gameplay).levelFinishedEvent += StopSampling;
        ((ILevelEndActions)gameplay).levelFailedEvent += StopSampling;
        pauseController.didPauseEvent += OnPaused;
        pauseController.didResumeEvent += OnResumed;
    }

    private void OnLevelStarted() => Guard(StartSampling);

    private void StartSampling()
    {
        if (_session is not null || _ended || _gameplay == null || _transition == null)
            return;

        if (!HeadTracker.TryCreate(_gameplay.gameObject.scene, out var tracker))
        {
            _warn("Could not find the gameplay headset transform. Measurement skipped.");
            return;
        }

        var setupGetter = AccessTools.PropertyGetter(typeof(LevelScenesTransitionSetupDataSO), "gameplayCoreSceneSetupData");
        if (setupGetter?.Invoke(_transition, null) is not GameplayCoreSceneSetupData setup)
            throw new InvalidOperationException("Could not read the active level setup.");

        var mode = (_transition as StandardLevelScenesTransitionSetupDataSO)?.gameMode ?? "Campaign";
        if (setup.practiceSettings is not null)
            mode += " Practice";
#if BS_LEGACY_LEVEL
        var difficulty = setup.difficultyBeatmap;
        var level = setup.previewBeatmapLevel ?? difficulty?.level;
        var metadata = new SessionMetadata(level?.levelID, level?.songName, difficulty?.difficulty.ToString(),
            mode, _gameVersion, _modVersion);
#else
        var key = setup.beatmapKey;
        var metadata = new SessionMetadata(key.levelId, setup.beatmapLevel?.songName, key.difficulty.ToString(),
            mode, _gameVersion, _modVersion);
#endif
        _session = new MeasurementSession(Clock.Elapsed.TotalSeconds, metadata);
        _tracker = tracker;
        if (_paused)
            _session.Pause();

        _sampling = _gameplay.gameObject.AddComponent<GameplaySampling>();
        _sampling.Tick = Observe;
    }

    private void Observe()
    {
        if (_paused || _ended || _session is null || _tracker is null)
            return;

        try
        {
            _session.Observe(Clock.Elapsed.TotalSeconds, _tracker.Read());
        }
        catch (Exception error)
        {
            DetachGameplay();
            _warn($"Headset sampling stopped: {error}");
        }
    }

    private void OnPaused()
    {
        _paused = true;
        _session?.Pause();
    }

    private void OnResumed()
    {
        _paused = false;
        if (!_ended)
            _session?.Resume();
    }

    private void StopSampling()
    {
        _ended = true;
        _session?.Pause();
        if (_sampling != null)
            _sampling.enabled = false;
    }

    private void Complete(LevelCompletionResults gameResult, bool clearedObjectives = true)
    {
        var session = _session;
        if (session is null)
            return;

        _session = null;
        StopSampling();

        if (gameResult.levelEndStateType == LevelCompletionResults.LevelEndStateType.Incomplete
            || gameResult.levelEndAction == LevelCompletionResults.LevelEndAction.Quit)
        {
            session.Discard();
            return;
        }

        var outcome = gameResult.levelEndStateType == LevelCompletionResults.LevelEndStateType.Cleared && clearedObjectives
            ? PlayOutcome.Cleared
            : PlayOutcome.Failed;
        var result = session.Complete(outcome);
        if (result is null)
            return;

        if (gameResult.levelEndAction != LevelCompletionResults.LevelEndAction.Restart)
        {
            _gameResult = gameResult;
            _result = result;
        }

        _onCompleted(result);
    }

    private void DetachGameplay()
    {
        // Scene unload can destroy another component before its gameplay manager.
        if (_gameplay is not null)
        {
            ((ILevelStartController)_gameplay).levelDidStartEvent -= OnLevelStarted;
            ((ILevelEndActions)_gameplay).levelFinishedEvent -= StopSampling;
            ((ILevelEndActions)_gameplay).levelFailedEvent -= StopSampling;
        }

        if (_pauseController is not null)
        {
            _pauseController.didPauseEvent -= OnPaused;
            _pauseController.didResumeEvent -= OnResumed;
        }

        if (_sampling != null)
        {
            _sampling.Tick = null;
            UnityEngine.Object.Destroy(_sampling);
        }

        _session?.Discard();
        _session = null;
        _tracker = null;
        _sampling = null;
        _gameplay = null;
        _pauseController = null;
        _paused = false;
        _ended = false;
    }

    private void ShowResults(ViewController view, LevelCompletionResults gameResult)
    {
        if (_result is not null && ReferenceEquals(_gameResult, gameResult) && _isEnabled())
        {
            _resultsView = view;
            _show(view.transform, _result);
        }
        else
        {
            HideResults(clear: true);
        }
    }

    private void HideResults(bool clear)
    {
        _resultsView = null;
        if (clear)
        {
            _gameResult = null;
            _result = null;
        }

        _hide();
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            _warn($"HeadMetrics game hook failed: {error}");
        }
    }
}
