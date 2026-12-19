using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum StreetLootSource { Dumpster, ProduceCrate, DeliveryBoxes }

public class Dumpster : MonoBehaviour, IInteractable
{
    [Header("Loot Settings")]
    public int  minSpoiled     = 1;
    public int  maxSpoiled     = 4;
    public int  junkLootChance = 50;
    public Sprite lootPortrait;
    public bool alreadySearched;

    [Tooltip("Пул просроченных IngredientData, которые могут выпасть из бака. " +
             "Если пуст — используется defaultSpoiledIngredient из PlayerEconomy.")]
    public List<IngredientData> spoiledIngredientPool = new List<IngredientData>();

    [Tooltip("Пул свежих IngredientData, которые могут выпасть из бака с шансом freshFoodChance.")]
    public List<IngredientData> freshIngredientPool = new List<IngredientData>();

    [Range(0, 100)]
    public int freshFoodChance = 15;

    public GameObject searchParticlePrefab;
    public float searchDuration = 1.8f;
    [Range(0f, 1f)] public float batteryChance = 0.18f;
    [SerializeField] private StreetLootSource source;
    [SerializeField] private StreetStockProps props;
    private WorldSpaceBar _progressBar;
    private bool _searching;

    public bool CanInteract(PlayerController player) => !alreadySearched && !_searching
        && GameManager.Instance?.State == CampaignState.NightScavenging;
    public StreetLootSource Source => source;
    public string Prompt(PlayerController player) => source switch
    {
        StreetLootSource.ProduceCrate => "E  Check produce crate",
        StreetLootSource.DeliveryBoxes => "E  Check delivery boxes",
        _ => "E  Search dumpster"
    };

    void Awake()
    {
        if (source != StreetLootSource.Dumpster)
            props?.Place(transform, source == StreetLootSource.ProduceCrate);
    }

    void OnDisable()
    {
        StopAllCoroutines();
        _searching = false;
        _progressBar?.UpdateProgress(0f);
    }

    public void ResetForNewNight()
    {
        alreadySearched = false;
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        _searching = true;
        NightNoise.Emit(transform.position, 0.7f, 8f);
        StartCoroutine(Search(player));
    }

    IEnumerator Search(PlayerController player)
    {
        if (_progressBar == null)
        {
            var go = new GameObject("Search progress");
            go.transform.SetParent(transform, true);
            go.transform.position = transform.position + Vector3.up * 1.45f;
            _progressBar = go.AddComponent<WorldSpaceBar>();
        }
        float elapsed = 0f;
        while (elapsed < searchDuration)
        {
            if (player == null || GameManager.Instance?.IsWorldAvailable != true
                || (player.transform.position - transform.position).sqrMagnitude > 9f)
            {
                _searching = false;
                _progressBar.UpdateProgress(0f);
                yield break;
            }
            elapsed += Time.deltaTime;
            _progressBar.UpdateProgress(elapsed / searchDuration);
            yield return null;
        }
        _searching = false;
        _progressBar.UpdateProgress(0f);
        alreadySearched = true;
        StoryManager.Instance?.RecordScavenging();
        if (source == StreetLootSource.Dumpster)
            AudioManager.Instance?.PlayAt("dumpster_open", transform.position);

        int low = Mathf.Max(1, minSpoiled);
        int high = Mathf.Max(low, maxSpoiled);
        int count = Random.Range(low, high + 1);
        int day = GameManager.Instance?.Day ?? 1;
        Dictionary<string, int> foundItems = new Dictionary<string, int>();

        // Берём ингредиенты из пула, или фоллбэк на дефолтный
        for (int i = 0; i < count; i++)
        {
            IngredientData data = null;
            if (freshIngredientPool != null && freshIngredientPool.Count > 0 && Random.Range(0, 100) < CampaignConfig.Active.FreshChance(freshFoodChance, day, i == 0))
            {
                data = freshIngredientPool[Random.Range(0, freshIngredientPool.Count)];
            }
            else
            {
                data = PickSpoiled();
            }

            if (data != null)
            {
                PlayerEconomy.Instance?.AddScavengedIngredient(data);
                string name = data.ingredientName;
                if (foundItems.ContainsKey(name))
                    foundItems[name]++;
                else
                    foundItems[name] = 1;
            }
            else
            {
                PlayerEconomy.Instance?.AddResource(ResourceType.SpoiledIngredient, 1); // старый путь
                string name = "Spoiled Ingredient";
                if (foundItems.ContainsKey(name))
                    foundItems[name]++;
                else
                    foundItems[name] = 1;
            }
        }

        if (Random.Range(0, 100) < junkLootChance)
        {
            int amount = Random.Range(1, 3);
            PlayerEconomy.Instance?.AddResource(ResourceType.JunkLoot, amount);
            foundItems["Junk"] = amount;
        }

        if (Random.value < batteryChance)
        {
            var flashlight = player.GetComponent<FlashlightController>();
            if (flashlight != null && flashlight.BatteryPercent < 0.99f)
            {
                flashlight.AddBattery(30f);
                foundItems["Battery"] = 1;
            }
        }

        var loot = new List<string>();
        foreach (var pair in foundItems) loot.Add($"{pair.Key} ×{pair.Value}");
        NotificationManager.Instance?.ShowCustom(loot.Count > 0
            ? $"Found {string.Join(" · ", loot)}" : "Nothing usable here.", Color.white);

        if (searchParticlePrefab != null)
            Destroy(Instantiate(searchParticlePrefab, transform.position, Quaternion.identity), 3f);

        Debug.Log($"[Dumpster] Нашёл {count} ингредиентов.");
    }

    IngredientData PickSpoiled()
    {
        if (spoiledIngredientPool.Count > 0)
            return spoiledIngredientPool[Random.Range(0, spoiledIngredientPool.Count)];

        return PlayerEconomy.Instance?.defaultSpoiledIngredient;
    }
}
