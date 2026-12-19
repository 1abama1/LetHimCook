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
        if (!player.TryReceiveIngredient(new IngredientPortion(ingredientData))) return;
        Debug.Log($"[Pickup] Player picked up {ingredientData.ingredientName} from the world.");
        gameObject.SetActive(false);
    }
}
