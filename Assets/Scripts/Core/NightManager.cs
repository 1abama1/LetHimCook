using UnityEngine;
using UnityEngine.Events;
using System.Collections;

/// <summary>
/// Менеджер ночной фазы.
/// Активирует ночные объекты (Коп, Баки, Бомжи), выключает дневные.
/// Подпишитесь через GameManager.onNightBegin → OnNightBegin()
/// или назначьте автоматически в Start().
/// </summary>
public class NightManager : MonoBehaviour
{
    public static NightManager Instance { get; private set; }

    [Header("Night-only Objects")]
    [Tooltip("Все объекты ночной сцены: Коп, Мусорки, Бомжи")]
    public GameObject[] nightObjects;
    [SerializeField] private HomelessNPC alleyForager;
    public HomelessNPC AlleyForager => alleyForager;
    [SerializeField] private CopNPC reservePatrol;
    private bool _reserveDeployed;
    private GameObject ReserveRoot => reservePatrol == null ? null
        : reservePatrol.transform.parent != null ? reservePatrol.transform.parent.gameObject : reservePatrol.gameObject;

    [Header("Day-only Objects")]
    [Tooltip("Объекты дня, которые нужно спрятать ночью: клиенты, стойки, инспектор")]
    public GameObject[] dayObjects;

    [Header("Ambient Light")]
    public Color  nightAmbientColor  = new Color(0.05f, 0.05f, 0.15f);
    public Color  dayAmbientColor    = new Color(0.8f,  0.75f, 0.6f);
    public float  ambientTransitionTime = 1.5f;

    [Header("Fog")]
    public bool  useNightFog        = true;
    public Color nightFogColor      = new Color(0.03f, 0.03f, 0.08f);
    public float nightFogDensity    = 0.04f;
    public float dayFogDensity      = 0.01f;

    [Header("Events")]
    public UnityEvent onNightStart;
    public UnityEvent onNightEnd;

    private bool _isNight;
    private Coroutine _ambientTransition;
    private GameManager _boundGameManager;
    private Color _savedAmbient;
    private bool  _savedFog;
    private float _savedFogDensity;
    private Color _savedFogColor;

    private Dumpster[] _allDumpsters;
    private HomelessNPC[] _allHomeless;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start()
    {
        // Кэшируем все баки и бомжи до того, как они будут деактивированы фазой дня
        _allDumpsters = FindObjectsByType<Dumpster>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        _allHomeless  = FindObjectsByType<HomelessNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // Сохраняем дневные настройки
        _savedAmbient   = RenderSettings.ambientLight;
        _savedFog       = RenderSettings.fog;
        _savedFogDensity= RenderSettings.fogDensity;
        _savedFogColor  = RenderSettings.fogColor;

        // Подписываемся на смену фаз
        _boundGameManager = GameManager.Instance;
        if (_boundGameManager != null)
        {
            _boundGameManager.onNightBegin.AddListener(OnNightBegin);
        }
    }

    // ─── Ночная фаза ─────────────────────────────────────────────────────────
    public void OnNightBegin()
    {
        _isNight = true;
        _reserveDeployed = false;

        bool foragerIsGone = alleyForager != null && StoryManager.Instance?.AlleyIncidentOccurred == true;
        foreach (var obj in nightObjects)
            if (obj != null) obj.SetActive(!foragerIsGone || obj != alleyForager.gameObject);
        if (foragerIsGone) alleyForager.gameObject.SetActive(false);
        foreach (var obj in dayObjects)   if (obj != null) obj.SetActive(false);

        // Сброс объектов для новой ночи
        if (_allDumpsters != null)
        {
            foreach (var d in _allDumpsters) if (d != null) d.ResetForNewNight();
        }
        if (_allHomeless != null)
        {
            foreach (var h in _allHomeless)
                if (h != null && (!foragerIsGone || h != alleyForager)) h.ResetForNewNight();
        }

        CheckReservePatrol();
        SetAmbient(nightAmbientColor);

        if (useNightFog)
        {
            RenderSettings.fog         = true;
            RenderSettings.fogColor    = nightFogColor;
            RenderSettings.fogDensity  = nightFogDensity;
            RenderSettings.fogMode     = FogMode.Exponential;
        }

        onNightStart?.Invoke();
        AudioManager.Instance?.Play("night_start");
    }

    public void CheckReservePatrol()
    {
        if (!_isNight || _reserveDeployed || reservePatrol == null
            || (GameManager.Instance?.WantedLevel ?? 1) < CampaignConfig.Active.ReservePatrolLevel) return;
        _reserveDeployed = true;
        ReserveRoot.SetActive(true);
        reservePatrol.ResetForNewNight();
    }

    // ─── Дневная фаза ─────────────────────────────────────────────────────────
    public void OnDayBegin()
    {
        _isNight = false;
        if (ReserveRoot != null) ReserveRoot.SetActive(false);

        foreach (var obj in nightObjects) if (obj != null) obj.SetActive(false);
        foreach (var obj in dayObjects)   if (obj != null) obj.SetActive(true);

        int day = GameManager.Instance?.Day ?? 1;
        SetAmbient(day <= 2 ? dayAmbientColor : day <= 5 ? new Color(0.62f, 0.73f, 0.52f) : new Color(0.40f, 0.45f, 0.43f));

        RenderSettings.fogDensity = dayFogDensity;

        onNightEnd?.Invoke();
        AudioManager.Instance?.Play("day_start");
    }

    // ─── Плавный переход освещения ────────────────────────────────────────────
    void SetAmbient(Color color)
    {
        if (_ambientTransition != null) StopCoroutine(_ambientTransition);
        _ambientTransition = StartCoroutine(TransitionAmbient(RenderSettings.ambientLight, color));
    }

    IEnumerator TransitionAmbient(Color from, Color to)
    {
        float t = 0f;
        while (t < ambientTransitionTime)
        {
            t += Time.unscaledDeltaTime;
            RenderSettings.ambientLight = Color.Lerp(from, to, t / ambientTransitionTime);
            yield return null;
        }
        RenderSettings.ambientLight = to;
    }

    void OnDestroy()
    {
        if (_ambientTransition != null)
        {
            StopCoroutine(_ambientTransition);
            _ambientTransition = null;
        }
        if (_boundGameManager != null)
        {
            _boundGameManager.onNightBegin.RemoveListener(OnNightBegin);
            _boundGameManager = null;
        }
        if (Instance == this) Instance = null;
    }

    public bool IsNight => _isNight;
}
