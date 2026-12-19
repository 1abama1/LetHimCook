using System.Collections.Generic;
using UnityEngine;

public static class ModalPause
{
    private static readonly HashSet<Object> Owners = new();
    public static bool IsPaused
    {
        get
        {
            PruneDestroyed();
            return Owners.Count > 0;
        }
    }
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
        PruneDestroyed();
        if (owner != null && Owners.Add(owner)) Time.timeScale = 0f;
    }

    public static void Release(Object owner)
    {
        bool removed = Owners.Remove(owner);
        bool pruned = PruneDestroyed();
        if (!removed && !pruned) return;
        _releasedFrame = Time.frameCount;
        if (Owners.Count == 0) Time.timeScale = 1f;
    }

    private static bool PruneDestroyed()
    {
        if (Owners.Count == 0) return false;
        int removed = Owners.RemoveWhere(owner => owner == null);
        if (removed > 0 && Owners.Count == 0)
            Time.timeScale = 1f;
        return removed > 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Owners.Clear();
        _releasedFrame = -1;
        Time.timeScale = 1f;
    }
}
