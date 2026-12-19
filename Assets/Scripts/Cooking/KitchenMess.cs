using System.Collections.Generic;
using UnityEngine;

public static class KitchenMess
{
    private static Material _grimeMaterial;
    private static Material _spillMaterial;
    private static MaterialPropertyBlock _grimeBlock;

    internal static Material SpillMaterial
    {
        get
        {
            if (_spillMaterial != null) return _spillMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _spillMaterial = new Material(shader)
            {
                name = "KitchenSpillRuntime",
                hideFlags = HideFlags.DontSave,
                color = new Color(0.28f, 0.08f, 0.05f, 0.88f)
            };
            return _spillMaterial;
        }
    }

    private static Material GrimeMaterial
    {
        get
        {
            if (_grimeMaterial != null) return _grimeMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _grimeMaterial = new Material(shader)
            {
                name = "KitchenGrimeRuntime",
                hideFlags = HideFlags.DontSave
            };
            if (_grimeMaterial.HasProperty("_Surface")) _grimeMaterial.SetFloat("_Surface", 1f);
            if (_grimeMaterial.HasProperty("_SrcBlend"))
                _grimeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_grimeMaterial.HasProperty("_DstBlend"))
                _grimeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_grimeMaterial.HasProperty("_ZWrite")) _grimeMaterial.SetInt("_ZWrite", 0);
            _grimeMaterial.EnableKeyword("_ALPHABLEND_ON");
            _grimeMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return _grimeMaterial;
        }
    }

    public static void UpdateSurfaceGrime(ref GameObject overlay, Transform parent, Collider boundsSource,
        float dirtLevel, bool unsafeTint)
    {
        bool visible = dirtLevel >= 0.35f;
        if (!visible)
        {
            if (overlay != null) overlay.SetActive(false);
            return;
        }

        if (overlay == null)
        {
            overlay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            overlay.name = "SurfaceGrime";
            overlay.hideFlags = HideFlags.DontSave;
            if (overlay.TryGetComponent<Collider>(out var col)) Object.Destroy(col);
            var renderer = overlay.GetComponent<Renderer>();
            renderer.sharedMaterial = GrimeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Vector3 center = boundsSource != null
                ? new Vector3(boundsSource.bounds.center.x, boundsSource.bounds.max.y + 0.004f, boundsSource.bounds.center.z)
                : parent.position + Vector3.up * 0.4f;
            Vector3 size = boundsSource != null
                ? new Vector3(Mathf.Min(0.55f, boundsSource.bounds.size.x * 0.72f), 0.008f,
                    Mathf.Min(0.55f, boundsSource.bounds.size.z * 0.72f))
                : new Vector3(0.48f, 0.008f, 0.48f);

            overlay.transform.position = center;
            overlay.transform.rotation = Quaternion.Euler(0f, 12f, 0f);
            overlay.transform.localScale = size;
            overlay.transform.SetParent(parent, true);
        }

        overlay.SetActive(true);
        _grimeBlock ??= new MaterialPropertyBlock();
        Color color = unsafeTint
            ? new Color(0.48f, 0.05f, 0.05f, Mathf.Clamp(dirtLevel * 0.72f, 0.25f, 0.78f))
            : new Color(0.15f, 0.10f, 0.04f, Mathf.Clamp(dirtLevel * 0.68f, 0.22f, 0.75f));
        _grimeBlock.SetColor("_BaseColor", color);
        _grimeBlock.SetColor("_Color", color);
        overlay.GetComponent<Renderer>().SetPropertyBlock(_grimeBlock);
    }

    public static void EmitCleanSparkle(Vector3 position)
    {
        AudioManager.Instance?.PlayAt("plate_place", position);
    }
}

public sealed class KitchenWaste : MonoBehaviour, IContextualInteractable, IInteractionAnchored, IManualWorkTarget
{
    private static readonly List<KitchenWaste> AllSpots = new();
    private static readonly Vector3[] DefaultOffsets =
    {
        new(-0.9f, 0f, 1.5f),
        new(-2.8f, 0f, -0.3f),
        new(-1.1f, 0f, -1.6f)
    };

    private float _cleanProgress;
    private float _nextAudio;
    private float _nextClickScrub;
    private bool _active;
    private GameObject _visual;
    private WorldSpaceBar _bar;
    private Collider _collider;

    public bool IsActive => _active;
    public Transform InteractionAnchor => transform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearStatic() => AllSpots.Clear();

