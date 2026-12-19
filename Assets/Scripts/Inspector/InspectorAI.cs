using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using Object = UnityEngine.Object;

public enum InspectorState
{
    Departed,
    Arrival,
    ChooseTarget,
    Navigate,
    Inspect,
    Investigate,
    Dialogue,
    Evaluate,
    Fine,
    Bribed,
    Leave,
    Recovery
}

public sealed class InspectorAI : MonoBehaviour, IInteractable, IInteractionAnchored
{
    [Header("Navigation")]
    public Transform[] waypoints;
    public float roamSpeed = 1.45f;
    public float waitAtWaypointSeconds = 2.2f;

    [Header("Perception")]
    public float visionRange = 5.0f;
    public float visionAngle = 65f;

    [Header("Suspicion & Economy")]
    [Range(0f, 100f)] public float suspicion;
    public float suspicionDecayRate = 1.5f;
    public float suspicionMax = 100f;
    public int fineAmount = 65;
    public int bribeAmount = 50;

    public UnityEvent onInspectorWatching = new();
    public UnityEvent<float> onSuspicionChanged = new();
    public UnityEvent onFineIssued = new();
    public UnityEvent onBribeTaken = new();

    private static InspectorAI _current;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int IsInspectingHash = Animator.StringToHash("IsInspecting");
    private static readonly int CheckHash = Animator.StringToHash("Check");

    private InspectorState _state = InspectorState.Departed;
    private InspectorState _stateBeforeDialogue = InspectorState.ChooseTarget;
    private float _timerBeforeDialogue;
    private string _activityBeforeDialogue;
    private NavMeshAgent _agent;
    private Animator _animator;
    private InspectorPanelUI _panelUI;

    private readonly List<InspectionPoint> _points = new();
    private readonly HashSet<InspectionPoint> _checkedPoints = new();
    private readonly HashSet<InspectionPoint> _blockedPoints = new();
    private readonly List<string> _findings = new();

    // Cross-visit campaign memory
    private readonly HashSet<string> _flaggedStationKeys = new(StringComparer.Ordinal);
    private int _previousWarnings;
    private int _previousFines;

    private InspectionPoint _currentTarget;
    private Vector3 _currentStandPos;
    private Vector3 _arrivalPos;
    private Vector3 _exitPos;
    private float _floorY;
    private float _remaining;
    private float _stateTimer;
    private float _lastProgressAt;
    private float _lastRemainingDist;
    private float _leaveTimeout;
    private int _recoveryAttempts;
    private int _majorFindings;
    private int _complaintsThisVisit;
    private bool _bribed;
    private bool _fineIssued;
    private bool _hasIsWalking;
    private bool _hasIsInspecting;
    private bool _hasCheckTrigger;
    private string _activity = "Off duty";
    private string _lastResultSummary = "None";

    public static InspectorAI Current => _current;

    internal void CaptureHistory(CampaignSave save)
    {
        save.stations = new List<string>(_flaggedStationKeys).ToArray();
        save.warnings = _previousWarnings;
        save.fines = _previousFines;
    }

    internal void RestoreHistory(CampaignSave save)
    {
        _flaggedStationKeys.Clear();
        _flaggedStationKeys.UnionWith(save.stations);
        _previousWarnings = save.warnings;
        _previousFines = save.fines;
    }

    public InspectorState CurrentState => _state;
    public bool Present => _state is not (InspectorState.Departed or InspectorState.Leave or InspectorState.Bribed or InspectorState.Fine);
    public bool IsInKitchen => gameObject.activeInHierarchy && _state != InspectorState.Departed;
    public float SuspicionPercent => suspicion / Mathf.Max(1f, suspicionMax);
    public int SecondsLeft => Mathf.CeilToInt(Mathf.Max(0f, _remaining));
    public string CurrentActivity => _activity;
    public string LastResultSummary => _lastResultSummary;
    public IReadOnlyList<string> ObservedProblems => _findings;
    public Transform InteractionAnchor => transform;

    private void Awake()
    {
        if (_current == null) _current = this;
        _arrivalPos = transform.position;
        CacheAnimator();
        EnsureNavAgent();
    }

    private void OnDisable()
    {
        CloseDialoguePanel();
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.isStopped = true;
    }

