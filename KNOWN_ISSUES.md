# Open issues and verification limits

|Area|Reproduction or evidence|Impact and next check|
|---|---|---|
|Interaction targeting|Set a plate beside the fryer. Stand between them after loading a patty. The plate can become the selected interaction before collection. See controls6-Study in Logs.|Watch the prompt and step closer to the fryer. Repeat by hand and evaluate reach and selection before changing priorities.|
|Unattended runs|An overnight interruption caused two test timeouts. Two later control trials also exceeded their wall-clock deadlines. The input driver now measures active frames.|Keep the machine awake for timed tests. Preserve the failure record even after successful reruns.|
|Editor diagnostics|The batch run with graphics disabled logged render-target allocation failures. One startup stack originates in UnityEditor.Search.SearchDatabase during index initialization.|Do not draw visual conclusions from a headless test. Check a graphical player separately and investigate any recurrence there.|
|Standalone timing|The local D3D12 driver reported a swap-chain frame statistics fallback. Early runs included cache regeneration. The latest Windows log also shows DNS failures reaching Unity cloud services. No blocking gameplay exception was recorded.|Retest on the reference GPU. A local average FPS cannot establish worst-case behavior or a memory plateau.|
|Prototype references|Morning 1 has a broken player visual reference. Night 1 and Night 2 have a broken choice button reference each.|These scenes are excluded. Repair and validate before considering any of them for inclusion.|
|Scope and assets|See [art inventory](ASSET_INVENTORY.md), [design exceptions](CUT_LIST.md) and [audio map](AUDIO_CUE_SHEET.md).|Dedicated characters, seating, staging, dressing, some Foley and exact typography remain open. Confirm inherited asset rights before distribution.|
|Campaign|Progress resumes at the start of a night. Leaving before the next night loses the current shift.|Check recovery after a forced exit in both presets and verify the backup label before continuing.|
|Delivery|Second computer, reference GPU, external sessions, capture and approvals are outstanding.|No approval for public release. Browser packaging awaits Windows acceptance.|

Keep the distinction between a playtest observation, a batch diagnostic and a confirmed gameplay defect in every retest. Use the form in [PLAYTEST_REPORT](PLAYTEST_REPORT.md).
