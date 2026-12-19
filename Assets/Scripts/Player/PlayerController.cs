using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-25)]
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed        = 5f;
    public float sprintMultiplier = 1.6f;
    public float sneakMultiplier  = 0.5f;
    [Min(0.1f)] public float acceleration = 40f;
    [Min(0.1f)] public float deceleration = 55f;
    [Min(1f)] public float rotationSpeed = 1080f;
    [Range(0f, 0.9f)] public float analogDeadZone = 0.15f;

    [Header("Interaction")]
    public float     interactRange     = 1.5f;  
    public LayerMask interactableLayer = ~0;
    [Range(30f, 180f)] public float interactionHalfAngle = 100f;
    [Min(0f)] public float targetHysteresis = 0.16f;
    [Min(0f)] public float inputBuffer = 0.12f;

    private Rigidbody  _rb;
    private Animator   _animator;
    private bool _hasChoppingParameter;
    private Vector3    _moveInput;
    private bool       _isSprinting;
    private bool       _isSneaking;
    private bool       _isHiding;
    private bool       _isLocked; // Блокировка движения (для анимаций)
    private bool       _isInDialogue;
    private Coroutine  _freezeCoroutine;
    private readonly Collider[] _interactHits = new Collider[48];

    // Кешированные хэши параметров Animator — исключают string lookup каждый кадр.
    private static readonly int SpeedHash    = Animator.StringToHash("Speed");
    private static readonly int SneakingHash = Animator.StringToHash("IsSneaking");
    private static readonly int HidingHash   = Animator.StringToHash("IsHiding");
    private static readonly int ChoppingHash = Animator.StringToHash("IsChopping");
    private static readonly int CarryingHash = Animator.StringToHash("IsCarrying");


    private IngredientPortion _heldPortion;
    private IngredientData _heldIngredient => _heldPortion.definition;
    public IngredientData HeldIngredient => _heldIngredient;
    public IngredientPortion HeldPortion => _heldPortion;
    public float Stamina { get; private set; } = 1f;

    public Plate HeldPlate { get; private set; }

    [Header("Hold Settings")]
    public Transform holdAnchor;            // якорь над головой
    public GameObject ingredientVisualPrefab; // префаб визуала ингредиента (SpriteRenderer или 3D)

    private GameObject _currentIngredientVisual;

    private PlayerInput  _playerInput;
    private InputAction  _moveAction;
    private InputAction  _sprintAction;
    private InputAction  _sneakAction;
    private InputAction  _interactAction;
    private InputAction  _hideAction;

    private InputAction _processAction;
    private readonly Collider[] _overlapOverflow = new Collider[192];
    private Vector3 _facing;
    private float _interactUntil = -1f;
    private bool _waitForMovementRelease;
    private bool _waitForSprintRelease;
    private bool _waitForProcessRelease;
    private IInteractable _primaryTarget;
    private Collider _primaryCollider;
    private IManualWorkTarget _processingTarget;
    private Collider _processingCollider;
    private InteractionMarker _marker;

    public Vector3 PlanarVelocity => Vector3.ProjectOnPlane(_rb.linearVelocity, Vector3.up);
    public bool GameplayInputAvailable => isActiveAndEnabled && !_isLocked && !_isHiding && !_isInDialogue
        && !ModalPause.WasBlockedThisFrame && GameManager.Instance?.IsWorldAvailable == true;
    public bool UsesGamepad => _playerInput?.currentControlScheme == "Gamepad";

    void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _animator = GetComponent<Animator>();
        if (_animator != null)
            foreach (var parameter in _animator.parameters)
                if (parameter.nameHash == ChoppingHash && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    _hasChoppingParameter = true;
                    break;
                }
        _rb.constraints = RigidbodyConstraints.FreezeRotation;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        _playerInput = GetComponent<PlayerInput>();
        _facing = transform.forward;
    }

    void Start()
    {
        if (_playerInput != null && _playerInput.currentActionMap == null)
            _playerInput.SwitchCurrentActionMap("Player");
        _moveAction = FindAction("Move");
        _sprintAction = FindAction("Sprint");
        _sneakAction = FindAction("Sneak");
        _interactAction = FindAction("Interact");
        _hideAction = FindAction("Hide");
        _processAction = FindAction("Process");
    }

    public InputAction FindAction(string name) => _playerInput?.actions?.FindAction("Player/" + name);

    public static bool ActionPressed(string name)
    {
        var player = GameManager.Instance?.playerTransform;
        return player != null && player.TryGetComponent(out PlayerController controller)
            && controller.FindAction(name)?.WasPressedThisFrame() == true;
    }

    public static bool CancelPressed() =>
        ActionPressed("Pause")
        || Keyboard.current?.escapeKey.wasPressedThisFrame == true
        || Gamepad.current?.buttonEast.wasPressedThisFrame == true;

    public static bool ActiveUsesGamepad()
    {
        var player = GameManager.Instance?.playerTransform;
        return player != null && player.TryGetComponent(out PlayerController controller) && controller.UsesGamepad;
    }

    void Update()
    {
        bool openingOverlay = ActionPressed("Inventory") || ActionPressed("RecipeBook") || ActionPressed("Pause")
            || GameManager.Instance?.currentPhase == GamePhase.Day && ActionPressed("Shop");
        if (ModalPause.WasBlockedThisFrame || _isInDialogue || GameManager.Instance?.IsWorldAvailable != true
            || openingOverlay)
        {
            ClearInput();
            return;
        }

        if (_hideAction?.WasPressedThisFrame() == true) ToggleHide();
        if (_isLocked || _isHiding)
        {
            ClearInput();
            return;
        }

        var raw = _moveAction?.ReadValue<Vector2>() ?? Vector2.zero;
        var stick = _moveAction?.activeControl as UnityEngine.InputSystem.Controls.StickControl;
        if (stick != null) raw = stick.ReadUnprocessedValue();
        float magnitude = raw.magnitude;
        if (magnitude <= analogDeadZone) _waitForMovementRelease = false;
        float strength = Mathf.InverseLerp(analogDeadZone, 1f, magnitude);
        _moveInput = _waitForMovementRelease ? Vector3.zero : new Vector3(raw.x, 0f, raw.y).normalized * strength;
        if (_moveInput.sqrMagnitude > 0.001f) _facing = _moveInput.normalized;

        if (_sneakAction?.WasPressedThisFrame() == true) _isSneaking = !_isSneaking;
        bool sprintHeld = _sprintAction?.IsPressed() == true;
        if (!sprintHeld) _waitForSprintRelease = false;
        _isSprinting = !_isSneaking && !_waitForSprintRelease && Stamina > 0.05f
            && _moveInput.sqrMagnitude > 0.01f && sprintHeld;
        float dread = Mathf.InverseLerp(60f, 100f, StoryManager.Instance?.Paranoia ?? 0f);
        Stamina = Mathf.Clamp01(Stamina + (_isSprinting ? -0.3f - 0.06f * dread : 0.22f - 0.03f * dread) * Time.deltaTime);

        if (_interactAction?.WasPressedThisFrame() == true) _interactUntil = Time.unscaledTime + inputBuffer;
        RefreshInteractionTargets();
        if (Time.unscaledTime <= _interactUntil) TryInteract();
        UpdateAnimator();
    }

    void FixedUpdate()
    {
        if (!GameplayInputAvailable)
        {
            StopPlanarMovement();
            return;
        }

        float speed = moveSpeed * (_isSneaking ? sneakMultiplier : _isSprinting ? sprintMultiplier : 1f);
        Vector3 target = _moveInput * speed;
        Vector3 current = PlanarVelocity;
        if (target.sqrMagnitude > 0.001f && Vector3.Dot(current, target) < 0f)
            current -= Vector3.Project(current, target);
        float rate = target.sqrMagnitude < current.sqrMagnitude ? deceleration : acceleration;
        _rb.linearVelocity = Vector3.MoveTowards(current, target, rate * Time.fixedDeltaTime)
            + Vector3.up * _rb.linearVelocity.y;

        if (_moveInput.sqrMagnitude > 0.001f)
        {
            var rotation = Quaternion.LookRotation(_facing, Vector3.up);
            _rb.MoveRotation(Quaternion.RotateTowards(_rb.rotation, rotation, rotationSpeed * Time.fixedDeltaTime));
        }
    }

    void OnDisable() => ClearInput();

    private void StopPlanarMovement()
    {
        if (_rb != null && !_rb.isKinematic) _rb.linearVelocity = Vector3.up * _rb.linearVelocity.y;
    }

    private void ClearInput()
    {
        _waitForMovementRelease = (_moveAction?.ReadValue<Vector2>() ?? Vector2.zero).magnitude > analogDeadZone;
        _waitForSprintRelease = _sprintAction?.IsPressed() == true;
        _waitForProcessRelease = _processAction?.IsPressed() == true;
        _moveInput = Vector3.zero;
        _isSprinting = false;
        _interactUntil = -1f;
        SetProcessingTarget(null);
        _primaryTarget = null;
        _primaryCollider = null;
        _processingCollider = null;
        CurrentPrompt = "";
        _marker?.Hide();
        StopPlanarMovement();
        UpdateAnimator();
    }

    public void SetDialogueLock(bool locked)
    {
        _isInDialogue = locked;
        if (locked) ClearInput();
    }

    void UpdateAnimator()
    {
        if (_animator == null) return;
        _animator.SetFloat(SpeedHash, GameplayInputAvailable ? PlanarVelocity.magnitude / Mathf.Max(0.01f, moveSpeed) : 0f);
        _animator.SetBool(SneakingHash, _isSneaking);
        _animator.SetBool(HidingHash, _isHiding);
        _animator.SetBool(CarryingHash, HeldIngredient != null || HeldPlate != null);
        UpdateChoppingPose();
    }

    private void UpdateChoppingPose()
    {
        if (_hasChoppingParameter)
            _animator.SetBool(ChoppingHash, GameplayInputAvailable
                && _processingTarget is CookingStation station && station.IsProcessingManually(this));
    }

    private void RefreshInteractionTargets()
    {
        bool processHeld = _processAction?.IsPressed() == true;
        if (!processHeld) _waitForProcessRelease = false;
        FindInteraction(_primaryTarget, false, out var primary, out var primaryCollider);
        FindInteraction(_processingTarget as IInteractable, true, out var processing, out var processCollider);
        _primaryTarget = primary;
        _primaryCollider = primaryCollider;
        _processingCollider = processCollider;
        SetProcessingTarget(processHeld && !_waitForProcessRelease ? processing as IManualWorkTarget : null);
    }

    void LateUpdate()
    {
        if (!GameplayInputAvailable) { ClearInput(); return; }
        RefreshInteractionTargets();
        _processingTarget?.StartManualWork(this);
        _processingTarget?.AdvanceManualWork(this, Time.deltaTime);
        UpdateChoppingPose();

        bool processHeld = _processAction?.IsPressed() == true && !_waitForProcessRelease;
        var primary = _primaryTarget;
        var processing = _processingTarget as IInteractable ?? (FindManualCandidate());
        string primaryPrompt = primary?.Prompt(this) ?? "";
        if (UsesGamepad)
        {
            if (primaryPrompt.StartsWith("E  "))
                primaryPrompt = "South  " + primaryPrompt.Substring(3);
            else if (primaryPrompt.StartsWith("E / "))
                primaryPrompt = "South / " + primaryPrompt.Substring(4);
        }
        string processPrompt = processing is IManualWorkTarget work ? work.ManualWorkPrompt(this) : "";
        CurrentPrompt = processHeld && processing != null && !ReferenceEquals(processing, primary) || primary == null
            ? processPrompt : ReferenceEquals(processing, primary) && processPrompt.Length > 0
                ? (primaryPrompt.Contains("Hold ") ? primaryPrompt : primaryPrompt + "  /  " + processPrompt) : primaryPrompt;
        var highlighted = (primary == null || processHeld && processing != null) ? (_processingCollider != null ? _processingCollider : _primaryCollider)
            : primary.CanExecute(this) ? _primaryCollider : null;
        if (highlighted == null) { _marker?.Hide(); return; }
        if (_marker == null) _marker = InteractionMarker.Create(transform);
        _marker.Show(highlighted, transform.position);
    }

    private IInteractable FindManualCandidate()
    {
        FindInteraction(_processingTarget as IInteractable, true, out var manual, out var col);
        if (manual != null) _processingCollider = col;
        return manual;
    }

    private void SetProcessingTarget(IManualWorkTarget target)
    {
        if (ReferenceEquals(_processingTarget, target)) return;
        _processingTarget?.StopManualWork(this);
        _processingTarget = target;
        _processingTarget?.StartManualWork(this);
    }

    public string CurrentPrompt { get; private set; } = "";

    public void TryInteract()
    {
        if (!GameplayInputAvailable || _primaryTarget == null) return;
        FindInteraction(_primaryTarget, false, out var validated, out _);
        if (!ReferenceEquals(validated, _primaryTarget) || !validated.CanExecute(this)
            || (_processingTarget != null && !ReferenceEquals(_processingTarget, validated))) return;
        _interactUntil = -1f;
        validated.Interact(this);
    }

    private void FindInteraction(IInteractable previous, bool manualWork, out IInteractable candidate, out Collider selected)
    {
        candidate = null;
        selected = null;
        int mask = interactableLayer == 0 ? ~0 : interactableLayer.value;
        Vector3 origin = transform.position + Vector3.up * 0.85f;
        var hits = _interactHits;
        int hitCount = Physics.OverlapSphereNonAlloc(origin, interactRange, hits, mask, QueryTriggerInteraction.Collide);
        if (hitCount == hits.Length)
        {
            hits = _overlapOverflow;
            hitCount = Physics.OverlapSphereNonAlloc(origin, interactRange, hits, mask, QueryTriggerInteraction.Collide);
        }

        float minimumFacing = Mathf.Cos(interactionHalfAngle * Mathf.Deg2Rad);
        float best = float.PositiveInfinity;
        int bestId = int.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            var hit = hits[i];
            if (hit.transform.IsChildOf(transform)) continue;
            var target = hit.GetComponentInParent<IInteractable>();
            if (target is not MonoBehaviour behaviour || !behaviour.isActiveAndEnabled) continue;
            if (manualWork ? target is not IManualWorkTarget work || !work.CanWorkManually(this) : !target.CanInteract(this))
                continue;

            Vector3 contact = InteractionContact(hit, origin);
            if ((contact - origin).sqrMagnitude > interactRange * interactRange) continue;

            Vector3 scorePoint = contact;
            if (target is IInteractionAnchored anchored && anchored.InteractionAnchor != null
                && hit.bounds.extents.x <= 0.65f && hit.bounds.extents.z <= 0.65f)
            {
                Vector3 anchorPos = anchored.InteractionAnchor.position;
                if ((anchorPos - origin).magnitude <= interactRange + 0.35f)
                    scorePoint = anchorPos;
            }

            Vector3 offset = scorePoint - origin;
            var planar = Vector3.ProjectOnPlane(offset, Vector3.up);
            if (planar.sqrMagnitude < 0.0001f)
                planar = Vector3.ProjectOnPlane(hit.bounds.center - origin, Vector3.up);
            float facing = planar.sqrMagnitude < 0.0001f ? 1f : Vector3.Dot(_facing, planar.normalized);
            if (facing < minimumFacing) continue;

            float score = Vector3.Distance(origin, scorePoint) + (1f - facing) * 0.8f;
            if (!manualWork)
            {
                if (!target.CanExecute(this)) score += interactRange + 2.5f;
                else if (target is IContextualInteractable contextual) score += contextual.ContextualPriorityBonus(this);
            }
            if (ReferenceEquals(target, previous) && (manualWork || target.CanExecute(this)))
                score -= targetHysteresis;

            int id = behaviour.GetInstanceID();
            if (score > best || (score == best && id >= bestId) || IsOccluded(origin, scorePoint, behaviour.transform)) continue;
            best = score;
            bestId = id;
            candidate = target;
            selected = hit;
        }
    }

    internal bool CanReachInteraction(Collider collider, Transform target)
    {
        if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy
            || (interactableLayer.value != 0 && (interactableLayer.value & (1 << collider.gameObject.layer)) == 0))
            return false;
        Vector3 origin = transform.position + Vector3.up * 0.85f;
        Vector3 contact = InteractionContact(collider, origin);
        return (contact - origin).sqrMagnitude <= interactRange * interactRange
            && !IsOccluded(origin, contact, target);
    }

    private static Vector3 InteractionContact(Collider collider, Vector3 origin) =>
        collider is MeshCollider mesh && !mesh.convex ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin);

    // Layer names are fixed for a session. Avoid allocating a params array per candidate.
    private int _obstacleMask;

    private bool IsOccluded(Vector3 origin, Vector3 contact, Transform target)
    {
        if (_obstacleMask == 0) _obstacleMask = ~LayerMask.GetMask("Player", "Ignore Raycast", "Interactable");
        // Only solid walls/obstacles should occlude, not neighboring countertops/stations on Interactable.
        return Physics.Linecast(origin, contact + Vector3.up * 0.05f, out var hit, _obstacleMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(target) && !hit.transform.IsChildOf(transform);
    }

    public void ResetPhaseInput()
    {
        _isHiding = false;
        _isSneaking = false;
        _facing = _rb.rotation * Vector3.forward;
        ClearInput();
    }

    public void ToggleHide()
    {
        _isHiding = !_isHiding;
        if (_isHiding)
        {
            int mask = interactableLayer == 0 ? ~0 : interactableLayer.value;
            int hitsCount = Physics.OverlapSphereNonAlloc(transform.position, interactRange, _interactHits, mask);
            for (int i = 0; i < hitsCount; i++)
                _interactHits[i].GetComponent<CookingStation>()?.HideIngredient();
        }
    }

    public void FreezeMovement(float duration)
    {
        if (_freezeCoroutine != null) StopCoroutine(_freezeCoroutine);
        _freezeCoroutine = StartCoroutine(FreezeRoutine(duration));
    }

    private System.Collections.IEnumerator FreezeRoutine(float duration)
    {
        _isLocked = true;
        yield return new WaitForSeconds(duration);
        _isLocked        = false;
        _freezeCoroutine = null;
    }

    public bool IsHiding   => _isHiding;
    public bool IsSneaking  => _isSneaking;
    public bool IsSprinting => _isSprinting;
    public bool IsMoving    => GameplayInputAvailable && PlanarVelocity.sqrMagnitude > 0.04f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public bool IsInputLocked => _isLocked || _isInDialogue || _isHiding || ModalPause.IsPaused
        || GameManager.Instance?.IsWorldAvailable != true;
#endif

    // ── Ингредиент ──────────────────────────────────────────────
    public void GiveIngredient(IngredientData definition) => GiveIngredient(new IngredientPortion(definition));

    public void GiveIngredient(IngredientPortion portion) => TryReceiveIngredient(portion);

    public bool TryReceiveIngredient(IngredientPortion portion)
    {
        if (portion.definition == null || HeldPlate != null || HeldIngredient != null) return false;
        _heldPortion = portion;
        UpdateHoldVisual();
        AudioManager.Instance?.PlayAt("ingredient_pickup", transform.position);
        return true;
    }

    public IngredientData TakeIngredient() => TakePortion().definition;

    public IngredientPortion TakePortion()
    {
        var portion = _heldPortion;
        _heldPortion = default;
        UpdateHoldVisual();
        return portion;
    }

    public void GivePlate(Plate plate) => TryGivePlate(plate);

    public bool TryGivePlate(Plate plate) => TryReceivePlate(plate, null);

    internal bool TryReceivePlate(Plate plate, MonoBehaviour previousOwner)
    {
        if (plate == null || HeldPlate != null || HeldIngredient != null || holdAnchor == null
            || !plate.TryMove(previousOwner, this, holdAnchor)) return false;
        HeldPlate = plate;
        UpdateHoldVisual();
        return true;
    }

    internal bool TryPlaceHeldPlate(MonoBehaviour receiver, Transform anchor)
    {
        if (HeldPlate == null || !HeldPlate.TryMove(this, receiver, anchor)) return false;
        HeldPlate = null;
        UpdateHoldVisual();
        return true;
    }

    public Plate TakePlate()
    {
        var plate = HeldPlate;
        if (plate == null || !plate.Release(this, true)) return null;
        HeldPlate = null;
        UpdateHoldVisual();
        return plate;
    }

    internal bool RemoveHeldPlate(Plate expected)
    {
        if (expected == null || HeldPlate != expected) return false;
        HeldPlate = null;
        expected.Remove();
        UpdateHoldVisual();
        return true;
    }

    void UpdateHoldVisual()
    {
        // 1. Уничтожаем старый визуал ингредиента
        if (_currentIngredientVisual != null)
        {
            _currentIngredientVisual.SetActive(false);
            Destroy(_currentIngredientVisual);
            _currentIngredientVisual = null;
        }

        // 2. Создаём новый визуал, если игрок держит ингредиент
        if (_heldIngredient != null && holdAnchor != null)
        {
            // Если у ингредиента есть своя модель — используем её, иначе общий префаб
            GameObject model = _heldPortion.VisualModel;
            GameObject prefabToSpawn = model != null ? model : ingredientVisualPrefab;

            if (prefabToSpawn != null)
            {
                if (_heldPortion.VisualUsesWorldUnits && model != null)
                {
                    _currentIngredientVisual = FoodPresentation.Spawn(prefabToSpawn, holdAnchor,
                        holdAnchor.position + Vector3.up * 0.025f, FoodPresentation.Upright(transform.forward));
                    FoodPresentation.ApplyPortionState(_currentIngredientVisual, _heldPortion);
                    return;
                }

                _currentIngredientVisual = Instantiate(prefabToSpawn, holdAnchor);
                _currentIngredientVisual.transform.localPosition = _heldIngredient.playerHoldOffset;
                _currentIngredientVisual.transform.localRotation = Quaternion.Euler(_heldIngredient.playerHoldRotation);
                // Делим на 100 для коррекции масштаба моделей
                _currentIngredientVisual.transform.localScale    = Vector3.one * (_heldIngredient.visualScale);

                // Настраиваем визуал только если используем общий префаб (спрайтовый)
                if (prefabToSpawn == ingredientVisualPrefab)
                {
                    // Поддержка 2D-спрайтов
                    var sr = _currentIngredientVisual.GetComponent<SpriteRenderer>();
                    if (sr != null && _heldIngredient.sprite != null)
                        sr.sprite = _heldIngredient.sprite;

                    // Поддержка UI-Image (Canvas в world-space)
                    var img = _currentIngredientVisual.GetComponentInChildren<UnityEngine.UI.Image>();
                    if (img != null && _heldIngredient.sprite != null)
                        img.sprite = _heldIngredient.sprite;
                }

                // ОТКЛЮЧАЕМ ФИЗИКУ ДЛЯ ПРЕДМЕТА В РУКАХ
                foreach (var col in _currentIngredientVisual.GetComponentsInChildren<Collider>())
                    col.enabled = false;
                var rb = _currentIngredientVisual.GetComponent<Rigidbody>();
                if (rb != null) rb.isKinematic = true;
                FoodPresentation.ApplyPortionState(_currentIngredientVisual, _heldPortion);
            }
        }
        // Тарелка уже привязана через SetParent в GivePlate / TakePlate — ничего дополнительного не нужно.
    }

    public void ClearHandsForNight()
    {
        if (HeldIngredient != null)
        {
            var portion = TakePortion();
            if (!portion.ruined) PlayerEconomy.Instance?.AddIngredient(portion);
        }
        if (HeldPlate == null) return;
        var plate = HeldPlate;
        plate.ReturnToInventory();
        if (!plate.IsDispensed && plate.HomeCounter != null && plate.HomeCounter.TryReturnHomePlate(this, plate))
            return;
        RemoveHeldPlate(plate);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        var origin = transform.position + Vector3.up * 0.65f;
        var facing = Application.isPlaying ? _facing : transform.forward;
        Gizmos.DrawWireSphere(origin, interactRange);
        Gizmos.DrawRay(origin, Quaternion.Euler(0f, interactionHalfAngle, 0f) * facing * interactRange);
        Gizmos.DrawRay(origin, Quaternion.Euler(0f, -interactionHalfAngle, 0f) * facing * interactRange);
    }
}

public interface IInteractable
{
    void Interact(PlayerController player);
    bool CanInteract(PlayerController player) => true;
    bool CanExecute(PlayerController player) => true;
    string Prompt(PlayerController player) => $"E  {((MonoBehaviour)this).gameObject.name}";
}
