using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Core
{
    public enum FighterExpression { None, Blink, Anger, Smirk, Look }
    public enum CombatExpressionMode { Ambient, RaidPreview, DamageOnly }

    public static class FighterExpressionClip
    {
        public const float IdlePauseSeconds = 5f;
        // Each index is a painted cell. Repeated keys hold the expression before the recovery.
        private static readonly int[] Blink = { 1, 2, 3, 3, 2, 1 };
        private static readonly int[] Anger = { 4, 5, 6, 7, 7, 7, 6, 5, 4 };
        private static readonly int[] Look = { 17, 18, 19, 19, 19, 18, 17, 16, 21, 22, 23, 23, 23, 22, 21 };
        public const float Gather = .49f, Hold = 1f, Release = .49f;

        public static float Duration(FighterExpression expression) => expression switch
        {
            FighterExpression.Blink => Blink.Length * .072f,
            FighterExpression.Anger => Anger.Length * .082f,
            FighterExpression.Smirk => Gather + Hold + Release,
            FighterExpression.Look => Look.Length * .083f,
            _ => 0f
        };

        public static int Frame(FighterExpression expression, float time)
        {
            if (time < 0f || time >= Duration(expression)) return -1;
            return expression switch
            {
                FighterExpression.Blink => Blink[Mathf.FloorToInt(time / .072f)],
                FighterExpression.Anger => Anger[Mathf.FloorToInt(time / .082f)],
                FighterExpression.Look => Look[Mathf.FloorToInt(time / .083f)],
                _ => 8 + Mathf.Clamp(time < Gather ? Mathf.FloorToInt(7f * time / Gather)
                    : time < Gather + Hold ? 7 : 6 - Mathf.FloorToInt(7f * (time - Gather - Hold) / Release), 0, 7)
            };
        }
    }

    internal sealed class CombatFaceMotion
    {
        private static readonly FighterExpression[] AmbientSequence =
            { FighterExpression.Blink, FighterExpression.Look, FighterExpression.Smirk };
        private static readonly FighterExpression[] RaidSequence =
            { FighterExpression.Blink, FighterExpression.Anger, FighterExpression.Smirk, FighterExpression.Look };

        internal float SmirkTime { get; private set; } = -1f;
        internal float BreathingPhase => breathPhase;
        internal float BreathingWeight => weight;
        private readonly CombatExpressionMode mode;
        private readonly SpriteRenderer body, face;
        private readonly Transform helmet;
        private readonly Vector3 bodyRest, helmetRest;
        private readonly Sprite[] drawings;
        private readonly bool raccoonGaze;
        private readonly SpriteRenderer vapor;
        private readonly Sprite[] vaporDrawings;
        private readonly float breathSpeed;
        private float breathPhase, weight, idleTime, hitTime = -1f;
        private int gesture;

        public CombatFaceMotion(SpriteRenderer body, Transform helmet, string species, CombatExpressionMode mode)
        {
            this.body = body;
            this.helmet = helmet;
            this.mode = mode;
            raccoonGaze = species == "raccoon";
            bodyRest = body.transform.localPosition;
            if (helmet) helmetRest = helmet.localPosition;
            breathSpeed = species switch
            {
                "alien" or "dragon" => 1.90f, "golem" => 1.28f, "robot" => 1.55f, _ => 1.76f
            };
            drawings = SpritePoseAtlas.Load(RoundFighterRig.Art + species + "/combat_faces", species + "_face", 24, 4);
            var group = body.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = body.sortingLayerID;
            group.sortingOrder = body.sortingOrder;
            face = new GameObject("Painted face").AddComponent<SpriteRenderer>();
            face.transform.SetParent(body.transform, false);
            face.sortingLayerID = body.sortingLayerID;
            face.sortingOrder = body.sortingOrder + 1;
            if (species == "dragon")
            {
                var bounds = body.sprite.bounds;
                vaporDrawings = SpritePoseAtlas.Load(RoundFighterRig.Art + "dragon/nasal_vapor", "exhale", 8, 4);
                vapor = new GameObject("Nostril vapor").AddComponent<SpriteRenderer>();
                vapor.transform.SetParent(body.transform, false);
                vapor.sortingLayerID = body.sortingLayerID;
                vapor.sortingOrder = face.sortingOrder + 1;
                var vaporCell = vaporDrawings[0].bounds.size;
                vapor.transform.localScale = new Vector3(.855f * bounds.size.x / vaporCell.x,
                    .56f * bounds.size.y / vaporCell.y, 1);
            }
            Reset();
        }

        public void Hurt()
        {
            SmirkTime = -1f;
            hitTime = 0;
            if (vapor) vapor.enabled = false;
            idleTime = 0;
            Play(FighterExpression.Anger, 0f);
        }

        public void Reset()
        {
            SmirkTime = -1f;
            hitTime = -1;
            idleTime = -FighterExpressionClip.IdlePauseSeconds;
            gesture = 0;
            weight = breathPhase = 0;
            Breathe(0);
            face.enabled = false;
            if (vapor) vapor.enabled = false;
        }

        public void Sample(float dt, bool standing)
        {
            SmirkTime = -1f;
            weight = Mathf.MoveTowards(weight, standing ? 1 : 0, dt * 6f);
            breathPhase = Mathf.Repeat(breathPhase + dt * breathSpeed, 2f * Mathf.PI);
            Breathe(weight * (.5f - .5f * Mathf.Cos(breathPhase)));

            if (hitTime >= 0)
            {
                if (vapor) SampleExhale(hitTime);
                if (Play(FighterExpression.Anger, hitTime)) { hitTime += dt; return; }
                hitTime = -1;
                idleTime = -FighterExpressionClip.IdlePauseSeconds;
            }
            if (!standing || mode == CombatExpressionMode.DamageOnly)
            {
                idleTime = -FighterExpressionClip.IdlePauseSeconds;
                face.enabled = false;
                if (vapor) vapor.enabled = false;
                return;
            }
            idleTime += dt;
            if (idleTime < 0) { face.enabled = false; return; }
            bool previewEmotions = mode == CombatExpressionMode.RaidPreview;
            var sequence = previewEmotions ? RaidSequence : AmbientSequence;
            var expression = sequence[gesture];
            if (previewEmotions && vapor) SampleExhale(expression == FighterExpression.Anger ? idleTime : 0f);
            if (Play(expression, idleTime))
            {
                if (expression == FighterExpression.Smirk) SmirkTime = idleTime;
                return;
            }
            idleTime = -FighterExpressionClip.IdlePauseSeconds;
            gesture = (gesture + 1) % sequence.Length;
            face.enabled = false;
        }

        private bool Play(FighterExpression expression, float elapsed)
        {
            var bounds = body.sprite.bounds;
            if (raccoonGaze && expression == FighterExpression.Look)
            {
                if (elapsed >= RaccoonGazeClip.Duration) return false;
                var offset = RaccoonGazeClip.Offset(bounds.size);
                if (body.flipX) offset.x = -offset.x;
                Show(RaccoonGazeClip.Frame(elapsed), bounds.center + (Vector3)offset,
                    RaccoonGazeClip.Size(bounds.size), RaccoonGazeClip.Opacity(elapsed));
                return true;
            }
            int key = FighterExpressionClip.Frame(expression, elapsed);
            if (key < 0) return false;
            Show(drawings[key], bounds.center, bounds.size, 1f);
            return true;
        }

        private void Show(Sprite sprite, Vector3 center, Vector2 size, float opacity)
        {
            var cell = sprite.bounds.size;
            face.transform.localPosition = center;
            face.transform.localScale = new Vector3(size.x / cell.x, size.y / cell.y, 1f);
            face.sprite = sprite;
            face.flipX = body.flipX;
            var color = body.color;
            color.a *= opacity;
            face.color = color;
            face.enabled = body.enabled;
        }

        private void SampleExhale(float elapsed)
        {
            // The first three anger keys lead into the peak snarl. The vapor detaches and fades during recovery.
            int key = Mathf.FloorToInt((elapsed - 3 * .082f) / .060f);
            vapor.enabled = body.enabled && key >= 0 && key < vaporDrawings.Length;
            if (!vapor.enabled) return;
            var bounds = body.sprite.bounds;
            float side = body.flipX ? -1f : 1f;
            vapor.transform.localPosition = bounds.center + new Vector3(.4925f * side * bounds.size.x,
                .222f * bounds.size.y, 0);
            vapor.flipX = body.flipX;
            vapor.sprite = vaporDrawings[key];
            vapor.color = new Color(1, 1, 1, body.color.a);
        }

        private void Breathe(float amount)
        {
            float height = body.sprite.bounds.size.y * body.transform.localScale.y;
            var lift = Vector3.up * (.014f * height * amount);
            body.transform.localPosition = bodyRest + lift;
            if (helmet) helmet.localPosition = helmetRest + lift;
        }
    }
}
