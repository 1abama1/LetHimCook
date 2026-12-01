# LET HIM COOK! demo status

**READY WITH DOCUMENTED LIMITATIONS** for the local Windows demo.

The existing `feature/full-playable-demo` branch was used. Unity MCP confirmed the checkout, Unity **6000.3.11f1**, the PC URP asset and Windows x64 support. Git LFS verification passed. MainMenu and Morning are the release scenes. Morning 1, Night 1, Night 2 and NightTest_Adilet_1 are excluded prototypes. Both phases of the campaign run inside Morning.

| Area | Status | Evidence |
| --- | --- | --- |
| Release scene setup, asset links, both presets | INTEGRATED | Unity validated the scenes after idempotent configuration. |
| Menu, prologue, movement, sprint, crouch, pause, flashlight | RUNTIME_VERIFIED | PlayMode pointer and keyboard tests. |
| Burger, Salad, Vodka, stock transfers, cooking, plates, delivery, payments | RUNTIME_VERIFIED | Three orders served through Morning's window and stock cupboard. |
| Customer queue after a concurrent arrival | REGRESSION_VERIFIED | Forced arrival during a served customer's reaction. Three orders and a 35-order campaign passed after the fix. |
| Reputation | RUNTIME_VERIFIED | The three-recipe PlayMode test observed 50 → 62. |
| Dumpster interaction and one-time arrest charge | RUNTIME_VERIFIED | Search selected an authored dumpster, awarded loot once and rejected a repeat. Live CopNPC detection caused one $35 arrest. |
| Corbo | REGRESSION_VERIFIED | Five world-space route segments cleared colliders. PlayMode observed actual kitchen movement, suspicion from a contaminated order and one successful bribe. |
| Day 4 incident and one-time boiler batch | RUNTIME_VERIFIED | The unpaid campaign passed the disappearance, flag and resource checks. |
| Seven days, unpaid ending and restart | RUNTIME_VERIFIED | Assisted pass with no sales, $100 at the deadline and Day 1 after Play Again. |
| Paid ending through earned cash | RUNTIME_VERIFIED | 35 sales yielded $3,526. $495 in purchases left $3,131 before settlement and $131 after paying. Play Again reset the campaign. |
| Windows release and executable smoke | RUNTIME_VERIFIED | Final Windows x64 build succeeded with zero errors and one PSX shader warning. The final build passed the 1280×720 Day 1 smoke through market, kitchen and order expiration. The 1600×900 menu was checked. |
| Save and Continue | MISSING | Sessions restart from the prologue. |
| Human acceptance | NOT RUN | Both natural seven-day routes, full UI resolution sweep, listening check and standalone profiling remain separate checks. |

See [the QA matrix](DEMO_QA_MATRIX.md) and [Unity test report](MCP_TEST_REPORT.md) for evidence and test limits.
