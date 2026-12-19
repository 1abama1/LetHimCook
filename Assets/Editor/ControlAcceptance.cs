using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;

// Opt-in batch run. Observe prompts, visible buttons, tickets, positions and
// ledger. Only keyboard and pointer events may affect a running campaign.
public static class ControlAcceptance
{
    const string RunKey = "LHC.Acceptance";
    static Keyboard keys;
    static Mouse pointer;
    static PlayerController chef;
    static GameManager Game => GameManager.Instance;
    static int Cash => PlayerEconomy.Instance.Money;
    static string Prompt => chef == null ? "" : chef.CurrentPrompt;
    static Vector3 Pos => chef.transform.position;
    static void Log(string value) => Debug.Log("[Controls] " + value);

    public static void Run()
    {
        if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Use a closed project and batch mode.");
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        SessionState.SetString(RunKey, new[] { "arrest", "escape", "unpaid", "bribe", "refusal" }.FirstOrDefault(
            flag=>Environment.GetCommandLineArgs().Contains("-"+flag)) ?? "paid");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (Application.isBatchMode) EditorApplication.playModeStateChanged += OnMode;
    }

    static async void OnMode(PlayModeStateChange change)
    {
        string route = SessionState.GetString(RunKey,"");
        if (string.IsNullOrEmpty(route) || change != PlayModeStateChange.EnteredPlayMode) return;
        SessionState.EraseString(RunKey);
        try
        {
            var settings = Object.Instantiate(InputSystem.settings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            keys = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            pointer = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            Log($"Begin {route} at {Screen.width}x{Screen.height}");
            if (route=="arrest" || route=="escape")
            {
                await NightTrial(route=="arrest");
                EditorApplication.Exit(0);
                return;
            }
            await Campaign(route);
            Log("PASS " + route + (route=="paid" || route=="unpaid" ? " then restart" : " inspection"));
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Log($"FAIL {e} / {Game?.State} / {chef?.transform.position} / {Prompt}");
            EditorApplication.Exit(1);
        }
    }

    static async Task Wait(Func<bool> ready, string what, float limit=15)
    {
        // Keep wall-clock suspension outside gameplay timeouts, even over UI pauses.
        float elapsed = 0;
        while (!ready())
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            if (elapsed >= limit) throw new TimeoutException(what);
            await Awaitable.NextFrameAsync();
        }
    }

    static async Task Frames(int n=2)
    {
        for(int i=0; i<n; i++) await Awaitable.NextFrameAsync();
    }

    static void Hold(params Key[] held) => InputSystem.QueueStateEvent(keys, new KeyboardState(held));
    static async Task Press(Key key)
    {
        Hold(key);
        await Frames();
        Hold();
        await Frames();
    }

    static Button Named(string name) => GameObject.Find(name)?.GetComponent<Button>();
    static Vector2 Center(Button button)
    {
        RectTransform rt = (RectTransform)button.transform;
        return RectTransformUtility.WorldToScreenPoint(null,rt.TransformPoint(rt.rect.center));
    }

