using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TechGuy.Tests
{
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private const string WeaveDashPath = "Assets/_Project/ScriptableObjects/Abilities/Dash/Dash.asset";

        [UnityTest]
        public IEnumerator DashWeaveKeepsTheDistanceAndGivesTheBodyBackEvenInterrupted()
        {
            using (var input = new DirectInputScope())
            {
                Camera camera = BuildDirectRig(true); GiveBodyTheGameController(); input.Keys(); input.Aim(camera, Vector3.forward * 12);
                yield return null; yield return null;
                _controls.SendMessage("OnApplicationFocus", true);
                var dash = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DashScript>(WeaveDashPath));
                try
                {
                    dash.cooldownTime = 0f; _controls.dashScript = dash;
                    var holder = _player.GetComponent<AbilityHolder>(); var animator = _player.GetComponent<Animator>();
                    Vector3 start = _player.transform.position;
                    Assert.That(holder.TryUseDash(dash), Is.True);
                    float slowest = Time.deltaTime; yield return null;
                    slowest = Mathf.Max(slowest, Time.deltaTime); yield return null;
                    var weave = _player.GetComponent<DashWeave>();
                    Assert.That(weave && weave.IsPlaying, Is.True, "The Manopla dash must weave.");
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Dash"), Is.False, "No roll with the Manopla.");
                    // The dash moves in whole frames, so it may pass the authored distance by its slowest one.
                    while (dash.IsDashing(_player.gameObject)) { slowest = Mathf.Max(slowest, Time.deltaTime); yield return null; }
                    slowest = Mathf.Max(slowest, Time.deltaTime);
                    Assert.That(Vector3.Distance(start, _player.transform.position),
                        Is.EqualTo(dash.dashVelocity * dash.dashTime).Within(dash.dashVelocity * slowest * 2f + .05f));
                    yield return new WaitForSeconds(.4f);
                    AssertBodyIsFree(weave);

                    input.Aim(camera, _player.transform.position + Vector3.back * 12); yield return null; yield return null;
                    Assert.That(holder.TryUseDash(dash), Is.True);
                    yield return null; yield return null;
                    Assert.That(weave.IsPlaying, Is.True);
                    var source = new GameObject("Weave pull source"); _spawned.Add(source);
                    source.transform.position = _player.transform.position + Vector3.left * 4;
                    _player.BeginExternalPull(source.transform, .1f);
                    yield return new WaitForSeconds(.5f);
                    Assert.That(dash.IsDashing(_player.gameObject), Is.False);
                    AssertBodyIsFree(weave);
                }
                finally { _controls.dashScript = null; Object.DestroyImmediate(dash); }
            }
        }

        [UnityTest]
        public IEnumerator DashWithAnotherWeaponStillRolls()
        {
            using (var input = new DirectInputScope())
            {
                Camera camera = BuildDirectRig(true); GiveBodyTheGameController(); input.Keys(); input.Aim(camera, Vector3.forward * 12);
                _player.EquipWeapon(Resources.Load<WeaponScript>("Weapons/Ranged/Bow_arrow/Bow"));
                _player.GetComponent<AbilityHolder>().RefreshLoadout();
                yield return null; yield return null;
                _controls.SendMessage("OnApplicationFocus", true);
                var dash = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DashScript>(WeaveDashPath));
                try
                {
                    _controls.dashScript = dash;
                    Assert.That(_player.GetComponent<AbilityHolder>().TryUseDash(dash), Is.True);
                    yield return null; yield return null;
                    Assert.That(_player.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Dash"), Is.True);
                    Assert.That(_player.GetComponent<DashWeave>() == null, Is.True);
                }
                finally { _controls.dashScript = null; Object.DestroyImmediate(dash); }
            }
        }

        // The controller reference of PlayerArmature.prefab is broken, so the shared rig stands without one.
        private void GiveBodyTheGameController() => _player.GetComponent<Animator>().runtimeAnimatorController =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Art/Character/Animator Controller Character.controller");

        private void AssertBodyIsFree(DashWeave weave)
        {
            Assert.That(weave.IsPlaying, Is.False, "The weave must let go of the body.");
            Assert.That(_player.GetComponent<SkillAnimationPlayer>().IsPlaying, Is.False, "No pose graph may outlive the dash.");
        }
    }
}
