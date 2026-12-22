# Alien and robot A1

- Session and arena keep the selected player, add the missing test partner(s), and let the administrator select or end an individual turn via portraits. No roster unlock changes.
- BattleSimulation handles timed grip, motion and release, poison gating and robot line of sight, entry and end-of-turn effects. UnitMotor steps on the destructive grid. The existing rig and procedural drawing cover the visible cues.
- Entry contract tested with the compiled core assembly by species-route.ps1. Gameplay tests in BattleSimulationTests.Species.cs and SpeciesRaidTests.cs exercise movement, turns, combat and the HUD in the test Raid. The working tree also contains pre-existing changes outside this task.
