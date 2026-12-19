using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public enum CopState { Patrol, Suspicious, Investigate, Chase, Search, ReturnToPatrol, Arrest, Alert }

public class CopNPC : MonoBehaviour
{
    [Header("Patrol")]
    public Transform[] patrolPoints;
    public float patrolSpeed = 2f;
    public float waitAtPointSeconds = 1.5f;
    [SerializeField, Range(0f, 55f)] private float patrolScanDegrees;

    [Header("Detection")]
    public float visionRange = 6f;
    [Range(10f, 90f)] public float visionAngle = 45f;
    public LayerMask playerLayer;
    public LayerMask obstacleLayer;
    [Min(0.05f)] public float suspicionBuildTime = 1.5f;
    [Min(0.1f)] public float suspicionDecay = 0.75f;
    [Min(0.1f)] public float hearingRange = 12f;
    [Range(0f, 1f)] public float hearingThreshold = 0.15f;
    [Range(0.1f, 1f)] public float sneakVisibility = 0.55f;

    [Header("Pursuit")]
    public float chaseSpeed = 4f;
    public float arrestRange = 0.8f;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.24f;
    [SerializeField, Min(1f)] private float investigationSeconds = 7f;
    [SerializeField, Min(1f)] private float searchSeconds = 5f;
    [SerializeField, Min(1f)] private float alertRadius = 18f;
    [SerializeField, Min(1f)] private float alertLifetime = 6f;

    public UnityEvent onCopSpotPlayer;
    public UnityEvent onArrestPlayer;
    public UnityEvent<float> onSuspicionChanged;
    public Light copSpotlight;

    private CopState _state;
    private int _point;
    private int _searchPoint;
    private float _suspicion;
    private float _lastVisionAt;
    private float _nextVision;
    private float _nextPath;
    private float _deadline;
    private float _waitUntil;
    private float _waitDuration;
    private Quaternion _arrivalHeading;
    private bool _leavingSpawn;
    private float _difficulty;
    private float _lastProgressAt;
    private float _lastRemaining;
    private bool _hasPath;
    private bool _seen;
    private bool _hasVisualEvidence;
    private bool _reportedPursuit;
    private bool _issuedAlert;
    private float _lastHeardAt = float.NegativeInfinity;
    private float _lastNoiseStrength;
    private float _lastAlertAt = float.NegativeInfinity;
    private Vector3 _lastKnownPosition;
    private Vector3 _lastHeardPosition;
    private Vector3 _evidence;
    private Vector3 _searchDestination;
    private PlayerController _player;
    private FlashlightController _flashlight;
    private Animator _animator;
    private NavMeshAgent _agent;
    private NavMeshPath _path;
    private readonly RaycastHit[] _sightHits = new RaycastHit[24];
    private static event Action<AlertReport> AlertRaised;

