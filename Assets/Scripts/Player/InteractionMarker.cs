using TMPro;
using UnityEngine;

internal sealed class InteractionMarker : MonoBehaviour
{
    private TextMeshPro _glyph;
    private Camera _camera;

    public static InteractionMarker Create(Transform player)
    {
        var go = new GameObject("Interaction marker");
        go.transform.SetParent(player, true);
        var marker = go.AddComponent<InteractionMarker>();
        marker._camera = Camera.main;
        marker._glyph = go.AddComponent<TextMeshPro>();
        StoryManager.ApplyFont(marker._glyph);
        marker._glyph.rectTransform.sizeDelta = new Vector2(1f, 0.5f);
        marker._glyph.alignment = TextAlignmentOptions.Center;
        marker._glyph.fontSize = 2.6f;
        marker._glyph.color = new Color(0.96f, 0.86f, 0.59f);
        marker._glyph.text = "+";
        marker._glyph.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return marker;
    }

    public void Show(Collider target, Vector3 playerPosition)
    {
        var bounds = target.bounds;
        var contact = bounds.ClosestPoint(playerPosition);
        transform.position = new Vector3(contact.x, Mathf.Min(bounds.max.y, bounds.center.y + 1.4f) + 0.16f, contact.z);
        if (_camera != null) transform.rotation = _camera.transform.rotation;
        if (!_glyph.enabled) _glyph.enabled = true;
    }

    public void Hide() => _glyph.enabled = false;
}
