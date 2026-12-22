# Refactor check and test delta

One shared SurfaceRain object owns columns, placement and roof sampling for fire and toxin. It retains the fire timing and erosion path. The independent RainTurns field on an existing active effect avoids a second damage dispatch or an extension of movement and armor bonuses. The HUD uses existing weather layout. Further generalization would add unrelated scope.

The standard/admin route script and inputs stayed unchanged from the baseline. Logs/ToxicEdit.xml reports 70 passing cases including 8 new ToxicRain methods. The fire, frost, gravity, meteor, timer, transfer, repair and toxic weapon assertions stayed intact. AdminRaidToxicRain reuses the existing menu-to-battle fixture and movement controls. The original fire assertions still run in its own test. The toxin branch adds its own health, status, icon, tint and cleanup assertions. No skips or loosened expectations.
