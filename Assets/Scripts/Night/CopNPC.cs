using UnityEngine;
using UnityEngine.Events;
using System.Collections;

public enum CopState { Patrol, Suspicious, Investigate, Chase, Search, ReturnToPatrol, Arrest }

public class CopNPC : MonoBehaviour
{
    [Header("Patrol")]
    public Transform[] patrolPoints;
    public float patrolSpeed          = 2f;
    public float waitAtPointSeconds   = 1.5f;

    [Header("Detection")]
    public float visionRange          = 6f;
    [Range(10f, 90f)]
    public float visionAngle          = 45f;
    public LayerMask playerLayer;
    public LayerMask obstacleLayer;
    public float suspicionBuildTime   = 1.5f;

    [Header("Chase")]
    public float chaseSpeed           = 4f;
    public float arrestRange          = 0.8f;

    public UnityEvent onCopSpotPlayer;
    public UnityEvent onArrestPlayer;
    public UnityEvent<float> onSuspicionChanged;

    [Header("Visuals")]
    public Light copSpotlight;

    private CopState  _state = CopState.Patrol;
    private int       _currentPoint;
    private Transform _player;
    private PlayerController _playerController;
    private float     _suspicionTimer;
    private bool      _isWaiting;
    private FlashlightController _playerFlashlight;
    private Animator             _animator;
    private bool                 _lastIsMoving;

    private readonly RaycastHit[] _visionHits = new RaycastHit[1];
    private float _visionCheckTimer;
    private bool _canSeePlayerCached;
    private Vector3 _lastKnownPosition;
    private float _searchRemaining;
    private float _difficulty;

