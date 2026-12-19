using UnityEngine;

public class DeliveryCounter : MonoBehaviour, IContextualInteractable, IInteractionAnchored
{
    [SerializeField] private ClientSpawner _spawner;
    public ClientSpawner Spawner => _spawner;
    public Transform InteractionAnchor => transform;

    void Start()
    {
        if (_spawner == null) _spawner = FindFirstObjectByType<ClientSpawner>();
    }

    public bool CanInteract(PlayerController player) =>
        GameManager.Instance?.State == CampaignState.RestaurantOpen;

    public bool CanExecute(PlayerController player) =>
        _spawner != null && _spawner.WindowCustomer != null && player.HeldPlate?.Contents.Count > 0;

    public float ContextualPriorityBonus(PlayerController player) =>
        CanExecute(player) ? -0.60f : 0f;

    public string Prompt(PlayerController player)
    {
        var customer = _spawner != null ? _spawner.WindowCustomer : null;
        if (customer == null) return "No customer at the window";
        if (customer.WantedRecipe == null) return "Wait for an order";
        return player.HeldPlate?.Contents.Count > 0
            ? $"E  Serve {customer.WantedRecipe.recipeName}" : "Bring a prepared dish to the window";
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract(player) || ModalPause.IsPaused || GameManager.Instance?.IsWorldAvailable != true) return;
        var customer = _spawner != null ? _spawner.WindowCustomer : null;
        var manager = RecipeManager.Instance;
        if (manager == null) return;
        var plate = player.HeldPlate;
        var result = manager.TryServeOrder(customer, customer != null ? customer.OrderId : 0, plate);
        if (result == ServeResult.Served)
        {
            player.RemoveHeldPlate(plate);
            return;
        }

        AudioManager.Instance?.Play("order_fail");
        string message = result switch
        {
            ServeResult.EmptyPlate => "Bring a prepared dish on a plate.",
            ServeResult.WrongDish => "Check the ingredients and their preparation.",
            _ => "Wait for a customer at the window."
        };
        NotificationManager.Instance?.ShowCustom(message, Color.yellow);
    }
}
