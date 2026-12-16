using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Recipe")]
public class RecipeData : ScriptableObject
{
    public string recipeName;
    public Sprite icon;
    [Tooltip("Finished food model, Y up with its base at the origin. The gameplay plate stays visible.")]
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
