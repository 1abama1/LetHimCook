using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public enum GamePhase { Night, Day }
public enum CampaignState
{
    MainMenu, Prologue, NightScavenging, MorningPreparation, RestaurantOpen,
    DaySummary, StoryEvent, DebtSettlement, Ending
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public PlayerEconomy playerEconomy;
    public GamePhase currentPhase = GamePhase.Night;
    public Vector3 daySpawnPosition;
    public Vector3 daySpawnRotation;
    public Vector3 nightSpawnPosition;
    public Vector3 nightSpawnRotation;
    public Transform playerTransform;
    [SerializeField] private Transform[] inspectorWaypoints;
    public Transform[] InspectorWaypoints => inspectorWaypoints;
    public float fadeDuration = 0.6f;
    public float holdBlackDuration = 0.3f;

    public UnityEvent onNightBegin = new();
    public UnityEvent onDayBegin = new();
    public UnityEvent onArrest = new();
    public UnityEvent onInspectorFine = new();

    [HideInInspector] public float phaseTimer;
    public CampaignState State { get; private set; } = CampaignState.Prologue;
    public int Day { get; private set; } = 1;
    public bool IsTransitioning { get; private set; }
    public ColdRoom Freezer { get; private set; }
    public float Heat { get; private set; }
    public int WantedLevel => CampaignConfig.Active.WantedLevel(Heat);
    private float _lastHeatAt = float.NegativeInfinity;
    private float _lastCrimeAt = float.NegativeInfinity;
    private float _lastSightedAt = float.NegativeInfinity;
    public bool IsWorldAvailable => !IsTransitioning && State is
        CampaignState.NightScavenging or CampaignState.MorningPreparation or CampaignState.RestaurantOpen;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        ModalPause.Release(this);
        if (Instance == this) Instance = null;
    }

    IEnumerator Start()
    {
        yield return null;
        playerEconomy ??= PlayerEconomy.Instance;
        if (playerTransform == null)
            playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        gameObject.AddComponent<DemoDebugPanel>();
#endif
        var room = Resources.Load<GameObject>("Campaign/PF_Station_Freezer");
        if (room != null) Freezer = Instantiate(room).GetComponent<ColdRoom>();
        CutsceneManager.EnsureInstalled(this);
        KitchenWaste.EnsureInstalled(this);
        InspectorAI.Install(this);
        if (playerTransform != null && playerTransform.TryGetComponent(out MurderSystem sandbox))
            sandbox.enabled = false;
        NightReturn.Install(nightSpawnPosition);
        if (NotificationManager.Instance == null) gameObject.AddComponent<NotificationManager>();
        IsTransitioning = true;
        ModalPause.Acquire(this);
        ScreenFader.Instance?.SetTransparent();
        var save = CampaignSave.Pending;
        CampaignSave.Pending = null;
        if (save != null)
        {
            Day = save.day;
            Heat = save.heat;
            KitchenSupplies.Restore(save.seed, save.sharpenedKnife);
            var reputation = RestaurantReputation.Instance;
            reputation.ChangeReputation(save.reputation - reputation.reputation);
            StoryManager.Instance.RestoreNight(save);
            CutsceneManager.Instance.RestorePlayedHistory(save.cinematics);
            InspectorAI.Current?.RestoreHistory(save);
            playerEconomy.RestoreNight(save);
        }
        else
        {
            KitchenSupplies.Reset();
            if (StoryManager.Instance != null)
                yield return StoryManager.Instance.ShowBriefing(Day);
        }
        yield return EnterNight();
        FinishTransition();
    }

    void Update()
    {
        if (!IsWorldAvailable || ModalPause.IsPaused) return;
        if (Time.time - _lastHeatAt > CampaignConfig.Active.HeatDecayDelay)
            Heat = Mathf.Max(0f, Heat - CampaignConfig.Active.HeatDecayPerSecond * Time.deltaTime);
        phaseTimer = Mathf.Max(0f, phaseTimer - Time.deltaTime);
        if (phaseTimer == 0f) AdvancePhase();
    }

    public void AdvancePhase()
    {
        if (!IsWorldAvailable || ModalPause.IsPaused) return;
        IsTransitioning = true;
        ModalPause.Acquire(this);
        StartCoroutine(Advance());
    }

    IEnumerator Advance()
    {
        switch (State)
        {
            case CampaignState.NightScavenging:
                yield return EnterPreparation();
                break;
            case CampaignState.MorningPreparation:
                if (Freezer != null) Freezer.Leave();
                State = CampaignState.RestaurantOpen;
                phaseTimer = CampaignConfig.Active.DayDuration;
                if (InspectorAI.ShouldVisit(Day, StoryManager.Instance?.SicknessCount ?? 0, Random.value))
                {
                    InspectorAI.BeginVisits(Day);
                    if (CutsceneManager.Instance != null)
                        yield return CutsceneManager.Instance.Play("inspector_arrival");
                }
                onDayBegin.Invoke();
                break;
            case CampaignState.RestaurantOpen:
                InspectorAI.EndVisits();
                State = CampaignState.DaySummary;
                DayManager.Instance?.CloseRestaurant();
                playerEconomy?.SellJunkLoot();
                playerEconomy?.PayOperatingExpenses();
                Heat = Mathf.Max(0f, Heat - CampaignConfig.Active.HeatAfterServiceDecay);
                if (StoryManager.Instance != null)
                    yield return StoryManager.Instance.ShowDaySummary();
                if (Day >= CampaignConfig.Active.TotalDays)
                {
                    State = CampaignState.DebtSettlement;
                    if (StoryManager.Instance != null)
                        yield return StoryManager.Instance.ShowDebtSettlement();
                    State = CampaignState.Ending;
                    if (!CampaignSave.Clear())
                        NotificationManager.Instance?.ShowCustom("Could not clear the previous night.", Color.yellow);
                    if (StoryManager.Instance != null)
                        yield return StoryManager.Instance.ShowEndingRoutine();
                    FinishTransition();
                    yield break;
                }

                Day++;
                State = CampaignState.StoryEvent;
                if (StoryManager.Instance != null)
                    yield return StoryManager.Instance.ShowBriefing(Day);
                playerEconomy?.AgeInventory();
                if (!CampaignSave.Write(this))
                    NotificationManager.Instance?.ShowCustom("Could not save this night. Check disk space.", Color.yellow);
                yield return EnterNight();
                break;
        }
        FinishTransition();
    }

    IEnumerator EnterNight()
    {
        yield return FadeAndTeleport(GamePhase.Night);
        State = CampaignState.NightScavenging;
        phaseTimer = CampaignConfig.Active.NightDuration;
        playerEconomy?.BeginNight();
        onNightBegin.Invoke();
        foreach (var cop in FindObjectsByType<CopNPC>(FindObjectsSortMode.None)) cop.ResetForNewNight();
        yield return Reveal();
    }

    IEnumerator EnterPreparation()
    {
        yield return FadeAndTeleport(GamePhase.Day);
        State = CampaignState.MorningPreparation;
        phaseTimer = CampaignConfig.Active.PreparationDuration;
        NightManager.Instance?.OnDayBegin();
        DayManager.Instance?.ShowPlatePointer();
        playerTransform?.GetComponent<FlashlightController>()?.TurnOff();
        if (ShopUI.Instance == null) new GameObject("ShopSystem").AddComponent<ShopUI>();
        yield return Reveal();
        if (StoryManager.Instance != null)
            yield return StoryManager.Instance.ShowMorningBriefing(Day);
        if (ShopUI.Instance != null) yield return ShopUI.Instance.ShowShopCoroutine();
    }

    IEnumerator FadeAndTeleport(GamePhase phase)
    {
        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeToBlack(fadeDuration);
        currentPhase = phase;
        if (playerTransform != null)
        {
            Vector3 position = phase == GamePhase.Night ? nightSpawnPosition : daySpawnPosition;
            Quaternion rotation = Quaternion.Euler(phase == GamePhase.Night ? nightSpawnRotation : daySpawnRotation);
            if (playerTransform.TryGetComponent(out Rigidbody body))
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.position = position;
                body.rotation = rotation;
            }
            else playerTransform.SetPositionAndRotation(position, rotation);
            playerTransform.GetComponent<PlayerController>()?.ResetPhaseInput();
            Physics.SyncTransforms();
        }
        yield return new WaitForSecondsRealtime(holdBlackDuration);
    }

    IEnumerator Reveal()
    {
        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeFromBlack(fadeDuration);
    }

    void FinishTransition()
    {
        IsTransitioning = false;
        ModalPause.Release(this);
    }

    public void TriggerArrest()
    {
        if (State != CampaignState.NightScavenging || !IsWorldAvailable || ModalPause.IsPaused) return;
        IsTransitioning = true;
        ModalPause.Acquire(this);
        AddHeat(CampaignConfig.Active.HeatForArrest);
        int paid = playerEconomy != null ? playerEconomy.ApplyFine(CampaignConfig.Active.ArrestFine) : 0;
        playerEconomy?.LoseAllNightResources();
        onArrest.Invoke();
        StartCoroutine(ArrestSequence(paid));
    }

    IEnumerator ArrestSequence(int paid)
    {
        if (StoryManager.Instance != null)
            yield return StoryManager.Instance.ShowNotice("BUSTED", $"Police confiscated tonight's finds. Fine paid ${paid}.");
        yield return Advance();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public void DebugSetDay(int day)
    {
        if (!IsWorldAvailable || ModalPause.IsPaused) return;
        Day = Mathf.Clamp(day, 1, CampaignConfig.Active.TotalDays);
        StoryManager.Instance?.RefreshCash();
    }
#endif

    internal void TryRecordPoliceSightings()
    {
        if (Time.time - _lastSightedAt < 12f) return;
        _lastSightedAt = Time.time;
        AddHeat(CampaignConfig.Active.HeatForSightedPursuit);
    }

    internal void TryRecordWitnessedCrime(float timestamp)
    {
        if (timestamp - _lastCrimeAt < 0.8f) return;
        _lastCrimeAt = timestamp;
        AddHeat(CampaignConfig.Active.HeatForWitnessedCrime);
    }

    internal void AddHeat(float value)
    {
        if (value <= 0f) return;
        Heat = Mathf.Clamp(Heat + value, 0f, 100f);
        _lastHeatAt = Time.time;
        NightManager.Instance?.CheckReservePatrol();
    }

    public void TriggerInspectorFine(int amount)
    {
        if (State != CampaignState.RestaurantOpen) return;
        int paid = playerEconomy != null ? playerEconomy.ApplyFine(amount) : 0;
        onInspectorFine.Invoke();
        NotificationManager.Instance?.ShowCustom($"Corbo issued a fine. Paid ${paid}.", Color.yellow);
    }
}
