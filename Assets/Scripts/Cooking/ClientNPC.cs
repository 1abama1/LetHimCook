using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;

public enum CustomerProfile
{
    Normal,
    Impatient,
    Loyal,
    Demanding,
    StoryRelated
}

public class ClientNPC : MonoBehaviour
{
    [Header("Order & Profile")]
    public RecipeData wantedRecipe;
    public CustomerProfile profile = CustomerProfile.Normal;

    [Header("Patience (only ticks at window)")]
    public float patienceTime = 30f;

    [Header("Movement")]
    public float moveSpeed = 2f;
    [Tooltip("Расстояние, при котором считается что NPC достиг точки")]
    public float arrivalThreshold = 0.15f;

    [Header("UI Settings")]
    [Tooltip("Высота слайдера над головой NPC")]
    public float sliderHeightOffset = 2.2f;
    [Tooltip("Высота окошка заказа над головой NPC")]
    public float orderBubbleHeightOffset = 3.0f;

    public UnityEvent onClientAngry;

    public static readonly System.Collections.Generic.List<ClientNPC> ActiveClients = new();

    private enum State
    {
        WalkingToQueue,
        WaitingInQueue,
        WalkingToWindow,
        AtWindow,
        Reacting,
        Consuming,
        WalkingToExit,
        Done
    }

    private State _state = State.WalkingToQueue;
    private Vector3 _queueTarget;
    private Vector3 _consumeTarget;
    private float _currentPatience;
    private float _baseSpeed;
    private bool _isServed;
    private bool _wrongDishReported;
    private float _reactionRemaining;
    private float _consumeRemaining;
    public long OrderId { get; private set; }
    private ClientSpawner _spawner;
    private Animator _animator;
    private bool _lastIsWalking;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");

    private Slider _patienceSlider;
    private Image _sliderFillImg;
    private Image _bubbleBg;
    private TMP_Text _bubbleLabel;
    private GameObject _patienceSliderGO;
    private GameObject _orderBubbleGO;
    private Canvas _worldCanvas;
    private Camera _mainCamera;

    private static readonly string[] HappyRemarks =
    {
        "Grazie! Perfetto!",
        "Caldo e buono!",
        "Just like Sunday in Spaccanapoli.",
        "Buonissimo!"
    };

    private static readonly string[] StoryRemarks =
    {
        "Port road's crawling with Pasquale's men.",
        "Heard Vincenzo vanished by the crates...",
        "Keep your head down, Angelo.",
        "Nobody asks where the ragù meat comes from."
    };

    public void Init(ClientSpawner spawner, long orderId, RecipeData recipe, float patience)
        => Init(spawner, orderId, recipe, patience, CustomerProfile.Normal);

    public void Init(ClientSpawner spawner, long orderId, RecipeData recipe, float patience, CustomerProfile customerProfile)
    {
        _spawner = spawner;
        OrderId = orderId;
        profile = customerProfile;
        _animator = GetComponentInChildren<Animator>();
        wantedRecipe = recipe;
        _baseSpeed = moveSpeed > 0f ? moveSpeed : 2f;

        float patienceMult = profile switch
        {
            CustomerProfile.Impatient => 0.78f,
            CustomerProfile.Loyal => 1.24f,
            CustomerProfile.Demanding => 0.88f,
            CustomerProfile.StoryRelated => 1.12f,
            _ => 1.0f
        };
        moveSpeed = profile == CustomerProfile.Impatient ? _baseSpeed * 1.2f : _baseSpeed;
        patienceTime = Mathf.Max(8f, patience * patienceMult);

        _currentPatience = patienceTime;
        _mainCamera = Camera.main;

        CreateWorldCanvas();
        CreatePatienceSlider();
        CreateOrderBubble();
    }

    void OnEnable() => ActiveClients.Add(this);
    void OnDisable() => ActiveClients.Remove(this);

