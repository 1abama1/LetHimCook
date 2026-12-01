# Balancing

| Parameter | Showcase | Standard |
| --- | ---: | ---: |
| Days | 7 | 7 |
| Night seconds | 35 | 90 |
| Preparation seconds | 20 | 25 |
| Service seconds | 120 | 250 |
| Base spawn interval | 10 s | 15 s |
| Base patience | 41 s | 50 s |
| Queue cap | 3 | 3 |
| Starting cash | $100 | $100 |
| Starting stock | 3 of each ingredient | 3 of each ingredient |
| Ingredient unit price | $9 | $9 |
| Salvage sale | $8 each | $8 each |

Showcase has 1,225 seconds of timed play across seven days, or 20m 25s. Standard has 2,555 seconds, or 42m 35s. Briefings, the market and other blocking panels use player-controlled pacing. Returning before dawn reduces the timed total.

An order takes one turn at the window. Customers spawn faster as business improves or days advance. Patience can fall by up to 9 seconds. Recipe payments before costs are $125, $105 and $72. Frying takes 4 seconds and chopping takes 2.5 seconds, separate from travel and assembly. A new shift starts its first spawn after 2 seconds. A straight 13.3-unit initial route at 2 units/s adds about 6.6 seconds. With prep and an active queue, serving five orders per shift would require one completion about every 22 seconds after the first arrival.

The spreadsheet-free simulation below rotates the three orders, uses starting inventory up front, buys remaining ingredients, and assumes fresh service. It credits no scavenged food or salvage. It uses purchase cost per ingredient rather than average dish cost.

| Scenario | Orders | Burger / Salad / Vodka | Gross | Purchased inputs | Other deductions | Cash before debt |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| Low throughput | 21 | 7 / 7 / 7 | $2,114 | $180 | $0 | $2,034 |
| Four per shift | 28 | 10 / 9 / 9 | $2,843 | $288 | $0 | $2,655 |
| Five per shift | 35 | 12 / 12 / 11 | $3,552 | $396 | $0 | $3,256 |
| Five per shift with penalties | 35 | 12 / 12 / 11 | $3,552 | $396 | $145 | $3,111 |
| Six per shift | 42 | 14 / 14 / 14 | $4,228 | $495 | $0 | $3,833 |

Risky accepted food pays 58% of the recipe price rounded to currency units. Sickness pays zero. The chance of sickness is contamination divided by 100 plus any freshness shortfall below 45 divided by 140, capped at 100%. Corbo and arrest deductions apply directly to available cash. The penalties in the table are three $35 arrests and one $40 bribe.

## Phase II scenario simulation

1,000 deterministic seeds per profile used the ongoing Burger / Salad / Vodka rotation. Daily order count varied by one in either direction with 15% probability each. Poor / Average / Skilled attempted 3 / 4 / 5 orders per shift, with risky-food rates of 20% / 10% / 2%, arrest rates of 30% / 15% / 2% and 0 / 1 / 2 units of salvage sold nightly. Each risky meal had a modeled 40% chance of no payout, otherwise it paid 58%. The model used three starter units per ingredient and the $9 market price, and did not include Corbo penalties or retained-food spoilage. It used the recurrence `seed = (1664525 * seed + 1013904223) mod 2^32`, starting at 1 through 1000.

| Profile | Cash range | 10th–90th percentile | Median | Can pay |
| --- | ---: | ---: | ---: | ---: |
| Poor | $964–$2,224 | $1,479–$1,933 | $1,723 | 0 / 1,000 |
| Average | $1,875–$2,938 | $2,278–$2,692 | $2,482 | 0 / 1,000 |
| Skilled | $2,812–$3,688 | $3,127–$3,465 | $3,316 | 983 / 1,000 |

The simulation estimates economic feasibility under the stated assumptions. Assisted PlayMode evidence and remaining human tests are recorded in [MCP_TEST_REPORT.md](MCP_TEST_REPORT.md).
