using UnityEngine;
using UnityEngine.Events;

public class InspectorAI : MonoBehaviour, IInteractable
{
    public Transform[] waypoints;
    public float roamSpeed = 1.15f;
    public float waitAtWaypointSeconds = 3f;
    public float visionRange = 5f;
    public float visionAngle = 60f;
    [Range(0f, 100f)] public float suspicion;
    public float suspicionDecayRate = 3f;
    public float suspicionMax = 100f;
    public int fineAmount = 65;
    public int bribeAmount = 50;

    public UnityEvent onInspectorWatching = new();
    public UnityEvent<float> onSuspicionChanged = new();
    public UnityEvent onFineIssued = new();
    public UnityEvent onBribeTaken = new();

    private enum State { Inspecting, Waiting, Departed }
    private State _state = State.Departed;
    private static InspectorAI _current;
    private CookingStation[] _stations;
    private Vector3 _arrival;
    private int _nextWaypoint;
    private float _remaining;
    private float _wait;
    private bool _bribed;

    public static InspectorAI Current => _current;
    public bool Present => _state != State.Departed;
    public float SuspicionPercent => suspicion / Mathf.Max(1, suspicionMax);

    void Awake()
    {
        if (_current == null) _current = this;
        _arrival = transform.position;
    }

    void OnDestroy()
    {
        if (_current == this) _current = null;
    }

