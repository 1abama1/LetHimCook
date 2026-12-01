using UnityEngine;

public class DeliveryCounter : MonoBehaviour, IInteractable
{
    public Transform plateReturnAnchor;
    public bool returnCleanPlate = true;
    [SerializeField] private ClientSpawner _spawner;
    public ClientSpawner Spawner => _spawner;

    void Start()
    {
        if (_spawner == null) _spawner = FindFirstObjectByType<ClientSpawner>();
    }

    public bool CanInteract(PlayerController player) =>
        GameManager.Instance?.State == CampaignState.RestaurantOpen;

    public string Prompt(PlayerController player) =>
        _spawner != null && _spawner.WindowCustomer != null
            ? $"E  Serve {_spawner.WindowCustomer.WantedRecipe.recipeName}" : "No customer at the window";

    public void Interact(PlayerController player)
    {
        var customer = _spawner != null ? _spawner.WindowCustomer : null;
        var manager = RecipeManager.Instance;
        if (manager == null) return;
        var result = manager.TryServeOrder(customer, customer != null ? customer.OrderId : 0, player.HeldPlate);
        if (result == ServeResult.Served)
        {
            if (returnCleanPlate && plateReturnAnchor != null)
            {
                var plate = player.TakePlate();
                plate.transform.SetPositionAndRotation(plateReturnAnchor.position, plateReturnAnchor.rotation);
            }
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
