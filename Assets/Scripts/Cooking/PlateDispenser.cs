using UnityEngine;

public sealed class PlateDispenser : MonoBehaviour, IContextualInteractable, IInteractionAnchored
{
    [SerializeField] private Plate platePrefab;
    [SerializeField] private Transform spawnAnchor;
    [SerializeField] private Transform visualStackRoot;
    [SerializeField] private Collider interactionCollider;

    public Plate PlatePrefab => platePrefab;
    public Transform SpawnAnchor => spawnAnchor;
    public Transform VisualStackRoot => visualStackRoot;
    public Collider InteractionCollider => interactionCollider;
    public Transform InteractionAnchor => spawnAnchor != null ? spawnAnchor : transform;
    public bool IsConfigured => platePrefab != null && !platePrefab.gameObject.scene.IsValid()
        && platePrefab.StartsEmpty && spawnAnchor != null && visualStackRoot != null && interactionCollider != null;

    public bool CanInteract(PlayerController player)
    {
        var game = GameManager.Instance;
        if (!isActiveAndEnabled || !IsConfigured || player == null || game == null || !game.IsWorldAvailable
            || ModalPause.IsPaused || game.State is not (CampaignState.MorningPreparation or CampaignState.RestaurantOpen))
            return false;
        return player.CanReachInteraction(interactionCollider, transform);
    }

    public bool CanExecute(PlayerController player) => player.HeldIngredient == null
        && (player.HeldPlate == null || player.HeldPlate.Contents.Count == 0);

    public string Prompt(PlayerController player)
    {
        if (player.HeldPlate != null)
            return player.HeldPlate.Contents.Count == 0 ? "E  Return empty plate" : "Discard food before returning the plate";
        return player.HeldIngredient != null ? "Hands are full" : "E  Take clean plate";
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player)) return;
        if (player.HeldPlate != null)
        {
            if (player.HeldPlate.Contents.Count == 0 && player.RemoveHeldPlate(player.HeldPlate))
                AudioManager.Instance?.PlayAt("plate_return", spawnAnchor.position);
            return;
        }
        if (player.HeldIngredient != null) return;

        var plate = Instantiate(platePrefab, spawnAnchor.position, spawnAnchor.rotation);
        plate.IsDispensed = true;
        if (!player.TryGivePlate(plate))
        {
            plate.Remove();
            return;
        }
        StoryManager.Instance?.RecordPlateTaken();
        AudioManager.Instance?.PlayAt("plate_pickup", spawnAnchor.position);
    }
}
