using UnityEngine;
using UnityEngine.Events;
using System.Collections;

/// <summary>
/// Станция обработки (нарезка / жарка / варка).
/// Игрок кладёт ингредиент → идёт автоматический кук → забирает.
/// Если держит тарелку → готовый ингредиент ложится прямо на неё.
/// </summary>
public class CookingStation : MonoBehaviour, IInteractable
{
    [Header("Station")]
    public string stationName = "Cutting Board";
    public IngredientData.ProcessType stationType;

    [Header("UI")]
    public WorldSpaceBar progressBar;
    public Vector3       progressBarOffset = new Vector3(0, 1.2f, 0);

    [Header("Events")]
    public UnityEvent<IngredientData> onIngredientPlaced;
    public UnityEvent<IngredientData> onIngredientReady;
    public UnityEvent                 onIngredientTaken;

    // ── State ──────────────────────────────────────────────
    private IngredientPortion _portion;
    private bool _storyProcessing;
    public IngredientData CurrentIngredient => _portion.definition;
    public bool IsUnsafe => CurrentIngredient != null && _portion.IsUnsafe;
    public bool           IsCooking         { get; private set; }
    public bool           IsReady           { get; private set; }
    public float          CookProgress      => IsCooking ? Mathf.Clamp01(1f - (_timer / _duration)) : (IsReady ? 1f : 0f);

    [Header("Visuals")]
    public Transform itemAnchor;
    public GameObject ingredientIconPrefab;

    private GameObject _currentVisual;

    private static MaterialPropertyBlock _propBlock;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float _timer;
    private float _duration;
    private bool  _ingredientHidden;
    private AudioManager.LoopHandle _cookingLoop;

    // ── Init ───────────────────────────────────────────────
    void Start()
    {
        if (progressBar == null)
        {
            var go = new GameObject($"{stationName}_Bar");
            go.transform.position = transform.position + new Vector3(0, 1.5f, 0);
            go.transform.SetParent(transform, true);
            progressBar = go.AddComponent<WorldSpaceBar>();
        }
        else
        {
            progressBar.transform.SetParent(null, true);
            progressBar.transform.position = transform.position + new Vector3(0, 1.5f, 0);
            progressBar.transform.SetParent(transform, true);
        }

        RefreshVisual();
    }

    private bool CanProcessStory => stationType == IngredientData.ProcessType.Boil
        && StoryManager.Instance?.StoryBatchAvailable == true;

    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day;

    public string Prompt(PlayerController player)
    {
        if (_storyProcessing) return $"Unmarked batch / {Mathf.RoundToInt(CookProgress * 100f)}%";
        if (IsCooking) return $"{stationName} · {Mathf.RoundToInt(CookProgress * 100f)}%";
        if (IsReady) return $"E  Collect {CurrentIngredient.ingredientName}";
        if (CanProcessStory && player.HeldIngredient == null && player.HeldPlate == null)
            return "E  Finish the unmarked batch";
        return $"E  Use {stationName}";
    }

    // ── IInteractable ──────────────────────────────────────
    public void Interact(PlayerController player)
    {
        // ── Игрок держит тарелку ──────────────────────────
        if (player.HeldPlate != null)
        {
            if (IsReady && CurrentIngredient != null)
            {
                if (player.HeldPlate.TryAddIngredient(_portion))
                {
                    _portion = default;
                    IsReady = false;
                    ResetBar();
                    RefreshVisual();
                    onIngredientTaken?.Invoke();
                }
            }
            return;
        }

        // ── Игрок держит ингредиент ───────────────────────
        if (player.HeldIngredient != null)
        {
            if (!IsCooking && CurrentIngredient == null)
            {
                if (PlaceIngredient(player.HeldPortion)) player.TakePortion();
                else NotificationManager.Instance?.ShowCustom("Use the station required by this ingredient.", Color.yellow);
            }
            return;
        }

        if (CurrentIngredient == null && !IsCooking && CanProcessStory)
        {
            StartCoroutine(ProcessStory());
            return;
        }

        // ── Пустые руки ───────────────────────────────────
        if (IsReady && CurrentIngredient != null)
        {
            player.GiveIngredient(_portion);
            _portion = default;
            IsReady = false;
            ResetBar();
            RefreshVisual();
            onIngredientTaken?.Invoke();
            return;
        }

        // Можно подобрать ещё не готовый ингредиент (отмена готовки)
        if (!IsCooking && CurrentIngredient != null)
        {
            player.GiveIngredient(_portion);
            _portion = default;
            ResetBar();
            RefreshVisual();
        }
    }

