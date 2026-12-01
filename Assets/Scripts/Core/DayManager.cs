using UnityEngine;
using UnityEngine.Events;
using System.Collections;

/// <summary>
/// Менеджер дневной фазы.
/// При старте дня: назначает рецепт, продаёт хлам, сбрасывает нужные состояния.
/// При конце дня: автоматически продаёт накопленный JunkLoot.
/// </summary>
public class DayManager : MonoBehaviour
{
    public static DayManager Instance { get; private set; }

    [Header("Tutorial")]
    public GameObject tutorialPointerPrefab;
    private System.Collections.Generic.List<TutorialPointer> _activePointers = new System.Collections.Generic.List<TutorialPointer>();

    [Header("Events")]
    public UnityEvent onDayStart;
    public UnityEvent onDayEnd;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.onDayBegin.AddListener(OnDayBegin);

        }
    }

    // ─── Начало дня ───────────────────────────────────────────────────────────
    public void OnDayBegin()
    {
        if (StoryManager.Instance != null && StoryManager.Instance.TutorialActive && tutorialPointerPrefab != null)
        {
            var stations = FindObjectsByType<CookingStation>(FindObjectsSortMode.None);
            foreach (var st in stations) _activePointers.Add(TutorialPointer.Create(st.transform, tutorialPointerPrefab));

            var deliveries = FindObjectsByType<DeliveryCounter>(FindObjectsSortMode.None);
            foreach (var del in deliveries) _activePointers.Add(TutorialPointer.Create(del.transform, tutorialPointerPrefab));
        }

        onDayStart?.Invoke();
    }

    // ─── Конец дня / начало ночи ──────────────────────────────────────────────
    public void CloseRestaurant()
    {
        foreach (var pointer in _activePointers)
            if (pointer != null) Destroy(pointer.gameObject);
        _activePointers.Clear();

        FindFirstObjectByType<ClientSpawner>()?.ClearQueue();
        RecipeManager.Instance?.AssignRecipe(null);
        var player = FindFirstObjectByType<PlayerController>();
        // Return food to stock while leaving reusable plates in the kitchen.
        if (player != null && player.HeldIngredient != null)
            PlayerEconomy.Instance?.AddIngredient(player.TakePortion());
        foreach (var station in FindObjectsByType<CookingStation>(FindObjectsSortMode.None))
            station.StoreRemainingIngredient();
        foreach (var counter in FindObjectsByType<Countertop>(FindObjectsSortMode.None))
            counter.ResetCountertop();
        foreach (var plate in FindObjectsByType<Plate>(FindObjectsSortMode.None))
            if (plate.Contents.Count > 0) plate.ReturnToInventory();

        onDayEnd?.Invoke();
    }

    /// <summary>Ручная закупка свежих ингредиентов (кнопка в меню магазина).</summary>
    public bool BuyFreshIngredients(int units)
    {
        bool ok = PlayerEconomy.Instance?.BuyFreshIngredients(units) ?? false;
        if (ok) AudioManager.Instance?.Play("buy_ingredients");
        else    AudioManager.Instance?.Play("error");
        return ok;
    }
}
