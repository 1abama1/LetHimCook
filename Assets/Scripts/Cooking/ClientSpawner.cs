using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Спавнит клиентов и управляет очередью к окошку.
///
/// Точка 1 (spawnPoint)  — место появления
/// Точка 2 (windowPoint) — окошко, куда подходит первый в очереди
/// Точка 3 (exitPoint)   — точка выхода после обслуживания / злого ухода
/// </summary>
public class ClientSpawner : MonoBehaviour
{
    [Header("Points")]
    public Transform spawnPoint;   // точка 1 — место спавна
    public Transform windowPoint;  // точка 2 — окошко выдачи
    public Transform exitPoint;    // точка 3 — выход

    [Header("Queue Settings")]
    [Tooltip("Расстояние между клиентами в очереди")]
    public float queueSpacing = 1.2f;

    [Header("Spawn Settings")]
    public List<GameObject> clientPrefabs = new List<GameObject>();
    public float spawnInterval = 15f;
    public int maxClients = 6;

    // Очередь: [0] — у окошка, [1],[2]... — стоят сзади
    private readonly List<ClientNPC> _queue = new List<ClientNPC>();

    private float _spawnTimer;
    private float _cleanupTimer = 1.5f;
    private bool _isDayPhase;
    private int _orderSequence;
    private GameManager _boundGameManager;
    private readonly List<ClientNPC> _spawnedClients = new();
    public ClientNPC WindowCustomer => _queue.Count > 0 && _queue[0] != null && _queue[0].IsAtWindow ? _queue[0] : null;

    // ──────────────────────────────────────────────────────────────
    void Start()
    {
        _boundGameManager = GameManager.Instance;
        if (_boundGameManager != null)
        {
            _boundGameManager.onDayBegin.AddListener(OnDayBegin);
            _boundGameManager.onNightBegin.AddListener(OnNightBegin);
            _isDayPhase = _boundGameManager.State == CampaignState.RestaurantOpen;
        }
        _spawnTimer = spawnInterval;
    }

    void OnDestroy()
    {
        if (_boundGameManager != null)
        {
            _boundGameManager.onDayBegin.RemoveListener(OnDayBegin);
            _boundGameManager.onNightBegin.RemoveListener(OnNightBegin);
            _boundGameManager = null;
        }
    }