    static bool Visible(Button button)
    {
        if (button == null || !button.IsInteractable() || EventSystem.current == null) return false;
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=Center(button)},hits);
        return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button;
    }

    static async Task Click(Func<Button> get, string label)
    {
        await Wait(()=>Visible(get()), "Clickable " + label);
        await Frames();
        var button = get();
        Vector2 point = Center(button);
        InputSystem.QueueStateEvent(pointer,new MouseState{position=point});
        await Frames();
        if (!Visible(button)) throw new InvalidOperationException("Obstructed " + label);
        InputSystem.QueueStateEvent(pointer,new MouseState{position=point}.WithButton(MouseButton.Left));
        await Frames();
        InputSystem.QueueStateEvent(pointer,new MouseState{position=point});
        await Frames();
    }

    static Task Click(string name) => Click(()=>Named(name),name);

    static async Task NightTrial(bool arrest)
    {
        await Click(()=>Object.FindFirstObjectByType<MainMenuUI>()?.playButton,"New Game");
        await Wait(()=>Game!=null && Game.State==CampaignState.Prologue,"prologue",30);
        await Click("Continue");
        await Wait(()=>Game.IsWorldAvailable && Game.State==CampaignState.NightScavenging,"alley");
        chef = Object.FindFirstObjectByType<PlayerController>();
        await Wait(()=>Prompt.Contains("Return to the kitchen"),"entry");
        var bins = Object.FindObjectsByType<Dumpster>(FindObjectsSortMode.None);
        var cops = Object.FindObjectsByType<CopNPC>(FindObjectsSortMode.None);
        var bin = bins.OrderBy(b=>Vector3.Distance(Pos,b.transform.position)).First();
        var economy = PlayerEconomy.Instance;
        int Stock() => economy.inventory.Sum(stack=>stack.amount);
        int before = Stock(), junk=economy.JunkLoot;
        Log($"Alley {Pos} bin {bin.transform.position} stock {before} cash {Cash}");
        await Walk(27.2f,-47.72f);
        await Approach(26.38f,-50.47f,Key.S,"Search dumpster");
        await Use("Search dumpster");
        await Wait(()=>bin.alreadySearched,"loot",4);
        var finds = economy.inventory.Where(stack=>stack.Portion.source==IngredientSource.Scavenged).ToList();
        int after = Stock();
        if (after<=before) throw new InvalidOperationException("Missing loot");
        Log($"Collected {after-before} plus {economy.JunkLoot-junk} salvage");
        foreach (var item in finds) Log($"{item.amount} {item.ingredient.ingredientName} {item.Portion.QualityLabel}");
        await Walk(26.38f,-47.72f);
        await Walk(23.25f,-47.72f);
        var cop = cops.OrderBy(c=>Vector3.Distance(Pos,c.transform.position)).First();
        Log($"Nearest patrol {cop.transform.position} {cop.State}");
        await Press(Key.G);
        float limit=Time.time+13f;
        CopState last=cop.State;
        while(cop.State!=CopState.Chase && !Game.IsTransitioning && Time.time<limit)
        {
            Vector3 diff = cop.transform.position - Pos;
            if (last!=cop.State) Log($"Officer {cop.State} at {cop.transform.position} player {Pos}");
            last=cop.State;
            if (Mathf.Abs(diff.z)>1.9f) Hold(diff.z>0?Key.W:Key.S);
            else if (diff.x < -2.6f) Hold(Key.A);
            else Hold();
            await Frames(1);
        }
        Hold();
        Log($"Encounter {cop.State} at {cop.transform.position} player {Pos}");
        if (cop.State!=CopState.Chase && !Game.IsTransitioning) throw new InvalidOperationException("Chase not observed");
        if (arrest)
        {
            await Wait(()=>Cash==65,"arrest",8);
            await Click("Continue");
        }
        else
        {
            Hold(Key.D,Key.LeftShift);
            await Wait(()=>Pos.x>=28f,"get clear",3);
            Hold();
            await Walk(31f,-47.72f);
            await Walk(36.68f,-47.76f);
            await Use("Return to the kitchen");
        }
        await Click("ContinueBtn");
        await Wait(()=>Game.IsWorldAvailable && Game.State==CampaignState.MorningPreparation,"return");
        Log($"Back in kitchen stock {Stock()} cash {Cash} salvage {economy.JunkLoot}");
        if(Stock()!=(arrest?before:after) || Cash!=(arrest?65:100) || (arrest && economy.JunkLoot!=junk))
            throw new InvalidOperationException("Incorrect confiscation or return");
        Log("PASS " + (arrest?"arrest":"escape"));
        if (arrest || !finds.Any(stack=>stack.Portion.IsUnsafe)) return;
        var queue=Object.FindFirstObjectByType<ClientSpawner>();
        await PlacePlate();
        await Wait(()=>Game.State==CampaignState.RestaurantOpen,"service",45);
        for (int dish=0; dish<2; dish++)
        {
            if (dish>0) await PlacePlate();
            await Wait(()=>queue.WindowCustomer!=null,"ticket",30);
            var order=queue.WindowCustomer.WantedRecipe;
            bool tainted=false;
            foreach (string name in order.requiredIngredientNames)
            {
                bool use=finds.Any(stack=>stack.Portion.IsUnsafe && stack.ingredient.ingredientName==name);
                await Prepare(name,use);
                tainted|=use;
            }
            await Use("Pick up plate");
            await Walk(50.9f,-45.2f);
            await Walk(50.9f,-47.7f);
            await Approach(52.13f,-47.72f,Key.D,"Serve ");
            var story=StoryManager.Instance;
            int cash=Cash, served=story.CustomersServed, illnesses=story.SicknessCount;
            float rep=RestaurantReputation.Instance.reputation, dread=story.Paranoia;
            await Use("Serve ");
            await Wait(()=>story.CustomersServed>served,"order accepted",2);
            if (!tainted) continue;
            bool sick=story.SicknessCount>illnesses;
            float repDelta=RestaurantReputation.Instance.reputation-rep;
            float pressure=story.Paranoia-dread;
            Log($"Unsafe {order.recipeName} paid {Cash-cash} rep {repDelta} dread +{pressure} sickness {sick}");
            if (repDelta!=(sick?-13:-5) || pressure!=(sick?12:5) || Cash-cash!=(sick?0:Mathf.RoundToInt(order.basePayment*0.58f)))
                throw new InvalidOperationException("Unexpected food response");
            Log("PASS unsafe");
            return;
        }
        throw new InvalidOperationException("No unsafe ticket served");
    }

    static async Task ColdStorage()
    {
        await Wait(()=>Pos.x>49, "kitchen spawn");
        await Walk(50.85f,-45.14f);
        await Walk(45.33f,-45.15f);
        Hold(Key.W);
        await Wait(()=>Prompt.Contains("Enter freezer"), "door",1);
        Hold();
        await Use("Enter freezer");
        await Wait(()=>Pos.z>30,"walk in");
        var story=StoryManager.Instance;
        Log($"Entered freezer {Pos} with {story.BatchesRemaining} remaining");
        if (!Prompt.Contains("Load one portion"))
        {
            Hold(Key.W,Key.D);
            await Wait(()=>Prompt.Contains("Load one portion"),"reach crank",1);
            Hold();
        }
        for(int batch=0; batch<2; batch++)
        {
            int was=story.BatchesRemaining;
            int stock=PlayerEconomy.Instance.inventory.Sum(s=>s.amount);
            await Use("Load one portion");
            await Use("Turn crank");
            await Wait(()=>story.BatchesRemaining==was-1,"finish grind",6);
            if (stock+1!=PlayerEconomy.Instance.inventory.Sum(s=>s.amount))
                throw new InvalidOperationException("Unexpected reserve yield");
            Log($"Processed one portion. Left {story.BatchesRemaining}, dread {story.Paranoia}, hygiene {story.Hygiene}, prep {Game.phaseTimer:F1}");
        }
        await Wait(()=>Game.State==CampaignState.RestaurantOpen && Pos.z<0,"leave at opening",30);
        Log($"Returned to service {Pos} with {story.BatchesRemaining} remaining");
    }

    static async Task Audit(bool canPay)
    {
        var inspector=InspectorAI.Current;
        if (inspector==null || !inspector.Present || StoryManager.Instance.BatchesRemaining!=0)
            throw new InvalidOperationException("Visit or batch count");
        int before=Cash;
        float reputation=RestaurantReputation.Instance.reputation;
        float end=Time.time+8;
        while (!Prompt.Contains("Speak with Corbo") && Time.time<end)
        {
            var delta=inspector.transform.position-Pos;
            if (Mathf.Abs(delta.x)>Mathf.Abs(delta.z)) Hold(delta.x>0 ? Key.D : Key.A);
            else Hold(delta.z>0 ? Key.W : Key.S);
            await Frames(1);
        }
        Hold();
        await Use("Speak with Corbo");
        await Wait(()=>Named("InspectorCloseBtn")!=null,"inspection panel",3);
        if (canPay)
        {
            await Click("InspectorBribeBtn");
            await Frames(3);
            Log($"Bribe attempt {before} to {Cash}, present {inspector.Present}, reputation {RestaurantReputation.Instance.reputation}");
            if (Cash!=before-50 || inspector.Present) throw new InvalidOperationException("Bribe");
            return;
        }
        await Click("InspectorCloseBtn");
        await Frames(3);
        Log($"Refusal check {before} to {Cash}, present {inspector.Present}, reputation {RestaurantReputation.Instance.reputation}");
        if (before>=50 || Cash!=before || !inspector.Present) throw new InvalidOperationException("Refusal");
        await Wait(()=>!inspector.Present,"fine",45);
        float deltaRep=RestaurantReputation.Instance.reputation-reputation;
        Log($"Inspection ended. Cash {Cash}, reputation change {deltaRep}");
        if (deltaRep!=-10) throw new InvalidOperationException("Expected reputation loss on fine");
    }

    static async Task Campaign(string route)
    {
        bool paid=route=="paid";
        bool visit=route=="bribe" || route=="refusal";
        await Click(()=>Object.FindFirstObjectByType<MainMenuUI>()?.playButton,"New Game");
        await Wait(()=>Game!=null && Game.State==CampaignState.Prologue,"prologue",30);
        Log("Started at " + Cash);
        for (int day=1;day<=7;day++)
        {
            await Click("Continue");
            await Wait(()=>Game.IsWorldAvailable && Game.State==CampaignState.NightScavenging,"alley");
            if (Game.Day != day) throw new InvalidOperationException("Unmatched day");
            chef = Object.FindFirstObjectByType<PlayerController>();
            Log($"Day {day} balance {Cash} alley {Pos} {Prompt}");
            await Wait(()=>Prompt.Contains("Return to the kitchen"),"return prompt");
            await Press(Key.E);
            if (day==4) await Click("Continue");
            await Click("ContinueBtn");
            await Wait(()=>Game.IsWorldAvailable && Game.State==CampaignState.MorningPreparation,"prep");
            var queue=Object.FindFirstObjectByType<ClientSpawner>();
            Log($"Prep {Pos} cupboard {Object.FindFirstObjectByType<IngredientCabinet>().transform.position}");
            if (visit && day>=4)
            {
                await ColdStorage();
                if (day==5)
                {
                    await Audit(route=="bribe");
                    return;
                }
            }
            if (paid || (route=="bribe" && day==1))
            {
                await PlacePlate();
                await Wait(()=>Game.State==CampaignState.RestaurantOpen,"service",45);
                for (int ticket=0;ticket<(visit?1:5);ticket++)
                {
                    if (Game.phaseTimer<13f) break;
                    if (ticket>0) await PlacePlate();
                    await Wait(()=>queue.WindowCustomer!=null,"active ticket",40);
                    var order=queue.WindowCustomer.WantedRecipe;
                    Log($"Ticket {order.recipeName} {Game.phaseTimer:F1}s");
                    if (Game.phaseTimer < order.requiredIngredientNames.Length * 11 + 2) break;
                    foreach (var name in order.requiredIngredientNames) await Prepare(name);
                    await Use("Pick up plate");
                    await Walk(50.9f,-45.2f);
                    await Walk(50.9f,-47.7f);
                    await Approach(52.13f,-47.72f,Key.D,"Serve ");
                    int before=Cash;
                    await Use("Serve ");
                    await Wait(()=>Cash>before,"payment",2);
                    Log($"Paid {order.recipeName} +{Cash-before} balance {Cash} remaining {Game.phaseTimer:F1}");
                }
            }
            await Wait(()=>Game.State==CampaignState.DaySummary,"close",330);
            Log($"Closed day {day} balance {Cash} served {StoryManager.Instance.CustomersServed} dread {StoryManager.Instance.Paranoia}");
            await Click("Summary Continue");
        }
        await Wait(()=>Game.State==CampaignState.DebtSettlement,"debt");
        int cash=Cash;
        if ((cash>=3000)!=paid) throw new InvalidOperationException("Insufficient throughput or incorrect route");
        await Click("Continue");
        await Wait(()=>Game.State==CampaignState.Ending,"ending");
        if (PlayerEconomy.Instance.DebtSettled!=paid || Cash!=cash-(paid?3000:0))
            throw new InvalidOperationException("Incorrect settlement");
        Log($"Outcome {paid} remaining {Cash}");
        await Click("Btn_PLAY AGAIN");
        await Wait(()=>Game!=null && Game.State==CampaignState.Prologue && Game.Day==1 && Cash==100,"fresh restart",25);
    }

    static async Task Walk(float x, float z)
    {
        float deadline=Time.time+6;
        var body=chef.GetComponent<Rigidbody>();
        var dest=new Vector2(x,z);
        while (true)
        {
            if (Time.time>deadline) throw new TimeoutException($"Walk to {dest} from {Pos}");
            var delta = dest - new Vector2(body.position.x,body.position.z);
            var velocity=body.linearVelocity;
            var drift=new Vector2(velocity.x,velocity.z);
            delta -= drift * (drift.magnitude / (2*chef.deceleration));
            if (delta.magnitude < 0.105f)
            {
                Hold();
                await Wait(()=>body.linearVelocity.sqrMagnitude<0.04f,"stop",1);
                if (Vector2.Distance(dest,new Vector2(body.position.x,body.position.z))<0.14f) break;
            }
            var dx=delta.x>0 ? Key.D : Key.A;
            var dz=delta.y>0 ? Key.W : Key.S;
            if (delta.magnitude>1.8f && Mathf.Abs(delta.x)>1.7f && Mathf.Abs(delta.y)<0.6f) Hold(dx,Key.LeftShift);
            else if (Mathf.Abs(delta.x)<0.075f) Hold(dz);
            else if (Mathf.Abs(delta.y)<0.075f) Hold(dx);
            else Hold(dx,dz);
            await Frames(1);
        }
    }

    static async Task Approach(float x, float z, Key facing, string match)
    {
        await Walk(x,z);
        Hold(facing);
        await Wait(()=>Vector3.Dot(chef.transform.forward,facing==Key.D?Vector3.right:facing==Key.S?Vector3.back:Vector3.forward)>0.8f,"turn",0.5f);
        await Wait(()=>Prompt.Contains(match),match,0.38f);
        Hold();
        await Frames();
    }

    static async Task Use(string expected)
    {
        await Wait(()=>Prompt.Contains(expected), expected,1.5f);
        Log($"{Pos} {Prompt}");
        await Press(Key.E);
    }

    static Vector3 placed;
    static async Task PlacePlate()
    {
        await Walk(51.1f,-45.3f);
        await Approach(52.24f,-44.72f,Key.W,"Take clean plate");
        await Use("Take clean plate");
        await Wait(()=>chef.HeldPlate!=null,"plate acquired",1);
        await Walk(51.1f,-45.15f);
        await Approach(51.57f,-44.62f,Key.W,"Put down plate");
        var plate=chef.HeldPlate;
        await Use("Put down plate");
        await Wait(()=>chef.HeldPlate==null,"plate left on counter",1);
        placed=Object.FindObjectsByType<Countertop>(FindObjectsSortMode.None).Single(c=>c.storedPlate==plate).transform.position;
        Log("Plate at " + placed);
    }

    static async Task Buy(string ingredient)
    {
        await Press(Key.B);
        await Wait(()=>Named("ContinueBtn")!=null,"market");
        Button Card()=>GameObject.Find("MarketCard_"+ingredient)?.GetComponentInChildren<Button>();
        await Wait(()=>Card()!=null,ingredient);
        var area = (RectTransform)GameObject.Find("MarketScroll").transform;
        var pos = RectTransformUtility.WorldToScreenPoint(null,area.TransformPoint(area.rect.center));
        for (int i=0; i<15 && !Visible(Card()); i++)
        {
            InputSystem.QueueStateEvent(pointer,new MouseState{position=pos,scroll=new Vector2(0,-120)});
            await Frames(3);
        }
        int money=Cash;
        await Click(Card,ingredient);
        await Wait(()=>Cash<money,"purchase");
        Log($"Bought {ingredient} for {money-Cash}");
        await Click("ContinueBtn");
        await Wait(()=>Game.IsWorldAvailable && Time.timeScale>0,"close market");
    }

    static async Task Prepare(string ingredient, bool unsafeStock=false)
    {
        Log("Need " + ingredient);
        if (!PlayerEconomy.Instance.inventory.Any(s=>s.ingredient.ingredientName==ingredient && !s.Portion.IsUnsafe && s.amount>0))
            await Buy(ingredient);
        Vector3 cabinet=Object.FindFirstObjectByType<IngredientCabinet>().transform.position;
        bool fridge=cabinet.z < -47;
        await Walk(50.85f,-45.12f);
        if (fridge)
        {
            await Walk(50.9f,-50.24f);
            await Approach(cabinet.x-1.2f,cabinet.z,Key.D,"Open ingredient");
        }
        else
        {
            await Walk(45.9f,-45.5f);
            await Walk(43.75f,-46.64f);
            await Walk(41.1f,-46.64f);
            await Approach(cabinet.x,cabinet.z-1.18f,Key.W,"Open ingredient");
        }
        await Use("Open ingredient");
        Button Stock()=>Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Where(b=>b.name=="Card_"+ingredient)
            .FirstOrDefault(b=>{
                var text=b.transform.Find("Type").GetComponent<TMP_Text>().text;
                bool safe = text.StartsWith("Fresh") || text.StartsWith("Acceptable");
                return safe != unsafeStock;
            });
        await Click(Stock,ingredient);
        await Wait(()=>chef.HeldIngredient!=null,"picked up " + ingredient);
        var process=chef.HeldIngredient.requiredProcess;
        if(fridge) await Walk(50.85f,-50.20f);
        else
        {
            await Walk(41.1f,-46.64f);
            await Walk(43.75f,-46.64f);
            await Walk(45.9f,-45.5f);
            await Walk(50.85f,-45.15f);
        }
        if(process!=IngredientData.ProcessType.None)
        {
            bool north=process==IngredientData.ProcessType.Fry;
            float x=north?50.50f:process==IngredientData.ProcessType.Chop?49.73f:46.84f;
            await Walk(50.85f,north?-45.2f:-50.65f);
            await Approach(x,north?-44.68f:-50.95f,north?Key.W:Key.S,"Place on");
            await Use("Place on");
            await Wait(()=>chef.HeldIngredient==null,"station loaded",1);
            if(process==IngredientData.ProcessType.Chop) Hold(Key.Space);
            else
            {
                await Frames(4);
                if (!Prompt.Contains("Collect"))
                {
                    Hold(north?Key.W:Key.S);
                    float until=Time.time+(north ? 0.16f : 0.09f);
                    await Wait(()=>Time.time>until,"step");
                    Hold();
                }
            }
            await Wait(()=>Prompt.Contains("Collect"),"cooked " + ingredient,10);
            Hold();
            await Use("Collect");
            if(!north) await Walk(50.85f,-50.65f);
        }
        await Walk(50.85f,-45.15f);
        await Approach(placed.x,placed.z-1.16f,Key.W,"Add ");
        await Use("Add ");
    }
}