    private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
    private static readonly int CopCheckHash = Animator.StringToHash("CopCheck");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p)
        {
            _player           = p.transform;
            _playerFlashlight = p.GetComponent<FlashlightController>();
            _playerController = p.GetComponent<PlayerController>();
        }
    }

    void Update()
    {
        if (GameManager.Instance?.State != CampaignState.NightScavenging
            || GameManager.Instance?.IsWorldAvailable != true || ModalPause.IsPaused) return;
        if (_animator != null)
        {
            bool isMoving = (_state == CopState.Patrol && !_isWaiting) || _state is CopState.Chase or CopState.Investigate or CopState.ReturnToPatrol;
            if (isMoving != _lastIsMoving)
            {
                _lastIsMoving = isMoving;
                _animator.SetBool(IsWalkingHash, isMoving);
            }
        }

        if (copSpotlight != null)
        {
            if (_state == CopState.Patrol) copSpotlight.color = Color.white;
            else if (_state is CopState.Suspicious or CopState.Investigate or CopState.Search) copSpotlight.color = Color.yellow;
            else if (_state == CopState.Chase || _state == CopState.Arrest) copSpotlight.color = Color.red;
        }

        switch (_state)
        {
            case CopState.Patrol:     UpdatePatrol();     break;
            case CopState.Suspicious: UpdateSuspicious(); break;
            case CopState.Chase:      UpdateChase();      break;
            case CopState.Investigate: UpdateInvestigation(); break;
            case CopState.Search: UpdateSearch(); break;
            case CopState.ReturnToPatrol: ReturnToPatrol(); break;
        }
    }

    void UpdatePatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        if (CheckVisionThrottled()) { TransitionTo(CopState.Suspicious); return; }
        if (_playerController != null && _playerController.IsSprinting && _player != null
            && (_player.position - transform.position).sqrMagnitude < 12f
            && HasLineOfSight(_player.position))
        {
            _lastKnownPosition = _player.position;
            _searchRemaining = 3f;
            TransitionTo(CopState.Investigate);
            return;
        }
        if (_isWaiting) return;

        Vector3 targetPos = patrolPoints[_currentPoint].position;
        MoveTowards(targetPos, patrolSpeed);

        float dx = transform.position.x - targetPos.x;
        float dz = transform.position.z - targetPos.z;
        if (dx * dx + dz * dz < 0.25f * 0.25f)
            StartCoroutine(WaitAndNext());
    }

    private bool CheckVisionThrottled()
    {
        _visionCheckTimer -= Time.deltaTime;
        if (_visionCheckTimer <= 0f)
        {
            _visionCheckTimer = 0.06f;
            _canSeePlayerCached = CanSeePlayer();
        }
        return _canSeePlayerCached;
    }

    IEnumerator WaitAndNext()
    {
        _isWaiting = true;
        yield return new WaitForSeconds(waitAtPointSeconds);
        _currentPoint = (_currentPoint + 1) % patrolPoints.Length;
        _isWaiting = false;
    }
    public void ResetSuspicion()
    {
        _suspicionTimer = 0f;
        onSuspicionChanged?.Invoke(0f);
        if (_state == CopState.Chase) TransitionTo(CopState.Patrol);
    }

    /// <summary>
    /// Полный сброс копа на новую ночь: возврат на стартовую точку,
    /// сброс состояния и подозрения, перезапуск патруля.
    /// </summary>
    public void ResetForNewNight()
    {
        StopAllCoroutines();
        _suspicionTimer = 0f;
        _isWaiting = false;
        _currentPoint = 0;
        _visionCheckTimer = 0f;
        _canSeePlayerCached = false;
        _difficulty = CampaignConfig.Active.Difficulty(GameManager.Instance?.Day ?? 1);
        _state = CopState.Patrol;
        onSuspicionChanged?.Invoke(0f);

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            transform.position = patrolPoints[0].position;
            transform.rotation = patrolPoints[0].rotation;
        }

        gameObject.SetActive(true);
    }

    void UpdateSuspicious()
    {
        if (CheckVisionThrottled())
        {
            if (_suspicionTimer == 0f && _animator != null)
                _animator.SetTrigger(CopCheckHash);

            float visibility = _playerController != null && _playerController.IsSneaking ? 0.45f
                : _playerController != null && _playerController.IsSprinting ? 1.45f : 1f;
            _suspicionTimer += Time.deltaTime * visibility * Mathf.Lerp(0.65f, 1.2f, _difficulty);
            _lastKnownPosition = _player.position;
            onSuspicionChanged?.Invoke(SuspicionPercent * 100f);

            if (_suspicionTimer >= suspicionBuildTime)
            {
                onCopSpotPlayer?.Invoke();
                NotificationManager.Instance?.ShowCustom("Police spotted you. Break line of sight.", Color.yellow);
                TransitionTo(CopState.Chase);
            }
        }
        else
        {
            _suspicionTimer -= Time.deltaTime * 2f;
            _suspicionTimer = Mathf.Max(0f, _suspicionTimer);
            onSuspicionChanged?.Invoke(SuspicionPercent * 100f);

            if (_suspicionTimer <= 0f)
            {
                _searchRemaining = 2f;
                TransitionTo(CopState.Investigate);
            }
        }
    }

    void UpdateChase()
    {
        if (_player == null || !HasLineOfSight(_player.position)
            || (_player.position - transform.position).sqrMagnitude > 150f)
        {
            _searchRemaining = 3f;
            TransitionTo(CopState.Investigate);
            return;
        }
        _lastKnownPosition = _player.position;
        MoveTowards(_lastKnownPosition, chaseSpeed);
        if (HorizontalDistance(_lastKnownPosition) < arrestRange) Arrest();
    }

    void UpdateInvestigation()
    {
        if (CheckVisionThrottled()) { TransitionTo(CopState.Suspicious); return; }
        _searchRemaining -= Time.deltaTime;
        MoveTowards(_lastKnownPosition, patrolSpeed);
        if (HorizontalDistance(_lastKnownPosition) > 0.35f && _searchRemaining > 0f) return;
        _searchRemaining = 2f;
        TransitionTo(CopState.Search);
    }

    void UpdateSearch()
    {
        if (CheckVisionThrottled()) { TransitionTo(CopState.Suspicious); return; }
        _searchRemaining -= Time.deltaTime;
        transform.Rotate(0f, 110f * Time.deltaTime, 0f);
        if (_searchRemaining <= 0f)
        {
            ResetSuspicion();
            _searchRemaining = 5f;
            TransitionTo(CopState.ReturnToPatrol);
        }
    }

    void ReturnToPatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            TransitionTo(CopState.Patrol);
            return;
        }
        _searchRemaining -= Time.deltaTime;
        var target = patrolPoints[_currentPoint].position;
        MoveTowards(target, patrolSpeed);
        if (HorizontalDistance(target) < 0.3f || _searchRemaining <= 0f) TransitionTo(CopState.Patrol);
    }

    float HorizontalDistance(Vector3 target)
    {
        var offset = target - transform.position;
        return Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z);
    }

    void Arrest()
    {
        _state = CopState.Arrest;
        if (_animator != null) _animator.SetTrigger(AttackHash);

        onArrestPlayer?.Invoke();
        GameManager.Instance?.TriggerArrest();
    }

    bool CanSeePlayer()
    {
        if (_player == null) return false;
        Vector3 toPlayer = _player.position - transform.position;

        // Фонарик расширяет эффективный радиус зрения
        float mult   = _playerFlashlight != null ? _playerFlashlight.DetectionMult : 1f;
        float range = visionRange * mult * Mathf.Lerp(0.87f, 1.13f, _difficulty);
        if (_playerController != null && _playerController.IsSneaking) range *= 0.65f;
        float distanceSq = toPlayer.sqrMagnitude;
        if (distanceSq > range * range) return false;

        float dot = Vector3.Dot(transform.forward, toPlayer);
        if (dot <= 0f) return false;

        float cos = Mathf.Cos(visionAngle * Mathf.Deg2Rad);
        if (dot * dot < distanceSq * cos * cos) return false;

        return HasLineOfSight(_player.position);
    }

    bool HasLineOfSight(Vector3 target)
    {
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        Vector3 offset = target + Vector3.up * 0.5f - origin;
        return Physics.RaycastNonAlloc(origin, offset.normalized, _visionHits, offset.magnitude,
            obstacleLayer, QueryTriggerInteraction.Ignore) == 0;
    }

    void MoveTowards(Vector3 target, float speed)
    {
        Vector3 targetAtSameHeight = new Vector3(target.x, transform.position.y, target.z);

        Vector3 dir = (targetAtSameHeight - transform.position);
        if (dir.sqrMagnitude > 0.01f) transform.forward = dir.normalized;

        float step = speed * Time.deltaTime;
        if (dir.sqrMagnitude > 0.001f && Physics.Raycast(transform.position + Vector3.up * 0.4f,
            dir.normalized, step + 0.15f, obstacleLayer, QueryTriggerInteraction.Ignore)) return;
        transform.position = Vector3.MoveTowards(transform.position, targetAtSameHeight, step);
    }

    void TransitionTo(CopState newState)
    {
        _state = newState;
        _visionCheckTimer = 0f;
    }

    public float SuspicionPercent => Mathf.Clamp01(_suspicionTimer / suspicionBuildTime);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public CopState DebugState => _state;
#endif

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, visionRange);

        Vector3 leftBoundary = Quaternion.Euler(0, -visionAngle, 0) * transform.forward;
        Vector3 rightBoundary = Quaternion.Euler(0, visionAngle, 0) * transform.forward;

        Gizmos.DrawLine(transform.position, transform.position + leftBoundary * visionRange);
        Gizmos.DrawLine(transform.position, transform.position + rightBoundary * visionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, arrestRange);
    }
}