    public static void Install(GameManager game)
    {
        if (_current != null) return;
        var config = CampaignConfig.Active;
        var root = new GameObject("Inspector Corbo");
        int layer = LayerMask.NameToLayer("Interactable");
        root.layer = layer >= 0 ? layer : 0;
        var route = game.InspectorWaypoints;
        root.transform.position = route != null && route.Length > 0 && route[0] != null
            ? route[0].position : game.daySpawnPosition + new Vector3(0.6f, -0.15f, 0.7f);
        var collider = root.AddComponent<CapsuleCollider>();
        collider.center = Vector3.up * 0.55f;
        collider.radius = 0.3f;
        collider.height = 1.1f;
        collider.isTrigger = true;
        var modelAsset = config.InspectorModel;
        if (modelAsset != null
            && Instantiate((Object)modelAsset, root.transform) is GameObject model)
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
            placeholder.transform.localPosition = Vector3.up * 0.55f;
            placeholder.transform.localScale = Vector3.one * 0.55f;
            placeholder.GetComponent<Collider>().enabled = false;
        }
        root.AddComponent<InspectorAI>().waypoints = route;
        root.SetActive(false);
    }

    public int SecondsLeft => Mathf.CeilToInt(_remaining);
    public static bool ShouldVisit(int day, int sick, float roll) =>
        day == 5 || ((day == 4 || day == 6) && sick > 3 && roll < 0.75f);

    public static void BeginVisits(int day)
    {
        if (_current == null) return;
        _current.Arrive(day);
    }

    public static void EndVisits() => _current?.Depart();

    public static void ReportUnsafeService()
    {
        if (_current != null && _current.Present) _current.AddSuspicion(30f);
    }

    void Arrive(int day)
    {
        _stations = FindObjectsByType<CookingStation>(FindObjectsSortMode.None);
        _remaining = Mathf.Lerp(17f, 35f, CampaignConfig.Active.Difficulty(day));
        _nextWaypoint = 0;
        _bribed = false;
        _state = State.Inspecting;
        transform.position = _arrival;
        gameObject.SetActive(true);
        ResetSuspicion();
        var story = StoryManager.Instance;
        if (story != null)
        {
            AddSuspicion(Mathf.Min(55f, (100 - story.Hygiene) * 0.55f + story.SicknessCount * 4f));
            story.AddParanoia(3f);
        }
        onInspectorWatching.Invoke();
        NotificationManager.Instance?.ShowCustom($"Corbo is inspecting. Fine ${fineAmount} / Bribe ${bribeAmount}", Color.yellow);
    }

    void Update()
    {
        if (!Present || ModalPause.IsPaused) return;
        _remaining -= Time.deltaTime;
        if (_remaining <= 0f)
        {
            NotificationManager.Instance?.ShowCustom("Corbo signs the inspection sheet.", Color.white);
            Depart();
            return;
        }

        if (waypoints?.Length > 0 && _state == State.Inspecting)
        {
            Transform target = waypoints[_nextWaypoint];
            bool arrived = true;
            if (target != null)
            {
                var direction = target.position - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.02f) transform.forward = direction.normalized;
                transform.position = Vector3.MoveTowards(transform.position, target.position, Time.deltaTime * roamSpeed);
                arrived = Vector3.Distance(transform.position, target.position) <= 0.15f;
            }
            if (arrived)
            {
                _state = State.Waiting;
                _wait = waitAtWaypointSeconds;
            }
        }
        else if (_state == State.Waiting && (_wait -= Time.deltaTime) <= 0f)
        {
            _nextWaypoint = (_nextWaypoint + 1) % waypoints.Length;
            _state = State.Inspecting;
        }

        bool observed = false;
        foreach (var station in _stations)
            if (station != null && station.IsUnsafe && !station.IsIngredientHidden && IsWatchingStation(station))
                observed = true;
        int wanted = GameManager.Instance?.WantedLevel ?? 1;
        float scrutiny = 1f + 0.08f * (wanted - 1);
        // Uncollected burnt food is a heat violation regardless of provenance.
        bool overheated = System.Array.Exists(_stations, s => s != null && s.State == StationState.Overcooked);
        bool filthy = StoryManager.Instance != null && StoryManager.Instance.Hygiene < 45;
        if (overheated || filthy) { AddSuspicion((overheated ? 12 : 6) * scrutiny * Time.deltaTime); return; }
        AddSuspicion((observed ? 24f * scrutiny : -suspicionDecayRate) * Time.deltaTime);
    }

    public bool IsWatchingStation(CookingStation station)
    {
        if (!Present || station == null) return false;
        Vector3 toStation = station.transform.position - transform.position;
        return toStation.sqrMagnitude <= visionRange * visionRange
            && (waypoints == null || waypoints.Length == 0 || Vector3.Angle(transform.forward, toStation) <= visionAngle / 2f)
            && (!Physics.Linecast(transform.position + Vector3.up * 1.15f, station.transform.position + Vector3.up * 0.25f,
                out var hit, Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Player"), QueryTriggerInteraction.Ignore)
                || hit.transform.IsChildOf(station.transform));
    }

    public void AddSuspicion(float amount)
    {
        if (!Present) return;
        float next = Mathf.Clamp(suspicion + amount, 0f, suspicionMax);
        if (Mathf.Approximately(next, suspicion)) return;
        suspicion = next;
        onSuspicionChanged.Invoke(suspicion);
        if (suspicion < suspicionMax) return;
        StoryManager.Instance?.AddParanoia(8);
        onFineIssued.Invoke();
        AudioManager.Instance?.Play("inspector_fine");
        GameManager.Instance?.TriggerInspectorFine(fineAmount);
        Depart();
    }

    public void ResetSuspicion()
    {
        suspicion = 0f;
        onSuspicionChanged.Invoke(0f);
    }

    public void NotifyPlayerCleaned(Vector3 position, float hygieneGain)
    {
        if (!Present) return;
        if ((position - transform.position).sqrMagnitude <= visionRange * visionRange)
            AddSuspicion(-Mathf.Clamp(hygieneGain * 0.6f, 2f, 8f));
    }

    public bool CanInteract(PlayerController player) => Present && !_bribed;
    public string Prompt(PlayerController player) =>
        $"E  Bribe Corbo (${bribeAmount}) / Suspicion {SuspicionPercent:P0}";

    public void Interact(PlayerController player)
    {
        if (!TryBribe())
            NotificationManager.Instance?.ShowCustom($"Corbo wants ${bribeAmount}.", Color.yellow);
    }

    public bool TryBribe()
    {
        if (!Present || _bribed || PlayerEconomy.Instance == null) return false;
        _bribed = true;
        if (!PlayerEconomy.Instance.ApplyBribeCost(bribeAmount))
        {
            _bribed = false;
            return false;
        }
        onBribeTaken.Invoke();
        AudioManager.Instance?.Play("bribe");
        NotificationManager.Instance?.ShowCustom("Corbo takes the Taurasi and cash. The freezer stays locked.", Color.white);
        Depart();
        return true;
    }

    void Depart()
    {
        if (!Present) return;
        _state = State.Departed;
        ResetSuspicion();
        gameObject.SetActive(false);
    }
}
