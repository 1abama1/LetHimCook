using UnityEngine;

/// <summary>
/// Обычный стол. Игрок может оставить/забрать ингредиент ИЛИ тарелку.
/// Только одна «вещь» лежит одновременно.
/// </summary>
public class Countertop : MonoBehaviour, IContextualInteractable, IInteractionAnchored, IManualWorkTarget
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
    private Collider _cachedCollider;
    private GameObject _grimeOverlay;
    private WorldSpaceBar _cleanBar;
    private float _dirtLevel;
    private bool _unsafeSoiled;
    private float _cleanProgress;
    private float _nextCleanAudio;
    private float _nextCleanClick;

    public float DirtLevel => _dirtLevel;
    public bool IsDirty => _dirtLevel >= 0.35f;
    public bool IsUnsafeSurface => _unsafeSoiled;
    public Transform InteractionAnchor => itemAnchor != null ? itemAnchor : transform;
    private bool CanClean(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && player != null && player.HeldPlate == null && player.HeldIngredient == null
        && storedIngredient == null && storedPlate == null && IsDirty;

    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && player != null
        && (player.HeldPlate != null ? storedPlate == null
            : player.HeldIngredient != null ? storedIngredient == null
            : storedIngredient != null || storedPlate != null || IsDirty);

    public bool CanExecute(PlayerController player)
    {
        if (player == null) return false;
        if (player.HeldPlate != null)
            return storedPlate == null && (storedIngredient == null || player.HeldPlate.CanAccept(_storedPortion));
        if (player.HeldIngredient != null)
            return !player.HeldPortion.ruined && storedIngredient == null
                && (storedPlate == null || storedPlate.CanAccept(player.HeldPortion));
        return storedIngredient != null || storedPlate != null || IsDirty;
    }

    public float ContextualPriorityBonus(PlayerController player)
    {
        if (player == null || GameManager.Instance?.currentPhase != GamePhase.Day) return 0f;
        if (player.HeldPlate != null && storedIngredient != null && player.HeldPlate.CanAccept(_storedPortion))
            return -0.40f;
        if (player.HeldIngredient != null && storedPlate != null && storedPlate.CanAccept(player.HeldPortion))
            return -0.55f;
        if (player.HeldPlate == null && player.HeldIngredient == null)
        {
            if (storedIngredient != null) return -0.10f;
            if (CanClean(player)) return -0.18f;
        }
        return 0f;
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
            if (player.HeldPortion.ruined) return "Discard ruined food";
            if (storedPlate == null) return "E  Put down ingredient";
            return storedPlate.CanAccept(player.HeldPortion)
                ? "E  Add ingredient to plate" : storedPlate.RejectPrompt(player.HeldPortion);
        }
        if (storedPlate != null) return "E  Pick up plate";
        if (storedIngredient != null) return "E  Pick up ingredient";
        return CanClean(player) ? $"E / Hold {(player.UsesGamepad ? "West" : "Space")}  Clean counter" : "";
    }

    void Start()
    {
        _cachedCollider = GetComponentInChildren<Collider>();
        if (storedIngredient != null) _storedPortion = new IngredientPortion(storedIngredient);
        if (autoSpawnPlate && defaultPlatePrefab != null && storedPlate == null)
        {
            Plate instance = Instantiate(defaultPlatePrefab);
            instance.HomeCounter = this;
            PlacePlate(instance);
        }
        else if (storedPlate != null && !storedPlate.gameObject.scene.IsValid())
        {
            Plate instance = Instantiate(storedPlate);
            instance.HomeCounter = this;
            PlacePlate(instance);
        }
        else if (storedPlate != null)
        {
            // Если это уже инстанс на сцене — просто привязываем
            storedPlate.HomeCounter = this;
            PlacePlate(storedPlate);
        }

        RefreshVisual();
        RefreshDirtVisual();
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
                if (_storedPortion.IsUnsafe)
                {
                    AddDirt(0.55f, true);
                    StoryManager.Instance?.SoilKitchen(3);
                }
                else
                {
                    AddDirt(0.10f, false);
                }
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
            return;
        }

        if (CanClean(player) && Time.unscaledTime >= _nextCleanClick)
        {
            _nextCleanClick = Time.unscaledTime + 0.12f;
            AdvanceCleaning(0.38f);
        }
    }

    public bool CanWorkManually(PlayerController player) => CanClean(player);
    public string ManualWorkPrompt(PlayerController player) =>
        $"Hold {(player.UsesGamepad ? "West" : "Space")} to clean · {Mathf.RoundToInt(_cleanProgress * 100f)}%";
    public void StartManualWork(PlayerController player) { }
    public void StopManualWork(PlayerController player) { }
    public void AdvanceManualWork(PlayerController player, float delta)
    {
        if (CanClean(player) && delta > 0f) AdvanceCleaning(delta / 1.6f);
    }

    internal void NotifyPortionPlated(IngredientPortion portion)
    {
        if (portion.IsUnsafe)
        {
            AddDirt(0.55f, true);
            StoryManager.Instance?.SoilKitchen(3);
        }
        else
        {
            AddDirt(0.15f, false);
        }
    }

    private void AddDirt(float amount, bool unsafeSource)
    {
        _dirtLevel = Mathf.Clamp01(_dirtLevel + amount);
        _unsafeSoiled |= unsafeSource;
        RefreshDirtVisual();
    }

    internal void ForceDirtyForTest(float amount = 0.7f, bool unsafeSource = false) => AddDirt(amount, unsafeSource);

    private void AdvanceCleaning(float amount)
    {
        if (!IsDirty || storedIngredient != null || storedPlate != null) return;
        if (_cleanBar == null)
        {
            var barGo = new GameObject("CounterCleanBar");
            barGo.transform.SetParent(transform, false);
            barGo.transform.position = InteractionAnchor.position + Vector3.up * 0.45f;
            _cleanBar = barGo.AddComponent<WorldSpaceBar>();
            _cleanBar.SetColor(new Color(0.32f, 0.84f, 0.88f));
        }

        _cleanProgress = Mathf.Clamp01(_cleanProgress + amount);
        _cleanBar.UpdateProgress(_cleanProgress);
        if (Time.time >= _nextCleanAudio)
        {
            _nextCleanAudio = Time.time + 0.35f;
            AudioManager.Instance?.PlayAt("ingredient_pickup", InteractionAnchor.position);
        }
        if (_cleanProgress < 1f) return;

        _dirtLevel = 0f;
        _unsafeSoiled = false;
        _cleanProgress = 0f;
        _cleanBar.UpdateProgress(0f);
        RefreshDirtVisual();
        StoryManager.Instance?.RestoreHygiene(5);
        KitchenMess.EmitCleanSparkle(InteractionAnchor.position);
        InspectorAI.Current?.NotifyPlayerCleaned(transform.position, 5f);
        NotificationManager.Instance?.ShowCustom("Counter cleaned  /  +5 Hygiene", new Color(0.75f, 0.94f, 0.85f));
    }

    private void RefreshDirtVisual() =>
        KitchenMess.UpdateSurfaceGrime(ref _grimeOverlay, transform, _cachedCollider, _dirtLevel, _unsafeSoiled);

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

    internal void PlacePlate(Plate plate)
    {
        if (plate != null && plate.TryMove(null, this, itemAnchor != null ? itemAnchor : transform))
            storedPlate = plate;
        RefreshVisual();
    }

    internal bool TryReturnHomePlate(PlayerController player, Plate plate)
    {
        if (player == null || plate == null || storedPlate != null) return false;
        if (!player.TryPlaceHeldPlate(this, itemAnchor != null ? itemAnchor : transform)) return false;
        storedPlate = plate;
        RefreshVisual();
        return true;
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
                    FoodPresentation.ApplyPortionState(_currentVisual, _storedPortion);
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

                FoodPresentation.ApplyPortionState(_currentVisual, _storedPortion);
            }
        }
        // тарелка — GameObject самой тарелки и так виден
    }
}
