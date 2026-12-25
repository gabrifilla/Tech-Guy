using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Universe 1 look on the generated rooms: drawing only, and gone with the run.</summary>
    public sealed class ServerCoreRoomArtPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private const string ContentPath = "Assets/_Project/ScriptableObjects/Run/FirstSectorContent.asset";
        private static readonly FieldInfo StyleField = typeof(FirstSectorContentDefinition).GetField("_roomStyle", BindingFlags.Instance | BindingFlags.NonPublic);
        private FirstSectorContentDefinition _content; private ServerCoreStyle _style; private int _oldWeapon; private bool _hadWeapon, _hadSerene, _oldSerene;
        private ProgressionDirector _director; private PlayerActor _player; private RunBoons _run;

        [SetUp] public void Setup()
        {
            _content = AssetDatabase.LoadAssetAtPath<FirstSectorContentDefinition>(ContentPath); _style = _content.RoomStyle;
            _hadWeapon = PlayerPrefs.HasKey(WeaponLoadout.PreferenceKey); _oldWeapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0); PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0);
            _hadSerene = EditorPrefs.HasKey(ProgressionDirector.ForceSereneRoomPrefKey); _oldSerene = EditorPrefs.GetBool(ProgressionDirector.ForceSereneRoomPrefKey, false);
        }

        [TearDown] public void Teardown()
        {
            StyleField.SetValue(_content, _style); Time.timeScale = 1f; SessionState.EraseString(RunSeedSource.NextEditorSeedKey);
            if (_hadWeapon) PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, _oldWeapon); else PlayerPrefs.DeleteKey(WeaponLoadout.PreferenceKey);
            if (_hadSerene) EditorPrefs.SetBool(ProgressionDirector.ForceSereneRoomPrefKey, _oldSerene); else EditorPrefs.DeleteKey(ProgressionDirector.ForceSereneRoomPrefKey);
        }

        private IEnumerator Load(string seed)
        {
            SessionState.SetString(RunSeedSource.NextEditorSeedKey, seed);
            yield return SceneManager.LoadSceneAsync("FirstSector");
            for (int i = 0; i < 6; i++) yield return null;
            _director = Object.FindFirstObjectByType<ProgressionDirector>(); _player = Object.FindFirstObjectByType<PlayerActor>();
            _run = _player.GetComponent<RunBoons>(); _player.AddDamageImmunity(_director);
        }

        [UnityTest] public IEnumerator StyleAddsNoColliderKeepsNavigationAndLeavesNoFogBehind()
        {
            var colliders = new List<string>[2]; var vertices = new Vector3[2][]; var indices = new int[2][];
            for (int pass = 0; pass < 2; pass++)
            {
                StyleField.SetValue(_content, pass == 0 ? null : _style);
                yield return Load("101");
                var art = _director.ManualEnvironment.RoomArt;
                Assert.AreEqual(pass == 1, art && art.IsBuilt);
                colliders[pass] = _director.ManualEnvironment.GeometryRoot.GetComponentsInChildren<Collider>(true)
                    .Select(c => c.name + c.bounds.center.ToString("F3") + c.bounds.size.ToString("F3")).ToList();
                var mesh = NavMesh.CalculateTriangulation(); vertices[pass] = mesh.vertices; indices[pass] = mesh.indices;
                if (pass == 0) { Assert.IsFalse(RenderSettings.fog); continue; }
                Assert.IsTrue(RenderSettings.fog);
                Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true));
                var rooms = _director.ManualSession.Route.Nodes;
                Assert.IsTrue(rooms.All(n => art.LandmarkOf(n.Id).HasValue), "Every room has a landmark.");
                Assert.GreaterOrEqual(rooms.Select(n => art.LandmarkOf(n.Id)).Distinct().Count(), 7);
                var environment = _director.ManualEnvironment;
                foreach (var node in rooms) // no landmark on walkable floor, the room's own or a neighbour's
                {
                    var landmark = art.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Marco") && t.IsChildOf(art.RoomRoot(node.Id)));
                    foreach (var other in rooms) Assert.IsFalse(environment.NodeShape(other.Id).Contains(landmark.position - other.Center), "Landmark of " + node.Id + " on the floor of " + other.Id);
                }
                Debug.Log("SERVER_CORE_ART ms=" + art.LastBuildMilliseconds.ToString("F0") + " vertices=" + art.VertexCount + " renderers=" + art.GetComponentsInChildren<Renderer>(true).Length);
            }
            CollectionAssert.AreEqual(colliders[0], colliders[1]);
            CollectionAssert.AreEqual(indices[0], indices[1]); CollectionAssert.AreEqual(vertices[0], vertices[1]);
            // The Nexus shares the style of Universe 1, fog included, so the leak is looked for in the main menu, whose fog is exponential.
            yield return SceneManager.LoadSceneAsync("MainMenu"); yield return null;
            Assert.AreEqual(FogMode.ExponentialSquared, RenderSettings.fogMode, "The next scene does not inherit the fog.");
            Assert.AreNotEqual(_style.Fog, RenderSettings.fogColor); Assert.AreNotEqual(_style.Sky, RenderSettings.ambientSkyColor);
        }

        // ---------------------------------------------------------------- review captures (run by name)
        private static readonly string Folder = Path.GetFullPath("Temp/Universo1");

        [Explicit("Capturas de revisão em Temp/Universo1; rodar pelo nome")]
        [UnityTest, Timeout(600000)] public IEnumerator CaptureRoute([Values("101", "7", "63")] string seed)
        {
            Directory.CreateDirectory(Folder); EditorPrefs.SetBool(ProgressionDirector.ForceSereneRoomPrefKey, true);
            yield return Load(seed);
            var session = _director.ManualSession; var environment = _director.ManualEnvironment; var art = environment.RoomArt;
            Overview(seed);
            var special = new[] { _director.ManualShopNode }.Concat(session.Route.Nodes.Where(n => n.IsSerene).Select(n => n.Id)).ToArray();
            var path = session.Route.Paths.OrderByDescending(p => p.Count(special.Contains)).First();
            yield return Shot(seed, path[0], "inicio", art);
            foreach (int id in path.Skip(1))
            {
                var edge = session.Route.Connections.First(c => c.From == session.CurrentNode && c.To == id);
                Assert.IsTrue(_director.TryCommitDestination(session.Id, id));
                var corridor = ProceduralRunGeometryPlan.Create(session.Route)[edge.Id];
                Warp(CorridorEventPlan.Anchor(corridor)); yield return new WaitForSeconds(.5f); yield return Shot(seed, id, "corredor", art);
                var node = session.Route.Node(id);
                Warp(node.Center); Assert.IsTrue(_director.TryEnterNode(session.Id, id)); yield return new WaitForSeconds(1.4f);
                string kind = node.IsShop ? "loja" : node.IsSerene ? "serena" : node.Kind.ToString();
                yield return Shot(seed, id, kind + "-" + environment.NodeShape(id).Family, art);
                var exit = session.Route.Connections.FirstOrDefault(c => c.From == id);
                if (exit != null) { Warp(ProceduralRunGeometryPlan.Create(session.Route)[exit.Id][0] + Vector3.back * 3f); yield return new WaitForSeconds(.6f); yield return Shot(seed, id, "saida", art); }
                if (session.Phase == RunPhase.RepairPending) { _director.TryResolveRepair(session.Id, id, false); yield return null; }
                if (node.Kind == ManualNodeKind.Boss) break;
                if (session.Phase == RunPhase.Encounter) yield return Clear(id);
            }
        }

        [Explicit("Medição antes/depois na mesma sala cheia; rodar pelo nome")]
        [UnityTest, Timeout(600000)] public IEnumerator MeasureFullRoom()
        {
            Directory.CreateDirectory(Folder); var report = new List<string>(); int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            try
            {
                for (int pass = 0; pass < 4; pass++) // ABBA
                {
                    bool styled = pass == 1 || pass == 2; StyleField.SetValue(_content, styled ? _style : null);
                    yield return Load("101"); var session = _director.ManualSession;
                    Assert.IsTrue(_director.TryCommitDestination(session.Id, 1)); Warp(session.Route.Node(1).Center); Assert.IsTrue(_director.TryEnterNode(session.Id, 1));
                    yield return new WaitForSeconds(2f);
                    var times = new List<float>(); var batches = new List<int>(); var draws = new List<int>();
                    for (int i = 0; i < 400; i++) { yield return null; times.Add(Time.unscaledDeltaTime * 1000f); batches.Add(UnityStats.drawCalls); draws.Add(UnityStats.setPassCalls); }
                    times.Sort(); batches.Sort(); draws.Sort(); var art = _director.ManualEnvironment.RoomArt;
                    report.Add((styled ? "com estilo" : "sem estilo") + " inimigos=" + _director.ManualEnemiesRemaining + " mediana=" + times[200].ToString("F2") + "ms p95=" + times[380].ToString("F2") + "ms drawcalls=" + batches[200] + " setpass=" + draws[200] +
                        " navmesh=" + _director.ManualEnvironment.LastNavigationBuildMilliseconds.ToString("F0") + "ms arte=" + (art ? art.LastBuildMilliseconds.ToString("F0") : "0") + "ms");
                }
            }
            finally { QualitySettings.vSyncCount = vsync; Application.targetFrameRate = rate; }
            File.WriteAllLines(Path.Combine(Folder, "medicao.txt"), report);
        }

        private void Warp(Vector3 point)
        { if (NavMesh.SamplePosition(point, out var hit, 4f, NavMesh.AllAreas)) _player.GetComponent<NavMeshAgent>().Warp(hit.position); }

        private IEnumerator Clear(int node)
        {
            var session = _director.ManualSession; float deadline = Time.realtimeSinceStartup + 6f;
            while (session.Phase == RunPhase.Encounter)
            {
                foreach (var enemy in _director.GetComponentsInChildren<Actor>())
                { enemy.transform.rotation = Quaternion.LookRotation(enemy.transform.position - _player.transform.position + new Vector3(.01f, 0f, .01f)); enemy.TakeDamage(1000000f); }
                Assert.Less(Time.realtimeSinceStartup, deadline, "room " + node); yield return null;
            }
            while (session.Phase == RunPhase.RewardPending)
            {
                yield return null; yield return null;
                if (!_run.IsChoosing) Assert.IsTrue(_director.TryOpenManualReward(session.Id, node, session.RewardOrdinal));
                Assert.IsTrue(_run.Choose(0));
            }
            yield return null;
            while (_run.IsChoosing && _run.IsBonusChoice) { yield return null; Assert.IsTrue(_run.Choose(0)); yield return null; }
        }

        private IEnumerator Shot(string seed, int node, string label, ServerCoreRoomArt art)
        {
            for (int i = 0; i < 14; i++) yield return null;
            Render(Camera.main, seed + "-" + node.ToString("00") + "-" + label + "-" + (label == "corredor" ? "" : art.LandmarkOf(node).ToString()));
        }

        private static void Render(Camera camera, string name)
        {
            var target = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32); var old = camera.targetTexture;
            camera.targetTexture = target; camera.Render(); camera.targetTexture = old;
            var active = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply(); RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG()); Object.Destroy(image); RenderTexture.ReleaseTemporary(target);
        }

        private void Overview(string seed)
        {
            var art = _director.ManualEnvironment.RoomArt; var hidden = new List<GameObject>();
            foreach (Transform child in art.transform) if (!child.gameObject.activeSelf) { hidden.Add(child.gameObject); child.gameObject.SetActive(true); }
            bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var nodes = _director.ManualSession.Route.Nodes; float minZ = nodes.Min(n => n.Center.z), maxZ = nodes.Max(n => n.Center.z); int parts = 4;
            var camera = new GameObject("Vista geral").AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = (maxZ - minZ + 60) / parts * .42f; camera.farClipPlane = 400; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.transform.rotation = Quaternion.Euler(55, 0, 0);
            for (int i = 0; i < parts; i++)
            {
                var focus = new Vector3(nodes.Average(n => n.Center.x), 0, Mathf.Lerp(minZ - 10, maxZ + 10, (i + .5f) / parts));
                camera.transform.position = focus - camera.transform.forward * 150; Render(camera, seed + "-geral-" + i);
            }
            Object.Destroy(camera.gameObject); RenderSettings.fog = fog; foreach (var go in hidden) go.SetActive(false);
        }
    }
}
