using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public enum StationProcessingMode { Automatic, Manual, Passive, Assembly }
public enum StationState { Empty, Loaded, Processing, Paused, Ready, Overcooked }

public class CookingStation : MonoBehaviour, IInteractable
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
    private bool _storyProcessing;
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

    private static MaterialPropertyBlock _propBlock;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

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

    private bool CanProcessStory => stationType == IngredientData.ProcessType.Boil
        && StoryManager.Instance?.StoryBatchAvailable == true;
    private static bool IsDay => GameManager.Instance?.currentPhase == GamePhase.Day;
    private bool CanCollect => State is StationState.Ready or StationState.Overcooked
        || ProcessingMode == StationProcessingMode.Manual && CurrentIngredient != null;

    void Start()
    {
        if (progressBar == null)
        {
            var bar = new GameObject($"{stationName}_Bar");
            bar.transform.SetParent(transform, true);
            bar.transform.position = transform.position + progressBarOffset;
            progressBar = bar.AddComponent<WorldSpaceBar>();
        }
        if (choppingKnife != null) _knifeRestPosition = choppingKnife.localPosition;
        RefreshVisual();
    }

    public bool CanInteract(PlayerController player)
    {
        if (!IsDay || _storyProcessing) return false;
        if (player.HeldPlate != null)
            return State == StationState.Ready && player.HeldPlate.Contents.Count < player.HeldPlate.maxIngredients;
        if (player.HeldIngredient != null) return CanPlace(player.HeldPortion);
        return CanCollect || State == StationState.Empty && CanProcessStory;
    }

    public bool CanProcessManually(PlayerController player) => IsDay
        && ProcessingMode == StationProcessingMode.Manual
        && State is StationState.Loaded or StationState.Paused or StationState.Processing
        && !_storyProcessing && player.HeldIngredient == null && player.HeldPlate == null;

    public string ProcessPrompt(PlayerController player) =>
        $"Hold {(player.UsesGamepad ? "West" : "Space")} to chop · {Mathf.RoundToInt(CookProgress * 100f)}%";

    public string Prompt(PlayerController player)
    {
        if (player.HeldIngredient != null) return $"E  Place on {stationName}";
        if (State == StationState.Overcooked) return "E  Clear ruined food";
        if (IsReady) return $"E  Collect {CurrentIngredient.ingredientName}";
        if (CurrentIngredient != null) return $"E  Take back {CurrentIngredient.ingredientName}";
        return CanProcessStory ? "E  Finish the unmarked batch" : "";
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
        else if (CanProcessStory)
        {
            StartCoroutine(ProcessStory());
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
        _duration = Mathf.Max(0.25f, portion.definition.processingSeconds);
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
            float parentScale = Mathf.Max(0.001f, Mathf.Abs(choppingKnife.parent.lossyScale.y));
            choppingKnife.localPosition = _knifeRestPosition + Vector3.up * (0.15f * lift / parentScale);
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
            float worldScale = Mathf.Max(0.001f, Mathf.Abs(parent.lossyScale.y));
            _currentVisual.transform.localPosition = _visualRestPosition + Vector3.up * (_placementTime * 0.55f / worldScale);
        }
        if (!IsDay || _storyProcessing || ProcessingMode != StationProcessingMode.Passive) return;
        if (IsCooking) AdvanceTimer(Time.deltaTime);
        else if (IsReady)
        {
            _readyRemaining -= Time.deltaTime;
            if (_readyRemaining <= 0f) Overcook();
            else if (!_warned && _readyRemaining <= 1.5f)
            {
                _warned = true;
                progressBar?.SetColor(new Color(0.94f, 0.58f, 0.19f));
                AudioManager.Instance?.PlayAt("warning", FeedbackPosition);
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
        RefreshVisual();
        _placementTime = 0f;
        StoryManager.Instance?.RecordPreparation();
        AudioManager.Instance?.PlayAt("cook_done", transform.position);
        onIngredientReady?.Invoke(CurrentIngredient);
    }

    private void Overcook()
    {
        _portion.ruined = true;
        State = StationState.Overcooked;
        progressBar?.SetColor(new Color(0.77f, 0.25f, 0.15f));
        if (!_ingredientHidden && _currentVisual != null)
        {
            _propBlock ??= new MaterialPropertyBlock();
            foreach (var renderer in _currentVisual.GetComponentsInChildren<Renderer>())
            {
                renderer.GetPropertyBlock(_propBlock);
                var charred = new Color(0.23f, 0.17f, 0.12f);
                _propBlock.SetColor(BaseColorId, charred);
                _propBlock.SetColor(ColorId, charred);
                renderer.SetPropertyBlock(_propBlock);
            }
        }
        AudioManager.Instance?.PlayAt("warning", transform.position);
        NotificationManager.Instance?.ShowCustom($"{CurrentIngredient.ingredientName} is ruined.", Color.yellow);
        BeginPassiveParticles(true);
    }

    IEnumerator ProcessStory()
    {
        State = StationState.Processing;
        _storyProcessing = true;
        _duration = _timer = 6f;
        PlayCookingAudio();
        BeginPassiveParticles(false);
        while (_timer > 0f)
        {
            _timer -= Time.deltaTime;
            progressBar?.UpdateProgress(CookProgress);
            yield return null;
        }
        if (StoryManager.Instance?.TryProcessStoryBatch(PlayerEconomy.Instance) == true)
        {
            AudioManager.Instance?.Play("cook_done");
            NotificationManager.Instance?.ShowCustom("Unmarked batch added to your cupboard.", Color.yellow);
        }
        _storyProcessing = false;
        State = StationState.Empty;
        StopCookingFeedback();
        progressBar?.UpdateProgress(0f);
    }

    public void StoreRemainingIngredient()
    {
        if (CurrentIngredient != null && !_portion.ruined) PlayerEconomy.Instance?.AddIngredient(_portion);
        ResetStation();
    }

    public void ResetStation()
    {
        StopAllCoroutines();
        _storyProcessing = false;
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
        onIngredientTaken?.Invoke();
    }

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

    private void OnDisable()
    {
        StopAllCoroutines();
        if (_storyProcessing)
        {
            _storyProcessing = false;
            State = StationState.Empty;
        }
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
            
            GameObject prefab = CurrentIngredient.modelPrefab != null
                ? CurrentIngredient.modelPrefab
                : ingredientIconPrefab;

            if (prefab != null)
            {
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

                if (CurrentIngredient.tintColor != Color.white)
                {
                    if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                    foreach (var r in _currentVisual.GetComponentsInChildren<Renderer>())
                    {
                        r.GetPropertyBlock(_propBlock);
                        _propBlock.SetColor(BaseColorId, CurrentIngredient.tintColor);
                        _propBlock.SetColor(ColorId, CurrentIngredient.tintColor);
                        r.SetPropertyBlock(_propBlock);
                    }
                }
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
