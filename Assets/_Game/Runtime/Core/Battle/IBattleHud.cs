using System;
using UnityEngine;

namespace Game.Core.Battle
{
    /// <summary>
    /// Battle HUD contract. The scene renders a <see cref="BattleHudState"/> each frame
    /// and reacts to input events, without knowing the concrete UI toolkit.
    /// </summary>
    public interface IBattleHud
    {
        event Action FireRequested;
        event Action<int> WeaponSelected;
        event Action<bool> ArsenalVisibilityChanged;
        event Action SettingsRequested;
        event Action MoveLeftStarted;
        event Action MoveLeftStopped;
        event Action MoveRightStarted;
        event Action MoveRightStopped;
        event Action JumpReleased;
        event Action JumpLeftRequested;
        event Action JumpRightRequested;
        event Action RopeUpStarted;
        event Action RopeUpStopped;
        event Action RopeDownStarted;
        event Action RopeDownStopped;
        event Action RestartRequested;
        event Action ContinueRequested;
        event Action MenuRequested;
        event Action TutorialSkipRequested;

        void Render(in BattleHudState state);
        void RenderFrost(int? remaining, bool warning, Action stepRange);
        void RenderRain(int? remaining, bool warning, Action stepRange);
        void RenderToxicRain(int? remaining, bool warning, Action stepRange);
        void RenderMeteors(int? remaining, bool warning, float tilt, Action stepRange);
        void RenderGravity(int? level, Action stepRange);
        void RenderRangeFighter(string species, int index, bool active, Action select);
        void SetAimTouchPosition(Vector2? screenPosition);
    }
}
