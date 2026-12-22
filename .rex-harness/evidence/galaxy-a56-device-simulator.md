# Galaxy A56 Device Simulator profile

Date: 2026-11-17
Disposition: guarded; one editor-only configuration addition.
Outcome: Samsung Galaxy A56 5G appears in the Unity Device Simulator list.
Non-goals: gameplay, player text, packages, hardware performance emulation, invented camera cutout geometry.
Baseline: Development tracks origin/Development; worktree contains unrelated edits, so no pull or cleanup.

## Reuse and decision

1. A named profile is needed because the user cannot select A56 in the installed list.
2. No project .device file exists; installed Samsung profiles do not include A56.
3. Unity's built-in .device JSON importer owns this behavior.
4. Existing com.unity.device-simulator.devices 1.0.1 stays unchanged.
5. A JSON profile under Assets/_Game/Editor/Devices is sufficient; no C# helper is needed.
6. Add one minimal profile plus metadata and a short source/limitations README. No dependency or new abstraction.

Samsung's official specifications report 1080 x 2340 pixels and a 6.7-inch full rectangle. Compute approximate physical DPI as sqrt(1080^2 + 2340^2) / 6.7 = 384.67, rounded to 385. Use Android without claiming the user's installed OS version or regional device identifier. Exact safe area/cutout measurements are unavailable, so omit those optional fields and explicitly document Unity's full-screen safe-area default.

Source: https://www.samsung.com/uk/smartphones/galaxy-a/galaxy-a56-5g-awesome-lightgrey-256gb-sm-a566bzaceub/?modelCode=SM-A566BZACEUB
Schema: https://docs.unity3d.com/6000.5/Documentation/Manual/device-simulator-adding-a-device.html

## Acceptance oracle

- Strict UTF-8 JSON with required schema keys, 1080 x 2340 dimensions, 385 DPI and Android.
- Live Unity importer recognizes the file as a DeviceInfoAsset without parse errors.
- The simulator device list includes Samsung Galaxy A56 5G.
- Only this profile, its metadata and supporting notes are changed by this task.

State: implemented, imported and selected in the open Simulator; acceptance verified.

## Verification

- Before import, live Unity DeviceLoader enumerated 93 profiles and zero A56 matches.
- Added the minimal .device JSON and README under Assets/_Game/Editor/Devices. Unity generated the folder/file metadata.
- Python strict UTF-8/JSON parsing, official dimensions, required schema keys and computed physical DPI checks passed.
- Live AssetDatabase.LoadMainAssetAtPath returned UnityEditor.DeviceSimulation.DeviceInfoAsset with no parse errors.
- Live DeviceLoader enumerated 94 devices and included this asset exactly once.
- Updated the already-open Simulator device list and selected A56 via its deviceIndex property. Readback returned Samsung Galaxy A56 5G and landscape target size (2340, 1080).
- Filtered Unity console query returned zero device-related errors.
- No scripts, packages, gameplay, localization dictionaries or existing user changes were modified. No cleanup/refactor is needed for a declarative profile.
- The receipt's file-presence check is supplementary; actual importer, device-list and selection observations above are the acceptance evidence. No new automated test file was added for this low-impact configuration change.

VERDICT:
FILES_REVIEWED:
  - Assets/_Game/Editor/Devices/Samsung Galaxy A56 5G.device: lines 1-14 (added).
  - Assets/_Game/Editor/Devices/README.md: lines 1-9 (added).
  - Unity-generated folder and file .meta files (added).
CHECKS:
  - Python UTF-8/JSON/specification validation: PASS.
  - Live Unity asset import and parseErrors inspection: PASS.
  - Live Simulator device list and selected-device readback: PASS.
  - git diff --check -- Assets/_Game/Editor/Devices Assets/_Game/Editor/Devices.meta: PASS.
CODE:
  > "friendlyName": "Samsung Galaxy A56 5G"
VALIDATION:
  APPROVED - resolution profile is available and selected. Physical camera cutout, safe-area insets, Android-reported density and hardware performance remain unverified; these limits are documented.

## Standards review

Reviewed the added profile, README and generated metadata against the current AGENTS.md rules. Ownership is editor-only; no runtime dependency or player-facing text was added. UTF-8 content is valid and profile values are supported by the official specification or clearly marked as estimates. All 12 smell checks (naming, duplicate code, feature envy, data clumps, primitive obsession, repeated switches, shotgun surgery, divergent change, speculative generality, message chains, middle man, refused bequest) have no findings for this declarative data addition. No unrelated files are part of this review.

## Spec review

Specification: the user's request to add Samsung Galaxy A56 after its absence in the device menu, with the resolution-only limitation explained before implementation. The supplied screenshot and live pre-import list agreed on absence. The post-import list and selected-device readback establish that the requested profile is available and active at 2340 x 1080 in landscape. The source and unmeasured physical-device characteristics are documented. Findings: none. No committed-branch diff was requested; review covers the actual uncommitted additions against the inspected baseline.

Review verdict: APPROVED; Standards findings 0; Spec findings 0.
