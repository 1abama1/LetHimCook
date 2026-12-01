using System.Collections.Generic;
using UnityEngine;

public static class ModalPause
{
    private static readonly HashSet<Object> Owners = new();
    public static bool IsPaused => Owners.Count > 0;
    private static int _releasedFrame = -1;
    public static bool WasBlockedThisFrame => IsPaused || _releasedFrame == Time.frameCount;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static IEnumerable<string> DebugOwners
    {
        get
        {
            foreach (var owner in Owners)
                if (owner != null) yield return owner.GetType().Name;
        }
    }
#endif

    public static void Acquire(Object owner)
    {
        if (owner != null && Owners.Add(owner)) Time.timeScale = 0f;
    }

    public static void Release(Object owner)
    {
        if (!Owners.Remove(owner)) return;
        _releasedFrame = Time.frameCount;
        if (Owners.Count == 0) Time.timeScale = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Owners.Clear();
        _releasedFrame = -1;
        Time.timeScale = 1f;
    }
}
