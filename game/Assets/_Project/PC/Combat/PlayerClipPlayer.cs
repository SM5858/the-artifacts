using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Plays humanoid clips on the player through a Playables graph built in code (no Animator Controller asset): an idle
    /// and a run blended by how fast she moves, and one move at a time over them (a blow, a cast, a hit), faded in and
    /// out. Her avatar is built from her own skeleton (<see cref="PlayerHumanoid"/>), so the clips can come from anywhere.
    /// </summary>
    public sealed class PlayerClipPlayer : IDisposable
    {
        const int IdleInput = 0, RunInput = 1, MoveInput = 2, LastMoveInput = 3;

        readonly Animator _animator;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable _idle, _run, _move, _lastMove;
        AnimationClip _moveClip;
        float _moveWeight, _lastMoveWeight, _fade = 0.12f;
        bool _hold;

        /// <summary>A move is being shown (false once it has faded out).</summary>
        public bool Playing => _moveClip != null;

        PlayerClipPlayer(Animator animator, AnimationClip idle, AnimationClip run, bool manual)
        {
            _animator = animator;
            _graph = PlayableGraph.Create("Player clips");
            _graph.SetTimeUpdateMode(manual ? DirectorUpdateMode.Manual : DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 4);
            _idle = Clip(idle);
            _run = Clip(run);
            _graph.Connect(_idle, 0, _mixer, IdleInput);
            _graph.Connect(_run, 0, _mixer, RunInput);
            _mixer.SetInputWeight(IdleInput, 1f);
            AnimationPlayableOutput.Create(_graph, "Player", animator).SetSourcePlayable(_mixer);
            _graph.Play();
        }

        /// <summary>
        /// Sets her up to be moved by clips: builds her humanoid avatar, gives her an Animator (no root motion: the fight
        /// moves her), and starts the idle. Null, with the reason, if her skeleton is not accepted or a clip is not humanoid.
        /// </summary>
        /// <param name="manual">The graph advances only when <see cref="Evaluate"/> is called (tests).</param>
        public static PlayerClipPlayer Create(GameObject model, AnimationClip idle, AnimationClip run, out string problem, bool manual = false)
        {
            problem = null;
            if (idle == null || run == null) { problem = "an idle and a run clip are needed"; return null; }
            foreach (var clip in new[] { idle, run })
                if (!clip.humanMotion) { problem = $"'{clip.name}' is not a humanoid clip (set its model's Rig to Humanoid)"; return null; }
            var avatar = PlayerHumanoid.Build(model, out problem);
            if (avatar == null) return null;
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return new PlayerClipPlayer(animator, idle, run, manual);
        }

        /// <summary>
        /// The same for a rig that is not a person (a bought animal moved by its own clips, whose pose is then carried
        /// onto ours): its Animator plays the clips as they are. The graph is advanced by <see cref="Evaluate"/>, so
        /// the pose is there to be read in the same frame.
        /// </summary>
        public static PlayerClipPlayer CreateGeneric(GameObject rig, AnimationClip idle, AnimationClip run, out string problem)
        {
            problem = null;
            if (idle == null || run == null) { problem = "an idle and a run clip are needed"; return null; }
            foreach (var clip in new[] { idle, run })
                if (clip.humanMotion || clip.legacy) { problem = $"'{clip.name}' is not a generic clip"; return null; }
            var animator = rig.GetComponent<Animator>();
            if (animator == null) animator = rig.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // The pack's clips call its own scripts, which are not here.
            animator.fireEvents = false;
            return new PlayerClipPlayer(animator, idle, run, manual: true);
        }

        /// <summary>Changes the idle and the run she stands and moves in (the campus's for the fight's, and back).</summary>
        public void SetLocomotion(AnimationClip idle, AnimationClip run)
        {
            if (!_graph.IsValid() || idle == null || run == null) return;
            if (_idle.GetAnimationClip() == idle && _run.GetAnimationClip() == run) return;
            _graph.Disconnect(_mixer, IdleInput);
            _graph.Disconnect(_mixer, RunInput);
            _idle.Destroy();
            _run.Destroy();
            _idle = Clip(idle);
            _run = Clip(run);
            _graph.Connect(_idle, 0, _mixer, IdleInput);
            _graph.Connect(_run, 0, _mixer, RunInput);
        }

        /// <summary>Shows a move over the idle and run, fading from whatever was showing.</summary>
        /// <param name="hold">Stay on its last frame (a fall) instead of fading back out.</param>
        public void Play(AnimationClip clip, float fade = 0.12f, float speed = 1f, bool hold = false)
        {
            if (clip == null || !_graph.IsValid()) return;
            // The move that was showing fades out from the weight it had.
            if (_lastMove.IsValid()) { _graph.Disconnect(_mixer, LastMoveInput); _lastMove.Destroy(); }
            if (_move.IsValid())
            {
                _graph.Disconnect(_mixer, MoveInput);
                _lastMove = _move;
                _lastMoveWeight = _moveWeight;
                _graph.Connect(_lastMove, 0, _mixer, LastMoveInput);
            }
            else _lastMoveWeight = 0f;
            _move = Clip(clip);
            _move.SetSpeed(Mathf.Max(0.05f, speed));
            _move.SetDuration(clip.length);
            _graph.Connect(_move, 0, _mixer, MoveInput);
            _moveClip = clip;
            _moveWeight = 0f;
            _fade = Mathf.Max(0.01f, fade);
            _hold = hold;
        }

        /// <summary>
        /// A clip in the graph. Foot IK is off: the feet go where the retargeted legs put them, which is steadier than
        /// goals authored for another body, and a clip without foot goals (one made in code) is not pulled apart.
        /// </summary>
        AnimationClipPlayable Clip(AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(_graph, clip);
            playable.SetApplyFootIK(false);
            return playable;
        }

        /// <summary>
        /// Holds the move at a moment of its clip, its own clock stopped: for a move the fight times (a Guardian's tell
        /// winds its clip up to the blow as the tell runs out). <see cref="Resume"/> lets it run on.
        /// </summary>
        public void Scrub(float seconds)
        {
            if (_moveClip == null) return;
            _move.SetSpeed(0.0);
            _move.SetTime(Mathf.Clamp(seconds, 0f, _moveClip.length));
        }

        /// <summary>Lets a scrubbed move run on from where it is.</summary>
        public void Resume(float speed = 1f) { if (_moveClip != null) _move.SetSpeed(Mathf.Max(0.05f, speed)); }

        /// <summary>The move being shown, or null.</summary>
        public AnimationClip Move => _moveClip;

        /// <summary>Drops any move at once (a new fight).</summary>
        public void Stop()
        {
            _moveClip = null;
            _moveWeight = _lastMoveWeight = 0f;
            _hold = false;
        }

        /// <summary>Each frame: blends idle and run by <paramref name="moving"/> (0 to 1) and fades the move in and out.</summary>
        /// <param name="runSpeed">How fast the run clip plays (her speed over the speed it was made for).</param>
        public void Tick(float dt, float moving, float runSpeed = 1f)
        {
            if (!_graph.IsValid()) return;
            if (_moveClip != null)
            {
                var left = (float)((_moveClip.length - _move.GetTime()) / Math.Max(0.05, _move.GetSpeed()));
                var target = _hold || left > _fade ? 1f : Mathf.Clamp01(left / _fade);
                _moveWeight = Mathf.MoveTowards(_moveWeight, target, dt / _fade);
                if (_hold && left <= 0f) _move.SetSpeed(0.0);
                if (!_hold && left <= 0f) { _moveClip = null; _moveWeight = 0f; }
            }
            _lastMoveWeight = Mathf.MoveTowards(_lastMoveWeight, 0f, dt / _fade);
            // The idle and the run loop whatever their import settings say.
            Loop(_idle);
            Loop(_run);
            _run.SetSpeed(Mathf.Clamp(runSpeed, 0.3f, 2.5f));

            var moves = Mathf.Clamp01(_moveWeight + _lastMoveWeight);
            var scale = moves > 1e-4f ? Mathf.Min(1f, 1f / (_moveWeight + _lastMoveWeight)) : 1f;
            _mixer.SetInputWeight(MoveInput, _moveClip != null ? _moveWeight * scale : 0f);
            _mixer.SetInputWeight(LastMoveInput, _lastMove.IsValid() ? _lastMoveWeight * scale : 0f);
            _mixer.SetInputWeight(IdleInput, (1f - moves) * (1f - Mathf.Clamp01(moving)));
            _mixer.SetInputWeight(RunInput, (1f - moves) * Mathf.Clamp01(moving));
        }

        static void Loop(AnimationClipPlayable playable)
        {
            var length = playable.GetAnimationClip().length;
            if (length > 1e-3f && playable.GetTime() > length) playable.SetTime(playable.GetTime() % length);
        }

        /// <summary>Advances a manually updated graph (tests).</summary>
        public void Evaluate(float dt) { if (_graph.IsValid()) _graph.Evaluate(dt); }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
