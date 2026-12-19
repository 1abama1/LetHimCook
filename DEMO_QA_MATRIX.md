# Verification record

> [!NOTE]
> **Historical baseline notice:** The table and scenarios below record the pre-overhaul verification pass (`7e10214` / `b8342f0`). For subsequent overhaul runs see [docs/evidence/78a1ca4-EditMode.xml](docs/evidence/78a1ca4-EditMode.xml) (45/45 passed) and [docs/evidence/78a1ca4-PlayMode.xml](docs/evidence/78a1ca4-PlayMode.xml) (33/33 passed). For Phase 1–2 hardening runs see [FINAL_PRODUCTION_PROGRESS.md](FINAL_PRODUCTION_PROGRESS.md).

Unity 6000.3.11f1 on the development PC. Use the evidence corresponding to the revision under review.

The [test index](docs/evidence/test-index.md) lists each case and duration from the two final XML reports.

## Evidence types

**Unity Test Framework.** Scene fixtures exercise actual components. Some reposition the player, call interactions, advance phases or control the clock. [Assisted runs](docs/evidence/verify-ledger.txt) served five or zero dishes every day. End is before operating costs. A later start can include household expenses. These tests cannot establish player pace.

**Normal controls.** ControlAcceptance opens MainMenu in batch Play Mode. It configures background focus and queues Input System keyboard and mouse events. It reads positions, prompts, inventory, ticket requirements, button hit tests and ledger state. All play goes through movement, interactions, UI clicks and clocks. No forced days, payments, transform changes, completed orders or time scaling. The known route and machine access to state preclude judging tutorial clarity. Graphics are disabled, so these runs cannot verify appearance or sound.

**Standalone.** A separate graphical player ran locally. Menu observations and Windows frame samples are independent of the Editor campaigns. Internal checks count as zero external participants.

## Revision history

|Run|Result|Interpretation|
|---|---|---|
|70ba7d0|15/15 EditMode, 18/19 PlayMode|An old fixture tried to boil vodka despite its no-process definition. The correction uses pasta.|
|Early campaign revision|19/20 PlayMode|The reserve fixture looked for a queue at night. It now waits for service and serves preceding tickets.|
|Verified campaign|[30/30 EditMode](docs/evidence/verify-EditMode.xml), [20/20 PlayMode](docs/evidence/verify-PlayMode.xml)|Both assisted outcomes, police, Corbo, contamination, reserve ragù, service and pause passed.|
|Five menu icons|[31/31 EditMode](docs/evidence/final-EditMode.xml), 18/20 PlayMode|An interrupted overnight run timed out in paid service and Corbo tests. See Logs/final-PlayMode.xml.|
|Clean repeat with icons|[31/31 EditMode](docs/evidence/fresh-EditMode.xml), [20/20 PlayMode](docs/evidence/fresh-PlayMode.xml)|Zero failures and skips. This copy predates the separate fresh loot pools.|
|Loot revision|Two successful configure validations and [31/31 EditMode](docs/evidence/night-EditMode.xml), [20/20 PlayMode](docs/evidence/night-PlayMode.xml) on a clean import.|No failures or skipped tests. Both suites covered the updated scene revision.|
|Input rehearsals|Missed plate placement, fryer collection and plate prompts|Attempt 6 closed three days at $622, $1,134 and $1,612, then saw Pick up plate instead of Collect Patty. The runner now steps closer and observes the actual plate. No credit for completing that campaign.|

## Scenario evidence and open gates

