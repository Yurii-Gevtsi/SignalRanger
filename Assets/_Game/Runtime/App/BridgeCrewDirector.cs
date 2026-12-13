using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.App
{
    [DefaultExecutionOrder(100)] // Sample expressions after the station poses and before the canvas renders.
    internal sealed class BridgeCrewDirector : MonoBehaviour
    {
        private const float TripPause = 3f;
        internal const float IdleStretch = 3f;
        internal const float CaptainBreathRate = 1.76f;
        private static readonly FighterExpression[] Expressions =
            { FighterExpression.Blink, FighterExpression.Look, FighterExpression.Anger, FighterExpression.Smirk };

        private static readonly FighterExpression[] CaptainExpressions =
            { FighterExpression.Look, FighterExpression.Blink, FighterExpression.Smirk };
        private const float FallAsleep = .85f, WakeUp = .8f;
        private const float SnoreDuration = 1.05f, AfterSnore = .28f;
        private const float FirstSoloNapDelay = 8f, SoloNapInterval = 44f, SoloDreamDuration = 3.5f;
        private const float ExtraSleepSeconds = 5f;
        private readonly List<BridgeCrewFigure> _crew = new(5);
        private readonly List<int> _nextExpression = new(5);
        private readonly List<int> _travelers = new(2);
        private readonly Queue<(FighterExpression Emotion, float Facing, float Expires)> _cues = new();
        private BridgeCrewFigure _captain, _away;
        private Motion _ambient, _reaction;
        private int _nextActor;
        private float _nextAmbient, _nextTrip, _nextSoloNap;
        private float _sleepStart = -1f, _wakeStart = float.PositiveInfinity;
        private float _firstExhale;
        private float DreamStarts => _firstExhale + SnoreDuration + AfterSnore;
        private bool _departureReported, _companionPlayed;

        private readonly struct Motion
        {
            internal readonly BridgeCrewFigure Actor;
            internal readonly FighterExpression Emotion;
            internal readonly float Started, Facing;

            internal Motion(BridgeCrewFigure actor, FighterExpression emotion, float facing = 0f, bool holdAction = true)
            {
                Actor = actor;
                Emotion = emotion;
                Started = Time.time;
                Facing = facing;
                actor.Emoting = true;
                actor.HoldingAction = holdAction;
            }
        }

        internal void Register(BridgeCrewFigure actor, bool captain = false, bool travels = false, bool startsWithBlink = false)
        {
            if (travels) _travelers.Add(_crew.Count);
            _nextExpression.Add(captain || startsWithBlink ? 0 : _crew.Count % Expressions.Length);
            _crew.Add(actor);
            if (captain) _captain = actor;
        }

        internal bool TryBeginTrip(BridgeCrewFigure actor)
        {
            if (_away == actor) return _sleepStart < 0f || Time.time >= DreamStarts;
            if (_away != null || Time.time < _nextTrip || _sleepStart >= 0f) return false;
            if (_captain != null && _captain.Root.gameObject.activeInHierarchy && !TryStartNap()) return false;
            _away = actor;
            _departureReported = _companionPlayed = false;
            return _sleepStart < 0f;
        }

        private bool TryStartNap()
        {
            if (_captain == null || !_captain.Root.gameObject.activeInHierarchy ||
                !_captain.CanStartAmbient || _ambient.Emotion == FighterExpression.Blink) return false;
            _sleepStart = Time.time;
            // The chest reaches its crest at pi. Let the eyes close before the first sleeping exhale.
            float closedPhase = _captain.BreathPhase + CaptainBreathRate * FallAsleep;
            _firstExhale = _sleepStart + FallAsleep + Mathf.Repeat(Mathf.PI - closedPhase, 2f * Mathf.PI) / CaptainBreathRate;
            _wakeStart = float.PositiveInfinity;
            _captain.Emoting = _captain.HoldingAction = true;
            _cues.Clear();
            return true;
        }

        private void TryStartSoloNap()
        {
            if (_sleepStart >= 0f || _away != null || Time.time < _nextSoloNap) return;
            foreach (int traveler in _travelers)
                if (_crew[traveler].Root.gameObject.activeInHierarchy) return;
            if (!TryStartNap()) return;
            _wakeStart = DreamStarts + SoloDreamDuration + ExtraSleepSeconds;
            _nextSoloNap = _wakeStart + WakeUp + SoloNapInterval;
        }

        internal void OffDeck(BridgeCrewFigure actor)
        {
            if (_away != actor || _departureReported) return;
            _departureReported = true;
            _wakeStart = Time.time + .55f + ExtraSleepSeconds;
        }

        private void UpdateNap()
        {
            if (_sleepStart < 0f) return;
            float close = Mathf.SmoothStep(0f, 1f, (Time.time - _sleepStart) / FallAsleep);
            float open = Mathf.SmoothStep(0f, 1f, (Time.time - _wakeStart) / WakeUp);
            float sinceExhale = Time.time - _firstExhale;
            float exhale = sinceExhale < 0f ? 0f : Mathf.Clamp01(
                Mathf.Repeat(sinceExhale, 2f * Mathf.PI / CaptainBreathRate) / SnoreDuration);
            float sinceDream = Time.time - DreamStarts;
            float cloud = Mathf.SmoothStep(0f, 1f, sinceDream / .35f) * (1f - open);
            _captain.Doze(close * (1f - open), exhale, cloud, Mathf.Sin(sinceDream * 1.2f));
            if (open >= 1f) EndNap();
        }

        private void EndNap()
        {
            if (_sleepStart < 0f) return;
            _sleepStart = -1f;
            _captain.Emoting = _captain.HoldingAction = false;
            _captain.BeginIdlePause();
            if (_captain.Root) _captain.Doze(0f, 0f, 0f, 0f);
        }

        internal void EndTrip(BridgeCrewFigure actor)
        {
            if (actor == null || _away != actor) return;
            _away = null;
            if (_sleepStart >= 0f && !_departureReported) _wakeStart = Time.time;
            _nextTrip = Time.time + TripPause;
        }

        internal void React(FighterExpression emotion, float direction)
        {
            if (_sleepStart < 0f) _cues.Enqueue((emotion, direction, Time.time + 7f));
        }

        // Advance the authored pose clock without slowing the independent breathing clock.
        internal static float AdvanceTimeline(float time, float delta, (float From, float Until, float Stretch)[] intervals)
        {
            foreach (var (from, until, stretch) in intervals)
            {
                if (time >= until) continue;
                if (time + delta <= from) break;
                if (time < from)
                {
                    delta -= from - time;
                    time = from;
                }
                float remaining = (until - time) * stretch;
                if (delta <= remaining) return time + delta / stretch;
                time = until;
                delta -= remaining;
            }
            return time + delta;
        }

        private void OnEnable()
        {
            _nextAmbient = Time.time + FighterExpressionClip.IdlePauseSeconds;
            _nextSoloNap = Time.time + FirstSoloNapDelay;
        }

        private void OnDisable()
        {
            Clear(ref _ambient);
            Clear(ref _reaction);
            _cues.Clear();
            _away = null;
            EndNap();
        }

        private void Update()
        {
            if (Expired(_ambient)) EndAmbient();
            if (Expired(_reaction)) Clear(ref _reaction);
            if (_away != null && !_away.Root.gameObject.activeInHierarchy) EndTrip(_away);

            TryStartSoloNap();
            while (_cues.TryPeek(out var pending) && Time.time >= pending.Expires) _cues.Dequeue();
            if (_captain != null && (_captain.CanStartAmbient || _captain.CanReactWhileActive) && !_captain.Emoting &&
                _cues.TryPeek(out var cue) && Available(cue.Emotion))
            {
                _cues.Dequeue();
                _reaction = new Motion(_captain, cue.Emotion, cue.Facing, holdAction: _captain.Ready);
            }
            if (_ambient.Actor == null && Time.time >= _nextAmbient) ChooseAmbient();
            Draw(_ambient);
            Draw(_reaction);
            UpdateNap();
        }

        private bool Available(FighterExpression emotion)
        {
            if (_ambient.Emotion == emotion || _reaction.Emotion == emotion) return false;
            if (emotion == FighterExpression.Blink && _sleepStart >= 0f &&
                (Time.time < _sleepStart + FallAsleep ||
                 Time.time + BridgeCrewFigure.ExpressionDuration(emotion) >= _wakeStart)) return false;
            if (emotion == FighterExpression.Anger)
            {
                foreach (var actor in _crew)
                    if (actor.Root.gameObject.activeInHierarchy && actor.NativeAngerReserved) return false;
            }
            return true;
        }

        private void ChooseAmbient()
        {
            if (_away != null && _departureReported && !_companionPlayed)
                foreach (int traveler in _travelers)
                    if (_crew[traveler] != _away && TryChoose(traveler))
                    {
                        _companionPlayed = true;
                        return;
                    }
            for (int offset = 0; offset < _crew.Count; ++offset)
            {
                int index = (_nextActor + offset) % _crew.Count;
                if (TryChoose(index)) break;
            }
        }

        private bool TryChoose(int index)
        {
            var actor = _crew[index];
            if (actor == _away || !actor.Root.gameObject.activeInHierarchy || !actor.CanStartAmbient ||
                (actor == _captain && _cues.Count != 0)) return false;
            var sequence = actor == _captain ? CaptainExpressions : Expressions;
            var emotion = sequence[_nextExpression[index]];
            if (!Available(emotion)) return false;
            _ambient = new Motion(actor, emotion);
            _nextActor = (index + 1) % _crew.Count;
            _nextExpression[index] = (_nextExpression[index] + 1) % sequence.Length;
            return true;
        }

        private static bool Expired(Motion motion) => motion.Actor != null &&
            (!motion.Actor.Root.gameObject.activeInHierarchy || Time.time - motion.Started >= motion.Actor.DurationFor(motion.Emotion));

        private void EndAmbient()
        {
            Clear(ref _ambient);
            _nextAmbient = Time.time + FighterExpressionClip.IdlePauseSeconds;
        }

        private static void Clear(ref Motion motion)
        {
            if (motion.Actor == null) return;
            motion.Actor.Emoting = false;
            motion.Actor.HoldingAction = false;
            motion.Actor.BeginIdlePause();
            if (motion.Actor.Root) motion.Actor.ShowExpression(FighterExpression.None, 0f, 0f);
            motion = default;
        }

        private static void Draw(Motion motion) =>
            motion.Actor?.ShowExpression(motion.Emotion, Time.time - motion.Started, motion.Facing);
    }
}