    private readonly struct AlertReport
    {
        public readonly CopNPC Source;
        public readonly Vector3 Position;
        public readonly float Severity;
        public readonly float Timestamp;

        public AlertReport(CopNPC source, Vector3 position, float severity)
        {
            Source = source;
            Position = position;
            Severity = severity;
            Timestamp = Time.time;
        }
    }

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int CopCheckHash = Animator.StringToHash("CopCheck");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    public CopState State => _state;
    public Vector3 LastKnownPosition => _lastKnownPosition;
    public Vector3 LastHeardPosition => _lastHeardPosition;
    public float SuspicionPercent => _suspicion;
    private bool OnMesh => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;
    private int WantedLevel => GameManager.Instance != null ? GameManager.Instance.WantedLevel : 1;

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _path = new NavMeshPath();
        _animator = GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        NightNoise.Heard += OnNoise;
        AlertRaised += ReceiveAlert;
    }

    void OnDisable()
    {
        NightNoise.Heard -= OnNoise;
        AlertRaised -= ReceiveAlert;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAlerts() => AlertRaised = null;

    public void ResetForNewNight()
    {
        gameObject.SetActive(true);
        var player = GameManager.Instance?.playerTransform;
        _player = player != null ? player.GetComponent<PlayerController>() : null;
        _flashlight = player != null ? player.GetComponent<FlashlightController>() : null;
        _difficulty = CampaignConfig.Active.Difficulty(GameManager.Instance?.Day ?? 1);
        _point = 0;
        _leavingSpawn = true;
        _lastKnownPosition = _lastHeardPosition = _evidence = Vector3.zero;
        _lastHeardAt = _lastAlertAt = float.NegativeInfinity;
        _reportedPursuit = _issuedAlert = _seen = _hasVisualEvidence = false;
        _waitUntil = 0f;
        _lastVisionAt = Time.time;
        _nextVision = 0f;
        SetSuspicion(0f);
        if (_agent == null && TryGetComponent(out NavMeshAgent agent)) _agent = agent;
        if (patrolPoints != null && patrolPoints.Length > 0 && patrolPoints[0] != null)
        {
            var start = patrolPoints[0];
            if (_agent != null && NavMesh.SamplePosition(start.position, out var hit, 2f, _agent.areaMask))
                _agent.Warp(hit.position);
            transform.rotation = patrolPoints.Length > 1 && patrolPoints[1] != null
                ? Quaternion.LookRotation(Planar(patrolPoints[1].position - start.position), Vector3.up) : start.rotation;
        }
        Transition(CopState.Patrol);
    }

    public void ResetSuspicion()
    {
        SetSuspicion(0f);
        _seen = _hasVisualEvidence = false;
        Transition(CopState.Patrol);
    }

    void Update()
    {
        if (GameManager.Instance?.State != CampaignState.NightScavenging
            || GameManager.Instance?.IsWorldAvailable != true || ModalPause.IsPaused || _state == CopState.Arrest) return;

        SampleVision();
        switch (_state)
        {
            case CopState.Patrol:
            case CopState.ReturnToPatrol:
                UpdatePatrol();
                break;
            case CopState.Chase:
                UpdatePursuit();
                break;
            case CopState.Alert:
            case CopState.Investigate:
                if (Time.time >= _deadline || Move(_evidence, patrolSpeed, 0.5f))
                    BeginSearch();
                break;
            case CopState.Search:
                UpdateSearch();
                break;
        }

        if (_animator != null) _animator.SetBool(IsWalkingHash, OnMesh && _agent.velocity.sqrMagnitude > 0.025f);
        if (copSpotlight != null) copSpotlight.color = _state switch
        {
            CopState.Patrol or CopState.ReturnToPatrol => Color.white,
            CopState.Chase or CopState.Arrest => Color.red,
            _ => Color.yellow
        };
    }

    private void SampleVision()
    {
        if (Time.time < _nextVision) return;
        float elapsed = Mathf.Min(0.15f, Time.time - _lastVisionAt);
        _lastVisionAt = Time.time;
        _nextVision = Time.time + 0.07f;
        _seen = TrySeePlayer(out var position);
        if (_seen)
        {
            _lastKnownPosition = position;
            _hasVisualEvidence = true;
            if (_state == CopState.Chase) return;
            if (_state != CopState.Suspicious)
            {
                Transition(CopState.Suspicious);
                _animator?.SetTrigger(CopCheckHash);
            }
            Face(position);
            float visibility = _player.IsSneaking ? sneakVisibility : _player.IsSprinting ? 1.35f : _player.IsMoving ? 1f : 0.86f;
            float attention = Mathf.Lerp(0.8f, 1.12f, _difficulty) + 0.09f * (WantedLevel - 1);
            SetSuspicion(_suspicion + elapsed * visibility * attention / Mathf.Max(0.05f, suspicionBuildTime));
            if (_suspicion < 1f) return;
            Transition(CopState.Chase);
            onCopSpotPlayer?.Invoke();
            if (!_reportedPursuit)
            {
                _reportedPursuit = true;
                GameManager.Instance.TryRecordPoliceSightings();
                NotificationManager.Instance?.ShowCustom("Police spotted you. Break line of sight.", Color.yellow);
            }
            if (!_issuedAlert)
            {
                _issuedAlert = true;
                AlertRaised?.Invoke(new AlertReport(this, position, 1f));
            }
        }
        else
        {
            SetSuspicion(_suspicion - elapsed * suspicionDecay);
            if (_state is CopState.Chase or CopState.Suspicious)
                Investigate(_lastKnownPosition, CopState.Investigate);
        }
    }

    private bool TrySeePlayer(out Vector3 position)
    {
        position = default;
        if (_player == null || _player.IsHiding) return false;
        var target = _player.transform.position;
        float range = visionRange * (_flashlight?.DetectionMult ?? 1f)
            * Mathf.Lerp(0.87f, 1.13f, _difficulty) * (1f + 0.07f * (WantedLevel - 1));
        if (_player.IsSneaking) range *= sneakVisibility + 0.1f;
        Vector3 delta = Planar(target - transform.position);
        if (delta.sqrMagnitude > range * range) return false;
        if (delta.sqrMagnitude > arrestRange * arrestRange
            && Vector3.Dot(transform.forward, delta.normalized) < Mathf.Cos(visionAngle * Mathf.Deg2Rad)) return false;
        if (IsOccluded(target)) return false;
        position = target;
        return true;
    }

    private bool IsOccluded(Vector3 target)
    {
        Vector3 origin = transform.position + Vector3.up * 0.85f;
        Vector3 offset = target + Vector3.up * 0.35f - origin;
        int mask = (obstacleLayer.value | LayerMask.GetMask("Default")) & ~LayerMask.GetMask("Player", "Ignore Raycast");
        int count = Physics.RaycastNonAlloc(origin, offset.normalized, _sightHits, offset.magnitude, mask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = _sightHits[i].transform;
            if (!hit.IsChildOf(transform) && (_player == null || !hit.IsChildOf(_player.transform))) return true;
        }
        return count == _sightHits.Length;
    }

    private void OnNoise(NightNoise noise)
    {
        if (GameManager.Instance?.IsWorldAvailable != true || _state == CopState.Arrest) return;
        float distance = Vector3.Distance(transform.position, noise.Position);
        float maximum = Mathf.Min(hearingRange, noise.Radius);
        if (maximum <= 0f || distance > maximum) return;
        bool occluded = IsOccluded(noise.Position);
        if (noise.Crime && !occluded && TrySeePlayer(out _))
            GameManager.Instance.TryRecordWitnessedCrime(noise.Timestamp);
        if (_state == CopState.Chase || _seen) return;
        float strength = noise.Intensity * (1f - distance / maximum) * (occluded ? 0.45f : 1f);
        if (strength < hearingThreshold
            || (noise.Timestamp - _lastHeardAt < 0.8f && strength <= _lastNoiseStrength + 0.12f)) return;
        _lastHeardPosition = noise.Position;
        _lastHeardAt = noise.Timestamp;
        _lastNoiseStrength = strength;
        if (_state != CopState.Alert || strength >= 0.45f)
            Investigate(_lastHeardPosition, CopState.Investigate);
    }

    private void ReceiveAlert(AlertReport alert)
    {
        if (_state is CopState.Arrest or CopState.Chase || _seen || ReferenceEquals(alert.Source, this)
            || Time.time - alert.Timestamp > alertLifetime || alert.Timestamp - _lastAlertAt < 1f
            || Planar(alert.Source.transform.position - transform.position).sqrMagnitude > alertRadius * alertRadius)
            return;
        _lastAlertAt = alert.Timestamp;
        SetSuspicion(Mathf.Max(_suspicion, Mathf.Clamp01(alert.Severity) * 0.25f));
        Investigate(alert.Position, CopState.Alert);
    }

    private void UpdatePursuit()
    {
        if (!_seen || !_hasVisualEvidence) return;
        Move(_lastKnownPosition, chaseSpeed, 0.15f);
        if (Planar(_lastKnownPosition - transform.position).sqrMagnitude <= arrestRange * arrestRange
            && TrySeePlayer(out var current) && Planar(current - transform.position).sqrMagnitude <= arrestRange * arrestRange)
            Arrest();
    }

    private void Investigate(Vector3 position, CopState state)
    {
        _evidence = position;
        Transition(state);
        _deadline = Time.time + investigationSeconds;
    }

    private void BeginSearch()
    {
        Transition(CopState.Search);
        _deadline = Time.time + searchSeconds + (WantedLevel - 1) * CampaignConfig.Active.HeatSearchBonus;
        _searchPoint = 0;
        _searchDestination = _evidence;
    }

    private void UpdateSearch()
    {
        if (Time.time >= _deadline)
        {
            Transition(CopState.ReturnToPatrol);
            return;
        }
        if (!Move(_searchDestination, patrolSpeed, 0.55f)) return;
        transform.Rotate(Vector3.up, 100f * Time.deltaTime);
        _searchPoint++;
        var offset = Quaternion.Euler(0f, _searchPoint * 137.5f, 0f) * Vector3.forward;
        _searchDestination = _evidence + offset * (1.2f + _searchPoint % 3 * 0.8f);
        _nextPath = 0f;
    }

    private void UpdatePatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (Time.time < _waitUntil)
        {
            if (patrolScanDegrees > 0f)
            {
                float progress = 1f - (_waitUntil - Time.time) / _waitDuration;
                float sweep = Mathf.Sin(progress * 2f * Mathf.PI) * patrolScanDegrees;
                transform.rotation = _arrivalHeading * Quaternion.Euler(0f, sweep, 0f);
            }
            return;
        }
        var point = patrolPoints[_point];
        if (point != null && !Move(point.position, patrolSpeed * (1f + 0.06f * (WantedLevel - 1)), 0.35f)) return;
        _point = (_point + 1) % patrolPoints.Length;
        if (_state == CopState.ReturnToPatrol) Transition(CopState.Patrol);
        _arrivalHeading = transform.rotation;
        _waitDuration = waitAtPointSeconds / (1f + 0.15f * (WantedLevel - 1));
        // The first waypoint is the spawn marker. Begin walking on the reveal.
        _waitUntil = Time.time + (_leavingSpawn ? 0f : _waitDuration);
        _leavingSpawn = false;
    }

    private bool Move(Vector3 target, float speed, float stop)
    {
        if (!OnMesh) return true;
        _agent.speed = speed;
        _agent.stoppingDistance = stop;
        if (Planar(target - transform.position).sqrMagnitude <= stop * stop) { StopPath(); return true; }

        if (Time.time >= _nextPath)
        {
            _nextPath = Time.time + repathInterval;
            if (!_hasPath || !_agent.hasPath || _agent.isPathStale || Planar(_agent.destination - target).sqrMagnitude > 0.25f)
            {
                if (!NavMesh.SamplePosition(target, out var hit, 1.8f, _agent.areaMask)
                    || !_agent.CalculatePath(hit.position, _path) || _path.status == NavMeshPathStatus.PathInvalid
                    || !_agent.SetPath(_path))
                {
                    StopPath();
                    _nextPath = Time.time + repathInterval;
                    return true;
                }
                _agent.isStopped = false;
                _hasPath = true;
            }
        }
        if (!_hasPath || _agent.pathPending) return false;
        if (_agent.remainingDistance <= stop + 0.08f)
        {
            StopPath();
            _nextPath = Time.time + repathInterval;
            return true;
        }
        if (_agent.velocity.sqrMagnitude > 0.04f || _agent.remainingDistance < _lastRemaining - 0.12f)
        {
            _lastProgressAt = Time.time;
            _lastRemaining = _agent.remainingDistance;
        }
        if (Time.time - _lastProgressAt < 2.5f) return false;
        StopPath();
        return true;
    }

    private void StopPath()
    {
        if (OnMesh)
        {
            _agent.ResetPath();
            _agent.isStopped = true;
        }
        _hasPath = false;
        _nextPath = 0f;
        _lastRemaining = float.PositiveInfinity;
        _lastProgressAt = Time.time;
    }

    private void Face(Vector3 target)
    {
        var delta = Planar(target - transform.position);
        if (delta.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(delta), 65f);
    }

    private static Vector3 Planar(Vector3 vector) => new Vector3(vector.x, 0f, vector.z);

    private void Transition(CopState state)
    {
        _state = state;
        StopPath();
    }

    private void SetSuspicion(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Approximately(value, _suspicion)) return;
        _suspicion = value;
        onSuspicionChanged?.Invoke(_suspicion * 100f);
    }

    private void Arrest()
    {
        Transition(CopState.Arrest);
        if (copSpotlight != null) copSpotlight.color = Color.red;
        _animator?.SetTrigger(AttackHash);
        onArrestPlayer?.Invoke();
        GameManager.Instance?.TriggerArrest();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public CopState DebugState => _state;
#endif

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, visionRange);
        Gizmos.DrawRay(transform.position, Quaternion.Euler(0f, -visionAngle, 0f) * transform.forward * visionRange);
        Gizmos.DrawRay(transform.position, Quaternion.Euler(0f, visionAngle, 0f) * transform.forward * visionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, arrestRange);
    }
}
