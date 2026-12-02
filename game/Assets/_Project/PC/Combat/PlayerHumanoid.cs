using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Builds a Humanoid avatar for the player model from her own 22-bone skeleton, at run time, without changing the
    /// FBX or its import settings: the bones keep their names (clothing and weapons are bound by them), and humanoid
    /// clips from any source can then be played on her through an Animator.
    ///
    /// Checked on 2026-12-01 in a throwaway Unity 6000.3.28f1 project with player.fbx: Unity accepts the avatar (valid,
    /// human, 19 bones mapped); her rest pose reads as a standing humanoid's muscles (arms down -0.6, upper legs 0.6,
    /// lower legs stretched 0.94); writing those muscles back moves no bone more than 0.6 cm; and poses set by muscle
    /// bend the right limbs the right way. Not yet used by the game: PlayerMotion still turns her bones directly.
    /// </summary>
    public static class PlayerHumanoid
    {
        /// <summary>Her bones and the Humanoid bones they stand for. Fingers, toes, eyes and jaw are optional and absent.</summary>
        public static readonly (string bone, string human)[] Map =
        {
            ("Hips", "Hips"), ("Spine", "Spine"), ("Chest", "Chest"), ("Neck", "Neck"), ("Head", "Head"),
            ("Shoulder_L", "LeftShoulder"), ("UpperArm_L", "LeftUpperArm"), ("LowerArm_L", "LeftLowerArm"), ("Hand_L", "LeftHand"),
            ("Shoulder_R", "RightShoulder"), ("UpperArm_R", "RightUpperArm"), ("LowerArm_R", "RightLowerArm"), ("Hand_R", "RightHand"),
            ("UpperLeg_L", "LeftUpperLeg"), ("LowerLeg_L", "LeftLowerLeg"), ("Foot_L", "LeftFoot"),
            ("UpperLeg_R", "RightUpperLeg"), ("LowerLeg_R", "RightLowerLeg"), ("Foot_R", "RightFoot"),
        };

        /// <summary>
        /// Whether her model faces its root's -Z (it does). Moved by humanoid clips she faces the root's +Z, the way the
        /// clips do, so a model that faces back at rest must be turned half round while clips move her.
        /// </summary>
        public static bool FacesBack(GameObject model)
        {
            Transform left = null, right = null, leftArm = null, rightArm = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (left == null && t.name == "UpperLeg_L") left = t;
                if (right == null && t.name == "UpperLeg_R") right = t;
                if (leftArm == null && t.name == "UpperArm_L") leftArm = t;
                if (rightArm == null && t.name == "UpperArm_R") rightArm = t;
            }
            // A robed Guardian has no legs of its own (Build gives it stand-ins): its shoulders say which way it faces.
            if (leftArm != null && rightArm != null) { left = leftArm; right = rightArm; }
            if (left == null || right == null) return false;
            var forward = Vector3.Cross(right.position - left.position, model.transform.up);
            return Vector3.Dot(model.transform.InverseTransformDirection(forward), Vector3.forward) < 0f;
        }

        /// <summary>
        /// The avatar, or null with the reason in <paramref name="problem"/>. The model must be in its rest pose and is
        /// left in it: it is put in a T-pose only while the avatar is measured (arms straight out to the sides, legs
        /// straight down), which is the reference Humanoid needs and her rest pose is not.
        /// </summary>
        /// <remarks>
        /// Also used for the Guardians that stand on two legs or float in a robe (GuardianMotion plays bought humanoid
        /// clips on them). Two things differ from the player there. A robed Guardian (Alma Mater, the Origin Sage) has no
        /// leg bones, and Humanoid requires legs: it is given stand-in leg transforms under its hips that move no mesh.
        /// And a skeleton with a Spine2 between Spine and Chest maps Spine2 as the humanoid Chest and Chest as the
        /// UpperChest, so a clip's bend is spread over all three.
        /// </remarks>
        public static Avatar Build(GameObject model, out string problem)
        {
            problem = null;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            var hadLegs = bones.ContainsKey("UpperLeg_L") && bones.ContainsKey("UpperLeg_R");
            if (!hadLegs && bones.TryGetValue("Hips", out var hips) && bones.ContainsKey("UpperArm_L") && bones.ContainsKey("UpperArm_R"))
            {
                // Stand-in legs: straight down from the hips to the floor, a little apart.
                var modelUp = model.transform.up;
                var side = bones["UpperArm_L"].position - bones["UpperArm_R"].position;
                side = (side - Vector3.Dot(side, modelUp) * modelUp).normalized;
                var height = Mathf.Max(0.2f, Vector3.Dot(hips.position - model.transform.position, modelUp));
                foreach (var (suffix, sign) in new[] { ("_L", 1f), ("_R", -1f) })
                {
                    var parent = hips;
                    foreach (var (name, down) in new[] { ("UpperLeg", 0.05f), ("LowerLeg", 0.5f), ("Foot", 0.95f) })
                    {
                        var leg = new GameObject(name + suffix).transform;
                        leg.SetParent(parent, false);
                        leg.position = hips.position + side * (sign * 0.12f * height) - modelUp * (down * height);
                        leg.rotation = model.transform.rotation;
                        bones[leg.name] = leg;
                        parent = leg;
                    }
                }
            }
            var all = model.GetComponentsInChildren<Transform>(true);
            (string bone, string human)[] map = Map;
            if (bones.ContainsKey("Spine2"))
                map = Map.Select(m => m.bone == "Chest" ? (bone: "Spine2", human: "Chest") : m).Append((bone: "Chest", human: "UpperChest")).ToArray();
            var missing = map.Where(m => !bones.ContainsKey(m.bone)).Select(m => m.bone).ToArray();
            if (missing.Length > 0) { problem = "missing bones: " + string.Join(", ", missing); return null; }
            // The skeleton Unity is told about: the model's root, whatever stands between it and the hips, and everything
            // under the hips that is a bone (not a mesh hung on one, such as a weapon in her hand). Their names must differ.
            var skeleton = new List<Transform>();
            for (var t = bones["Hips"].parent; t != null && t != model.transform.parent; t = t.parent) skeleton.Insert(0, t);
            skeleton.AddRange(bones["Hips"].GetComponentsInChildren<Transform>(true).Where(t => t.GetComponent<Renderer>() == null));
            var repeated = skeleton.GroupBy(t => t.name).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
            if (repeated.Length > 0) { problem = "bone names used twice: " + string.Join(", ", repeated); return null; }

            var saved = all.Select(t => t.localRotation).ToArray();
            var up = model.transform.up;
            var left = hadLegs ? bones["UpperLeg_L"].position - bones["UpperLeg_R"].position
                : bones["UpperArm_L"].position - bones["UpperArm_R"].position;
            left = (left - Vector3.Dot(left, up) * up).normalized;

            void Point(string bone, string child, Vector3 direction)
            {
                var b = bones[bone];
                var now = (bones[child].position - b.position).normalized;
                b.rotation = Quaternion.FromToRotation(now, direction) * b.rotation;
            }
            // Parents before children.
            Point("UpperArm_L", "LowerArm_L", left); Point("LowerArm_L", "Hand_L", left);
            Point("UpperArm_R", "LowerArm_R", -left); Point("LowerArm_R", "Hand_R", -left);
            if (bones.ContainsKey("Fingers_R")) Point("Hand_R", "Fingers_R", -left);
            if (bones.ContainsKey("Fingers_L")) Point("Hand_L", "Fingers_L", left);
            Point("UpperLeg_L", "LowerLeg_L", -up); Point("LowerLeg_L", "Foot_L", -up);
            Point("UpperLeg_R", "LowerLeg_R", -up); Point("LowerLeg_R", "Foot_R", -up);

            // Humanoid's reference pose must face the root's +Z, and her model faces its -Z. The avatar is therefore told
            // that the node under the root is turned half round; the model itself is not turned, so animated she faces
            // the way she always has. (Without this every muscle that swings a limb forward, back or sideways runs
            // backwards: arms rise when a clip lowers them.)
            var forward = Vector3.Cross(-left, up);
            var facesBack = Vector3.Dot(model.transform.InverseTransformDirection(forward), Vector3.forward) < 0f;
            var turned = facesBack && skeleton.Count > 1 ? skeleton[1] : null;
            var about = Quaternion.Euler(0f, 180f, 0f);

            var description = new HumanDescription
            {
                human = map.Select(m => new HumanBone { boneName = m.bone, humanName = m.human, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = skeleton.Select(t => new SkeletonBone
                {
                    name = t.name,
                    // The model's own place under whatever holds it (the game hangs her a metre down and half round under
                    // her capsule) is not part of the skeleton: described with it, the avatar takes that offset and turn
                    // for her pose, and clips then sink her into the floor and bend her backwards.
                    position = t == model.transform ? Vector3.zero : t == turned ? about * t.localPosition : t.localPosition,
                    rotation = t == model.transform ? Quaternion.identity : t == turned ? about * t.localRotation : t.localRotation,
                    scale = t.localScale,
                }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
            var avatar = AvatarBuilder.BuildHumanAvatar(model, description);
            for (var i = 0; i < all.Length; i++) all[i].localRotation = saved[i];
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                problem = "Unity did not accept the skeleton as a humanoid (see the console for its reason)";
                return null;
            }
            avatar.name = model.name + " humanoid";
            return avatar;
        }
}
}
