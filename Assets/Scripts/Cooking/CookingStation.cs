using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public enum StationProcessingMode { Automatic, Manual, Passive, Assembly }
public enum StationState { Empty, Loaded, Processing, Paused, Ready, Overcooked }

public class CookingStation : MonoBehaviour, IContextualInteractable, IInteractionAnchored, IManualWorkTarget
{
    public string stationName = "Cutting Board";
    public IngredientData.ProcessType stationType;
    [SerializeField] private StationProcessingMode processingMode;
    [SerializeField, Min(0.25f)] private float readyGraceSeconds = 5f;

    [Header("UI")]
    public WorldSpaceBar progressBar;
    public Vector3 progressBarOffset = new Vector3(0, 1.5f, 0);

    [Header("Events")]
    public UnityEvent<IngredientData> onIngredientPlaced;
    public UnityEvent<IngredientData> onIngredientReady;
    public UnityEvent onIngredientTaken;

    [Header("Visuals")]
    public Transform itemAnchor;
    public GameObject ingredientIconPrefab;
    [SerializeField] private Transform choppingKnife;

    private IngredientPortion _portion;
    private PlayerController _processor;
    private float _timer;
    private float _duration;
    private float _readyRemaining;
    private bool _warned;
    private float _nextChop;
    private bool _ingredientHidden;
    private AudioManager.LoopHandle _cookingLoop;
    private GameObject _currentVisual;
    private Vector3 _visualRestPosition;
    private float _placementTime;
    private Vector3 _knifeRestPosition;
    private ParticleSystem _particles;
    private Collider _cachedCollider;
    private GameObject _grimeOverlay;
    private float _dirtLevel;
    private bool _unsafeSoiled;
    private float _cleanProgress;
    private float _nextCleanAudio;
    private float _nextCleanClick;

    public StationProcessingMode ProcessingMode => processingMode != StationProcessingMode.Automatic
        ? processingMode : stationType switch
        {
            IngredientData.ProcessType.Chop => StationProcessingMode.Manual,
            IngredientData.ProcessType.None => StationProcessingMode.Assembly,
            _ => StationProcessingMode.Passive
        };

    public StationState State { get; private set; }
    public IngredientData CurrentIngredient => _portion.definition;
    public bool IsUnsafe => CurrentIngredient != null && _portion.IsUnsafe;
    public bool IsCooking => State == StationState.Processing;
    public bool IsReady => State == StationState.Ready;
    public float CookProgress => _duration > 0f ? Mathf.Clamp01(1f - _timer / _duration) : 0f;
    public float DirtLevel => _dirtLevel;
    public bool IsDirty => _dirtLevel >= 0.35f;
    public bool IsUnsafeSurface => _unsafeSoiled;
    public Transform InteractionAnchor => itemAnchor != null ? itemAnchor : transform;

    private static bool IsDay => GameManager.Instance?.currentPhase == GamePhase.Day;
    private bool CanCollect => _processor == null && (State is StationState.Ready or StationState.Overcooked
        || ProcessingMode == StationProcessingMode.Manual && CurrentIngredient != null);
    private bool CanClean(PlayerController player) => IsDay && State == StationState.Empty && IsDirty
        && player != null && player.HeldPlate == null && player.HeldIngredient == null;

    void Start()
    {
        _cachedCollider = GetComponentInChildren<Collider>();
        if (progressBar == null)
        {
            var bar = new GameObject($"{stationName}_Bar");
            bar.transform.SetParent(transform, true);
            bar.transform.position = transform.position + progressBarOffset;
            progressBar = bar.AddComponent<WorldSpaceBar>();
        }
        if (choppingKnife != null) _knifeRestPosition = choppingKnife.localPosition;
        RefreshVisual();
        RefreshDirtVisual();
    }

    public bool CanInteract(PlayerController player)
    {
        if (!IsDay || player == null) return false;
        if (player.HeldPlate != null)
            return State == StationState.Ready && player.HeldPlate.CanAccept(_portion);
        if (player.HeldIngredient != null) return CanPlace(player.HeldPortion);
        return CanCollect || CanClean(player);
    }

