using System.Collections.Generic;
using HarmonyLib;
using HeadMetrics.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace HeadMetrics.Tracking;

internal sealed class HeadTracker
{
    private static readonly AccessTools.FieldRef<PlayerTransforms, Transform> ReadHead =
        AccessTools.FieldRefAccess<PlayerTransforms, Transform>("_headTransform");
    private static readonly AccessTools.FieldRef<PlayerTransforms, Transform> ReadOrigin =
        AccessTools.FieldRefAccess<PlayerTransforms, Transform>("_originTransform");

    private readonly Transform _head;
    private readonly Transform _trackingSpace;
    private readonly Transform _playArea;
    private readonly Behaviour? _poseDriver;
    private readonly bool _canUseLocalXrPose;
    private readonly bool _tracksCentreEye;
    private readonly List<XRNodeState> _nodeStates = new();
    private InputDevice _headDevice;
    private XRInputSubsystem? _headSubsystem;

    private HeadTracker(Transform head, Transform trackingSpace, Transform playArea)
    {
        _head = head;
        _trackingSpace = trackingSpace;
        _playArea = playArea;

        foreach (var behaviour in head.GetComponents<Behaviour>())
        {
            if (behaviour == null)
                continue;

            var driverType = behaviour.GetType();
            if (driverType.FullName == "UnityEngine.SpatialTracking.TrackedPoseDriver")
            {
                _poseDriver = behaviour;
                _tracksCentreEye = AccessTools.PropertyGetter(driverType, "poseSource")
                    ?.Invoke(behaviour, null)?.ToString() == "Center"
                    && AccessTools.PropertyGetter(driverType, "trackingType")
                        ?.Invoke(behaviour, null)?.ToString() == "RotationAndPosition"
                    && AccessTools.PropertyGetter(driverType, "poseProviderComponent")
                        ?.Invoke(behaviour, null) is null;

                // The default head driver writes an absolute XR pose into the camera's local space.
                _canUseLocalXrPose = _tracksCentreEye && AccessTools.PropertyGetter(driverType, "UseRelativeTransform")
                    ?.Invoke(behaviour, null) is false;
                break;
            }

            if (driverType.FullName == "UnityEngine.InputSystem.XR.TrackedPoseDriver")
            {
                _poseDriver = behaviour;
                break;
            }
        }

#if BS_UNITY_2019
        // In the legacy PC player, Unity's stereo camera receives the centre-eye pose directly.
        if (_poseDriver is null && head.GetComponent<Camera>() != null)
        {
            _tracksCentreEye = true;
            _canUseLocalXrPose = true;
        }
#endif
    }

    public static bool TryCreate(Scene scene, out HeadTracker tracker)
    {
        foreach (var player in Object.FindObjectsOfType<PlayerTransforms>())
        {
            if (player.gameObject.scene != scene)
                continue;

            var head = ReadHead(player);
            var origin = ReadOrigin(player);
            if (head != null && origin != null && head.parent != null && origin.parent != null && head.IsChildOf(origin))
            {
                tracker = new HeadTracker(head, head.parent, origin.parent);
                return true;
            }
        }

        tracker = null!;
        return false;
    }

    public HeadPose? Read()
    {
        if (_head == null || _trackingSpace == null || _playArea == null
            || (_poseDriver is not null && (_poseDriver == null || !_poseDriver.isActiveAndEnabled)))
            return null;

        if (!_headDevice.isValid)
        {
            _headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            _headSubsystem = _headDevice.isValid ? _headDevice.subsystem : null;
        }

        Vector3 worldPosition;
        Quaternion worldRotation;
        XRInputSubsystem? subsystem;
        if (_canUseLocalXrPose
            && _headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out var position)
            && _headDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation)
            && (DeviceTrackingStatus(_headDevice) ?? HasTrackedNode(XRNode.Head)) == true)
        {
            worldPosition = _trackingSpace.TransformPoint(position);
            worldRotation = _trackingSpace.rotation * rotation;
            subsystem = _headSubsystem;
        }
        else
        {
            if (!_tracksCentreEye)
                return null;

            var centreDevice = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            var centreTracked = HasTrackedNode(XRNode.CenterEye);
            if (centreTracked is true)
            {
                worldPosition = _head.position;
                worldRotation = _head.rotation;
            }
            else if (centreTracked is null && _canUseLocalXrPose
                && DeviceTrackingStatus(centreDevice) == true
                && centreDevice.TryGetFeatureValue(CommonUsages.centerEyePosition, out var centrePosition)
                && centreDevice.TryGetFeatureValue(CommonUsages.centerEyeRotation, out var centreRotation))
            {
                // Some providers report live features without supplying a node state for the camera driver.
                worldPosition = _trackingSpace.TransformPoint(centrePosition);
                worldRotation = _trackingSpace.rotation * centreRotation;
            }
            else
            {
                return null;
            }

            subsystem = centreDevice.isValid ? centreDevice.subsystem : null;
        }

        // The rig's Origin carries Room Adjust. The parent is Beat Saber's play-area frame.
        var playPosition = _playArea.InverseTransformPoint(worldPosition);
        var forward = Vector3.ProjectOnPlane(_playArea.forward, Vector3.up).normalized;
        var playRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up)) * worldRotation;
        return new HeadPose(playPosition.x, HasFloorOrigin(subsystem) ? playPosition.y : (float?)null, playPosition.z,
            playRotation.x, playRotation.y, playRotation.z, playRotation.w);
    }

    private static bool? DeviceTrackingStatus(InputDevice device)
    {
        const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
        var hasTrackedFlag = device.TryGetFeatureValue(CommonUsages.isTracked, out var tracked);
        if (hasTrackedFlag && !tracked)
            return false;

        if (device.TryGetFeatureValue(CommonUsages.trackingState, out var tracking))
            return (tracking & required) == required;

        return hasTrackedFlag ? tracked : (bool?)null;
    }

    private bool? HasTrackedNode(XRNode nodeType)
    {
        InputTracking.GetNodeStates(_nodeStates);
        foreach (var node in _nodeStates)
        {
            if (node.nodeType == nodeType)
                return node.tracked && node.TryGetPosition(out _) && node.TryGetRotation(out _);
        }

        return null;
    }

    private static bool HasFloorOrigin(XRInputSubsystem? subsystem)
    {
        if (subsystem != null)
            return (subsystem.GetTrackingOriginMode() & TrackingOriginModeFlags.Floor) != 0;

#if BS_UNITY_2019
        // The built-in legacy PC XR path predates XRInputSubsystem.
#pragma warning disable CS0618
        return XRSettings.isDeviceActive && XRDevice.GetTrackingSpaceType() == TrackingSpaceType.RoomScale;
#pragma warning restore CS0618
#else
        return false;
#endif
    }
}
