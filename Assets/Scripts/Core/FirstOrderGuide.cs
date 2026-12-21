using UnityEngine;
using static UnityEngine.Object;

internal sealed class FirstOrderGuide
{
    readonly TutorialPointer _pointer;
    readonly Dumpster[] _sources = Targets<Dumpster>();
    readonly Countertop[] _counters = Targets<Countertop>();
    readonly CookingStation[] _stations = Targets<CookingStation>();
    readonly PlateDispenser _stack = FindFirstObjectByType<PlateDispenser>(FindObjectsInactive.Include);
    readonly IngredientCabinet _cabinet = FindFirstObjectByType<IngredientCabinet>(FindObjectsInactive.Include);
    readonly DeliveryCounter _window = FindFirstObjectByType<DeliveryCounter>(FindObjectsInactive.Include);
    Plate _chosenPlate;
    bool _moved;
    bool _finished;

    static T[] Targets<T>() where T : MonoBehaviour =>
        FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

    public FirstOrderGuide(Canvas canvas) => _pointer = TutorialPointer.Create(canvas);

    public void Hide() => _pointer.PointAt(null);

    public string Hint(PlayerController player, CampaignState phase, ClientNPC customer, bool served)
    {
        if (_finished) return null;
        (Transform target, string label) = phase == CampaignState.NightScavenging
            ? Street(player)
            : served ? Cleanup(player) : Kitchen(player, customer != null ? customer.WantedRecipe : null);
        _pointer.PointAt(target);
        return label;
    }

    (Transform, string) Street(PlayerController player)
    {
        _moved |= player.IsMoving;
        Dumpster nearest = null;
        float distance = float.PositiveInfinity;
        foreach (var source in _sources)
        {
            if (source == null || !source.isActiveAndEnabled) continue;
            if (source.alreadySearched) return (null, "Stay out of sight until dawn");
            if (!source.CanInteract(player)) continue;
            float d = (source.transform.position - player.transform.position).sqrMagnitude;
            if (d >= distance) continue;
            nearest = source;
            distance = d;
        }
        if (!_moved) return (null, player.UsesGamepad ? "Left stick   Move" : "WASD   Move");
        if (nearest == null) return (null, "Stay out of sight until dawn");
        return (nearest.transform, player.UsesGamepad ? "South   Search for supplies" : "E   Search for supplies");
    }

    (Transform, string) Kitchen(PlayerController player, RecipeData recipe)
    {
        var held = player.HeldPlate;
        if (held != null) _chosenPlate = held;
        if (held != null && RecipeManager.Matches(recipe, held.Contents) && _window != null && _window.isActiveAndEnabled)
            return (_window.InteractionAnchor, "Serve the order at the window");

        var ingredient = player.HeldIngredient;
        if (ingredient != null && player.HeldPortion.ruined) return (null, "Discard the burnt food");
        if (ingredient != null && ingredient.requiredProcess != IngredientData.ProcessType.None
            && ingredient.requiredProcess != player.HeldPortion.processed)
        {
            foreach (var station in _stations)
                if (station != null && station.isActiveAndEnabled && station.CanInteract(player))
                    return (station.InteractionAnchor, ingredient.requiredProcess == IngredientData.ProcessType.Chop
                        ? "Put it on the cutting board" : "Put it on the stove");
            return (null, "Wait for a free station");
        }

        Countertop empty = null;
        Plate plate = null;
        foreach (var counter in _counters)
        {
            if (counter == null || !counter.isActiveAndEnabled) continue;
            var candidate = counter.storedPlate;
            if (candidate == null)
            {
                if (counter.storedIngredient == null && (empty == null || empty.IsDirty))
                    empty = counter;
                continue;
            }
            if (held != null) continue;
            if (ingredient != null && !candidate.CanAccept(player.HeldPortion)) continue;
            if (RecipeManager.Matches(recipe, candidate.Contents) && ingredient == null)
                return (candidate.transform, "Pick up the finished dish");
            if (plate == null || candidate.Contents.Count > plate.Contents.Count
                || candidate == _chosenPlate && plate.Contents.Count == 0)
                plate = candidate;
        }

        if (held != null)
            return (empty != null ? empty.InteractionAnchor : null, "Set the plate on a free counter");
        if (ingredient != null)
            return plate != null ? (plate.transform, "Add it to the plate") : (null, "Find a plate with room");

        CookingStation chopping = null, cooking = null, burnt = null;
        foreach (var station in _stations)
        {
            if (station == null || !station.isActiveAndEnabled) continue;
            if (station.IsReady) return (station.InteractionAnchor, "Pick up the cooked ingredient");
            if (station.CanProcessManually(player)) chopping = station;
            else if (station.IsCooking) cooking = station;
            else if (station.State == StationState.Overcooked) burnt = station;
        }
        if (burnt != null) return (burnt.InteractionAnchor, "Clear the burnt food");
        if (chopping != null)
            return (chopping.InteractionAnchor, player.UsesGamepad ? "Hold West to chop" : "Hold Space to chop");
        if (cooking != null) return (cooking.InteractionAnchor, "Wait for the bar to fill");

        if ((plate == null || plate != _chosenPlate && !plate.IsDispensed && plate.Contents.Count == 0)
            && _stack != null && _stack.isActiveAndEnabled)
            return (_stack.InteractionAnchor, "Take a clean plate from the stack");
        if (recipe == null) return (null, "Wait for the first order at the window");
        return (_cabinet != null && _cabinet.isActiveAndEnabled ? _cabinet.InteractionAnchor : null,
            player.UsesGamepad ? "D-Pad Up   Check the recipe, then collect ingredients"
                : "R   Check the recipe, then collect ingredients");
    }

    (Transform, string) Cleanup(PlayerController player)
    {
        if (player.HeldIngredient != null || player.HeldPlate != null) return default;
        string label = player.UsesGamepad ? "Hold West to scrub the surface" : "Hold Space to scrub the surface";
        foreach (var counter in _counters)
            if (counter != null && counter.isActiveAndEnabled && counter.CanWorkManually(player))
                return (counter.InteractionAnchor, label);
        foreach (var station in _stations)
            if (station != null && station.isActiveAndEnabled && station.IsDirty
                && station.State == StationState.Empty && station.CanWorkManually(player))
                return (station.InteractionAnchor, label);

        _finished = true;
        return default;
    }
}
