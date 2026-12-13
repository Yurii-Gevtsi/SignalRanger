using System;
using Game.Audio;
using Game.Core;

namespace Game.App
{
    /// <summary>
    /// Routes battle feedback keys to SFX ids on the audio service. Keeps the mapping
    /// in one place so gameplay only emits abstract keys and the audio layer decides
    /// which clip (if any) plays.
    /// </summary>
    public sealed class AppBattleFeedbackSink : IBattleFeedbackSink
    {
        private readonly IAudioService _audio;
        private readonly Func<bool> _vibrationEnabled;
        private readonly Action _vibrate;

        public AppBattleFeedbackSink(IAudioService audio, Func<bool> vibrationEnabled = null, Action vibrate = null)
        {
            _audio = audio;
            _vibrationEnabled = vibrationEnabled;
            _vibrate = vibrate;
        }

        public void Report(string feedbackKey)
        {
            if (string.IsNullOrEmpty(feedbackKey))
            {
                return;
            }

            if (feedbackKey == BattleFeedbackBridge.PlayerShot)
            {
                _audio?.PlaySfx($"sfx.battle.{BattleFeedbackBridge.Shot}");
                if (_vibrationEnabled?.Invoke() == true)
                    _vibrate?.Invoke();
                return;
            }

            _audio?.PlaySfx($"sfx.battle.{feedbackKey}");
        }
    }
}
