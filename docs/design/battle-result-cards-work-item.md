# Battle result cards — 2026-12-13

## Goal

Use the approved victory and defeat backgrounds on the result overlay reached after a battle. Display the localized outcome, existing mission and reward information, and the existing available actions in the reserved spaces. Remove superseded result artwork after reference checks.

## Scope

The owner is BattleHudView and its result art resources. Preserve existing progression, rewards, result outcomes, draw behavior, tutorial highlight and action callbacks. Existing unrelated changes in the working tree belong to the user.

## Acceptance and evidence

- Finish a player victory through the normal campaign path and capture the result card with its title, mission, reward and menu action.
- Finish a player defeat through the normal campaign path and capture the corresponding card and text.
- Verify long localized result strings fit and that any existing action remains usable. Check draw behavior and results for other modes through the same public render state.
- Validate alpha around both PNGs against dark, light and colored backgrounds.
- Use targeted Unity tests for result logic where available and report actual execution.
- Do not broaden into gameplay, translations, or unrelated interface redesign.

## Test seam

The player-facing scene is the primary visual oracle. BattleHudView.Render with BattleHudState is the common public UI entry for victory, defeat, draw and other modes. Existing BattleResultScreenFactory tests cover the outcome model. When live scene interaction is unavailable, report visual acceptance as incomplete rather than substituting a mockup.

## Implemented and verified

- The battle overlay now loads the cleaned victory or defeat artwork at its original aspect ratio. Runtime labels, mission status and the reward summary use the existing localized battle state.
- The centered menu action uses the shared satin button artwork. A local story defeat also offers the existing restart action.
- The superseded win_content and lose_content textures were removed. The replacement metadata keeps their asset GUIDs.
- Unity Play Mode ran the first story mission through the menu and star map with an isolated save. It rendered both results, verified the blue button artwork, retried after defeat and returned to the menu after victory. Test result: 1 passed. RED HUD result receipt: 164d64e8-80d3-496e-a913-c39d165cdf95. Final Play Mode receipt: 43c0408d-c800-477f-abc4-5ecb6615ded7.
- [Victory](../../Captures/battle-result-cards-2026-12-13/victory.png) and [defeat](../../Captures/battle-result-cards-2026-12-13/defeat.png) were captured from that run. Battle outcomes were triggered by the test through the battle simulation. Arena and a physical device were outside this live capture.

The updated Play Mode test checks both texture names and localized titles through the real result overlay. It keeps the earlier settings and arsenal coverage. The HUD probe used the same command before and after the change, observing dialog_glass twice before and victory_card/defeat_card after. No production refactor or new test seam was needed after verification.

## Review

The result UI is the sole consumer of the renamed textures. The existing battle state still owns the result title, mission and reward. The menu keeps its existing callback and replay calls the existing restart callback only after a local story defeat. Draw still uses non-victory artwork. The updated test checks the exact artwork and button sprite, localized title and observable navigation. The victory and defeat frame captures confirm the layout and alpha cleanup. Arena and physical device capture remain unverified. No in-scope blockers were found in this review.
