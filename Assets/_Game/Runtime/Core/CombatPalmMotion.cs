using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public static class FighterPalmGesture
    {
        public static Vector2 MeetingPoint(string species) => species switch
        {
            "robot" => new(.66f, .32f), "alien" => new(.70f, .26f),
            "dragon" => new(.70f, .17f), "golem" => new(.72f, .235f), _ => new(.72f, .23f)
        };

        public static (float Gather, float Opacity, float Slide) Sample(float time)
        {
            const float gatherTime = FighterExpressionClip.Gather, hold = FighterExpressionClip.Hold;
            const float release = FighterExpressionClip.Release;
            float holdTime = Mathf.Clamp01((time - gatherTime) / hold);
            float gather = Mathf.SmoothStep(0, 1, Mathf.Min(time / gatherTime, (gatherTime + hold + release - time) / release));
            float opacity = Mathf.SmoothStep(0, 1, gather / .42f);
            return (gather, opacity, Mathf.Sin(4f * Mathf.PI * holdTime) * Mathf.Sin(Mathf.PI * holdTime));
        }
    }

    internal sealed class CombatPalmMotion
    {
        private readonly SpriteRenderer body, nearRest, farRest, near, far;
        private readonly Sprite nearArt, farArt;
        private readonly Transform rig;
        private readonly Vector2 meetingPoint;
        private readonly List<(SpriteRenderer part, float alpha)> restingParts = new(5);

        public CombatPalmMotion(SpriteRenderer body, SpriteRenderer nearRest, SpriteRenderer farRest, string species)
        {
            this.body = body;
            this.nearRest = nearRest;
            this.farRest = farRest;
            rig = body.transform.parent;
            nearArt = Resources.Load<Sprite>(RoundFighterRig.Art + species + "/idle_near");
            farArt = Resources.Load<Sprite>(RoundFighterRig.Art + species + "/idle_far");
            // The tips meet just below each mouth, in the body's three-quarter view.
            meetingPoint = FighterPalmGesture.MeetingPoint(species);
            far = MakePalm("Smirk far palm");
            near = MakePalm("Smirk near palm");
        }

        private SpriteRenderer MakePalm(string name)
        {
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(rig, false);
            part.sortingLayerID = body.sortingLayerID;
            part.enabled = false;
            return part;
        }

        public void Sample(float time, Sprite gloves, bool inwardThumb, SpriteRenderer blade, SpriteRenderer shield, SpriteRenderer artifact)
        {
            if (time < 0 || !nearRest || !farRest) { Reset(); return; }
            if (restingParts.Count == 0)
            {
                Remember(nearRest);
                Remember(farRest);
                Remember(blade);
                Remember(shield);
                Remember(artifact);
            }
            var (gather, unfold, slide) = FighterPalmGesture.Sample(time);
            foreach (var (part, alpha) in restingParts) SetAlpha(part, alpha * (1f - unfold));

            var sprite = body.sprite;
            var local = (Vector2.Scale(sprite.rect.size, meetingPoint) - sprite.pivot) / sprite.pixelsPerUnit;
            if (body.flipX) local.x = -local.x;
            var apex = rig.InverseTransformPoint(body.transform.TransformPoint(local));
            int order = Mathf.Max(body.sortingOrder, Mathf.Max(nearRest.sortingOrder, farRest.sortingOrder)) + 3;
            Pose(far, farRest, true, gloves, inwardThumb, apex, gather, unfold, slide, order);
            Pose(near, nearRest, false, gloves, inwardThumb, apex, gather, unfold, slide, order + 1);
        }

        private void Pose(SpriteRenderer hand, SpriteRenderer resting, bool farSide, Sprite gloves, bool inwardThumb,
            Vector3 apex, float gather, float opacity, float slide, int order)
        {
            float side = farSide ? -1 : 1;
            hand.sprite = gloves ? gloves : farSide ? farArt : nearArt;
            hand.flipX = !gloves || farSide == inwardThumb;
            var tr = hand.transform;
            var size = Vector2.Scale(resting.sprite.bounds.size, resting.transform.localScale);
            float span = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y));
            var rect = hand.sprite.rect.size / hand.sprite.pixelsPerUnit;
            var posedSize = new Vector2(.60f * span, .98f * span);
            var drawnSize = Vector2.Lerp(size, posedSize, gather);
            tr.localScale = new Vector3(drawnSize.x / rect.x, drawnSize.y / rect.y, 1);
            // Inward thumbs put the finger pad farther from the wrist axis.
            float angle = gloves ? (inwardThumb ? 150f : 154f) : 139f;
            var restRotation = Quaternion.Inverse(rig.rotation) * resting.transform.rotation;
            tr.localRotation = Quaternion.Slerp(restRotation, Quaternion.Euler(0, 0, side * (angle + 1.8f * slide)), gather);
            // The native paws face left at rest. Stock inventory gloves face right.
            // Bring the pads of the two long fingers together, rotating the dorsal surfaces outwards.
            var padUV = gloves
                ? new Vector2(inwardThumb ? .31f : .55f, .09f)
                : new Vector2(farSide ? .69f : .31f, .10f);
            Vector2 fromPivot = Vector2.Scale(padUV, rect) - hand.sprite.pivot / hand.sprite.pixelsPerUnit;
            if (hand.flipX) fromPivot.x = -fromPivot.x;
            var padOffset = tr.localRotation * Vector2.Scale(fromPivot, tr.localScale);
            var target = apex + new Vector3(side * .014f * span, side * .057f * span * slide) - padOffset;
            var centre = hand.sprite.bounds.center;
            if (hand.flipX) centre.x = -centre.x;
            var start = rig.InverseTransformPoint(resting.bounds.center) - tr.localRotation * Vector3.Scale(centre, tr.localScale);
            tr.localPosition = Vector3.Lerp(start, target, gather) + Vector3.up * (6f * Mathf.Sin(Mathf.PI * gather));
            hand.sortingOrder = order;
            var color = resting.color;
            color.a = restingParts[farSide ? 1 : 0].alpha * opacity;
            hand.color = color;
            hand.enabled = opacity > 0;
        }

        private void Remember(SpriteRenderer part)
        {
            if (part) restingParts.Add((part, part.color.a));
        }

        private static void SetAlpha(SpriteRenderer part, float alpha)
        {
            var color = part.color;
            color.a = alpha;
            part.color = color;
        }

        public void Reset()
        {
            if (restingParts.Count == 0) return;
            foreach (var (part, alpha) in restingParts) if (part) SetAlpha(part, alpha);
            restingParts.Clear();
            if (near) near.enabled = false;
            if (far) far.enabled = false;
        }
    }
}