    public float ContextualPriorityBonus(PlayerController player)
    {
        if (!IsDay || player == null) return 0f;
        if (player.HeldPlate != null)
            return State == StationState.Ready && player.HeldPlate.CanAccept(_portion) ? -0.55f : 0f;
        if (player.HeldIngredient != null)
            return CanPlace(player.HeldPortion) ? -0.55f : 0f;
        if (State == StationState.Ready) return -0.60f;
        if (State == StationState.Overcooked) return -0.45f;
        if (ProcessingMode == StationProcessingMode.Manual && CurrentIngredient != null) return -0.20f;
        return CanClean(player) ? -0.18f : 0f;
    }

    public bool CanProcessManually(PlayerController player) => IsDay
        && ProcessingMode == StationProcessingMode.Manual
        && State is StationState.Loaded or StationState.Paused or StationState.Processing
        && player.HeldIngredient == null && player.HeldPlate == null;

    public bool CanWorkManually(PlayerController player) => CanProcessManually(player) || CanClean(player);

    public string ManualWorkPrompt(PlayerController player) =>
        CanProcessManually(player)
            ? ProcessPrompt(player)
            : $"Hold {(player.UsesGamepad ? "West" : "Space")} to clean · {Mathf.RoundToInt(_cleanProgress * 100f)}%";

    public void StartManualWork(PlayerController player)
    {
        if (CanProcessManually(player)) StartManualProcessing(player);
    }

    public void StopManualWork(PlayerController player)
    {
        StopManualProcessing(player);
        if (State == StationState.Empty) RefreshCleaningBar();
    }

    public void AdvanceManualWork(PlayerController player, float delta)
    {
        if (CanProcessManually(player)) AdvanceManualProcessing(player, delta);
        else if (CanClean(player)) AdvanceCleaning(delta / 1.6f);
    }

    public string ProcessPrompt(PlayerController player) =>
        $"Hold {(player.UsesGamepad ? "West" : "Space")} to chop · {Mathf.RoundToInt(CookProgress * 100f)}%";

    public string Prompt(PlayerController player)
    {
        if (player.HeldIngredient != null) return $"E  Place on {stationName}";
        if (State == StationState.Overcooked) return "E  Clear ruined food";
        if (IsReady) return $"E  Collect {CurrentIngredient.ingredientName}";
        if (CurrentIngredient != null) return $"E  Take back {CurrentIngredient.ingredientName}";
        if (CanClean(player)) return $"E / Hold {(player.UsesGamepad ? "West" : "Space")}  Clean {stationName}";
        return "";
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        if (player.HeldPlate != null)
        {
            player.HeldPlate.TryAddTransferredIngredient(_portion, ClearSlot);
        }
        else if (player.HeldIngredient != null)
        {
            Load(player.TakePortion());
        }
        else if (CanCollect)
        {
            if (player.TryReceiveIngredient(_portion)) ClearSlot();
        }
        else if (CanClean(player) && Time.unscaledTime >= _nextCleanClick)
        {
            _nextCleanClick = Time.unscaledTime + 0.12f;
            AdvanceCleaning(0.38f);
        }
    }

    private bool CanPlace(IngredientPortion portion) => State == StationState.Empty && portion.definition != null
        && ProcessingMode != StationProcessingMode.Assembly && stationType != IngredientData.ProcessType.None
        && portion.definition.requiredProcess == stationType && portion.processed == IngredientData.ProcessType.None
        && !portion.ruined;

    public bool PlaceIngredient(IngredientPortion portion)
    {
        if (!CanPlace(portion)) return false;
        Load(portion);
        return true;
    }

