using UnityEngine;

// Only the stage copy changes expression. The playable cook shares its material.
internal sealed class AngeloExpression
{
    private readonly Renderer[] _parts;
    private readonly CutsceneDefinition _scene;
    private readonly MaterialPropertyBlock _pose = new();
    private readonly Texture _worried = Resources.Load<Texture2D>("AngeloWorried");
    private readonly Texture _talking = Resources.Load<Texture2D>("AngeloTalking");
    private Texture _current;

    public AngeloExpression(GameObject actor, CutsceneDefinition scene)
    {
        _scene = scene;
        _parts = System.Array.FindAll(actor.GetComponentsInChildren<Renderer>(),
            part => part.sharedMaterial != null && part.sharedMaterial.mainTexture?.name == "RGB");
        Evaluate(0f);
    }

    public void Evaluate(float time)
    {
        bool relax = _scene.cutsceneId == "family_visit" && time >= 6.45f
            || _scene.cutsceneId == "ending_paid" && time >= 7.3f;
        Texture next = relax ? null : _worried;
        foreach (var line in _scene.dialogueBeats ?? System.Array.Empty<CutsceneDialogueBeat>())
        {
            if (line.speaker != "Angelo" || time < line.startTime || time >= line.endTime) continue;
            float age = time - line.startTime;
            if (Mathf.Sin(age * 22f) + .5f * Mathf.Sin(age * 33f) > .05f) next = _talking;
            break;
        }

        if (_current == next) return;
        _current = next;
        if (next != null)
        {
            _pose.SetTexture("_BaseMap", next);
            _pose.SetTexture("_MainTex", next);
        }
        foreach (var part in _parts) part.SetPropertyBlock(next != null ? _pose : null);
    }
}
