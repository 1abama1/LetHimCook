using UnityEngine;

public class AssemblyStation : MonoBehaviour, IContextualInteractable, IInteractionAnchored
{
    public string stationName = "Assembly Table";
    public Transform plateAnchor;
    public Plate PlateOnStation { get; private set; }
    public Transform InteractionAnchor => plateAnchor != null ? plateAnchor : transform;

    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && (player.HeldPlate != null ? PlateOnStation == null : PlateOnStation != null);

    public bool CanExecute(PlayerController player) =>
        player.HeldPlate != null ? PlateOnStation == null
            : PlateOnStation != null && (player.HeldIngredient == null || PlateOnStation.CanAccept(player.HeldPortion));

    public float ContextualPriorityBonus(PlayerController player) =>
        player != null && player.HeldIngredient != null && PlateOnStation != null
        && PlateOnStation.CanAccept(player.HeldPortion) ? -0.55f : 0f;

    public string Prompt(PlayerController player)
    {
        if (player.HeldPlate != null) return "E  Put down plate";
        if (player.HeldIngredient == null) return "E  Pick up plate";
        return PlateOnStation.CanAccept(player.HeldPortion)
            ? "E  Add ingredient to plate" : PlateOnStation.RejectPrompt(player.HeldPortion);
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player) || !CanExecute(player)) return;
        if (player.HeldPlate != null)
        {
            var plate = player.HeldPlate;
            if (player.TryPlaceHeldPlate(this, plateAnchor != null ? plateAnchor : transform))
            {
                PlateOnStation = plate;
                plate.PlaceOnSurface(player);
                AudioManager.Instance?.PlayAt("plate_place", plate.transform.position);
            }
        }
        else if (player.HeldIngredient != null)
        {
            PlateOnStation.TryAddTransferredIngredient(player.HeldPortion, () => player.TakePortion());
        }
        else if (player.TryReceivePlate(PlateOnStation, this))
        {
            PlateOnStation = null;
            AudioManager.Instance?.PlayAt("plate_pickup", transform.position);
        }
    }

    internal void ResetStation()
    {
        if (PlateOnStation == null)
        {
            PlateOnStation = null;
            return;
        }
        PlateOnStation.ReturnToInventory();
        if (PlateOnStation.IsDispensed)
        {
            PlateOnStation.Remove();
            PlateOnStation = null;
        }
    }
}
