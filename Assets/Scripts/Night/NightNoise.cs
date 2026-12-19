using System;
using UnityEngine;

public readonly struct NightNoise
{
    public readonly Vector3 Position;
    public readonly float Intensity;
    public readonly float Radius;
    public readonly float Timestamp;
    public readonly bool Crime;

    private NightNoise(Vector3 position, float intensity, float radius, bool crime)
    {
        Position = position;
        Intensity = intensity;
        Radius = radius;
        Timestamp = Time.time;
        Crime = crime;
    }

    public static event Action<NightNoise> Heard;

    public static void Emit(Vector3 position, float intensity, float radius, bool crime = false)
    {
        if (GameManager.Instance?.State != CampaignState.NightScavenging || ModalPause.IsPaused || radius <= 0f) return;
        Heard?.Invoke(new NightNoise(position, Mathf.Clamp01(intensity), radius, crime));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Heard = null;
}
