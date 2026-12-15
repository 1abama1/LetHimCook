using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Recipe")]
public class RecipeData : ScriptableObject
{
    public string recipeName;
    public Sprite icon;
    [Tooltip("Optional complete dish model with a Plate mesh as a direct child for fitting.")]
    public GameObject platedModel;

    public string[] requiredIngredientNames;

    [Range(1, 7)] public int firstDay = 1;
    [Min(0)] public float extraPatience;
    public int basePayment = 20;
    public string Id => name;

    [Range(0, 100)] public int clientSatisfactionFresh   = 90;
    [Range(0, 100)] public int clientSatisfactionSpoiled = 40;

    public float cookTimeSeconds = 8f;
}