    void CreateWorldCanvas()
    {
        var go = new GameObject("ClientCanvas");
        go.transform.SetParent(transform);
        go.transform.localPosition = Vector3.zero;

        _worldCanvas = go.AddComponent<Canvas>();
        _worldCanvas.renderMode = RenderMode.WorldSpace;
        _worldCanvas.sortingOrder = 10;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 100f;
        go.AddComponent<GraphicRaycaster>();
        go.transform.localScale = Vector3.one * 0.01f;
    }

    void CreatePatienceSlider()
    {
        _patienceSliderGO = new GameObject("PatienceSlider");
        _patienceSliderGO.transform.SetParent(_worldCanvas.transform, false);

        var rect = _patienceSliderGO.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(120f, 14f);
        rect.anchoredPosition = new Vector2(0f, sliderHeightOffset * 100f);

        var bg = new GameObject("Background");
        bg.transform.SetParent(_patienceSliderGO.transform, false);
        var bgRect = bg.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.sizeDelta = Vector2.zero;
        var bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0.15f, 0.15f, 0.15f, 0.85f);

        var fillArea = new GameObject("Fill Area");
        fillArea.transform.SetParent(_patienceSliderGO.transform, false);
        var faRect = fillArea.AddComponent<RectTransform>();
        faRect.anchorMin = Vector2.zero;
        faRect.anchorMax = Vector2.one;
        faRect.offsetMin = new Vector2(2f, 2f);
        faRect.offsetMax = new Vector2(-2f, -2f);

        var fill = new GameObject("Fill");
        fill.transform.SetParent(fillArea.transform, false);
        var fillRect = fill.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.sizeDelta = Vector2.zero;
        var fillImg = fill.AddComponent<Image>();
        fillImg.color = new Color(0.2f, 0.85f, 0.3f);
        _sliderFillImg = fillImg;

        _patienceSlider = _patienceSliderGO.AddComponent<Slider>();
        _patienceSlider.fillRect = fillRect;
        _patienceSlider.targetGraphic = fillImg;
        _patienceSlider.direction = Slider.Direction.LeftToRight;
        _patienceSlider.minValue = 0f;
        _patienceSlider.maxValue = 1f;
        _patienceSlider.value = 1f;
        _patienceSlider.interactable = false;

