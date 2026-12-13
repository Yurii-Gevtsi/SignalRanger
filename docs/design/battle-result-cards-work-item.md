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