|ID|Observed|Still to verify|
|---|---|---|
|A • First play|Menu, premise, alley, shop and kitchen observed.|Blind sessions with just the visible tutorial.|
|B • Complete shift|Normal controls served burger, salad and vodka on Day 1, then pasta and tomato sauce. Five served, $540 gross, $18 closing expense and $622 total on Day 1. Separate tests check duplicate payment, cleanup and spoilage.|Review customer reactions by eye and reconcile leftover stock.|
|C • Night|Normal controls reached Chase twice. [Escape](docs/evidence/controls-escape.txt) retained one contaminated cucumber and two salvage with $100. [Arrest](docs/evidence/controls-arrest.txt) removed a contaminated bun and fresh patty, leaving the original 21 portions and $65.|Repeat after another night and test the salvage sale.|
|D • Unsafe service|The escape run served contaminated salad via controls. Illness paid zero, took 13 reputation and added 12 dread. A separate scene test covers reserve ragù.|Check reaction animation and compare with a clean order at equal reputation.|
|E • Corbo|Two input runs reached the Day 5 patrol with hygiene 44. [Payment](docs/evidence/corbo-bribe.txt) reduced $113 to $63 and Corbo left. [Refusal](docs/evidence/corbo-refusal.txt) at $0 preserved the visit. Inspection ended with −10 reputation.|Review the notifications and a fine with positive cash in Windows.|
|F • Story|Both inspection runs entered with E, loaded and turned the crank twice each on Days 4 and 5, reduced four parcels to zero, reached dread 100 and returned to service. Separate scene tests cover stove and reserve recipe.|Review family visits, hallucination, camera and audio. Complete the entire reserve-to-ragù chain in one input run.|
|G • Paid|[Passed with normal controls](docs/evidence/controls-paid.txt). 32 sales, $3,593 at collection, $593 after payment, Play Again and fresh $100.|Blind pacing and a standalone replay.|
|H • Unpaid|[Passed with normal controls](docs/evidence/controls-unpaid.txt). Zero deliveries, $0 at the deadline, unpaid ending and fresh $100.|Review ending text and staging in Windows.|
|I • Stability|Each control run reached its ending in one Editor session without a progression lock. Neither test asserts visual or sound quality.|Profile a continuous session. Check audio duplication, UI, occlusion and memory growth.|
|J • Windows|The first package reached the prologue, alley, market, service and first close. The subsequent icon build launched and exited from its extracted ZIP. The corrected build reached Settings, the timed alley, market, prep and service. Buying passata cost $6 and changed usable stock from 21 to 22.|Complete a delivered shift, return, restart and both outcomes on the final package. Repeat on another PC.|

## Repeat the input checks

Use the README Unity and project paths, Showcase and a closed checkout. Use new log names for subsequent trials. Omit -quit because the runner exits itself. A successful ending check verifies the debt flag, balance, Play Again and Day 1 prologue at $100. Logs in docs/evidence are excerpts.

```powershell
foreach ($route in 'paid','unpaid') {
    $flags = if ($route -eq 'unpaid') { '-unpaid' } else { '' }
    $run = Start-Process -WindowStyle Hidden -FilePath $unity -Wait -PassThru -ArgumentList (
        '-batchmode -nographics -projectPath "{0}" -executeMethod ControlAcceptance.Run {1} -logFile "{0}\Logs\{2}-controls.log"' -f $project,$flags,$route)
    Write-Output "$route $($run.ExitCode)"
}
```

## Campaign evidence

Attempt 7 and the first unpaid attempt timed out over an interruption. [Failed runs](docs/evidence/controls-rehearsals.txt) are retained. The next attempts used active-frame timeout accounting to survive long gaps. Game speed and phase durations were unchanged. Both use Showcase and immediately leave the alley with E. They do not demonstrate Standard, continuous human attention, natural cold-room use or a complete Windows run.

From the project root run these commands against the saved excerpts. A nonzero result signals missing confirmation or a mismatch. For isolated night checks use the same Editor command above with -arrest or -escape. The latter continues into kitchen service when the random search yields an unsafe item. Use -bribe or -refusal to replay the five-day inspection routes in place of -unpaid. The first earns one burger receipt. Both use the same cellar procedure and press E near Corbo.

```powershell
python Tools/check_campaign.py docs/evidence/controls-paid.txt paid
python Tools/check_campaign.py docs/evidence/controls-unpaid.txt unpaid
```

The checker matches each receipt, purchase, household and operating charge, closing balance, debt eligibility, payment and restart marker. It does not verify rendering or animation.