    private void Load(IngredientPortion portion)
    {
        _portion = portion;
        _ingredientHidden = false;
        _cleanProgress = 0f;
        float seconds = portion.definition.processingSeconds;
        if (stationType == IngredientData.ProcessType.Chop)
            seconds = KitchenSupplies.ChopDuration(seconds);
        _duration = Mathf.Max(0.25f, seconds);
        _timer = _duration;
        _nextChop = 0.08f;
        _warned = false;
        State = StationState.Loaded;
        RefreshVisual();
        _placementTime = 0.13f;
        if (ProcessingMode == StationProcessingMode.Passive)
        {
            State = StationState.Processing;
            PlayCookingAudio();
            BeginPassiveParticles(false);
        }
        else AudioManager.Instance?.PlayAt("ingredient_add", transform.position);
        onIngredientPlaced?.Invoke(portion.definition);
    }

    internal bool IsProcessingManually(PlayerController player) =>
        State == StationState.Processing && ReferenceEquals(_processor, player);

    internal void StartManualProcessing(PlayerController player)
    {
        if (!CanProcessManually(player) || _processor != null) return;
        _processor = player;
        State = StationState.Processing;
    }

    internal void StopManualProcessing(PlayerController player)
    {
        if (!ReferenceEquals(_processor, player)) return;
        _processor = null;
        if (IsCooking) State = StationState.Paused;
        ResetKnife();
    }

    internal void AdvanceManualProcessing(PlayerController player, float delta)
    {
        if (!ReferenceEquals(_processor, player) || State != StationState.Processing || delta <= 0f) return;
        AdvanceTimer(delta);
        if (!IsCooking) return;
        _nextChop -= delta;
        if (choppingKnife != null)
        {
            float lift = Mathf.Clamp01(_nextChop / 0.30f);
            Vector3 liftInWorld = Vector3.up * (0.15f * lift);
            choppingKnife.localPosition = _knifeRestPosition
                + choppingKnife.parent.InverseTransformVector(liftInWorld);
        }
        if (_nextChop > 0f) return;
        _nextChop += 0.30f;
        AudioManager.Instance?.PlayAt("chop", FeedbackPosition);
        var particles = GetParticles();
        particles.Emit(new ParticleSystem.EmitParams { startColor = new Color(0.75f, 0.68f, 0.46f), startSize = 0.045f }, 3);
    }

    void Update()
    {
        if (ModalPause.IsPaused) return;
        if (_placementTime > 0f && _currentVisual != null)
        {
            _placementTime = Mathf.Max(0f, _placementTime - Time.deltaTime);
            var parent = _currentVisual.transform.parent;
            _currentVisual.transform.localPosition = _visualRestPosition
                + parent.InverseTransformVector(Vector3.up * (_placementTime * 0.55f));
        }
        if (!IsDay || ProcessingMode != StationProcessingMode.Passive) return;
        if (IsCooking) AdvanceTimer(Time.deltaTime);
        else if (IsReady)
        {
            _readyRemaining -= Time.deltaTime;
            if (_readyRemaining <= 0f) Overcook();
            else if (_readyRemaining <= 2.0f)
            {
                if (!_warned)
                {
                    _warned = true;
                    AudioManager.Instance?.PlayAt("warning", FeedbackPosition);
                }
                float blink = Mathf.PingPong(Time.time * 5f, 1f);
                progressBar?.SetColor(Color.Lerp(new Color(0.95f, 0.52f, 0.16f), new Color(0.95f, 0.22f, 0.14f), blink));
            }
        }
    }

    private void AdvanceTimer(float delta)
    {
        _timer = Mathf.Max(0f, _timer - delta);
        progressBar?.UpdateProgress(CookProgress);
        if (_timer > 0f) return;

        State = StationState.Ready;
        _processor = null;
        ResetKnife();
        StopCookingFeedback();
        float grace = CurrentIngredient.overcookGraceSeconds;
        if (CurrentIngredient.cookedVersion != null) _portion.definition = CurrentIngredient.cookedVersion;
        _portion.processed = stationType;
        _readyRemaining = Mathf.Max(0.25f, grace > 0f ? grace : readyGraceSeconds);
        AddDirt(_portion.IsUnsafe ? 0.55f : 0.25f, _portion.IsUnsafe);
        if (_portion.IsUnsafe) StoryManager.Instance?.SoilKitchen(3);
        RefreshVisual();
        _placementTime = 0f;
        if (ProcessingMode == StationProcessingMode.Passive) BeginReadySteam();
        StoryManager.Instance?.RecordPreparation();
        AudioManager.Instance?.PlayAt("cook_done", transform.position);
        onIngredientReady?.Invoke(CurrentIngredient);
    }

