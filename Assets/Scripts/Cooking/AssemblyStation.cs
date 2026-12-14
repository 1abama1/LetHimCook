using UnityEngine;

public class AssemblyStation : MonoBehaviour, IInteractable
{
    public string stationName = "Assembly Table";
    public Transform plateAnchor;
    public Plate PlateOnStation { get; private set; }

    public bool CanInteract(PlayerController player) => GameManager.Instance?.currentPhase == GamePhase.Day
        && (player.HeldPlate != null ? PlateOnStation == null
            : PlateOnStation != null && (player.HeldIngredient == null
                || !player.HeldPortion.ruined && PlateOnStation.Contents.Count < PlateOnStation.maxIngredients));

    public string Prompt(PlayerController player) => player.HeldPlate != null ? "E  Put down plate"
        : player.HeldIngredient != null ? "E  Add ingredient to plate" : "E  Pick up plate";

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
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
