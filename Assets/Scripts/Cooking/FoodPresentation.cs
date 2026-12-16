using UnityEngine;

public interface IInteractionAnchored
{
    Transform InteractionAnchor { get; }
}

public interface IContextualInteractable : IInteractable
{
    float ContextualPriorityBonus(PlayerController player) => 0f;
}

public interface IManualWorkTarget
{
    bool CanWorkManually(PlayerController player);
    string ManualWorkPrompt(PlayerController player);
    void StartManualWork(PlayerController player);
    void StopManualWork(PlayerController player);
    void AdvanceManualWork(PlayerController player, float delta);
}

internal static class FoodPresentation
{
    private static MaterialPropertyBlock _propBlock;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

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

    public static void ApplyPortionState(GameObject visual, IngredientPortion portion)
    {
        if (visual == null || portion.definition == null) return;

        Color tint = portion.definition.tintColor;
        if (portion.ruined)
        {
            tint = new Color(0.20f, 0.15f, 0.11f, 1f);
        }
        else if (portion.processed == IngredientData.ProcessType.Fry)
        {
            tint *= new Color(0.84f, 0.65f, 0.49f, 1f);
        }
        else if (portion.processed == IngredientData.ProcessType.Boil)
        {
            tint *= new Color(0.98f, 0.94f, 0.80f, 1f);
        }
        else if (portion.definition.requiredProcess == IngredientData.ProcessType.Fry)
        {
            // Distinguish raw fryable meat from seared meat at a glance.
            tint *= new Color(1.0f, 0.84f, 0.84f, 1f);
        }

        if (!portion.ruined && portion.IsUnsafe && portion.definition.rotLevel < 50)
        {
            // Visually flag contaminated/aged portions even when using a fresh mesh.
            tint *= new Color(0.76f, 0.83f, 0.65f, 1f);
        }

        if (tint == Color.white) return;

        _propBlock ??= new MaterialPropertyBlock();
        foreach (var renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer) continue;
            renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, tint);
            _propBlock.SetColor(ColorId, tint);
            renderer.SetPropertyBlock(_propBlock);
        }
    }

    public static string FormatHeldLabel(IngredientPortion portion)
    {
        if (portion.definition == null) return "";
        string baseName = portion.source == IngredientSource.Story ? "Unmarked patty" : portion.definition.ingredientName;
        if (portion.ruined) return $"Ruined {baseName}";

        string state = portion.processed switch
        {
            IngredientData.ProcessType.Chop => "Chopped",
            IngredientData.ProcessType.Fry => "Fried",
            IngredientData.ProcessType.Boil => "Boiled",
            _ when portion.definition.requiredProcess != IngredientData.ProcessType.None => "Raw",
            _ => ""
        };
        string prefix = string.IsNullOrEmpty(state) ? "" : state + " ";
        return $"{prefix}{baseName} ({portion.QualityLabel})";
    }
}
