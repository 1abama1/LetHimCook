using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

public class Plate : MonoBehaviour, IInteractable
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
    private Renderer _plateRenderer;
    private GameObject _dishVisual;
    internal bool IsDispensed { get; set; }
    public bool StartsEmpty => !startingIngredients.Exists(ingredient => ingredient != null);

    void Awake()
    {
        _looseColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(), collider => collider.enabled);
        _body = GetComponent<Rigidbody>();
        _looseKinematic = _body != null && _body.isKinematic;
        _plateMesh = GetComponent<MeshFilter>();
        _plateRenderer = GetComponent<Renderer>();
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
        if (!CanInteract(player)) return;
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
    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && !_serving && _owner == null && player.HeldPlate == null
        && GetComponentInParent<Countertop>() == null && GetComponentInParent<AssemblyStation>() == null
        && (player.HeldIngredient == null || !player.HeldPortion.ruined && _contents.Count < maxIngredients);

    public string Prompt(PlayerController player) => player.HeldIngredient == null ? "E  Pick up plate" : "E  Add to plate";

    public bool TryAddIngredient(IngredientPortion portion) => TryAddTransferredIngredient(portion, null);

    internal bool TryAddTransferredIngredient(IngredientPortion portion, System.Action commitSource)
    {
        var ing = portion.definition;
        if (_serving || ing == null || portion.ruined || _contents.Count >= maxIngredients) return false;
        _contents.Add(portion);
        commitSource?.Invoke();
        SpawnIcon(ing);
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

    internal bool TryMove(MonoBehaviour from, MonoBehaviour to, Transform anchor, Quaternion rotation)
    {
        if (_serving || !isActiveAndEnabled || _owner != from) return false;
        _owner = to;
        transform.SetParent(anchor, true);
        transform.SetLocalPositionAndRotation(Vector3.zero, rotation);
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
        if (manager != null && _plateMesh != null && _plateMesh.sharedMesh != null && _plateRenderer != null)
        {
            var recipe = manager.allRecipes.Find(candidate =>
                candidate != null && candidate.platedModel != null && RecipeManager.Matches(candidate, _contents));
            if (recipe != null) _dishVisual = SpawnDishVisual(recipe.platedModel);
        }

        bool showingDish = _dishVisual != null;
        if (_plateRenderer != null) _plateRenderer.forceRenderingOff = showingDish;
        foreach (var icon in _icons)
            if (icon != null) icon.SetActive(!showingDish);
    }

    private GameObject SpawnDishVisual(GameObject prefab)
    {
        var sourcePlate = prefab.transform.Find("Plate")?.GetComponent<MeshFilter>();
        if (sourcePlate == null || sourcePlate.sharedMesh == null) return null;

        var dish = Instantiate(prefab, transform, false);
        var visual = dish.transform;
        visual.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
        var importedPlate = visual.Find("Plate");
        var sourceBounds = sourcePlate.sharedMesh.bounds;
        var plateBounds = _plateMesh.sharedMesh.bounds;
        var meshToPlate = transform.worldToLocalMatrix * importedPlate.localToWorldMatrix;
        float sourceWidth = meshToPlate.MultiplyVector(Vector3.right * sourceBounds.size.x).magnitude;
        if (sourceWidth <= Mathf.Epsilon)
        {
            dish.SetActive(false);
            Destroy(dish);
            return null;
        }

        float scale = plateBounds.size.x / sourceWidth;
        visual.localScale *= scale;
        visual.localPosition = plateBounds.center - meshToPlate.MultiplyPoint3x4(sourceBounds.center) * scale;
        return dish;
    }

    private void ClearDishVisual()
    {
        if (_dishVisual == null) return;
        _dishVisual.SetActive(false);
        Destroy(_dishVisual);
        _dishVisual = null;
        if (_plateRenderer != null) _plateRenderer.forceRenderingOff = false;
    }

    // ── Иконки ────────────────────────────────────────────
    void SpawnIcon(IngredientData ing)
    {
        // Фолбек: если ingredientSlotRoot не назначен — кладём прямо на тарелку
        Transform root = ingredientSlotRoot != null ? ingredientSlotRoot : transform;

        // Приоритет: собственная модель ингредиента → общий иконка-префаб
        GameObject prefab = ing.modelPrefab != null ? ing.modelPrefab : ingredientIconPrefab;

        if (prefab == null)
        {
            Debug.LogWarning($"[Plate] SpawnIcon: нет modelPrefab и нет ingredientIconPrefab для {ing.ingredientName}. Назначь одно из двух!");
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

        // Применяем tintColor если есть Renderer (работает и для 3D и для спрайтов)
        if (ing.tintColor != Color.white)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.material.color = ing.tintColor;
        }

        // ОТКЛЮЧАЕМ ФИЗИКУ ДЛЯ МОДЕЛИ НА ТАРЕЛКЕ
        foreach (var col in go.GetComponentsInChildren<Collider>())
            col.enabled = false;
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        Debug.Log($"[Plate] SpawnIcon: {ing.ingredientName}, prefab={prefab.name}, root={root.name}");
        _icons.Add(go);
    }
}
