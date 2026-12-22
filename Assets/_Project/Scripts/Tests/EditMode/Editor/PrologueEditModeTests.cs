using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TechGuy.Tests.EditMode
{
    /// <summary>Prólogo narrativo (Etapa 4c): flow wiring, the no-death rule and the main-menu route.</summary>
    public sealed class PrologueEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Prologue.unity";

        [TestCase(100f, 500f, 500f, 100f)]   // healthy: the hit lands in full
        [TestCase(100f, 180f, 500f, 30f)]    // near the floor: only down to 30%
        [TestCase(100f, 150f, 500f, 0f)]     // at the floor: nothing more
        [TestCase(100f, 120f, 500f, 0f)]     // below the floor (healed less than a hit): never lower
        [TestCase(0f, 500f, 500f, 0f)]
        [TestCase(float.NaN, 500f, 500f, 0f)]
        public void SurvivalGuardNeverDropsBelowThirtyPercent(float hit, float health, float max, float expected)
        {
            Assert.That(PrologueSurvivalGuard.Clamp(hit, health, max), Is.EqualTo(expected).Within(.001f));
        }

        [Test]
        public void PrologueComesRightAfterTheMainMenuAndTheOldTutorialLeavesTheFlow()
        {
            var scenes = EditorBuildSettings.scenes;
            int menu = System.Array.FindIndex(scenes, s => s.path == "Assets/_Project/Scenes/MainMenu.unity");
            Assert.That(menu, Is.GreaterThanOrEqualTo(0));
            Assert.That(scenes[menu + 1].path, Is.EqualTo(ScenePath));
            Assert.That(scenes[menu + 1].enabled, Is.True);
            Assert.That(scenes.Any(s => s.enabled && s.path == "Assets/_Project/Scenes/PrologueTutorial.unity"), Is.False);
        }

        [Test]
        public void MainMenuStartsTheNarrativePrologue()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Project/Scenes/MainMenu.unity");
            try
            {
                var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MainMenuUI>(true)).Single();
                Assert.That(new SerializedObject(menu).FindProperty("_tutorialScene").stringValue, Is.EqualTo("Prologue"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SavedPrologueDirectorHasEverySceneReference()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PrologueDirector>(true)).Single();
                var data = new SerializedObject(director);
                foreach (var field in new[] { "_player", "_camera", "_object", "_door1", "_door2", "_portal", "_floorTiles", "_silhouette",
                             "_chamberLight", "_swarmPrefab", "_gruntPrefab", "_heavyPrefab", "_erasedMaterial" })
                    Assert.That(data.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
                Assert.That(data.FindProperty("_arenaSpawns").arraySize, Is.GreaterThan(0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ScriptSpeakersAreDanteIcoOrTheEraser()
        {
            var speakers = PrologueScript.FusionTalk.Concat(PrologueScript.AfterFight).Concat(PrologueScript.EraserTalk)
                .Concat(PrologueScript.NexusArrival).Select(l => l.Speaker).Distinct();
            Assert.That(speakers, Is.SubsetOf(new[] { PrologueScript.Dante, PrologueScript.Ico, PrologueScript.IcoUnnamed, PrologueScript.Eraser }));
            Assert.That(PrologueScript.CrunchPanels, Has.Length.EqualTo(5));
        }
    }
}
