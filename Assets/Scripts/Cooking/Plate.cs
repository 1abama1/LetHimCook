using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

public class Plate : MonoBehaviour, IContextualInteractable, IInteractionAnchored
{
    [Header("Settings")]
    public int maxIngredients = 4;

    [Header("Visual")]
    public Transform ingredientSlotRoot;   // пустой Transform над тарелкой
    public GameObject ingredientIconPrefab; // мировой спрайт-иконка ингредиента

    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("ingredients")]
    private List<IngredientData> startingIngredients = new();
    private readonly List<IngredientPortion> _contents = new();
    public IReadOnlyList<IngredientPortion> Contents => _contents;
    private bool _serving;
    private MonoBehaviour _owner;
    private Collider[] _looseColliders;
    private Rigidbody _body;
    private bool _looseKinematic;
    private MeshFilter _plateMesh;
    private GameObject _dishVisual;
    internal bool IsDispensed { get; set; }
    internal Countertop HomeCounter { get; set; }
    public Transform InteractionAnchor => transform;
    public bool StartsEmpty => !startingIngredients.Exists(ingredient => ingredient != null);

    void Awake()
    {
        _looseColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), collider => collider.enabled);
        _body = GetComponent<Rigidbody>();
        _looseKinematic = _body != null && _body.isKinematic;
        _plateMesh = GetComponent<MeshFilter>();
        foreach (var definition in startingIngredients)
            if (definition != null) TryAddIngredient(new IngredientPortion(definition));
    }

    void Start()
    {
        if (_contents.Count > 0 && _dishVisual == null) RefreshDishVisual();
    }

    private List<GameObject> _icons = new List<GameObject>();

    public UnityEvent<IngredientData> onIngredientAdded;
    public UnityEvent onPlateCleared;
    public UnityEvent<Plate> onPickedUp;
    public UnityEvent<Plate> onPutDown;

    // ── IInteractable ──────────────────────────────────────
    public void Interact(PlayerController player)
    {
        if (!CanInteract(player) || !CanExecute(player)) return;
        // Если игрок держит ингредиент — положить на тарелку
        if (player.HeldIngredient != null)
        {
            TryAddTransferredIngredient(player.HeldPortion, () => player.TakePortion());
            return;
        }

        // Если игрок держит тарелку — положить текущую обратно (swap не нужен)
        if (player.HeldPlate != null) return;

        // Поднять тарелку
        if (player.TryGivePlate(this)) onPickedUp?.Invoke(this);
    }

    // ── API ────────────────────────────────────────────────
    public bool CanAccept(IngredientPortion portion) => !_serving && portion.definition != null
        && portion.IsPrepared && _contents.Count < maxIngredients;

    internal string RejectPrompt(IngredientPortion portion)
    {
        if (portion.ruined) return "Discard ruined food";
        if (portion.definition != null && portion.definition.requiredProcess != IngredientData.ProcessType.None
            && portion.processed != portion.definition.requiredProcess)
            return $"{portion.definition.requiredProcess} {portion.definition.ingredientName} first";
        return _contents.Count >= maxIngredients ? "Plate is full" : "";
    }

    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && !_serving && _owner == null && player.HeldPlate == null
        && GetComponentInParent<Countertop>() == null && GetComponentInParent<AssemblyStation>() == null;

    public bool CanExecute(PlayerController player) =>
        player.HeldIngredient == null || CanAccept(player.HeldPortion);

    public float ContextualPriorityBonus(PlayerController player) =>
        player != null && player.HeldIngredient != null && CanAccept(player.HeldPortion) ? -0.55f : 0f;

    public string Prompt(PlayerController player)
    {
        if (player.HeldIngredient == null) return "E  Pick up plate";
        return CanAccept(player.HeldPortion) ? "E  Add to plate" : RejectPrompt(player.HeldPortion);
    }

    public bool TryAddIngredient(IngredientPortion portion) => TryAddTransferredIngredient(portion, null);

    internal bool TryAddTransferredIngredient(IngredientPortion portion, System.Action commitSource)
    {
        if (!CanAccept(portion)) return false;
        var ing = portion.definition;
        _contents.Add(portion);
        commitSource?.Invoke();
        GetComponentInParent<Countertop>()?.NotifyPortionPlated(portion);
        SpawnIcon(portion);
        RefreshDishVisual();
        AudioManager.Instance?.PlayAt("ingredient_add", transform.position);
        onIngredientAdded?.Invoke(ing);
        Debug.Log($"[Plate] + {ing.ingredientName}  ({_contents.Count}/{maxIngredients})");
        return true;
    }

    public void Clear()
    {
        _contents.Clear();
        ClearDishVisual();
        foreach (var go in _icons) if (go) Destroy(go);
        _icons.Clear();
        onPlateCleared?.Invoke();
    }

    public void ReturnToInventory()
    {
        foreach (var portion in _contents) PlayerEconomy.Instance?.AddIngredient(portion);
        Clear();
    }

    public bool TryBeginServing()
    {
        if (_serving || _contents.Count == 0) return false;
        _serving = true;
        return true;
    }

    public void FinishServing()
    {
        Clear();
    }

    internal bool TryMove(MonoBehaviour from, MonoBehaviour to, Transform anchor)
    {
        if (_serving || !isActiveAndEnabled || _owner != from) return false;
        _owner = to;

        // Surface anchors are Z-up and scaled by the furniture import. The hand
        // anchor has a reflected parent. Set the serving face in world space first.
        transform.SetParent(null, true);
        var scale = transform.localScale;
        transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 nearEdge = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
        if (nearEdge.sqrMagnitude < 0.001f) nearEdge = Vector3.ProjectOnPlane(anchor.up, Vector3.up);
        transform.SetPositionAndRotation(anchor.position, Quaternion.LookRotation(Vector3.up, -nearEdge));
        transform.SetParent(anchor, true);
        SetLoosePhysics(false);
        return true;
    }

    internal bool Release(MonoBehaviour owner, bool restorePhysics)
    {
        if (_owner != owner) return false;
        _owner = null;
        transform.SetParent(null, true);
        if (restorePhysics && !_serving) SetLoosePhysics(true);
        return true;
    }

    internal void Remove()
    {
        _serving = true;
        _owner = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void SetLoosePhysics(bool loose)
    {
        foreach (var collider in _looseColliders)
            if (collider != null) collider.enabled = loose;
        if (_body != null) _body.isKinematic = !loose || _looseKinematic;
    }

    // Вызывается, когда игрок кладёт тарелку на стол / стойку
    public void PlaceOnSurface(PlayerController player)
    {
        onPutDown?.Invoke(this);
    }

    private void RefreshDishVisual()
    {
        ClearDishVisual();
        var manager = RecipeManager.Instance;
        if (manager != null && _plateMesh != null && _plateMesh.sharedMesh != null)
        {
            var recipe = manager.allRecipes.Find(candidate =>
                candidate != null && candidate.platedModel != null && RecipeManager.Matches(candidate, _contents));
            if (recipe != null) _dishVisual = SpawnDishVisual(recipe.platedModel);
        }

        bool showingDish = _dishVisual != null;
        foreach (var icon in _icons)
            if (icon != null) icon.SetActive(!showingDish);
    }

    private GameObject SpawnDishVisual(GameObject prefab)
    {
        var bounds = _plateMesh.sharedMesh.bounds;
        // The imported plate is in the XY plane, with its serving side along local +Z.
        Vector3 servingSurface = transform.TransformPoint(bounds.center.x, bounds.center.y, bounds.max.z);
        var orientation = Quaternion.LookRotation(-transform.up, transform.forward);
        float width = transform.TransformVector(Vector3.right * bounds.size.x).magnitude;
        return FoodPresentation.Spawn(prefab, transform, servingSurface, orientation, width / 0.58f);
    }

    private void ClearDishVisual()
    {
        if (_dishVisual == null) return;
        _dishVisual.SetActive(false);
        Destroy(_dishVisual);
        _dishVisual = null;
    }

    // ── Иконки ────────────────────────────────────────────
    void SpawnIcon(IngredientPortion portion)
    {
        var ing = portion.definition;
        // Фолбек: если ingredientSlotRoot не назначен — кладём прямо на тарелку
        Transform root = ingredientSlotRoot != null ? ingredientSlotRoot : transform;

        // Приоритет: собственная модель ингредиента → общий иконка-префаб
        GameObject model = portion.VisualModel;
        GameObject prefab = model != null ? model : ingredientIconPrefab;

        if (prefab == null)
        {
            Debug.LogWarning($"[Plate] SpawnIcon: нет modelPrefab и нет ingredientIconPrefab для {ing.ingredientName}. Назначь одно из двух!");
            return;
        }

        if (portion.VisualUsesWorldUnits && model != null && _plateMesh != null)
        {
            var bounds = _plateMesh.sharedMesh.bounds;
            float lateral = _icons.Count == 0 ? 0f : (_icons.Count % 2 == 0 ? -0.12f : 0.12f);
            Vector3 aboveRim = transform.TransformPoint(bounds.center.x, bounds.center.y, bounds.max.z);
            Vector3 position = aboveRim + transform.right * lateral + transform.forward * (0.016f * _icons.Count);
            var spawned = FoodPresentation.Spawn(prefab, root, position,
                Quaternion.LookRotation(-transform.up, transform.forward), 0.6f);
            FoodPresentation.ApplyPortionState(spawned, portion);
            _icons.Add(spawned);
            return;
        }

        Vector3 stackOffset = Vector3.up * 0.08f * _icons.Count;
        GameObject go = Instantiate(prefab, root);
        foreach (var collider in go.GetComponentsInChildren<Collider>()) collider.enabled = false;
        foreach (var body in go.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
        go.transform.localPosition = stackOffset + ing.plateOffset;
        go.transform.localRotation = Quaternion.Euler(ing.plateRotation);
        // Делим на 100 для коррекции масштаба моделей
        go.transform.localScale    = Vector3.one * (ing.visualScale);

        // Спрайт применяем только для иконка-префаба (не для 3D модели)
        if (prefab == ingredientIconPrefab)
        {
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr != null && ing.sprite != null) sr.sprite = ing.sprite;
        }

        // Применяем состояние/цвет через MaterialPropertyBlock без утечки материалов
        FoodPresentation.ApplyPortionState(go, portion);

        // ОТКЛЮЧАЕМ ФИЗИКУ ДЛЯ МОДЕЛИ НА ТАРЕЛКЕ
        foreach (var col in go.GetComponentsInChildren<Collider>())
            col.enabled = false;
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Debug.Log($"[Plate] SpawnIcon: {ing.ingredientName}, prefab={prefab.name}, root={root.name}");
        _icons.Add(go);
    }
}