    private void OnDestroy()
    {
        CloseDialoguePanel();
        if (_current == this) _current = null;
    }

    private void CacheAnimator()
    {
        _animator = GetComponentInChildren<Animator>();
        if (_animator == null) return;
        foreach (var param in _animator.parameters)
        {
            if (param.nameHash == IsWalkingHash && param.type == AnimatorControllerParameterType.Bool) _hasIsWalking = true;
            else if (param.nameHash == IsInspectingHash && param.type == AnimatorControllerParameterType.Bool) _hasIsInspecting = true;
            else if (param.nameHash == CheckHash && param.type == AnimatorControllerParameterType.Trigger) _hasCheckTrigger = true;
        }
    }

    private void EnsureNavAgent()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (_agent == null) _agent = gameObject.AddComponent<NavMeshAgent>();
        _agent.speed = roamSpeed;
        _agent.angularSpeed = 360f;
        _agent.acceleration = 10f;
        _agent.stoppingDistance = 0.22f;
        _agent.radius = 0.24f;
        _agent.height = 1.65f;
        _agent.autoBraking = true;
        _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        _agent.avoidancePriority = 90;
    }

    private void EnsurePanelUI()
    {
        if (_panelUI != null) return;
        var host = new GameObject("InspectorPanelHost");
        host.transform.SetParent(transform, false);
        _panelUI = host.AddComponent<InspectorPanelUI>();
    }

    public static void Install(GameManager game)
    {
        if (_current != null) return;
        var config = CampaignConfig.Active;
        var root = new GameObject("Inspector Corbo");
        int layer = LayerMask.NameToLayer("Interactable");
        root.layer = layer >= 0 ? layer : 0;
        var route = game.InspectorWaypoints;
        Vector3 spawn = route != null && route.Length > 0 && route[0] != null
            ? route[0].position : game.daySpawnPosition + new Vector3(0.6f, 0f, 0.7f);
        spawn.y = game.daySpawnPosition.y;
        root.transform.position = spawn;

        var collider = root.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * 0.75f;
        collider.radius = 0.3f;
        collider.height = 1.5f;
        collider.isTrigger = true;

        var modelAsset = config.InspectorModel;
        if (modelAsset != null && Instantiate((Object)modelAsset, root.transform) is GameObject model)
        {
            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null && config.InspectorAnimator != null)
            {
                animator.runtimeAnimatorController = config.InspectorAnimator;
                animator.applyRootMotion = false;
            }
        }
        else
        {
            Debug.LogWarning("Corbo's model is unavailable. Using a placeholder for this visit.", config);
            var placeholder = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            placeholder.transform.SetParent(root.transform, false);
            placeholder.transform.localPosition = Vector3.up * 0.75f;
            placeholder.transform.localScale = new Vector3(0.5f, 0.75f, 0.5f);
            placeholder.GetComponent<Collider>().enabled = false;
        }

        var ai = root.AddComponent<InspectorAI>();
        ai.waypoints = route;
        ai._floorY = game.daySpawnPosition.y;
        ai._arrivalPos = spawn;
        ai._exitPos = spawn;
        root.SetActive(false);
    }

    public static bool ShouldVisit(int day, int sick, float roll) =>
        day == 5 || ((day == 4 || day == 6) && sick > 3 && roll < 0.75f);

    public static void BeginVisits(int day)
    {
        if (_current == null) return;
        _current.Arrive(day);
    }

    public static void EndVisits()
    {
        if (_current == null) return;
        if (_current.Present && !_current._bribed && !_current._fineIssued)
            _current.EvaluateCompletedReport();
        _current.ForceDepartImmediately();
    }

    public static void ReportUnsafeService()
    {
        if (_current == null || !_current.Present) return;
        _current._complaintsThisVisit++;
        string description = _current._complaintsThisVisit <= 1
            ? "Customer complaint at serving window"
            : $"Customer complaint at serving window (#{_current._complaintsThisVisit})";
        _current.RecordFinding(description, major: true);
        _current.AddSuspicion(30f);
        if (_current.Present && _current._state is InspectorState.Navigate or InspectorState.ChooseTarget)
            _current.TryInvestigatePoint(_current.FindPointByCategory(InspectionCategory.ServiceWindow));
    }

    public void NotifyPlayerCleaned(Vector3 position, float hygieneGain)
    {
        if (!Present) return;
        if ((position - transform.position).sqrMagnitude <= visionRange * visionRange)
            AddSuspicion(-Mathf.Clamp(hygieneGain * 0.6f, 2f, 8f));
    }

    private void Arrive(int day)
    {
        if (_state != InspectorState.Departed) return;
        EnsureNavAgent();
        EnsurePanelUI();
        CacheAnimator();

        var gm = GameManager.Instance;
        _floorY = gm != null ? gm.daySpawnPosition.y : _arrivalPos.y;
        Vector3 entry = gm != null ? gm.daySpawnPosition + new Vector3(0.6f, 0f, 0.7f) : _arrivalPos;
        if (waypoints != null && waypoints.Length > 0 && waypoints[0] != null)
        {
            entry = waypoints[0].position;
            entry.y = _floorY;
        }
        if (NavMesh.SamplePosition(entry, out var entryHit, 2f, NavMesh.AllAreas) && Mathf.Abs(entryHit.position.y - _floorY) < 0.4f)
            entry = entryHit.position;

        _arrivalPos = entry;
        _exitPos = entry;
        _remaining = Mathf.Lerp(22f, 38f, CampaignConfig.Active.Difficulty(day));
        _bribed = false;
        _fineIssued = false;
        _majorFindings = 0;
        _complaintsThisVisit = 0;
        _recoveryAttempts = 0;
        _checkedPoints.Clear();
        _blockedPoints.Clear();
        _findings.Clear();
        _currentTarget = null;
        _lastResultSummary = "Inspection in progress";

        transform.position = _arrivalPos;
        gameObject.SetActive(true);
        if (_agent.isOnNavMesh) _agent.Warp(_arrivalPos);
        else if (NavMesh.SamplePosition(_arrivalPos, out var snap, 2.5f, NavMesh.AllAreas)
                 && Mathf.Abs(snap.position.y - _floorY) < 0.4f) _agent.Warp(snap.position);

        DiscoverInspectionPoints();
        ResetSuspicion();
        SetState(InspectorState.Arrival, 1.1f, "Entering kitchen");

        // Separate general hygiene baseline from observed station violations.
        var story = StoryManager.Instance;
        if (story != null)
        {
            float baseline = Mathf.Clamp((100 - story.Hygiene) * 0.24f + story.SicknessCount * 2.5f + _previousWarnings * 7f + _previousFines * 7f, 0f, 34f);
            if (baseline > 0f) AddSuspicion(baseline);
            if (story.Hygiene < 60) _findings.Add($"Substandard kitchen hygiene baseline ({story.Hygiene}/100)");
            story.AddParanoia(3f);
        }

        onInspectorWatching.Invoke();
        NotificationManager.Instance?.ShowCustom(
            $"Inspector Corbo arrived. Press E near him to review report or offer ${bribeAmount}.", Color.yellow);
    }

    private void DiscoverInspectionPoints()
    {
        _points.Clear();
        foreach (var existing in FindObjectsByType<InspectionPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (existing != null) _points.Add(existing);

        foreach (var station in FindObjectsByType<CookingStation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            AddPoint(InspectionPoint.Ensure(station, station.stationName, InspectionCategory.Station, station.InteractionAnchor));

        foreach (var trash in FindObjectsByType<TrashCan>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            AddPoint(InspectionPoint.Ensure(trash, "Waste Bin", InspectionCategory.Trash, trash.transform));

        var delivery = FindFirstObjectByType<DeliveryCounter>();
        if (delivery != null)
            AddPoint(InspectionPoint.Ensure(delivery, "Serving Window", InspectionCategory.ServiceWindow, delivery.transform));

        var cabinet = FindFirstObjectByType<IngredientCabinet>();
        if (cabinet != null)
            AddPoint(InspectionPoint.Ensure(cabinet, "Ingredient Cupboard", InspectionCategory.Cupboard, cabinet.transform));

        var fridge = GameObject.Find("Fridge.001");
        if (fridge != null)
            AddPoint(InspectionPoint.Ensure(fridge.transform, "Cold Storage Door", InspectionCategory.Freezer, fridge.transform));

        foreach (var counter in FindObjectsByType<Countertop>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (counter.IsDirty || counter.storedIngredient != null)
                AddPoint(InspectionPoint.Ensure(counter, counter.name, InspectionCategory.Counter, counter.InteractionAnchor));
        }

        foreach (var waste in FindObjectsByType<KitchenWaste>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (waste.IsActive)
                AddPoint(InspectionPoint.Ensure(waste, "Floor Spill", InspectionCategory.Waste, waste.transform));
    }

    private void AddPoint(InspectionPoint point)
    {
        if (point != null && !_points.Contains(point)) _points.Add(point);
    }

    private InspectionPoint FindPointByCategory(InspectionCategory category)
    {
        foreach (var p in _points)
            if (p != null && p.category == category) return p;
        return null;
    }

    private void Update()
    {
        if (!IsInKitchen) return;

        if (ModalPause.IsPaused)
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            SetAnimatorFlags(false, false);
            UpdateBanner();
            return;
        }

        if (_state == InspectorState.Leave)
        {
            UpdateLeaving();
            UpdateBanner();
            return;
        }

        if (_state == InspectorState.Bribed || _state == InspectorState.Fine)
            return;

        _remaining -= Time.deltaTime;
        if (_remaining <= 0f && _state != InspectorState.Dialogue && _state != InspectorState.Evaluate)
        {
            SetState(InspectorState.Evaluate, 0.2f, "Completing inspection report");
        }

        switch (_state)
        {
            case InspectorState.Arrival:
                SetAnimatorFlags(false, false);
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f) SetState(InspectorState.ChooseTarget, 0f, "Selecting next check");
                break;

            case InspectorState.ChooseTarget:
                SetAnimatorFlags(false, false);
                SelectNextTarget();
                break;

            case InspectorState.Navigate:
            case InspectorState.Investigate:
                UpdateNavigation();
                SampleVisionForViolations();
                break;

            case InspectorState.Inspect:
                UpdateInspecting();
                break;

            case InspectorState.Recovery:
                RecoverNavigation();
                break;

            case InspectorState.Dialogue:
                SetAnimatorFlags(false, false);
                break;

            case InspectorState.Evaluate:
                SetAnimatorFlags(false, false);
                EvaluateCompletedReport();
                break;
        }

        UpdateBanner();
    }

    private void UpdateBanner()
    {
        if (_panelUI == null) return;
        bool show = Present && GameManager.Instance?.State == CampaignState.RestaurantOpen && !ModalPause.IsPaused;
        _panelUI.UpdateBanner(show, _activity, SuspicionPercent, _findings.Count, SecondsLeft);
    }

    private void SelectNextTarget()
    {
        DiscoverInspectionPoints();
        InspectionPoint bestPoint = null;
        Vector3 bestStand = default;
        float bestScore = float.NegativeInfinity;

        int hygiene = StoryManager.Instance != null ? StoryManager.Instance.Hygiene : 100;
        float rep = RestaurantReputation.Instance != null ? RestaurantReputation.Instance.reputation : 50f;
        int sickness = StoryManager.Instance != null ? StoryManager.Instance.SicknessCount : 0;

        foreach (var point in _points)
        {
            if (point == null || _blockedPoints.Contains(point) || _checkedPoints.Contains(point)) continue;
            if (point.subject is KitchenWaste waste && !waste.IsActive) continue;
            if (!point.TryGetAccessibleStandPosition(transform.position, _floorY, out var standPos))
                continue;

            float score = 0f;

            // Distance & accessibility
            float dist = Vector3.Distance(transform.position, standPos);
            score -= dist * (_remaining < 8f ? 5.5f : 3.0f);

            // Personally observed violations (only if within vision cone & unoccluded)
            if (HasActiveViolation(point, out bool visibleViolation) && IsWatchingPoint(point) && visibleViolation)
                score += 48f;

            // Customer complaints & reputation
            if (point.category == InspectionCategory.ServiceWindow && (_complaintsThisVisit > 0 || sickness > 0 || rep < 45f))
                score += 26f + _complaintsThisVisit * 10f;

            // Hygiene history
            if (hygiene < 70 && point.category is InspectionCategory.Station or InspectionCategory.Waste or InspectionCategory.Trash)
                score += 18f;

            // Previous inspection results
            if (_flaggedStationKeys.Contains(point.PointKey))
                score += 15f;

            // Current suspicion
            if (suspicion >= 55f && point.category is InspectionCategory.Freezer or InspectionCategory.Station or InspectionCategory.ServiceWindow)
                score += 14f;

            if (score > bestScore)
            {
                bestScore = score;
                bestPoint = point;
                bestStand = standPos;
            }
        }

        if (bestPoint == null)
        {
            SetState(InspectorState.Evaluate, 0f, "Evaluating kitchen record");
            return;
        }

        _currentTarget = bestPoint;
        _currentStandPos = bestStand;
        BeginAgentMove(bestStand);
        SetState(InspectorState.Navigate, 0f, $"Checking {bestPoint.label}");
    }

    private void BeginAgentMove(Vector3 target)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        _agent.speed = roamSpeed;
        _agent.isStopped = false;
        _agent.SetDestination(target);
        _lastProgressAt = Time.time;
        _lastRemainingDist = float.PositiveInfinity;
    }

    private void UpdateNavigation()
    {
        if (_currentTarget == null || _agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            SetState(InspectorState.Recovery, 0f, "Reorienting route");
            return;
        }

        // Yield briefly if player is directly in front so Corbo never pins the player in a narrow aisle.
        var player = GameManager.Instance?.playerTransform;
        if (player != null && Vector3.Distance(transform.position, player.position) < 0.72f
            && Time.time - _lastProgressAt <= 2.4f)
        {
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            if (Vector3.Dot(transform.forward, toPlayer.normalized) > 0.55f)
            {
                _agent.isStopped = true;
                SetAnimatorFlags(false, false);
                return;
            }
        }

        if (_agent.isStopped) _agent.isStopped = false;
        SetAnimatorFlags(_agent.velocity.sqrMagnitude > 0.04f, false);

        if (_agent.pathPending) return;
        if (_agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            SetState(InspectorState.Recovery, 0f, "Path blocked, rerouting");
            return;
        }

        float dist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z),
            new Vector3(_currentStandPos.x, 0f, _currentStandPos.z));
        if (dist <= _agent.stoppingDistance + 0.16f && (!_agent.hasPath || _agent.remainingDistance <= _agent.stoppingDistance + 0.16f))
        {
            _agent.isStopped = true;
            _agent.ResetPath();
            _recoveryAttempts = 0;
            SetState(InspectorState.Inspect, waitAtWaypointSeconds, $"Inspecting {_currentTarget.label}");
            if (_hasCheckTrigger) _animator?.SetTrigger(CheckHash);
            return;
        }

        if (_agent.remainingDistance < _lastRemainingDist - 0.08f)
        {
            _lastProgressAt = Time.time;
            _lastRemainingDist = _agent.remainingDistance;
        }
        else if (Time.time - _lastProgressAt > 2.4f)
        {
            SetState(InspectorState.Recovery, 0f, "Recovering blocked route");
        }
    }

    private void UpdateInspecting()
    {
        SetAnimatorFlags(false, true);
        if (_currentTarget != null)
        {
            Vector3 look = _currentTarget.LookPosition - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.005f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 8f * Time.deltaTime);
        }

        _stateTimer -= Time.deltaTime;
        if (_stateTimer > 0f) return;

        EvaluateStationAtTarget(_currentTarget);
        if (!Present) return;

        _checkedPoints.Add(_currentTarget);
        SetAnimatorFlags(false, false);
        SetState(InspectorState.ChooseTarget, 0f, "Choosing next station");
    }

    private void EvaluateStationAtTarget(InspectionPoint point)
    {
        if (point == null) return;
        float scrutiny = 1f + 0.08f * ((GameManager.Instance?.WantedLevel ?? 1) - 1);
        bool foundIssue = false;

        if (point.subject is CookingStation station)
        {
            if (station.State == StationState.Overcooked)
            {
                RecordFinding($"Burnt food abandoned on {station.stationName}", major: true, point.PointKey);
                AddSuspicion(24f * scrutiny);
                foundIssue = true;
            }
            if (station.IsUnsafe)
            {
                if (!station.IsIngredientHidden)
                {
                    RecordFinding($"Unsafe ingredient on {station.stationName}", major: true, point.PointKey);
                    AddSuspicion(28f * scrutiny);
                    foundIssue = true;
                }
                else if (suspicion >= 50f)
                {
                    RecordFinding($"Concealed item suspected at {station.stationName}", major: false, point.PointKey);
                    AddSuspicion(10f * scrutiny);
                    foundIssue = true;
                }
            }
            if (station.IsDirty)
            {
                RecordFinding(station.IsUnsafeSurface
                    ? $"Contaminated residue on {station.stationName}"
                    : $"Unclean surface on {station.stationName}", major: station.IsUnsafeSurface, point.PointKey);
                AddSuspicion((station.IsUnsafeSurface ? 18f : 11f) * scrutiny);
                foundIssue = true;
            }
        }
        else if (point.subject is Countertop counter && counter.IsDirty)
        {
            RecordFinding($"Grimy prep counter ({counter.name})", major: counter.IsUnsafeSurface, point.PointKey);
            AddSuspicion((counter.IsUnsafeSurface ? 15f : 10f) * scrutiny);
            foundIssue = true;
        }
        else if (point.subject is KitchenWaste waste && waste.IsActive)
        {
            RecordFinding("Uncleaned spill on kitchen floor", major: true, point.PointKey);
            AddSuspicion(18f * scrutiny);
            foundIssue = true;
        }
        else if (point.category == InspectionCategory.ServiceWindow && _complaintsThisVisit > 0)
        {
            AddSuspicion(10f * scrutiny);
            foundIssue = true;
        }
        else if (point.category == InspectionCategory.Freezer && StoryManager.Instance != null
                 && (StoryManager.Instance.HasFlag("batch_processed")
                     || (StoryManager.Instance.HasFlag("grinder_choice") && StoryManager.Instance.BatchesRemaining < 4)))
        {
            RecordFinding("Locked cellar door drew scrutiny", major: false, point.PointKey);
            AddSuspicion(12f * scrutiny);
            foundIssue = true;
        }

        if (!foundIssue && suspicion > 0f)
            AddSuspicion(-4f);
    }

    private void SampleVisionForViolations()
    {
        if (_state != InspectorState.Navigate) return;

        foreach (var point in _points)
        {
            if (point == null || _checkedPoints.Contains(point) || _blockedPoints.Contains(point)) continue;
            if (!HasActiveViolation(point, out bool visible) || !visible) continue;
            if (!IsWatchingPoint(point)) continue;

            if (ReferenceEquals(point, _currentTarget)) return;
            TryInvestigatePoint(point);
            return;
        }

        if (suspicion > 0f && _state == InspectorState.Navigate)
            AddSuspicion(-suspicionDecayRate * 0.5f * Time.deltaTime);
    }

    private void TryInvestigatePoint(InspectionPoint point)
    {
        if (point == null || _blockedPoints.Contains(point) || _checkedPoints.Contains(point)) return;
        if (!point.TryGetAccessibleStandPosition(transform.position, _floorY, out var standPos)) return;
        _currentTarget = point;
        _currentStandPos = standPos;
        BeginAgentMove(standPos);
        SetState(InspectorState.Investigate, 0f, $"Investigating {point.label}");
    }

    private bool HasActiveViolation(InspectionPoint point, out bool visibleToEyes)
    {
        visibleToEyes = false;
        if (point == null) return false;
        if (point.subject is CookingStation station)
        {
            if (station.State == StationState.Overcooked) { visibleToEyes = true; return true; }
            if (station.IsUnsafe && !station.IsIngredientHidden) { visibleToEyes = true; return true; }
            if (station.IsDirty) { visibleToEyes = true; return true; }
            return false;
        }
        if (point.subject is Countertop counter && counter.IsDirty) { visibleToEyes = true; return true; }
        if (point.subject is KitchenWaste waste && waste.IsActive) { visibleToEyes = true; return true; }
        return false;
    }

    private bool IsWatchingPoint(InspectionPoint point)
    {
        if (!Present || point == null) return false;
        return IsWatchingPosition(point.LookPosition, point.transform);
    }

    public bool IsWatchingStation(CookingStation station)
    {
        if (!Present || station == null) return false;
        return IsWatchingPosition(station.InteractionAnchor.position, station.transform);
    }

    private bool IsWatchingPosition(Vector3 targetPos, Transform targetTransform)
    {
        Vector3 toTarget = targetPos - transform.position;
        Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
        if (flat.sqrMagnitude > visionRange * visionRange) return false;
        if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > visionAngle) return false;

        int mask = ~LayerMask.GetMask("Player", "Ignore Raycast", "Interactable");
        return !Physics.Linecast(transform.position + Vector3.up * 1.15f, targetPos + Vector3.up * 0.15f,
            out var hit, mask, QueryTriggerInteraction.Ignore)
            || hit.transform.IsChildOf(targetTransform);
    }

    private void RecoverNavigation()
    {
        SetAnimatorFlags(false, false);
        _recoveryAttempts++;
        if (_currentTarget != null) _blockedPoints.Add(_currentTarget);
        if (_agent != null && _agent.enabled)
        {
            if (_agent.isOnNavMesh) _agent.ResetPath();
            else if (NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)
                     && Mathf.Abs(hit.position.y - _floorY) < 0.4f)
                _agent.Warp(hit.position);
        }

        if (_recoveryAttempts >= 4)
        {
            SetState(InspectorState.Evaluate, 0f, "Concluding obstructed inspection");
            return;
        }
        SetState(InspectorState.ChooseTarget, 0f, "Rerouting inspection");
    }

    private enum ReportResult { Passed, Warning, Fine }

    private ReportResult PredictReport()
    {
        int hygiene = StoryManager.Instance != null ? StoryManager.Instance.Hygiene : 100;
        if (suspicion >= 75f || _majorFindings >= 2 || (suspicion >= 55f && hygiene < 45))
            return ReportResult.Fine;
        return _findings.Count > 0 || suspicion >= 40f || hygiene < 60
            ? ReportResult.Warning : ReportResult.Passed;
    }

    private void EvaluateCompletedReport()
    {
        CloseDialoguePanel();
        var result = PredictReport();
        if (result == ReportResult.Fine)
        {
            IssueFine("Inspection failed: violations recorded");
            return;
        }

        if (result == ReportResult.Warning)
        {
            _previousWarnings++;
            _lastResultSummary = $"Formal Warning ({_findings.Count} issues)";
            RestaurantReputation.Instance?.ChangeReputation(-4f);
            NotificationManager.Instance?.ShowCustom("Corbo issued a formal hygiene warning (-4 Rep).", Color.yellow);
            BeginLeave("Departing after warning");
            return;
        }

        _lastResultSummary = "Passed";
        RestaurantReputation.Instance?.ChangeReputation(2f);
        NotificationManager.Instance?.ShowCustom("Corbo passed the kitchen inspection (+2 Rep).", new Color(0.75f, 0.94f, 0.85f));
        BeginLeave("Departing after clean check");
    }

    private void RecordFinding(string description, bool major, string stationKey = null)
    {
        if (!_findings.Contains(description))
        {
            _findings.Add(description);
            if (major) _majorFindings++;
        }
        if (!string.IsNullOrEmpty(stationKey)) _flaggedStationKeys.Add(stationKey);
    }

    public void AddSuspicion(float amount)
    {
        if (!Present) return;
        float next = Mathf.Clamp(suspicion + amount, 0f, suspicionMax);
        if (Mathf.Approximately(next, suspicion)) return;
        suspicion = next;
        onSuspicionChanged.Invoke(suspicion);
        if (suspicion < suspicionMax) return;

        IssueFine("Maximum suspicion reached");
    }

    private void IssueFine(string reason)
    {
        if (_fineIssued || _bribed) return;
        _fineIssued = true;
        _previousFines++;
        _lastResultSummary = $"Fined ${fineAmount}";
        CloseDialoguePanel();
        SetState(InspectorState.Fine, 0f, reason);
        StoryManager.Instance?.AddParanoia(8f);
        onFineIssued.Invoke();
        AudioManager.Instance?.Play("inspector_fine");
        GameManager.Instance?.TriggerInspectorFine(fineAmount);
        BeginLeave("Departing after issuing fine");
    }

    public void ResetSuspicion()
    {
        suspicion = 0f;
        onSuspicionChanged.Invoke(0f);
    }

    public bool CanInteract(PlayerController player) =>
        Present && !_bribed && !_fineIssued && _state != InspectorState.Dialogue;

    public string Prompt(PlayerController player) =>
        $"E  Speak with Corbo · Suspicion {SuspicionPercent:P0}";

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        OpenDialoguePanel();
    }

    public void OpenDialoguePanel()
    {
        if (!CanInteract(null)) return;
        EnsurePanelUI();
        _stateBeforeDialogue = _state;
        _timerBeforeDialogue = _stateTimer;
        _activityBeforeDialogue = _activity;
        SetState(InspectorState.Dialogue, 0f, "Reviewing inspection report");
        ModalPause.Acquire(this);

        string forecast = PredictReport() switch
        {
            ReportResult.Fine => $"Likely Fine (${fineAmount})",
            ReportResult.Warning => "Likely Warning (-4 Rep)",
            _ => "Passing Inspection"
        };

        _panelUI.Open(
            _activityBeforeDialogue,
            SuspicionPercent,
            _findings,
            forecast,
            bribeAmount,
            fineAmount,
            PlayerEconomy.Instance?.Money ?? 0,
            _bribed,
            OnDialogueBribeClicked,
            CloseDialoguePanel);
    }

    private void OnDialogueBribeClicked()
    {
        if (TryBribe()) return;
        NotificationManager.Instance?.ShowCustom($"Corbo wants ${bribeAmount}.", Color.yellow);
    }

    private void CloseDialoguePanel()
    {
        _panelUI?.CloseSilent();
        ModalPause.Release(this);
        if (_state == InspectorState.Dialogue)
            SetState(_stateBeforeDialogue, _timerBeforeDialogue, _activityBeforeDialogue);
    }

    public bool TryBribe()
    {
        if (!Present || _bribed || _fineIssued || PlayerEconomy.Instance == null) return false;
        _bribed = true;
        if (!PlayerEconomy.Instance.ApplyBribeCost(bribeAmount))
        {
            _bribed = false;
            return false;
        }
        _lastResultSummary = $"Settled privately (${bribeAmount})";
        CloseDialoguePanel();
        onBribeTaken.Invoke();
        AudioManager.Instance?.Play("bribe");
        NotificationManager.Instance?.ShowCustom("Corbo takes the Taurasi and cash. The freezer stays locked.", Color.white);
        SetState(InspectorState.Bribed, 0f, "Bribe accepted");
        BeginLeave("Departing quietly");
        return true;
    }

    private void BeginLeave(string activity)
    {
        ResetSuspicion();
        _leaveTimeout = 9f;
        SetState(InspectorState.Leave, 0f, activity);
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
        {
            _agent.isStopped = false;
            _agent.SetDestination(_exitPos);
        }
    }

    private void UpdateLeaving()
    {
        _leaveTimeout -= Time.deltaTime;
        bool canWalk = _agent != null && _agent.enabled && _agent.isOnNavMesh;
        if (canWalk && _agent.isStopped) _agent.isStopped = false;
        bool reached = !canWalk || (!_agent.pathPending && _agent.remainingDistance <= 0.35f);
        SetAnimatorFlags(canWalk && _agent.velocity.sqrMagnitude > 0.04f, false);
        if (reached || _leaveTimeout <= 0f)
            ForceDepartImmediately();
    }

    private void ForceDepartImmediately()
    {
        if (_state == InspectorState.Departed && !gameObject.activeSelf) return;
        CloseDialoguePanel();
        _state = InspectorState.Departed;
        _activity = "Departed";
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            _agent.ResetPath();
        ResetSuspicion();
        UpdateBanner();
        gameObject.SetActive(false);
    }

    private void SetState(InspectorState next, float timer, string activity)
    {
        _state = next;
        _stateTimer = timer;
        _activity = activity;
    }

    private void SetAnimatorFlags(bool walking, bool inspecting)
    {
        if (_animator == null) return;
        if (_hasIsWalking) _animator.SetBool(IsWalkingHash, walking);
        if (_hasIsInspecting) _animator.SetBool(IsInspectingHash, inspecting);
    }
}
