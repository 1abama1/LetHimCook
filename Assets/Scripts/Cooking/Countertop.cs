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
            : player.HeldIngredient != null ? storedIngredient == null
            : storedIngredient != null || storedPlate != null);

    public bool CanExecute(PlayerController player)
    {
        if (player.HeldPlate != null)
            return storedPlate == null && (storedIngredient == null || player.HeldPlate.CanAccept(_storedPortion));
        if (player.HeldIngredient != null)
            return storedIngredient == null && (storedPlate == null || storedPlate.CanAccept(player.HeldPortion));
        return storedIngredient != null || storedPlate != null;
    }

    public string Prompt(PlayerController player)
    {
        if (player.HeldPlate != null)
        {
            if (storedIngredient == null) return "E  Put down plate";
            return player.HeldPlate.CanAccept(_storedPortion)
                ? "E  Transfer ingredient to plate" : player.HeldPlate.RejectPrompt(_storedPortion);
        }
        if (player.HeldIngredient != null)
        {
            if (storedPlate == null) return "E  Put down ingredient";
            return storedPlate.CanAccept(player.HeldPortion)
                ? "E  Add ingredient to plate" : storedPlate.RejectPrompt(player.HeldPortion);
        }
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
        if (!CanInteract(player) || !CanExecute(player)) return;
        // ── ИГРОК ДЕРЖИТ ТАРЕЛКУ ───────────────────────────
        if (player.HeldPlate != null)
        {
            if (storedIngredient != null)
            {
                // Добавить лежащий ингредиент на тарелку
                player.HeldPlate.TryAddTransferredIngredient(_storedPortion, () =>
                {
                    storedIngredient = null;
                    _storedPortion = default;
                    RefreshVisual();
                });
            }
            else if (storedPlate == null)
            {
                // Поставить тарелку на стол
                Plate plate = player.HeldPlate;
                if (player.TryPlaceHeldPlate(this, itemAnchor != null ? itemAnchor : transform))
                {
                    storedPlate = plate;
                    plate.PlaceOnSurface(player);
                    AudioManager.Instance?.PlayAt("plate_place", plate.transform.position);
                }
            }
            return;
        }

        // ── ИГРОК ДЕРЖИТ ИНГРЕДИЕНТ ────────────────────────
        if (player.HeldIngredient != null)
        {
            // ПРИОРИТЕТ: Попробовать положить в тарелку, которая стоит на столе
            if (storedPlate != null)
            {
                storedPlate.TryAddTransferredIngredient(player.HeldPortion, () => player.TakePortion());
                return;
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
            if (player.TryReceivePlate(storedPlate, this))
            {
                storedPlate = null;
                AudioManager.Instance?.PlayAt("plate_pickup", transform.position);
            }
            return;
        }

        if (storedIngredient != null && player.TryReceiveIngredient(_storedPortion))
        {
            storedIngredient = null;
            _storedPortion = default;
            RefreshVisual();
        }
    }

    public void ResetCountertop()
    {
        if (storedIngredient != null) PlayerEconomy.Instance?.AddIngredient(_storedPortion);
        storedIngredient = null;
        _storedPortion = default;
        if (storedPlate != null)
        {
            storedPlate.ReturnToInventory();
            if (storedPlate.IsDispensed)
            {
                storedPlate.Remove();
                storedPlate = null;
            }
        }
        else storedPlate = null;

        RefreshVisual();
    }

    void PlacePlate(Plate plate)
    {
        if (plate != null && plate.TryMove(null, this, itemAnchor != null ? itemAnchor : transform))
            storedPlate = plate;
        RefreshVisual();
    }

    void RefreshVisual()
    {
        if (_currentVisual)
        {
            _currentVisual.SetActive(false);
            Destroy(_currentVisual);
            _currentVisual = null;
        }

        if (storedIngredient != null && itemAnchor != null)
        {
            // Приоритет: собственная модель ингредиента → общий иконка-префаб
            GameObject model = _storedPortion.VisualModel;
            GameObject prefab = model != null ? model : ingredientIconPrefab;

            if (prefab != null)
            {
                if (_storedPortion.VisualUsesWorldUnits && model != null)
                {
                    _currentVisual = FoodPresentation.Spawn(prefab, itemAnchor, itemAnchor.position,
                        FoodPresentation.Upright(transform.forward));
                    return;
                }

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
