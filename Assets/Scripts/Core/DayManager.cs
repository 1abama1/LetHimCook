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

    void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.onDayBegin.RemoveListener(OnDayBegin);
        if (Instance == this) Instance = null;
    }

    // ─── Начало дня ───────────────────────────────────────────────────────────
    public void OnDayBegin()
    {
        onDayStart?.Invoke();
    }

    // ─── Конец дня / начало ночи ──────────────────────────────────────────────
    public void CloseRestaurant()
    {
        FindFirstObjectByType<ClientSpawner>()?.ClearQueue();
        RecipeManager.Instance?.AssignRecipe(null);
        FindFirstObjectByType<PlayerController>()?.ClearHandsForNight();
        foreach (var station in FindObjectsByType<CookingStation>(FindObjectsSortMode.None))
            station.StoreRemainingIngredient();
        foreach (var counter in FindObjectsByType<Countertop>(FindObjectsSortMode.None))
            counter.ResetCountertop();
        foreach (var station in FindObjectsByType<AssemblyStation>(FindObjectsSortMode.None))
            station.ResetStation();
        foreach (var plate in FindObjectsByType<Plate>(FindObjectsSortMode.None))
        {
            if (plate.Contents.Count > 0) plate.ReturnToInventory();
            if (plate.IsDispensed) plate.Remove();
        }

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
