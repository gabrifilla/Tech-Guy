using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    public sealed partial class BasicAttackR1PlayModeTests
    {
        [UnityTest]
        public IEnumerator PunchPoseHoldsUntilTheNextBlowAndThenReturnsToLocomotion()
        {
            using (var input = new DirectInputScope())
            {
                BuildDirectRig(true); GiveBodyTheGameController(); input.Keys(); yield return null; yield return null;
                var animator = _player.GetComponent<Animator>(); Vector3 aim = _player.transform.position + Vector3.forward * 6f;
                var bones = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.Spine };
                var last = new Quaternion[bones.Length];
                Assert.IsTrue(_controls.TryDirectionalBasicAttack(aim));
                var motion = _player.GetComponent<SkillAnimationPlayer>();
                while (motion.IsPlaying)
                {
                    Assert.IsFalse(animator.GetCurrentAnimatorStateInfo(0).IsName("Attack"), "The old attack state must not run under the clip.");
                    for (int i = 0; i < bones.Length; i++) last[i] = animator.GetBoneTransform(bones[i]).localRotation;
                    yield return new WaitForEndOfFrame();
                }
                for (int i = 0; i < bones.Length; i++)
                    Assert.Less(Quaternion.Angle(last[i], animator.GetBoneTransform(bones[i]).localRotation), 12f, bones[i] + " jumped when the punch let go.");
                var carry = _player.GetComponent<PunchCarry>();
                Assert.IsTrue(carry.IsFading);
                yield return new WaitForSeconds(.4f);
                Assert.IsFalse(carry.IsFading, "The body goes back to the controller.");
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"));
            }
        }
    }
}
