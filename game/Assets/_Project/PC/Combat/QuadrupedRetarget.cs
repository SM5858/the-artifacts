using System.Collections.Generic;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Carries the pose of one four-legged skeleton onto another with different bones and proportions: a hidden rig
    /// (the wolf of a bought animation pack) is moved by its own clips, and each frame every bone of ours takes the
    /// turn its counterpart has made from its rest pose, measured about the animal's own axes. Leg bones are first
    /// lined up with their counterparts, so a leg points where the source's does whatever pose our model was rigged
    /// in; the body is then set at the height that puts its lowest paw on the floor (plus however far the source's
    /// paws are off it, for a leap). The front legs are kept from spreading as far to the side as the source's do
    /// (<see cref="FrontSpread"/>): the wolf crouches with its elbows wide, which on the lion's deep chest reads as a
    /// chest far too broad [2026-12-08, the student]; for the same reason the shoulder blades are left at rest and
    /// do not take the turn of the wolf's collarbones.
    /// </summary>
    public sealed class QuadrupedRetarget
    {
        /// <summary>Ours, the source's (a second name: halfway between the two), and whether the bone is lined up with the source's.</summary>
        public readonly struct Pair
        {
            public readonly string Bone, From, FromB;
            public readonly bool Aligned;
            public Pair(string bone, string from, bool aligned = false, string fromB = null) { Bone = bone; From = from; FromB = fromB; Aligned = aligned; }
        }

        /// <summary>Malbers' Wolf Lite onto the Columbia Lion (tools/blender/rig_guardians.py), parents before children.</summary>
        public static readonly Pair[] WolfToLion =
        {
            new Pair("Hips", "Spine"),
            new Pair("Spine", "Spine1"), new Pair("Spine2", "Spine1", fromB: "Spine2"), new Pair("Chest", "Spine2"),
            new Pair("Neck", "Spine2", fromB: "Neck"), new Pair("Neck2", "Neck"), new Pair("Head", "Head"), new Pair("Jaw", "Jaw"),
            new Pair("RearUpper_L", "L Thigh", true), new Pair("RearLower_L", "L Calf", true), new Pair("RearFoot_L", "L HorseLink", true), new Pair("RearToe_L", "L Foot"),
            new Pair("RearUpper_R", "R Thigh", true), new Pair("RearLower_R", "R Calf", true), new Pair("RearFoot_R", "R HorseLink", true), new Pair("RearToe_R", "R Foot"),
            new Pair("FrontUpper_L", "L UpperArm", true), new Pair("FrontLower_L", "L Forearm", true), new Pair("FrontPaw_L", "L Hand"), new Pair("FrontToe_L", "L Hand"),
            new Pair("FrontUpper_R", "R UpperArm", true), new Pair("FrontLower_R", "R Forearm", true), new Pair("FrontPaw_R", "R Hand"), new Pair("FrontToe_R", "R Hand"),
            new Pair("Tail1", "Tail"), new Pair("Tail2", "Tail1"), new Pair("Tail3", "Tail1", fromB: "Tail2"), new Pair("Tail4", "Tail2"), new Pair("Tail5", "Tail3"), new Pair("Tail6", "Tail3"),
        };
        const string WolfHips = "Pelvis", LionHips = "Hips";
        static readonly string[] WolfPaws = { "L Foot", "R Foot", "L Hand", "R Hand" };
        static readonly string[] LionPaws = { "RearToe_L", "RearToe_R", "FrontToe_L", "FrontToe_R" };

        /// <summary>How much of the source's sideways spread of a front leg, beyond our rest pose's, is kept (1: all of it).</summary>
        public const float FrontSpread = 0.1f;

        struct Link
        {
            /// <summary>A front leg's upper or lower bone: its sideways lean is held near the rest pose's (RestSide, in the frame).</summary>
            public bool Narrow;
            public float RestSide;
            public Transform Bone, From, FromB;
            public Quaternion FromRest, FromBRest, Reference, RestLocal;
        }

        readonly Transform _source, _frame;
        readonly List<Link> _links = new List<Link>();
        readonly Transform _hips, _sourceHips;
        readonly Vector3 _hipsRest, _hipsRestLocal, _sourceHipsRest;
        readonly List<Transform> _paws = new List<Transform>(), _sourcePaws = new List<Transform>();
        readonly float _scale, _pawRest, _sourcePawRest;

        /// <summary>Usable: the skeletons had the bones the table names.</summary>
        public bool Valid => _links.Count > 0 && _hips != null && _sourceHips != null;

        /// <param name="source">The hidden rig's root, in its rest pose: it faces its own +Z and stands on its own y = 0.</param>
        /// <param name="model">Our model's root, in its rest pose, under <paramref name="frame"/>.</param>
        /// <param name="frame">Our animal's transform: +Z is its facing.</param>
        /// <param name="floor">The floor's height in the frame's own coordinates (the model's feet).</param>
        public QuadrupedRetarget(Transform source, Transform model, Transform frame, Pair[] pairs, float floor)
        {
            _source = source;
            _frame = frame;
            var ours = Index(model);
            var theirs = Index(source);
            foreach (var pair in pairs)
            {
                if (!ours.TryGetValue(pair.Bone, out var bone) || !theirs.TryGetValue(pair.From, out var from)) continue;
                var link = new Link { Bone = bone, From = from, RestLocal = bone.localRotation };
                link.FromRest = InSource(from.rotation);
                if (pair.FromB != null && theirs.TryGetValue(pair.FromB, out var fromB))
                {
                    link.FromB = fromB;
                    link.FromBRest = InSource(fromB.rotation);
                }
                link.Reference = InFrame(bone.rotation);
                if (pair.Aligned && bone.childCount > 0 && from.childCount > 0)
                {
                    var mine = _frame.InverseTransformDirection(bone.GetChild(0).position - bone.position);
                    var its = _source.InverseTransformDirection(from.GetChild(0).position - from.position);
                    link.Reference = Quaternion.FromToRotation(mine, its) * link.Reference;
                    if (pair.Bone.StartsWith("Front"))
                    {
                        link.Narrow = true;
                        link.RestSide = mine.normalized.x;
                    }
                }
                _links.Add(link);
            }
            ours.TryGetValue(LionHips, out _hips);
            theirs.TryGetValue(WolfHips, out _sourceHips);
            foreach (var name in LionPaws) if (ours.TryGetValue(name, out var t)) _paws.Add(t);
            foreach (var name in WolfPaws) if (theirs.TryGetValue(name, out var t)) _sourcePaws.Add(t);
            if (_hips == null || _sourceHips == null) return;
            _hipsRestLocal = _hips.localPosition;
            _hipsRest = _frame.InverseTransformPoint(_hips.position);
            _sourceHipsRest = _source.InverseTransformPoint(_sourceHips.position);
            _scale = (_hipsRest.y - floor) / Mathf.Max(0.01f, _sourceHipsRest.y);
            _pawRest = Lowest(_paws, _frame);
            _sourcePawRest = Lowest(_sourcePaws, _source);
        }

        static Dictionary<string, Transform> Index(Transform root)
        {
            var map = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && !map.ContainsKey(t.name)) map[t.name] = t;
            return map;
        }

        Quaternion InSource(Quaternion world) => Quaternion.Inverse(_source.rotation) * world;
        Quaternion InFrame(Quaternion world) => Quaternion.Inverse(_frame.rotation) * world;

        static float Lowest(List<Transform> bones, Transform space)
        {
            var low = float.MaxValue;
            foreach (var b in bones) low = Mathf.Min(low, space.InverseTransformPoint(b.position).y);
            return bones.Count > 0 ? low : 0f;
        }

        /// <summary>After the source rig has been posed this frame: poses ours to match.</summary>
        public void Apply()
        {
            if (!Valid) return;
            // The body's travel within the clip (a lunge, a crouch), at our size; its height is set from the paws below.
            var travel = (_source.InverseTransformPoint(_sourceHips.position) - _sourceHipsRest) * _scale;
            _hips.position = _frame.TransformPoint(_hipsRest + new Vector3(travel.x, 0f, travel.z));
            foreach (var link in _links)
            {
                var turn = InSource(link.From.rotation) * Quaternion.Inverse(link.FromRest);
                if (link.FromB != null)
                    turn = Quaternion.Slerp(turn, InSource(link.FromB.rotation) * Quaternion.Inverse(link.FromBRest), 0.5f);
                link.Bone.rotation = _frame.rotation * turn * link.Reference;
                if (!link.Narrow) continue;
                var along = _frame.InverseTransformDirection(link.Bone.GetChild(0).position - link.Bone.position).normalized;
                var held = along;
                held.x = link.RestSide + (along.x - link.RestSide) * FrontSpread;
                link.Bone.rotation = _frame.rotation * Quaternion.FromToRotation(along, held.normalized) * Quaternion.Inverse(_frame.rotation) * link.Bone.rotation;
            }
            if (_paws.Count == 0 || _sourcePaws.Count == 0) return;
            var air = Mathf.Max(0f, Lowest(_sourcePaws, _source) - _sourcePawRest) * _scale;
            var lift = _pawRest + air - Lowest(_paws, _frame);
            _hips.position += _frame.TransformVector(new Vector3(0f, lift, 0f));
        }

        /// <summary>Back to the rest pose it was built in.</summary>
        public void Restore()
        {
            if (_hips != null) _hips.localPosition = _hipsRestLocal;
            foreach (var link in _links) link.Bone.localRotation = link.RestLocal;
        }
    }
}