    private void Overcook()
    {
        _portion.ruined = true;
        AddDirt(1f, true);
        StoryManager.Instance?.SoilKitchen(8);
        State = StationState.Overcooked;
        progressBar?.SetColor(new Color(0.77f, 0.25f, 0.15f));
        RefreshVisual();
        AudioManager.Instance?.PlayAt("warning", transform.position);
        NotificationManager.Instance?.ShowCustom($"{CurrentIngredient.ingredientName} is ruined.", Color.yellow);
        BeginPassiveParticles(true);
    }

    public void StoreRemainingIngredient()
    {
        if (CurrentIngredient != null && !_portion.ruined) PlayerEconomy.Instance?.AddIngredient(_portion);
        ResetStation();
    }

    public void ResetStation()
    {
        StopAllCoroutines();
        ClearSlot();
    }

    private void ClearSlot()
    {
        _processor = null;
        ResetKnife();
        StopCookingFeedback();
        _portion = default;
        State = StationState.Empty;
        _duration = _timer = _placementTime = 0f;
        _ingredientHidden = false;
        progressBar?.ResetColor();
        progressBar?.UpdateProgress(0f);
        RefreshVisual();
        RefreshCleaningBar();
        onIngredientTaken?.Invoke();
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
        if (!IsDirty || State != StationState.Empty) return;
        _cleanProgress = Mathf.Clamp01(_cleanProgress + amount);
        RefreshCleaningBar();
        if (Time.time >= _nextCleanAudio)
        {
            _nextCleanAudio = Time.time + 0.35f;
            AudioManager.Instance?.PlayAt("ingredient_pickup", FeedbackPosition);
        }
        if (_cleanProgress < 1f) return;

        _dirtLevel = 0f;
        _unsafeSoiled = false;
        _cleanProgress = 0f;
        RefreshDirtVisual();
        progressBar?.ResetColor();
        progressBar?.UpdateProgress(0f);
        var particles = GetParticles();
        particles.Emit(new ParticleSystem.EmitParams { startColor = new Color(0.72f, 0.95f, 0.96f), startSize = 0.06f }, 6);
        StoryManager.Instance?.RestoreHygiene(6);
        KitchenMess.EmitCleanSparkle(FeedbackPosition);
        InspectorAI.Current?.NotifyPlayerCleaned(transform.position, 6f);
        NotificationManager.Instance?.ShowCustom($"{stationName} cleaned  /  +6 Hygiene", new Color(0.75f, 0.94f, 0.85f));
    }

    private void RefreshCleaningBar()
    {
        if (State != StationState.Empty || _cleanProgress <= 0f) return;
        progressBar?.SetColor(new Color(0.32f, 0.84f, 0.88f));
        progressBar?.UpdateProgress(_cleanProgress);
    }

    private void RefreshDirtVisual() =>
        KitchenMess.UpdateSurfaceGrime(ref _grimeOverlay, transform, _cachedCollider, _dirtLevel, _unsafeSoiled);

    private void ResetKnife()
    {
        if (choppingKnife != null) choppingKnife.localPosition = _knifeRestPosition;
    }

    private void PlayCookingAudio()
    {
        var audio = AudioManager.Instance;
        audio?.PlayAt("cook_start", FeedbackPosition);
        _cookingLoop = audio?.PlayLoop(stationType == IngredientData.ProcessType.Fry ? "cooking_loop" : "boiling_loop", FeedbackPosition);
    }

