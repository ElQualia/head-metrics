using System;
using UnityEngine;

namespace HeadMetrics.Integration;

internal sealed class GameplaySampling : MonoBehaviour
{
    public Action? Tick { private get; set; }

    private void LateUpdate() => Tick?.Invoke();
}
