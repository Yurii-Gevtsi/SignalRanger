# Raid missions · 22 December 2026
Kind rex.standards-spec-review.v1

Fixed point 7e186c533443a0f2d090458487b8e35469b77206 on Development, the recorded baseline for the raid objective work. HEAD is unchanged. The commit-only diff is empty. Nonempty local diff via git diff HEAD -- Assets/_Game/Runtime/Progression/Modes/RaidSetupService.cs Assets/_Game/Tests/PlayMode/RaidLobbyTests.cs and the battle files below. Included untracked mission sources. Excluded unrelated live edits.

## Standards
Source AGENTS.md. Reviewed RaidPlan, RaidSites, RaidObjective, BattleSimulation turn, projectile, gravity and teleport changes, BattleSceneController setup, skins and weapon inventory, RaidBriefing, RaidObjectiveView, menu, tests and raidLobby keys. No hard violations found. The model owns progress, views project it, keys match in 13 languages. No new texture imports. No actionable findings for mysterious name, duplicated code, feature envy, data clumps, primitive obsession, repeated switches, shotgun surgery, divergent change, speculative generality, message chains, middle man or refused bequest within the objective patch. Integrity gate passed. Existing Italian portal rarity match remains outside this review.

## Spec
Source docs/design/raid-and-pvp-battle-modes.md sections 1–5, user approvals and docs/design/raid-pve-lobby-ui.md. Seeded draw, brief, fixed drops, vertical shaft, relay action, two-stage downloads, returning to the pad, flying patrols, clear result and free teleport covered by focused checks. Resolved observed forest fallback and missing escort on the wreck. Opponent turn inventory now matches the assigned plan. No remaining blocking spec findings in exercised cases. Safe placement does not establish reachability on every map. Balance and manual runs remain open. No device performance claims.

Evidence .rex-harness/testing/raid-five-dec22.json and Captures/raid-missions. EditMode 32/32, PlayMode 15/15. Standards 0 outstanding findings. Spec 0 outstanding findings on tested paths. Verdict PASS for the bounded working tree review.
