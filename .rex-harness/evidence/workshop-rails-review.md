# Workshop edge alignment acceptance

Working-tree baseline: Development at ca6417af3d80ab98f09088ffdf028e5d2e874cbc plus the existing uncommitted workshop. The scoped implementation is in ArchitectScreenController.cs (SHA-256 276a044feee8a3d5f12c56fdfef7a87286f3cd0048b8fc5979314f3f268a4b58) and ArchitectScreenController.Droids.cs (cace33229b4e86632d1d2839dd751a99a00436e207b826e90a3d73bc34a35d13). Task record: docs/design/droid-workshop.md.

## Standards

No findings. Both tabs use the same edge-anchor helper. Weapon arrows retain their paging actions and derive their offsets from the same button artwork edges. The droid columns resize with the space available between the preview and side frames. This is a presentation change with no new text keys, game data or upgrade logic. UTF-8, whitespace and the relevant Unity console check passed.

## Spec

No findings. Against the supplied screenshot and follow-up, the probe compares six outer edges to Back/Settings with a 1.5-pixel tolerance. It also checks full thumbnail containment, increased preview size and center, selected part bounds and text, chip icon containment, and weapon navigation in both directions. The live probe passed at 2340x1080 and 1920x1080. Unity screenshots are Logs/workshop-droids-aligned.png and Logs/workshop-weapons-aligned.png. The Android build was not run.

Baseline observations are preserved in workshop-rails-testability.json. Verdict: accepted within the workshop layout scope.
