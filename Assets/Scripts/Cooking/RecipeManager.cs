using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum ServeResult { Served, NoOrder, EmptyPlate, WrongDish }

public readonly struct FoodEvaluation
{
    public readonly int Payment;
    public readonly int Satisfaction;
    public readonly float SicknessRisk;
    public readonly bool Unsafe;

    public FoodEvaluation(int payment, int satisfaction, float sicknessRisk, bool unsafeFood)
    {
        Payment = payment;
        Satisfaction = satisfaction;
        SicknessRisk = sicknessRisk;
        Unsafe = unsafeFood;
    }
}

public class RecipeManager : MonoBehaviour
{
    public static RecipeManager Instance { get; private set; }
    public List<RecipeData> allRecipes = new();
    public RecipeData currentRecipe { get; private set; }

    public UnityEvent<RecipeData> onRecipeAssigned = new();
    public UnityEvent<string> onIngredientAdded = new();
    public UnityEvent<RecipeData, bool> onDishCompleted = new();

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void AssignRecipe(RecipeData recipe)
    {
        currentRecipe = recipe;
        onRecipeAssigned.Invoke(recipe);
    }

    public RecipeData SelectOrder(int sequence)
    {
        var valid = allRecipes.FindAll(recipe => recipe != null && recipe.firstDay <= (GameManager.Instance?.Day ?? 1) && recipe.requiredIngredientNames?.Length > 0);
        return valid.Count == 0 ? null : valid[sequence % valid.Count];
    }

    public static bool Matches(RecipeData recipe, IReadOnlyList<IngredientPortion> contents)
    {
        string[] required = recipe != null ? recipe.requiredIngredientNames : null;
        if (required == null || required.Length == 0 || contents == null || required.Length != contents.Count)
            return false;

        var counts = new Dictionary<string, int>(System.StringComparer.Ordinal);
        foreach (string name in required)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            counts.TryGetValue(name, out int count);
            counts[name] = count + 1;
        }
        foreach (var portion in contents)
        {
            var definition = portion.definition;
            if (portion.ruined || definition == null || string.IsNullOrWhiteSpace(definition.ingredientName)
                || (definition.requiredProcess != IngredientData.ProcessType.None
                    && portion.processed != definition.requiredProcess)
                || !counts.TryGetValue(definition.ingredientName, out int count) || count == 0)
                return false;
            counts[definition.ingredientName] = count - 1;
        }
        return true;
    }

    public static FoodEvaluation Evaluate(RecipeData recipe, IReadOnlyList<IngredientPortion> portions)
    {
        int quality = 0;
        int contamination = 0;
        bool unsafeFood = false;
        bool reserve = false;
        foreach (var portion in portions)
        {
            quality += portion.freshness;
            contamination = Mathf.Max(contamination, portion.contamination);
            unsafeFood |= portion.IsUnsafe;
            reserve |= portion.source == IngredientSource.Story;
        }
        float average = quality / (float)portions.Count;
        int satisfaction = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(recipe.clientSatisfactionSpoiled,
            recipe.clientSatisfactionFresh, average / 100f) - contamination * 0.4f), 0, 100);
        float risk = Mathf.Clamp01(contamination / 100f + Mathf.Max(0f, 45f - average) / 140f);
        int payment = Quote(recipe.basePayment, unsafeFood, reserve, RestaurantReputation.Instance?.reputation ?? 50f);
        return new FoodEvaluation(payment, satisfaction, risk, unsafeFood);
    }

    public static int Quote(int price, bool unsafeFood, bool reserve, float reputation)
    {
        float factor = reserve ? 1.40f : unsafeFood ? 0.58f : 1f + Mathf.Clamp((reputation - 50f) / 500f, -0.1f, 0.1f);
        return Mathf.Max(0, Mathf.RoundToInt(price * factor));
    }

    public ServeResult TryServeOrder(ClientNPC customer, long orderId, Plate plate)
    {
        var economy = PlayerEconomy.Instance;
        if (customer == null || !customer.CanReceive(orderId) || economy == null
            || GameManager.Instance?.State != CampaignState.RestaurantOpen) return ServeResult.NoOrder;
        if (plate == null || plate.Contents.Count == 0) return ServeResult.EmptyPlate;

        var recipe = customer.WantedRecipe;
        if (!Matches(recipe, plate.Contents))
        {
            customer.RecordWrongDish();
            return ServeResult.WrongDish;
        }

        var evaluation = Evaluate(recipe, plate.Contents);
        bool reserve = false;
        foreach (var item in plate.Contents) reserve |= item.source == IngredientSource.Story;
        bool sick = evaluation.SicknessRisk > 0f && Random.value < evaluation.SicknessRisk;
        if (!plate.TryBeginServing()) return ServeResult.EmptyPlate;
        customer.CommitService();
        plate.FinishServing();

        int tip = customer.CalculateTip(sick, evaluation.Unsafe);
        int payment = sick ? 0 : evaluation.Payment + tip;
        economy.ReceiveOrderPayment(payment);
        if (payment > 0) AudioManager.Instance?.Play("till");
        float baseRep = sick ? -13f : evaluation.Unsafe ? -5f : 4f;
        RestaurantReputation.Instance?.ChangeReputation(customer.AdjustReputationDelta(baseRep, sick, evaluation.Unsafe));
        StoryManager.Instance?.RecordService(evaluation.Satisfaction, sick, evaluation.Unsafe);
        if (evaluation.Unsafe) InspectorAI.ReportUnsafeService();
        if (reserve) StoryManager.Instance?.RecordReserveSale();
        customer.ReactToService(sick, evaluation.Unsafe);
        onDishCompleted.Invoke(recipe, evaluation.Unsafe);
        if (currentRecipe == recipe) AssignRecipe(null);
        string tipNote = tip > 0 ? $" (+${tip} tip)" : "";
        NotificationManager.Instance?.ShowCustom(sick ? "Customer fell ill. No payment."
            : reserve ? $"Unmarked mince / +${payment}" : evaluation.Unsafe ? $"Complaint / +${payment}" : $"Order served / +${payment}{tipNote}", sick ? Color.red : Color.white);
        return ServeResult.Served;
    }
}