    void Update()
    {
        if (!_isDayPhase) return;

        // Редкая проверка на случай неожиданного уничтожения клиентов (раз в 1.5 сек без аллокаций)
        _cleanupTimer -= Time.deltaTime;
        if (_cleanupTimer <= 0f)
        {
            _cleanupTimer = 1.5f;
            CleanDeadClients();
        }

        if (_queue.Count >= CampaignConfig.Active.MaxCustomers) return;

        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer <= 0f)
        {
            SpawnClient();
            float reputation = RestaurantReputation.Instance != null ? RestaurantReputation.Instance.reputation : 50f;
            float difficulty = CampaignConfig.Active.Difficulty(GameManager.Instance?.Day ?? 1);
            _spawnTimer = CampaignConfig.Active.CustomerSpawnRate
                * Mathf.Lerp(1.2f, 0.85f, reputation / 100f) * Mathf.Lerp(1.1f, 0.82f, difficulty);
        }
    }

    private void CleanDeadClients()
    {
        bool headLost = _queue.Count > 0 && _queue[0] == null;
        bool changed = false;
        for (int i = _queue.Count - 1; i >= 0; i--)
        {
            if (_queue[i] == null)
            {
                _queue.RemoveAt(i);
                changed = true;
            }
        }
        if (changed)
            RefreshQueuePositions();
        if (headLost && _queue.Count > 0)
            _queue[0].GoToWindow();
    }

    // ──────────────────────────────────────────────────────────────
    void SpawnClient()
    {
        if (clientPrefabs == null || clientPrefabs.Count == 0 || spawnPoint == null || windowPoint == null || exitPoint == null) return;
        var recipe = RecipeManager.Instance?.SelectOrder(_orderSequence);
        if (recipe == null) return;

        // Выбираем случайный префаб из списка
        GameObject prefab = clientPrefabs[Random.Range(0, clientPrefabs.Count)];
        
        // Защита от пустых слотов (None) в инспекторе
        if (prefab == null) return;

        GameObject go = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);
        ClientNPC npc = go.GetComponent<ClientNPC>();
        if (npc == null) { Destroy(go); return; }

        float difficulty = CampaignConfig.Active.Difficulty(GameManager.Instance?.Day ?? 1);
        int day = GameManager.Instance?.Day ?? 1;
        long orderId = ++_orderSequence;
        CustomerProfile profile = SelectProfile(day, orderId);
        npc.Init(this, orderId, recipe, CampaignConfig.Active.CustomerPatience - difficulty * 9f + recipe.extraPatience, profile);
        _spawnedClients.RemoveAll(client => client == null);
        _spawnedClients.Add(npc);
        _queue.Add(npc);
        RefreshQueuePositions();

        // Если первый — сразу идёт к окошку
        if (_queue.Count == 1)
        {
            npc.GoToWindow();
            AudioManager.Instance?.Play("customer_arrive");
        }
    }

    // ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Вызывается ClientNPC когда клиент покидает очередь
    /// (получил еду или ушёл злым).
    /// </summary>
    public void OnClientLeft(ClientNPC client)
    {
        bool wasFirst = _queue.Count > 0 && _queue[0] == client;
        if (!_queue.Remove(client)) return;

        if (wasFirst)
        {
            while (_queue.Count > 0 && _queue[0] == null)
                _queue.RemoveAt(0);
        }

        RefreshQueuePositions();
        if (wasFirst && _queue.Count > 0)
            _queue[0].GoToWindow();
    }

    public static CustomerProfile SelectProfile(int day, long sequence)
    {
        // Keep the opening Day 1 tickets Normal for predictable onboarding & baseline rules.
        if (day <= 1 && sequence <= 3) return CustomerProfile.Normal;
        if (day >= 4 && sequence % 5 == 0) return CustomerProfile.StoryRelated;
        return (sequence % 5) switch
        {
            1 => CustomerProfile.Normal,
            2 => CustomerProfile.Impatient,
            3 => CustomerProfile.Loyal,
            4 => CustomerProfile.Demanding,
            _ => CustomerProfile.Normal
        };
    }

    // ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Пересчитывает целевые позиции всех стоящих клиентов.
    /// </summary>
    void RefreshQueuePositions()
    {
        if (windowPoint == null) return;

        // Строим очередь "назад" от окошка вдоль -forward
        Vector3 back = -windowPoint.forward;

        for (int i = 0; i < _queue.Count; i++)
        {
            if (_queue[i] == null) continue;

            Vector3 target = windowPoint.position + back * (i * queueSpacing);
            // isFirst == true только если i==0 И NPC уже получил команду GoToWindow,
            // иначе он просто стоит на позиции в очереди
            _queue[i].SetQueueTarget(target, i == 0);
        }
    }

    // ──────────────────────────────────────────────────────────────
    public Transform WindowPoint => windowPoint;
    public Transform ExitPoint   => exitPoint;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DebugSpawn()
    {
        if (_isDayPhase && _queue.Count < CampaignConfig.Active.MaxCustomers) SpawnClient();
    }
#endif

    public void ClearQueue()
    {
        _isDayPhase = false;
        _queue.Clear();
        foreach (var client in _spawnedClients)
        {
            if (client == null) continue;
            client.gameObject.SetActive(false);
            Destroy(client.gameObject);
        }
        _spawnedClients.Clear();
    }

    void OnDayBegin()
    {
        _isDayPhase = true;
        _spawnTimer = CampaignConfig.Active.FirstCustomerDelay;
    }

    void OnNightBegin()
    {
        _isDayPhase = false;
    }
}
