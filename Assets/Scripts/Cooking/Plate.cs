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

    void Awake()
    {
        foreach (var definition in startingIngredients)
            if (definition != null) TryAddIngredient(new IngredientPortion(definition));
    }

    private List<GameObject> _icons = new List<GameObject>();

    public UnityEvent<IngredientData> onIngredientAdded;
    public UnityEvent onPlateCleared;
    public UnityEvent<Plate> onPickedUp;
    public UnityEvent<Plate> onPutDown;

    // ── IInteractable ──────────────────────────────────────
    public void Interact(PlayerController player)
    {
        // Если игрок держит ингредиент — положить на тарелку
        if (player.HeldIngredient != null)
        {
            if (TryAddIngredient(player.HeldPortion)) player.TakePortion();
            return;
        }

        // Если игрок держит тарелку — положить текущую обратно (swap не нужен)
        if (player.HeldPlate != null) return;

        // Поднять тарелку
        player.GivePlate(this);
        onPickedUp?.Invoke(this);
    }

    // ── API ────────────────────────────────────────────────
    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && player.HeldPlate == null && GetComponentInParent<Countertop>() == null;

    public string Prompt(PlayerController player) => player.HeldIngredient == null ? "E  Pick up plate" : "E  Add to plate";

    public bool TryAddIngredient(IngredientPortion portion)
    {
        var ing = portion.definition;
        if (_serving || ing == null || _contents.Count >= maxIngredients) return false;
        _contents.Add(portion);
        SpawnIcon(ing);
        onIngredientAdded?.Invoke(ing);
        Debug.Log($"[Plate] + {ing.ingredientName}  ({_contents.Count}/{maxIngredients})");
        return true;
    }

    public void Clear()
    {
        _contents.Clear();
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
        _serving = false;
    }

    // Вызывается, когда игрок кладёт тарелку на стол / стойку
    public void PlaceOnSurface(PlayerController player)
    {
        onPutDown?.Invoke(this);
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
