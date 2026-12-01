using UnityEngine;

public class IngredientPickup : MonoBehaviour, IInteractable
{
    public IngredientData ingredientData;

    public bool CanInteract(PlayerController player) => ingredientData != null
        && player.HeldIngredient == null && player.HeldPlate == null;
    public string Prompt(PlayerController player) => $"E  Pick up {ingredientData.ingredientName}";
    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        player.GiveIngredient(ingredientData);
        Debug.Log($"[Pickup] Player picked up {ingredientData.ingredientName} from the world.");
        gameObject.SetActive(false);
    }
}
