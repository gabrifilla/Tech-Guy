using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    public sealed partial class BasicAttackR1PlayModeTests
    {
        [UnityTest]
        public IEnumerator BasicStepBringsTheFistToTheEnemyAndStaysPutWhenOutOfReachOrSwitchedOff()
        {
            using (var input = new DirectInputScope())
            {
                BuildDirectRig(true); input.Keys(); yield return null; yield return null;
                var weapon = Object.Instantiate(_player.CurrentWeapon);
                weapon.name = _player.CurrentWeapon.name; _player.EquipWeapon(weapon); yield return null;
                var settings = weapon.BasicStep; Assert.IsTrue(settings.enabled, "The Manopla ships with the step on.");
                Vector3 start = _player.transform.position;
                float jab = settings.punches[0].fistReach;
                // The fixture enemy is a 1 m box: its near face is .5 m closer than its centre.
                foreach (var (surface, on, expected) in new[] { (jab + .2f, true, .2f), (jab + .7f, true, 0f), (jab + .2f, false, 0f) })
                {
                    settings.enabled = on; _controls.CancelCombo(); SetPrivate(_controls, "nextAttackTime", 0f);
                    _agent.Warp(start); _player.transform.position = start;
                    var victim = BasicVictim(start + Vector3.forward * (surface + .5f)); Physics.SyncTransforms();
                    Vector3 enemy = victim.transform.position; float hp = victim.health;
                    Assert.IsTrue(_controls.TryDirectionalBasicAttack(enemy));
                    yield return WaitForBasicEnd();
                    Assert.AreEqual(expected, _player.transform.position.z - start.z, .03f);
                    Assert.Less(victim.health, hp, "The step decides the distance of the body, never whether the punch hits.");
                    Object.DestroyImmediate(victim.gameObject);
                }
                Object.Destroy(weapon);
            }
        }

        [UnityTest]
        public IEnumerator BasicThirdPunchUsesTheUppercutOnlyWhenTheLibraryHasIt()
        {
            BuildAuthoredBasicPlayer(); yield return null;
            var motion = _player.GetComponent<SkillAnimationPlayer>() ?? _player.gameObject.AddComponent<SkillAnimationPlayer>();
            var shipped = Resources.Load<SkillAnimationLibrary>(SkillAnimationLibrary.ResourcePath);
            var left = shipped.Get(SkillMotion.PunchLeft); var right = shipped.Get(SkillMotion.PunchRight);
            var library = ScriptableObject.CreateInstance<SkillAnimationLibrary>();
            foreach (bool authored in new[] { false, true })
            {
                var uppercut = new SkillAnimationLibrary.Entry { motion = SkillMotion.Uppercut, clip = authored ? left.clip : null, contact = .3333f };
                library.Configure(new[] { left, right, uppercut }); motion.Configure(library);
                _controls.CancelCombo(); SetPrivate(_controls, "nextAttackTime", 0f);
                var expected = new[] { SkillMotion.PunchRight, SkillMotion.PunchLeft, authored ? SkillMotion.Uppercut : SkillMotion.PunchRight };
                foreach (var punch in expected)
                {
                    while (!_controls.TryDirectionalBasicAttack(_player.transform.position + Vector3.forward * 4f)) yield return null;
                    Assert.IsTrue(motion.IsPlaying); Assert.AreEqual(punch, motion.CurrentMotion);
                    yield return WaitForBasicEnd();
                }
            }
            motion.Configure(shipped); Object.Destroy(library);
        }
    }
}
