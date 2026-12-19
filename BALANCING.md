# Can Angelo afford the deed?

The family needs $3,000 at the end of seven shifts. With $100 starting cash, $126 operating costs and $80 in full household payments, Angelo needs $3,106 before ingredients and extraordinary costs. That is $443.71 per day in receipts net of purchases. The original $120 ceiling cannot support honest success. The proposed adaptation makes throughput decisive.

|Preset|Alley|Prep|Service|Base spawn interval|Initial patience|
|---|---:|---:|---:|---:|---:|
|Showcase|35 s|20 s|120 s|10 s|41 s|
|Standard|90 s|25 s|250 s|15 s|50 s|

Both give three of each fresh definition, reputation 50 and a three-person queue. First arrival delay is 2 s. By Day 7 baseline patience falls 9 s. Longer dishes receive extra patience. Purchase prices are tomato $5, cucumber $6, passata $6, bun $7, pasta $8, vodka $10 and patty $15. Salvage pays $8. Each dumpster draw now rolls for a fresh ingredient from seven clean definitions, otherwise it selects from four unsafe ones. The base fresh chance starts at 15% and scales down to 9% at full difficulty. Only the first item of each completed search adds the preset bonus below. Arrest costs up to $35. Each closing costs up to $18. Days 3 and 6 deduct up to $40 each. Credit is narrative only.

Safe multiplier is 1 + (reputation − 50)/500 capped to 0.9–1.1. Ordinary unsafe food pays 58%. Unmarked meat pays 140% if accepted. Sickness probability is the highest contamination divided by 100 plus any shortfall below mean freshness 45 divided by 140, capped at 1. Illness pays zero. Reputation changes by +4, −5 or −13 for safe, unsafe or sick service. Reserve ragù at 20% risk pays $277 or $0. Expected receipts are $221.60 before purchases versus $218 for fresh ragù at maximum reputation. Avoiding the $15 meat cost matters. One failed order can erase the advantage.

Each grind adds 15 dread and removes 16 hygiene. Reserve service adds 6 dread and removes 7 hygiene in addition to ordinary service effects. Illness adds 12 dread and removes 15 hygiene. Safe service restores 3 hygiene. Burning costs 8. Overnight recovery restores 8 after the family check. Corbo comes on Day 5 and has a 75% chance on Days 4 and 6 after more than three illnesses. A bribe costs $50. Full suspicion triggers a $65 nominal fine.

## Night search value

All six dumpsters in Morning offer 1 to 4 items per search. The first roll adds 15 percentage points in Showcase and 10 in Standard. Later rolls use the original difficulty curve. A disabled fresh pool or zero base chance stays disabled. No ingredients, cash or progress are awarded just for going outside.

| Preset | First roll, days 1 / 7 | Expected fresh units per search, days 1 / 7 | Potential value, days 1 / 7 |
| --- | --- | --- | --- |
| Previous | 15% / 9% | 0.375 / 0.225 | $9.05 / $7.83 |
| Showcase | 30% / 24% | 0.525 / 0.375 | $10.28 / $9.05 |
| Standard | 25% / 19% | 0.475 / 0.325 | $9.87 / $8.65 |

These are expectations, not playthrough measurements. A search takes 1.8 seconds plus walking and evasion, out of 35 seconds in Showcase or 90 in Standard. The mean of 2.5 rolls times the base chance plus one bonus gives the fresh count. At equal odds for the seven ingredients, an immediately useful unit replaces $57 / 7 of shopping on average. Junk contributes 50% x 1.5 units x $8 = $6. The estimate excludes batteries and unsafe ingredients. Surplus, spoilage and confiscation reduce realized value. A $35 arrest can erase over three successful searches. Skipping the night is still viable by design. The paid and unpaid logs below predate this adjustment.

## Sensitivity study

[Raw results](docs/evidence/balance.csv) come from CampaignStudy.Run with seeds 1–1000 in each cell. Figures are median pre-settlement cash and cases covering the debt. This is a model of **completed** orders with a 10% chance each of one fewer or one more per day.

|Orders/day|Market only|Hybrid|Reserve when possible|
|---:|---:|---:|---:|
|3|$2,276 · 0/1,000|$2,326 · 0/1,000|$2,347 · 3/1,000|
|4|$3,029 · 666/1,000|$3,100 · 703/1,000|$3,145 · 699/1,000|
|5|$3,855 · 1,000/1,000|$3,901 · 1,000/1,000|$3,919 · 999/1,000|

The first pass with $6 overhead and a 1.12 reserve multiplier yielded 926, 731 and 657 successes at four orders. Increasing overhead and the reserve reward narrowed the gap while retaining downside. At four orders, reserve has the highest median but also the weakest tenth percentile ($2,833). Hybrid tries reserve half the time. Both nonmarket routes model a 15% arrest chance or 0–2 salvage items each night. They allow at most one grind daily. Market-only skips both. Starting stock ages and later purchases are just in time. The study omits queue gaps, missed tickets, cash feasibility of each individual purchase, route finding, prep competition, bribes and fines from Corbo. It cannot establish a player's success rate.

The assisted Showcase test bought ahead, processed five dishes each day and logged $3,837 before the last $18 expense. Compare the actual closing ledger with the model, then collect median time per served dish, unaffordable orders and cash before payment in each preset. Four completions in 120 seconds leaves 30 seconds per ticket including walking. Check actual traversal before another price change.

## Recorded Showcase routes

The [paid run](docs/evidence/paid-ledger.csv) used only event input, no scavenging and just-in-time purchases. It sold five dishes each on Days 1–4 and four each on Days 5–7. The 32 orders included eight burgers, six salads, five vodka orders, five pasta, five tomato sauce and three Naples ragù. Cash reconciles to $100 + $4,002 − $303 − $80 − $126 = $3,593 before debt, leaving $593. Day 6 closed at $3,072. The [unpaid run](docs/evidence/unpaid-ledger.csv) spent its $100 on $40 of groceries and $60 of operating expenses. Capped charges left zero from Day 4.

An automated route can meet the deadline. The driver knows the layout, reads the queue and travels directly between stations. These two examples cannot estimate a student's chance of success or validate Standard. Keep the blind-test target before revising prices.

## Midweek deliveries

Each campaign draws one bakery delivery on day 2 or 3 and one pantry delivery on day 4, 5 or 6. Buns on the first delivery and pasta and passata on the second cost $1 less per unit, with a $1 floor. A saved seed fixes both dates. Day 1 and the final settlement day always use regular prices.

Knife sharpening costs $28 once during days 2–6 and saves 20% of the manual chopping time. At four seconds per ingredient, ten cuts save eight seconds. It is recorded as a purchase in the shift ledger. The earlier study above predates both offers and assumes full market prices.
