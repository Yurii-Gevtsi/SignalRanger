Gravity B working tree, HEAD 7e186c533443a0f2d090458487b8e35469b77206. Development ahead 17 with unrelated uncommitted content. No reset or pull. Only local edits.
Public observed delta: GameSessionContext.ConfigureRaid now preserves gravitySeed for standard Raid and clears it for manual admin mode. This is the exact compiled entry exercised by gravity-route.ps1. GameSessionService requests it by chapter and environment selection. One BattleGravity per BattleState supplies the phase to world simulation, aiming, AI and the shared HUD. Base launch velocities and project-wide Unity physics are preserved. Shared turn and weather code reviewed separately from pre-existing changes.
Scope paths:
docs/design/raid-gravity.md
Assets/_Game/Runtime/Core/GameSessionContext.cs
Assets/_Game/Runtime/App/GameSessionService.cs
Assets/_Game/Runtime/Gameplay/Battle/Domain/BattleState.cs
Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.Arena.cs
Assets/_Game/Runtime/Gameplay/Battle/Domain/BattleGravity.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Gravity.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.cs
Assets/_Game/Runtime/Gameplay/Battle/Motion/UnitMotor.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Species.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Frost.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.FireRain.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Meteors.cs
Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.Aim.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Projectiles.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.TacticalQueries.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Weapons.cs
Assets/_Game/Runtime/Gameplay/Battle/AI/Ballistics/TrajectoryProbe.cs
Assets/_Game/Runtime/Gameplay/Battle/AI/BallisticShotPlanner.cs
Assets/_Game/Runtime/Gameplay/Battle/AI/Movement/JumpCandidateGenerator.cs
Assets/_Game/Runtime/Gameplay/Battle/AI/Movement/WalkReachabilityScanner.cs
Assets/_Game/Runtime/Gameplay/Battle/AI/Movement/BotPositionPlanner.cs
Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.Opponent.cs
Assets/_Game/Runtime/Gameplay/Battle/Simulation/BattleSimulation.Turns.cs
Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.cs
Assets/_Game/Runtime/Core/Battle/IBattleHud.cs
Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.Hud.cs
Assets/_Game/Runtime/UI/Battle/BattleHudView.Frost.cs
Assets/_Game/Runtime/UI/Battle/GravitySymbol.cs
Assets/_Game/Tests/EditMode/Gameplay/BattleSimulationTests.Gravity.cs
Assets/_Game/Tests/PlayMode/FrostBattleTests.cs
