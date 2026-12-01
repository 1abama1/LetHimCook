#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class DemoDebugPanel : MonoBehaviour
{
    private bool _visible;
    private int _money = 100;
    private int _targetDay = 1;
    private float _frameTime;
    private Vector2 _scroll;
    private ClientSpawner _spawner;
    private CopNPC[] _police;

    void Start()
    {
        _spawner = FindFirstObjectByType<ClientSpawner>();
        _police = FindObjectsByType<CopNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    void Update()
    {
        if (Keyboard.current?.f10Key.wasPressedThisFrame == true) _visible = !_visible;
        if (_visible) _frameTime = Mathf.Lerp(_frameTime, Time.unscaledDeltaTime, 0.1f);
    }

    void OnGUI()
    {
        if (!_visible || GameManager.Instance == null) return;
        var game = GameManager.Instance;
        var economy = PlayerEconomy.Instance;
        var story = StoryManager.Instance;
        var player = game.playerTransform?.GetComponent<PlayerController>();
        GUILayout.BeginArea(new Rect(15f, 160f, 395f, Mathf.Max(220f, Screen.height - 175f)), GUI.skin.box);
        _scroll = GUILayout.BeginScrollView(_scroll);
        GUILayout.Label($"QA · Day {game.Day} · {game.State} · {game.phaseTimer:F1}s");
        GUILayout.Label($"Cash ${economy?.Money ?? 0} · Debt ${(economy?.DebtSettled == true ? 0 : CampaignConfig.Active.TotalDebt)}");
        GUILayout.Label($"Reputation {RestaurantReputation.Instance?.reputation:F0} · Paranoia {story?.Paranoia:F0}");
        GUILayout.Label($"Customers {ClientNPC.ActiveClients.Count} · Order {_spawner?.WindowCustomer?.WantedRecipe?.recipeName ?? "none"}");
        GUILayout.Label($"Input locked {player?.IsInputLocked} · Time scale {Time.timeScale:F2} · FPS {1f / Mathf.Max(_frameTime, 0.001f):F0}");
        GUILayout.Label($"Corbo suspicion {InspectorAI.Current?.SuspicionPercent:P0}");
        GUILayout.Label("Police " + string.Join(", ", _police.Where(cop => cop != null && cop.isActiveAndEnabled)
            .Select(cop => $"{cop.transform.root.name} {cop.DebugState}")));
        GUILayout.Label("Open modals " + string.Join(", ", ModalPause.DebugOwners));
        GUILayout.Label("Story flags " + (story == null ? "" : string.Join(", ", story.DebugFlags)));
        GUILayout.Label($"Test cash ${_money}");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-100")) _money = Mathf.Max(0, _money - 100);
        if (GUILayout.Button("+100")) _money += 100;
        if (GUILayout.Button("Set funds") && economy != null)
        {
            int difference = _money - economy.Money;
            if (difference > 0) economy.EarnMoney(difference);
            else if (difference < 0) economy.SpendMoney(-difference);
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Give fresh ingredients") && economy != null)
            foreach (var item in CampaignConfig.Active.StartingInventory) economy.AddIngredient(item);
        if (GUILayout.Button("Advance phase")) game.AdvancePhase();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Previous day")) _targetDay = Mathf.Max(1, _targetDay - 1);
        if (GUILayout.Button("Next day")) _targetDay = Mathf.Min(CampaignConfig.Active.TotalDays, _targetDay + 1);
        if (GUILayout.Button($"Set Day {_targetDay}")) game.DebugSetDay(_targetDay);
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Spawn customer")) _spawner?.DebugSpawn();
        if (GUILayout.Button("Trigger Corbo")) InspectorAI.BeginVisits(game.Day);
        if (GUILayout.Button("Raise paranoia")) StoryManager.Instance?.AddParanoia(20f);
        if (GUILayout.Button("Show current story event") && StoryManager.Instance != null && !ModalPause.IsPaused)
            StartCoroutine(PreviewStory(game.Day));
        if (GUILayout.Button("Preview paid ending")) EndingScreen.Instance?.ShowOutcome(true, "QA preview");
        if (GUILayout.Button("Preview unpaid ending")) EndingScreen.Instance?.ShowOutcome(false, "QA preview");
        if (GUILayout.Button("Reset campaign")) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        if (GUILayout.Button("Check runtime links"))
        {
            bool linked = economy != null && player != null && story != null && _spawner != null
                && FindFirstObjectByType<DeliveryCounter>()?.Spawner == _spawner && RestaurantReputation.Instance != null;
            if (linked) Debug.Log("Demo runtime links are present.");
            else Debug.LogError("Demo runtime links are missing. Check the player, economy, story, order queue and reputation.");
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    System.Collections.IEnumerator PreviewStory(int day)
    {
        var story = CampaignConfig.Active.Narrative?.FindEvent(day);
        if (story == null) yield break;
        ModalPause.Acquire(this);
        yield return StoryManager.Instance.ShowNotice(story.title, story.body);
        ModalPause.Release(this);
    }

    void OnDestroy() => ModalPause.Release(this);
}
#endif