        _patienceSliderGO.SetActive(false);
    }

    void CreateOrderBubble()
    {
        _orderBubbleGO = new GameObject("OrderBubble");
        _orderBubbleGO.transform.SetParent(_worldCanvas.transform, false);

        var rect = _orderBubbleGO.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(108f, 96f);
        rect.anchoredPosition = new Vector2(0f, orderBubbleHeightOffset * 100f);

        var bubble = new GameObject("Bubble");
        bubble.transform.SetParent(_orderBubbleGO.transform, false);
        var bubbleRect = bubble.AddComponent<RectTransform>();
        bubbleRect.anchorMin = Vector2.zero;
        bubbleRect.anchorMax = Vector2.one;
        bubbleRect.sizeDelta = Vector2.zero;
        _bubbleBg = bubble.AddComponent<Image>();
        _bubbleBg.color = profile switch
        {
            CustomerProfile.Demanding => new Color(1f, 0.92f, 0.72f, 0.96f),
            CustomerProfile.Impatient => new Color(1f, 0.88f, 0.82f, 0.96f),
            CustomerProfile.Loyal => new Color(0.88f, 0.98f, 0.88f, 0.96f),
            CustomerProfile.StoryRelated => new Color(0.86f, 0.88f, 0.94f, 0.96f),
            _ => new Color(1f, 0.97f, 0.85f, 0.95f)
        };

        if (wantedRecipe != null && wantedRecipe.icon != null)
        {
            var iconGO = new GameObject("DishIcon");
            iconGO.transform.SetParent(_orderBubbleGO.transform, false);
            var iconRect = iconGO.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.14f, 0.36f);
            iconRect.anchorMax = new Vector2(0.86f, 0.94f);
            iconRect.sizeDelta = Vector2.zero;
            var iconImg = iconGO.AddComponent<Image>();
            iconImg.sprite = wantedRecipe.icon;
            iconImg.preserveAspect = true;
        }

        var labelGO = new GameObject("DishLabel");
        labelGO.transform.SetParent(_orderBubbleGO.transform, false);
        var labelRect = labelGO.AddComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 0.38f);
        labelRect.sizeDelta = Vector2.zero;
        labelRect.offsetMin = new Vector2(4f, 2f);
        labelRect.offsetMax = new Vector2(-4f, -2f);

        var tmp = labelGO.AddComponent<TextMeshProUGUI>();
        if (tmp != null)
        {
            StoryManager.ApplyFont(tmp);
            tmp.text = wantedRecipe != null ? wantedRecipe.recipeName : "?";
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 6f;
            tmp.fontSizeMax = 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.2f, 0.1f, 0f);
            _bubbleLabel = tmp;
        }

        _orderBubbleGO.SetActive(false);
    }

    public void SetQueueTarget(Vector3 position, bool isFirst)
    {
        if (_state is not (State.WalkingToQueue or State.WaitingInQueue)) return;
        _queueTarget = position;
        _state = State.WalkingToQueue;
    }

    public void GoToWindow()
    {
        if (_state == State.Done) return;
        _state = State.WalkingToWindow;
    }

    void Update()
    {
        if (_worldCanvas != null && _mainCamera != null)
        {
            if ((_patienceSliderGO != null && _patienceSliderGO.activeSelf) ||
                (_orderBubbleGO != null && _orderBubbleGO.activeSelf))
            {
                _worldCanvas.transform.rotation = _mainCamera.transform.rotation;
            }
        }

        if (_state == State.AtWindow)
            UpdateSliderColor();

        if (_animator != null)
        {
            bool isWalking = _state is State.WalkingToQueue or State.WalkingToWindow or State.WalkingToExit;
            if (isWalking != _lastIsWalking)
            {
                _lastIsWalking = isWalking;
                _animator.SetBool(IsWalkingHash, isWalking);
            }
        }

        switch (_state)
        {
            case State.WalkingToQueue:
                MoveTowards(_queueTarget);
                if (Arrived(_queueTarget))
                {
                    _state = State.WaitingInQueue;
                    FaceWindow();
                }
                break;

            case State.WaitingInQueue:
                FaceWindow();
                break;

            case State.WalkingToWindow:
                if (_spawner == null) break;
                Vector3 windowPos = _spawner.WindowPoint.position;
                MoveTowards(windowPos);
                if (Arrived(windowPos))
                    ArriveAtWindow();
                break;

            case State.AtWindow:
                FaceWindow();
                TickPatience();
                break;

            case State.Reacting:
                _reactionRemaining -= Time.deltaTime;
                if (_reactionRemaining <= 0f)
                {
                    if (_consumeRemaining > 0f) BeginConsumingAside();
                    else LeaveWindow();
                }
                break;

            case State.Consuming:
                if (!Arrived(_consumeTarget))
                {
                    MoveTowards(_consumeTarget);
                    if (_animator != null) _animator.SetBool(IsWalkingHash, true);
                }
                else
                {
                    if (_animator != null) _animator.SetBool(IsWalkingHash, false);
                    _consumeRemaining -= Time.deltaTime;
                    if (_consumeRemaining <= 0f)
                    {
                        _state = State.WalkingToExit;
                        HideUI();
                    }
                }
                break;

            case State.WalkingToExit:
                if (_spawner == null) break;
                Vector3 exitPos = _spawner.ExitPoint.position;
                MoveTowards(exitPos);
                if (Arrived(exitPos))
                {
                    _state = State.Done;
                    Destroy(gameObject);
                }
                break;

            case State.Done:
                break;
        }
    }

    void FaceWindow()
    {
        if (_spawner == null || _spawner.WindowPoint == null) return;
        Vector3 forward = _spawner.WindowPoint.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forward), 10f * Time.deltaTime);
    }

    void UpdateSliderColor()
    {
        if (_sliderFillImg == null) return;
        float t = _currentPatience / patienceTime;
        Color c = t > 0.5f
            ? Color.Lerp(new Color(1f, 0.8f, 0f), new Color(0.2f, 0.85f, 0.3f), (t - 0.5f) * 2f)
            : Color.Lerp(new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.8f, 0f), t * 2f);
        _sliderFillImg.color = c;
    }

    void MoveTowards(Vector3 target)
    {
        Vector3 flat = new Vector3(target.x, transform.position.y, target.z);
        Vector3 toTarget = flat - transform.position;
        Vector3 stepDir = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.zero;

        // Soft separation to prevent overlapping NPCs while walking.
        Vector3 separation = Vector3.zero;
        foreach (var other in ActiveClients)
        {
            if (other == null || other == this || other._state == State.Done) continue;
            Vector3 diff = transform.position - other.transform.position;
            diff.y = 0f;
            float sqr = diff.sqrMagnitude;
            if (sqr > 0.0001f && sqr < 0.49f)
                separation += diff.normalized * ((0.7f - Mathf.Sqrt(sqr)) * 1.4f);
        }

        Vector3 moveVec = stepDir * moveSpeed + separation;
        if (moveVec.magnitude > moveSpeed) moveVec = moveVec.normalized * moveSpeed;

        Vector3 next = transform.position + moveVec * Time.deltaTime;
        if ((flat - next).sqrMagnitude > toTarget.sqrMagnitude && toTarget.sqrMagnitude < 0.25f)
            next = Vector3.MoveTowards(transform.position, flat, moveSpeed * Time.deltaTime);

        transform.position = new Vector3(next.x, transform.position.y, next.z);

        Vector3 dir = flat - transform.position;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.deltaTime);
    }

    bool Arrived(Vector3 target)
    {
        Vector3 flat = new Vector3(target.x, transform.position.y, target.z);
        return (transform.position - flat).sqrMagnitude <= arrivalThreshold * arrivalThreshold;
    }

    void OnDestroy()
    {
        if (!_isServed && _spawner != null && _state is not (State.Done or State.WalkingToExit or State.Consuming))
            _spawner.OnClientLeft(this);
    }

    void ArriveAtWindow()
    {
        _state = State.AtWindow;
        if (_patienceSliderGO != null) _patienceSliderGO.SetActive(true);
        if (_orderBubbleGO != null) _orderBubbleGO.SetActive(true);
        if (RecipeManager.Instance != null)
            RecipeManager.Instance.AssignRecipe(wantedRecipe);
    }

    void TickPatience()
    {
        if (_isServed) return;
        _currentPatience -= Time.deltaTime;
        if (_patienceSlider != null) _patienceSlider.value = _currentPatience / patienceTime;
        if (_currentPatience <= 0f) LeaveAngry();
    }

    public float PatiencePercent => Mathf.Clamp01(_currentPatience / patienceTime);
    public RecipeData WantedRecipe => wantedRecipe;
    public bool IsAtWindow => _state == State.AtWindow;
    public bool IsConsuming => _state == State.Consuming;

    public bool CanReceive(long orderId) => orderId == OrderId && OrderId > 0
        && isActiveAndEnabled && _state == State.AtWindow && !_isServed && _currentPatience > 0f;

    public int CalculateTip(bool sick, bool unsafeFood)
    {
        if (sick || unsafeFood || PatiencePercent < 0.5f) return 0;
        return profile switch
        {
            CustomerProfile.Loyal => 6,
            CustomerProfile.Demanding => 10,
            CustomerProfile.Impatient when PatiencePercent >= 0.65f => 5,
            _ => 0
        };
    }

    public float AdjustReputationDelta(float baseDelta, bool sick, bool unsafeFood)
    {
        if (profile == CustomerProfile.Demanding)
            return sick ? -16f : unsafeFood ? -7f : baseDelta + 2f;
        if (profile == CustomerProfile.Loyal && !sick)
            return unsafeFood ? -3f : baseDelta + 1f;
        return baseDelta;
    }

    public void RecordWrongDish()
    {
        if (_bubbleLabel != null && wantedRecipe != null)
            _bubbleLabel.text = $"Wanted {wantedRecipe.recipeName}!";
        if (_bubbleBg != null) _bubbleBg.color = new Color(1f, 0.82f, 0.52f, 0.98f);
        if (_wrongDishReported) return;
        _wrongDishReported = true;
        RestaurantReputation.Instance?.ChangeReputation(profile == CustomerProfile.Loyal ? -2f : -3f);
    }

    public void CommitService() => _isServed = true;

    public void ReactToService(bool sick, bool unsafeFood)
    {
        _state = State.Reacting;
        _reactionRemaining = sick ? 1.4f : 0.45f;
        _consumeRemaining = (!sick && !unsafeFood) ? 2.0f : 0f;
        _patienceSliderGO?.SetActive(false);

        if (!sick && !unsafeFood)
        {
            if (_bubbleBg != null) _bubbleBg.color = new Color(0.84f, 0.98f, 0.84f, 0.96f);
            if (_bubbleLabel != null)
            {
                _bubbleLabel.text = profile == CustomerProfile.StoryRelated
                    ? StoryRemarks[Mathf.Abs((int)OrderId) % StoryRemarks.Length]
                    : HappyRemarks[Mathf.Abs((int)OrderId) % HappyRemarks.Length];
            }
            AudioManager.Instance?.Play("order_success");
        }
        else
        {
            if (_bubbleBg != null)
                _bubbleBg.color = sick ? new Color(0.82f, 0.92f, 0.72f, 0.96f) : new Color(1f, 0.78f, 0.72f, 0.96f);
            if (_bubbleLabel != null)
                _bubbleLabel.text = sick ? "I feel ill..." : "This tastes off.";
            AudioManager.Instance?.Play("order_fail");
        }
    }

    void BeginConsumingAside()
    {
        // Free the service window immediately so the queue never stalls while this customer eats nearby.
        _spawner?.OnClientLeft(this);
        Vector3 side = _spawner != null && _spawner.WindowPoint != null
            ? _spawner.WindowPoint.position + _spawner.WindowPoint.right * 1.15f + _spawner.WindowPoint.forward * 0.45f
            : transform.position + transform.right * 1.1f;
        _consumeTarget = side;
        _state = State.Consuming;
    }

    void LeaveAngry()
    {
        if (_isServed) return;
        _isServed = true;
        if (_bubbleBg != null) _bubbleBg.color = new Color(0.95f, 0.45f, 0.40f, 0.96f);
        StoryManager.Instance?.RecordLostOrder();
        if (_bubbleLabel != null) _bubbleLabel.text = "Too slow!";
        AudioManager.Instance?.Play("order_fail");
        onClientAngry?.Invoke();
        RestaurantReputation.Instance?.ChangeReputation(profile == CustomerProfile.Demanding ? -6f : -4f);
        RecipeManager.Instance?.AssignRecipe(null);
        NotificationManager.Instance?.ShowCustom("A customer left the window (order expired).", Color.yellow);
        LeaveWindow();
    }

    void LeaveWindow()
    {
        _state = State.WalkingToExit;
        HideUI();
        _spawner?.OnClientLeft(this);
    }

    void HideUI()
    {
        if (_patienceSliderGO != null) _patienceSliderGO.SetActive(false);
        if (_orderBubbleGO != null) _orderBubbleGO.SetActive(false);
    }
}
