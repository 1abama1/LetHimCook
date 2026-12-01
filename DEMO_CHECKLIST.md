# Demo checklist

PASS indicates completed verification for the stated check. NOT RUN indicates runtime validation is pending. BLOCKED indicates a current dependency prevents the check.

| Check | Status | Evidence or steps |
| --- | --- | --- |
| Base commit and feature branch | PASS | Clean `shah` at `12fa7df` before branching. |
| Fetch and Git LFS | PASS | Fetch and pull completed. `git lfs fsck` passed. |
| C# compilation against cached Unity references | PASS | Roslyn compiled runtime scripts and the verification source. |
| Tracked GUIDs in enabled scene text | PASS | MainMenu and Morning reference known asset GUIDs. |
| Campaign profile fields and schedules | PASS | Both assets contain seven entries and resolvable GUIDs in the checkout. |
| Editor import and full scene validation | BLOCKED | Unity exits 198 because the Editor license is missing. |
| EditMode test execution | NOT RUN | Exact quantities, preparation, quality, transfers, currency, confiscation and modal ownership. |
| PlayMode test execution | NOT RUN | Scene start and restart, service/payout, scavenging/arrest, inspector and both settlement paths. |
| Unity Editor startup smoke test | PASS | New Game, prologue Continue, Day 1 alley, morning market and kitchen preparation. Menu video played after re-encoding. |
| A · Complete restaurant shift | NOT RUN | Start from MainMenu, serve three orders and close the day. |
| B · Police escape and arrest | NOT RUN | Complete a search, evade pursuit, then repeat a separate night and allow arrest. |
| C · Fresh versus risky food | NOT RUN | Compare feedback, cash and reputation. Observe the sickness path. |
| D · Corbo | NOT RUN | Observe suspicion, wait out a visit, bribe with sufficient cash, and test insufficient cash and a fine. |
| E · Narrative and paranoia | NOT RUN | Reach Day 4, confirm the forager is absent, acknowledge the grinder scene, and try the optional boiler interaction. Continue through the family visits. |
| F · Natural paid ending | NOT RUN | Earn and pay $3,000 through seven days with QA controls closed. |
| G · Natural unpaid ending | NOT RUN | Complete seven days below the target. |
| H · Restart and return to menu | NOT RUN | Check state reset after both endings and after pause. |
| Accessibility, keyboard focus, 1920×1080 and 1280×720 | NOT RUN | Verify menu, shop, inventory, pause, subtitles and both endings. |
| Windows x64 executable | BLOCKED | Build method is present. Unity license validation prevents the build. |
| Windows launch, second computer and 60 FPS profiling | NOT RUN | Run a fresh build before measuring. |
| AudioMixer routing and PSX intensity setting | NOT RUN | Existing audio sources and PSX settings are in use. Dedicated mixer routing and a PSX slider are pending. |
| Save and Continue | BLOCKED | Deferred until the game loop passes runtime verification. |

See [README.md](README.md) for commands. The F10 QA panel is useful for edge cases. Natural acceptance runs use normal gameplay.