    // ── Placement ─────────────────────────────────────────
    public bool PlaceIngredient(IngredientPortion portion)
    {
        var ingredient = portion.definition;
        if (IsCooking || CurrentIngredient != null || ingredient == null
            || stationType == IngredientData.ProcessType.None
            || ingredient.requiredProcess != stationType || portion.processed != IngredientData.ProcessType.None)
            return false;

        _portion = portion;
        _ingredientHidden = false;
        IsReady = false;
        _duration = Mathf.Max(0.25f, ingredient.processingSeconds);
        IsCooking = true;
        _timer = _duration;
        RefreshVisual();
        onIngredientPlaced?.Invoke(ingredient);
        PlayCookingAudio();
        StartCoroutine(CookRoutine());
        return true;
    }

    IEnumerator ProcessStory()
    {
        IsCooking = true;
        _storyProcessing = true;
        _duration = _timer = 6f;
        PlayCookingAudio();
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
        StopCooking();
    }

    // ── Cook loop ─────────────────────────────────────────
    IEnumerator CookRoutine()
    {
        IsCooking = true;
        _timer    = _duration;

        while (_timer > 0f)
        {
            if (CurrentIngredient == null) { StopCooking(); yield break; }

            _timer -= Time.deltaTime;
            progressBar?.UpdateProgress(CookProgress);
            yield return null;
        }

        IsCooking = false;
        StopCookingAudio();
        if (CurrentIngredient == null) { ResetBar(); yield break; }

        // Трансформация
        if (CurrentIngredient.cookedVersion != null)
        {
            _portion.definition = CurrentIngredient.cookedVersion;
            RefreshVisual(); // Обновляем визуал на приготовленный!
        }

        _portion.processed = stationType;
        IsReady = true;
        progressBar?.UpdateProgress(1f);
        Debug.Log($"[{stationName}] {CurrentIngredient.ingredientName} готово!");
        StoryManager.Instance?.RecordPreparation();
        onIngredientReady?.Invoke(CurrentIngredient);
        AudioManager.Instance?.Play("cook_done");
    }

    public void StoreRemainingIngredient()
    {
        if (CurrentIngredient != null) PlayerEconomy.Instance?.AddIngredient(_portion);
        ResetStation();
    }

    public void ResetStation()
    {
        StopAllCoroutines();
        StopCookingAudio();
        _storyProcessing = false;
        _portion = default;
        IsReady = false;
        IsCooking = false;
        _ingredientHidden = false;
        ResetBar();
        RefreshVisual();
        onIngredientTaken?.Invoke();
    }

    void StopCooking() { IsCooking = false; StopCookingAudio(); ResetBar(); }
    void ResetBar()    { progressBar?.UpdateProgress(0f); }

    private void PlayCookingAudio()
    {
        var audio = AudioManager.Instance;
        audio?.PlayAt("cook_start", transform.position);
        if (stationType == IngredientData.ProcessType.Fry || stationType == IngredientData.ProcessType.Boil)
            _cookingLoop = audio?.PlayLoop(stationType == IngredientData.ProcessType.Fry ? "cooking_loop" : "boiling_loop", transform.position);
    }

    private void StopCookingAudio()
    {
        _cookingLoop?.Dispose();
        _cookingLoop = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        StopCookingAudio();
        _storyProcessing = false;
        IsCooking = false;
        ResetBar();
    }

    // ── Visuals ────────────────────────────────────────────
    void RefreshVisual()
    {
        if (_currentVisual) Destroy(_currentVisual);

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
                
                Vector3 baseOffset = itemAnchor == null ? new Vector3(0, 0.8f, 0) : Vector3.zero;
                
                _currentVisual.transform.localPosition = baseOffset + CurrentIngredient.countertopOffset;
                _currentVisual.transform.localRotation = Quaternion.Euler(CurrentIngredient.countertopRotation);
                _currentVisual.transform.localScale    = Vector3.one * (CurrentIngredient.visualScale * 0.01f);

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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, 1.5f);
    }
}