    public static void EnsureInstalled(GameManager game)
    {
        if (game == null || AllSpots.Count > 0) return;
        int layer = LayerMask.NameToLayer("Interactable");
        for (int i = 0; i < DefaultOffsets.Length; i++)
        {
            var go = new GameObject($"KitchenWaste_{i + 1}");
            go.layer = layer >= 0 ? layer : 0;
            Vector3 pos = game.daySpawnPosition + DefaultOffsets[i];
            pos.y = game.daySpawnPosition.y + 0.01f;
            go.transform.position = pos;
            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.05f;
            col.size = new Vector3(0.75f, 0.14f, 0.75f);
            col.isTrigger = true;
            var waste = go.AddComponent<KitchenWaste>();
            waste.SetActive(false);
        }
    }

    public static void OnKitchenSoiled(int hygiene, int amount)
    {
        if (amount < 6 && hygiene > 75) return;
        int desired = hygiene <= 45 ? 3 : hygiene <= 70 ? 2 : 1;
        int activeCount = 0;
        foreach (var spot in AllSpots)
            if (spot != null && spot._active) activeCount++;
        if (activeCount >= desired) return;

        foreach (var spot in AllSpots)
        {
            if (spot == null || spot._active) continue;
            spot.SetActive(true);
            break;
        }
    }

    public static int ActiveCount
    {
        get
        {
            int count = 0;
            foreach (var spot in AllSpots)
                if (spot != null && spot._active) count++;
            return count;
        }
    }

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        if (!AllSpots.Contains(this)) AllSpots.Add(this);
        BuildVisual();
    }

    private void OnDestroy()
    {
        AllSpots.Remove(this);
    }

    private void BuildVisual()
    {
        _visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _visual.name = "SpillDecal";
        if (_visual.TryGetComponent<Collider>(out var col)) Destroy(col);
        _visual.transform.SetParent(transform, false);
        _visual.transform.localPosition = new Vector3(0f, 0.012f, 0f);
        _visual.transform.localScale = new Vector3(0.68f, 0.008f, 0.68f);

        var renderer = _visual.GetComponent<Renderer>();
        renderer.sharedMaterial = KitchenMess.SpillMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var barGo = new GameObject("WasteBar");
        barGo.transform.SetParent(transform, false);
        barGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        _bar = barGo.AddComponent<WorldSpaceBar>();
        _bar.SetColor(new Color(0.32f, 0.84f, 0.88f));
        _bar.UpdateProgress(0f);
    }

    public void SetActive(bool active)
    {
        _active = active;
        _cleanProgress = 0f;
        if (_visual != null) _visual.SetActive(active);
        if (_collider != null) _collider.enabled = active;
        if (_bar != null) _bar.UpdateProgress(0f);
    }

    public bool CanInteract(PlayerController player) =>
        _active && GameManager.Instance?.currentPhase == GamePhase.Day
        && player != null && player.HeldPlate == null && player.HeldIngredient == null;

    public bool CanExecute(PlayerController player) => CanInteract(player);

    public float ContextualPriorityBonus(PlayerController player) => CanInteract(player) ? -0.22f : 0f;

    public string Prompt(PlayerController player) =>
        $"E / Hold {(player != null && player.UsesGamepad ? "West" : "Space")}  Mop spill ({Mathf.RoundToInt(_cleanProgress * 100f)}%)";

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player) || Time.unscaledTime < _nextClickScrub) return;
        _nextClickScrub = Time.unscaledTime + 0.12f;
        AdvanceClean(0.38f);
    }

    public bool CanWorkManually(PlayerController player) => CanInteract(player);

    public string ManualWorkPrompt(PlayerController player) =>
        $"Hold {(player != null && player.UsesGamepad ? "West" : "Space")} to clean spill · {Mathf.RoundToInt(_cleanProgress * 100f)}%";

    public void StartManualWork(PlayerController player) { }
    public void StopManualWork(PlayerController player) { }

    public void AdvanceManualWork(PlayerController player, float delta)
    {
        if (!CanInteract(player) || delta <= 0f) return;
        AdvanceClean(delta / 1.8f);
    }

    private void AdvanceClean(float amount)
    {
        _cleanProgress = Mathf.Clamp01(_cleanProgress + amount);
        _bar?.UpdateProgress(_cleanProgress);
        if (Time.time >= _nextAudio)
        {
            _nextAudio = Time.time + 0.35f;
            AudioManager.Instance?.PlayAt("ingredient_pickup", transform.position);
        }
        if (_cleanProgress < 1f) return;

        SetActive(false);
        StoryManager.Instance?.RestoreHygiene(8);
        KitchenMess.EmitCleanSparkle(transform.position);
        InspectorAI.Current?.NotifyPlayerCleaned(transform.position, 8f);
        NotificationManager.Instance?.ShowCustom("Floor cleaned  /  +8 Hygiene", new Color(0.75f, 0.94f, 0.85f));
    }
}
