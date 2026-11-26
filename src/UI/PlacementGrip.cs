using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BeatSaberMarkupLanguage.FloatingScreen;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HeadMetrics.UI
{
    internal sealed class PlacementGrip : IDisposable
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo? HandleField = typeof(FloatingScreen).GetField("handle", Members);
        private static readonly FieldInfo? LegacyMover = typeof(FloatingScreen).GetField("screenMover", Members);
        private static readonly MethodInfo? LegacyCreateHandle = LegacyMover == null ? null
            : typeof(FloatingScreen).GetMethod("CreateHandle", Members);
        private static readonly PropertyInfo? LegacyController = LegacyCreateHandle?.GetParameters()[0]
            .ParameterType.GetProperty("vrController", Members);
        private static readonly PropertyInfo? LegacyTrigger = LegacyController?.PropertyType.GetProperty("triggerValue", Members);
        private static readonly Func<int, bool>? LegacyMouseDown = LegacyMover == null ? null
            : (Func<int, bool>?)Type.GetType("UnityEngine.Input, UnityEngine.InputLegacyModule")
                ?.GetMethod("GetMouseButton", new[] { typeof(int) })?.CreateDelegate(typeof(Func<int, bool>));

        private readonly FloatingScreen _screen;
        private readonly GameObject _handle;
        private readonly BaseRaycaster _raycaster;
        private readonly Image _mark;
        private readonly Material _nativeMaterial;

        private PlacementGrip(FloatingScreen screen, GameObject handle)
        {
            _screen = screen;
            _handle = handle;
            _raycaster = screen.GetComponent<BaseRaycaster>();
            _handle.transform.localScale = new Vector3(4f, 20f, 3f);
            var renderer = handle.GetComponent<MeshRenderer>();
            _nativeMaterial = renderer.material;
            renderer.enabled = false;

            var marker = new GameObject("HeadMetricsPlacementGrip", typeof(RectTransform));
            marker.layer = screen.gameObject.layer;
            _mark = marker.AddComponent<Image>();
            _mark.raycastTarget = false;
            _mark.color = ResultsPanelContent.Accent;
            var rect = _mark.rectTransform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-0.8f, 0f);
            rect.sizeDelta = new Vector2(1.2f, 16f);
            _raycaster.enabled = true;
        }

        internal static PlacementGrip? TryCreate(FloatingScreen screen)
        {
            if (HandleField == null)
                return null;

            screen.HandleSide = FloatingScreen.Side.Right;
            if (LegacyCreateHandle != null)
            {
                // BSML 1.6 otherwise picks a pointer from loaded prefabs as well as the menu scene.
                var pointerType = LegacyCreateHandle.GetParameters()[0].ParameterType;
                var pointer = Object.FindObjectsOfType(pointerType).OfType<Behaviour>()
                    .FirstOrDefault(candidate => candidate.isActiveAndEnabled);
                if (pointer == null)
                    return null;

                LegacyCreateHandle.Invoke(screen, new object[] { pointer });
                if (LegacyMover?.GetValue(screen) is Behaviour mover && mover != null)
                {
                    // BSML 1.6 polls held input. Require a fresh press when a handle replaces a held one.
                    var controller = GetLegacyController(pointer);
                    if (IsLegacyInputHeld(pointer, controller))
                    {
                        mover.enabled = false;
                        screen.StartCoroutine(ArmLegacyMover(screen, mover, pointer, controller));
                    }
                }
            }

            screen.ShowHandle = true;
            return HandleField.GetValue(screen) is GameObject handle ? new PlacementGrip(screen, handle) : null;
        }

        private static IEnumerator ArmLegacyMover(FloatingScreen screen, Behaviour mover, Behaviour pointer,
            Component? originalController)
        {
            while (screen != null && mover != null && ReferenceEquals(LegacyMover?.GetValue(screen), mover))
            {
                if (!IsLegacyInputHeld(pointer, originalController))
                {
                    mover.enabled = true;
                    yield break;
                }
                yield return null;
            }
        }

        private static bool IsLegacyInputHeld(Behaviour pointer, Component? originalController)
            => IsTriggerHeld(originalController) || IsTriggerHeld(GetLegacyController(pointer))
                || LegacyMouseDown?.Invoke(0) == true;

        private static Component? GetLegacyController(Behaviour pointer)
            => pointer != null ? LegacyController?.GetValue(pointer) as Component : null;

        private static bool IsTriggerHeld(Component? controller)
            => controller != null && LegacyTrigger?.GetValue(controller) is float trigger && trigger > 0.9f;

        internal void SetHeld(bool held) => _mark.color = held ? ResultsPanelContent.Primary : ResultsPanelContent.Accent;

        public void Dispose()
        {
            // The old mover lives on the game pointer. The newer mover lives on the handle.
            // Destroying either ends its grab even when the pointer is still held down.
            if (LegacyMover?.GetValue(_screen) is Behaviour mover && mover != null)
            {
                mover.enabled = false;
                LegacyMover.SetValue(_screen, null);
                Object.Destroy(mover);
            }

            if (_screen != null)
            {
                _raycaster.enabled = false;
                _screen.ShowHandle = false;
                HandleField!.SetValue(_screen, null);
            }

            if (_mark != null)
            {
                _mark.gameObject.SetActive(false);
                Object.Destroy(_mark.gameObject);
            }
            Object.Destroy(_handle);
            Object.Destroy(_nativeMaterial);
        }
    }
}
