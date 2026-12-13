using Game.Gameplay.Battle.Simulation;
using UnityEngine;

namespace Game.Gameplay.Battle.Assembly
{
    // A downstroke follows each extra hop consumed by the simulation.
    internal sealed class HoppingGrenadeVisual : MonoBehaviour
    {
        private SpriteRenderer _renderer;
        private Sprite _folded;
        private Sprite _raised;
        private Sprite _downstroke;
        private int _remaining = -1;
        private float _strokeAt = float.NegativeInfinity;

        public void Initialize(SpriteRenderer renderer, Sprite raised, Sprite downstroke)
        {
            _renderer = renderer;
            _folded = renderer.sprite;
            _raised = raised;
            _downstroke = downstroke;
        }

        public void Sync(SimProjectile projectile)
        {
            if (_remaining >= 0 && projectile.HopsRemaining < _remaining)
                _strokeAt = Time.time;
            _remaining = projectile.HopsRemaining;
            var elapsed = Time.time - _strokeAt;
            _renderer.sprite = elapsed < .055f ? _raised : elapsed < .15f ? _downstroke
                : elapsed < .22f ? _raised : _folded;
        }
    }
}
