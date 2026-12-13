using Game.Core;
using Game.Core.Localization;
using Game.Gameplay.Battle.Domain;

namespace Game.Gameplay.Battle.Assembly
{
    /// <summary>
    /// Mandatory first-battle lesson. The controller validates input while this
    /// state describes the current teaching step and its HUD target.
    /// </summary>
    public sealed class FirstBattleGuideState
    {
        public enum GuidePhase
        {
            None = 0,
            MoveLeft = 1,
            MoveRight = 2,
            JumpLeft = 3,
            JumpRight = 4,
            ChooseFirstWeapon = 5,
            FirstAim = 6,
            FirstFire = 7,
            WaitingForRetry = 8,
            Done = 9
        }

        private const string FirstMissionId = "mission.training.01";

        public static bool IsFirstMission(string missionId) => missionId == FirstMissionId && !GameSessionContext.IsTrainingSkirmish;

        public FirstBattleGuideState(string missionId)
        {
            CurrentPhase = IsFirstMission(missionId) ? GuidePhase.MoveLeft : GuidePhase.None;
        }

        public GuidePhase CurrentPhase { get; private set; }
        public bool IsActive => CurrentPhase != GuidePhase.None && CurrentPhase != GuidePhase.Done;
        public bool SuspendsTurnClock(TurnState turn) => IsActive
            && turn.TurnNumber == 1 && turn.ActiveTeam == BattleTeamId.Player;
        public bool AllowsAimInput => !IsActive || CurrentPhase is GuidePhase.FirstAim or GuidePhase.FirstFire;
        public bool AllowsArsenal => !IsActive || CurrentPhase == GuidePhase.ChooseFirstWeapon;
        public bool AllowsFire => !IsActive || CurrentPhase == GuidePhase.FirstFire;
        public bool BlocksWeaponSwitch => IsActive && !AllowsArsenal;
        public bool BlocksCancelAim => CurrentPhase == GuidePhase.FirstAim || CurrentPhase == GuidePhase.FirstFire;

        public string TargetId => CurrentPhase switch
        {
            GuidePhase.MoveLeft => "battle.move-left",
            GuidePhase.MoveRight => "battle.move-right",
            GuidePhase.JumpLeft => "battle.jump-left",
            GuidePhase.JumpRight => "battle.jump-right",
            GuidePhase.ChooseFirstWeapon => "battle.arsenal",
            GuidePhase.FirstAim => "battle.aim-area",
            GuidePhase.FirstFire => "battle.fire-button",
            _ => string.Empty
        };

        public string Message => CurrentPhase switch
        {
            GuidePhase.MoveLeft => Text("tutorial.firstBattle.moveLeft"),
            GuidePhase.MoveRight => Text("tutorial.firstBattle.moveRight"),
            GuidePhase.JumpLeft => Text("tutorial.firstBattle.jumpLeft"),
            GuidePhase.JumpRight => Text("tutorial.firstBattle.jumpRight"),
            GuidePhase.ChooseFirstWeapon => Text("tutorial.firstBattle.chooseFirstWeapon"),
            GuidePhase.FirstAim => Text("tutorial.firstBattle.firstAim"),
            GuidePhase.FirstFire => Text("tutorial.firstBattle.firstFire"),
            GuidePhase.WaitingForRetry => Text("tutorial.firstBattle.retry"),
            _ => string.Empty
        };

        public bool AllowsWalkDirection(int direction) => CurrentPhase switch
        {
            GuidePhase.MoveLeft => direction < 0,
            GuidePhase.MoveRight => direction > 0,
            GuidePhase.None => direction != 0,
            GuidePhase.Done => direction != 0,
            _ => false
        };

        public bool AllowsJumpDirection(int direction) => CurrentPhase switch
        {
            GuidePhase.JumpLeft => direction < 0,
            GuidePhase.JumpRight => direction > 0,
            GuidePhase.None => direction != 0,
            GuidePhase.Done => direction != 0,
            _ => false
        };

        public void ObserveWalk(int direction)
        {
            if (CurrentPhase == GuidePhase.MoveLeft && direction < 0)
            {
                CurrentPhase = GuidePhase.MoveRight;
            }
            else if (CurrentPhase == GuidePhase.MoveRight && direction > 0)
            {
                CurrentPhase = GuidePhase.JumpLeft;
            }
        }

        public void ObserveJump(int direction)
        {
            if (CurrentPhase == GuidePhase.JumpLeft && direction < 0)
            {
                CurrentPhase = GuidePhase.JumpRight;
            }
            else if (CurrentPhase == GuidePhase.JumpRight && direction > 0)
            {
                CurrentPhase = GuidePhase.ChooseFirstWeapon;
            }
        }

        public void ObserveWeaponSelected()
        {
            if (CurrentPhase == GuidePhase.ChooseFirstWeapon)
            {
                CurrentPhase = GuidePhase.FirstAim;
            }
        }

        public void ObserveAimState(bool hasAimInput)
        {
            if (!hasAimInput)
            {
                return;
            }

            if (CurrentPhase == GuidePhase.FirstAim)
            {
                CurrentPhase = GuidePhase.FirstFire;
            }
        }

        public void ObservePlayerShotFired()
        {
            if (CurrentPhase == GuidePhase.FirstFire)
            {
                CurrentPhase = GuidePhase.Done;
            }
        }

        public void ObserveTurnAdvanced(BattleTeamId activeTeam)
        {
            if (!IsActive)
            {
                return;
            }

            CurrentPhase = activeTeam == BattleTeamId.Player ? GuidePhase.MoveLeft : GuidePhase.WaitingForRetry;
        }

        public void ObserveBattleFinished()
        {
            if (CurrentPhase != GuidePhase.None)
            {
                CurrentPhase = GuidePhase.Done;
            }
        }

        public void Skip()
        {
            CurrentPhase = GuidePhase.Done;
        }

        private static string Text(string key) => GameText.Localized(key, string.Empty);
    }
}
