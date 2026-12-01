using UnityEngine;

/// <summary>
/// Обычный стол. Игрок может оставить/забрать ингредиент ИЛИ тарелку.
/// Только одна «вещь» лежит одновременно.
/// </summary>
public class Countertop : MonoBehaviour, IInteractable
{
    [Header("Slots")]
    public IngredientData storedIngredient;
    public Plate          storedPlate;

    [Header("Auto Spawn")]
    public bool autoSpawnPlate = false;
    public Plate defaultPlatePrefab;

    [Header("Visual")]
    public Transform itemAnchor;            // позиция где показываем предмет
    public GameObject ingredientIconPrefab;

    private GameObject _currentVisual;
    private IngredientPortion _storedPortion;
    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && (player.HeldPlate != null ? storedPlate == null
            : player.HeldIngredient != null ? storedIngredient == null : storedIngredient != null || storedPlate != null);

    public string Prompt(PlayerController player)
    {
        if (player.HeldPlate != null) return storedIngredient != null ? "E  Transfer ingredient to plate" : "E  Put down plate";
        if (player.HeldIngredient != null) return storedPlate != null ? "E  Add ingredient to plate" : "E  Put down ingredient";
        return storedPlate != null ? "E  Pick up plate" : "E  Pick up ingredient";
    }

    void Start()
    {
        if (storedIngredient != null) _storedPortion = new IngredientPortion(storedIngredient);
        if (autoSpawnPlate && defaultPlatePrefab != null && storedPlate == null)
        {
            Plate instance = Instantiate(defaultPlatePrefab);
            PlacePlate(instance);
        }
        else if (storedPlate != null && !storedPlate.gameObject.scene.IsValid())
        {
            Plate instance = Instantiate(storedPlate);
            PlacePlate(instance);
        }
        else if (storedPlate != null)
        {
            // Если это уже инстанс на сцене — просто привязываем
            PlacePlate(storedPlate);
        }

        RefreshVisual();
    }

    public void Interact(PlayerController player)
    {
        // ── ИГРОК ДЕРЖИТ ТАРЕЛКУ ───────────────────────────
        if (player.HeldPlate != null)
        {
            if (storedIngredient != null)
            {
                // Добавить лежащий ингредиент на тарелку
                if (player.HeldPlate.TryAddIngredient(_storedPortion))
                {
                    storedIngredient = null;
                    RefreshVisual();
                }
            }
            else if (storedPlate == null)
            {
                // Поставить тарелку на стол
                Plate plate = player.TakePlate();
                PlacePlate(plate);
            }
            return;
        }

        // ── ИГРОК ДЕРЖИТ ИНГРЕДИЕНТ ────────────────────────
        if (player.HeldIngredient != null)
        {
            // ПРИОРИТЕТ: Попробовать положить в тарелку, которая стоит на столе
            if (storedPlate != null)
            {
                if (storedPlate.TryAddIngredient(player.HeldPortion))
                {
                    player.TakePortion();
                    return;
                }
            }

            // Иначе положить просто на стол (если он пуст)
            if (storedIngredient == null && storedPlate == null)
            {
                _storedPortion = player.TakePortion();
                storedIngredient = _storedPortion.definition;
                RefreshVisual();
            }
            return;
        }

        // ── ИГРОК С ПУСТЫМИ РУКАМИ ────────────────────────
        if (storedPlate != null)
        {
            Plate plate = storedPlate;
            storedPlate = null;
            RefreshVisual();
            player.GivePlate(plate);
            return;
        }

        if (storedIngredient != null)
        {
            player.GiveIngredient(_storedPortion);
            storedIngredient = null;
            RefreshVisual();
        }
    }

    public void ResetCountertop()
    {
        if (storedIngredient != null) PlayerEconomy.Instance?.AddIngredient(_storedPortion);
        storedIngredient = null;
        _storedPortion = default;
        if (storedPlate != null) storedPlate.ReturnToInventory();

        RefreshVisual();
    }

    void PlacePlate(Plate plate)
    {
        storedPlate = plate;
        if (plate != null)
        {
            plate.transform.SetParent(itemAnchor != null ? itemAnchor : transform);
            plate.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        RefreshVisual();
    }

    void RefreshVisual()
    {
        if (_currentVisual) Destroy(_currentVisual);

        if (storedIngredient != null && itemAnchor != null)
        {
            // Приоритет: собственная модель ингредиента → общий иконка-префаб
            GameObject prefab = storedIngredient.modelPrefab != null
                ? storedIngredient.modelPrefab
                : ingredientIconPrefab;

            if (prefab != null)
            {
                _currentVisual = Instantiate(prefab, itemAnchor);
                foreach (var collider in _currentVisual.GetComponentsInChildren<Collider>()) collider.enabled = false;
                if (_currentVisual.TryGetComponent(out Rigidbody body)) body.isKinematic = true;
                _currentVisual.transform.localPosition = storedIngredient.countertopOffset;
                _currentVisual.transform.localRotation = Quaternion.Euler(storedIngredient.countertopRotation);
                // Делим на 100 для коррекции масштаба моделей
                _currentVisual.transform.localScale    = Vector3.one * (storedIngredient.visualScale * 0.01f);

                // Спрайт применяем только для иконка-префаба
                if (prefab == ingredientIconPrefab)
                {
                    var sr = _currentVisual.GetComponent<SpriteRenderer>();
                    if (sr != null && storedIngredient.sprite != null)
                        sr.sprite = storedIngredient.sprite;
                }

                // Применяем tintColor
                if (storedIngredient.tintColor != Color.white)
                {
                    foreach (var r in _currentVisual.GetComponentsInChildren<Renderer>())
                        r.material.color = storedIngredient.tintColor;
                }
            }
        }
        // тарелка — GameObject самой тарелки и так виден
    }
}