    private void StopCookingFeedback()
    {
        _cookingLoop?.Dispose();
        _cookingLoop = null;
        if (_particles != null) _particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private Vector3 FeedbackPosition => itemAnchor != null ? itemAnchor.position
        : TryGetComponent<Collider>(out var collider) ? new Vector3(collider.bounds.center.x, collider.bounds.max.y, collider.bounds.center.z)
        : transform.position + Vector3.up * 0.8f;

    private ParticleSystem GetParticles()
    {
        if (_particles != null) return _particles;
        var go = new GameObject("Cooking particles");
        go.SetActive(false);
        go.transform.SetParent(transform, true);
        go.transform.position = FeedbackPosition;
        _particles = go.AddComponent<ParticleSystem>();
        var main = _particles.main;
        main.playOnAwake = false;
        main.startLifetime = 0.45f;
        main.startSpeed = 0.25f;
        main.startSize = 0.10f;
        main.maxParticles = 20;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = _particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.18f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var emission = _particles.emission;
        emission.enabled = false;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("CookingParticles");
        go.SetActive(true);
        return _particles;
    }

    private void BeginPassiveParticles(bool smoke)
    {
        var particles = GetParticles();
        var main = particles.main;
        main.startColor = smoke ? new Color(0.23f, 0.21f, 0.19f, 0.72f) : new Color(0.8f, 0.83f, 0.81f, 0.35f);
        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = smoke ? 9f : 6f;
        particles.Play();
    }

    private void BeginReadySteam()
    {
        var particles = GetParticles();
        var main = particles.main;
        main.startColor = new Color(0.95f, 0.93f, 0.84f, 0.42f);
        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 3.5f;
        particles.Play();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (_processor != null) StopManualProcessing(_processor);
        StopCookingFeedback();
    }

    void RefreshVisual()
    {
        if (_currentVisual)
        {
            _currentVisual.SetActive(false);
            Destroy(_currentVisual);
        }
        _currentVisual = null;

        if (CurrentIngredient != null)
        {
            Transform anchor = itemAnchor != null ? itemAnchor : transform;
            
            GameObject model = _portion.VisualModel;
            GameObject prefab = model != null ? model : ingredientIconPrefab;

            if (prefab != null)
            {
                if (_portion.VisualUsesWorldUnits && model != null)
                {
                    _currentVisual = FoodPresentation.Spawn(prefab, anchor, FeedbackPosition,
                        FoodPresentation.Upright(transform.forward));
                    _visualRestPosition = _currentVisual.transform.localPosition;
                    FoodPresentation.ApplyPortionState(_currentVisual, _portion);
                    _currentVisual.SetActive(!_ingredientHidden);
                    return;
                }

                _currentVisual = Instantiate(prefab, anchor);
                foreach (var collider in _currentVisual.GetComponentsInChildren<Collider>()) collider.enabled = false;
                if (_currentVisual.TryGetComponent(out Rigidbody body)) body.isKinematic = true;
                
                Vector3 baseOffset = itemAnchor == null ? anchor.InverseTransformPoint(FeedbackPosition) : Vector3.zero;
                
                _currentVisual.transform.localPosition = baseOffset + CurrentIngredient.countertopOffset;
                _currentVisual.transform.localRotation = Quaternion.Euler(CurrentIngredient.countertopRotation);
                _currentVisual.transform.localScale = Vector3.one * (CurrentIngredient.visualScale * 0.01f);
                _visualRestPosition = _currentVisual.transform.localPosition;
                _currentVisual.SetActive(!_ingredientHidden);

                if (prefab == ingredientIconPrefab)
                {
                    var sr = _currentVisual.GetComponent<SpriteRenderer>();
                    if (sr != null && CurrentIngredient.sprite != null)
                        sr.sprite = CurrentIngredient.sprite;
                }

                FoodPresentation.ApplyPortionState(_currentVisual, _portion);
            }
        }
    }

    // ── Inspector helpers ──────────────────────────────────
    public void HideIngredient()
    {
        if (!IsUnsafe) return;
        _ingredientHidden = true;
        if (_currentVisual != null) _currentVisual.SetActive(false);
    }
    public void RevealIngredient() 
    {
        _ingredientHidden = false;
        if (_currentVisual != null) _currentVisual.SetActive(true);
    }
    public bool IsIngredientHidden => _ingredientHidden;

}
