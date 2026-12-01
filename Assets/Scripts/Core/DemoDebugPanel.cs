#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;

public class DemoDebugPanel : MonoBehaviour
{
    private bool _visible;
    private int _money = 100;

    void Update()
    {
        if (Keyboard.current?.f10Key.wasPressedThisFrame == true) _visible = !_visible;
    }

    void OnGUI()
    {
        if (!_visible || GameManager.Instance == null) return;
        var game = GameManager.Instance;
        var economy = PlayerEconomy.Instance;
        GUILayout.BeginArea(new Rect(15f, 165f, 296f, 390f), GUI.skin.box);
        GUILayout.Label($"QA · Day {game.Day} · {game.State}");
        GUILayout.Label($"Cash {economy?.Money ?? 0} · Test value {_money}");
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
        if (GUILayout.Button("Set day to 7")) game.DebugSetDay(7);
        if (GUILayout.Button("Spawn customer")) FindFirstObjectByType<ClientSpawner>()?.DebugSpawn();
        if (GUILayout.Button("Trigger Corbo")) InspectorAI.BeginVisits(game.Day);
        if (GUILayout.Button("Raise paranoia")) StoryManager.Instance?.AddParanoia(20f);
        if (GUILayout.Button("Show current story event") && StoryManager.Instance != null && !ModalPause.IsPaused)
            StartCoroutine(PreviewStory(game.Day));
        if (GUILayout.Button("Preview paid ending")) EndingScreen.Instance?.ShowOutcome(true, "QA preview");
        if (GUILayout.Button("Preview unpaid ending")) EndingScreen.Instance?.ShowOutcome(false, "QA preview");
        GUILayout.EndArea();
    }

    System.Collections.IEnumerator PreviewStory(int day)
    {
        var stories = CampaignConfig.Active.StoryEventSchedule;
        var story = System.Array.Find(stories, item => item.day == day);
        if (story == null) yield break;
        ModalPause.Acquire(this);
        yield return StoryManager.Instance.ShowNotice(story.title, story.body);
        ModalPause.Release(this);
    }

    void OnDestroy() => ModalPause.Release(this);
}
#endif
