using UnityEngine;

internal static class FoodPresentation
{
    // New meshes are authored in metres, with their base at y=0 and Y up.
    public static GameObject Spawn(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation, float scale = 1f)
    {
        var visual = Object.Instantiate(prefab, position, rotation);
        visual.transform.localScale = Vector3.one * scale;
        visual.transform.SetParent(parent, true);
        return visual;
    }

    public static Quaternion Upright(Vector3 forward)
    {
        var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
        return flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : Quaternion.identity;
    }
}
