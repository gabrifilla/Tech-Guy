using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Builds a <see cref="NoirRunPlan"/> in the scene: colliders and navigation first, then hazards, lamps, gates and look. Every room stands
/// at its place on the map, all at once. What is seen comes from <see cref="NoirRunArt"/>.
/// </summary>
public sealed class NoirRunStage
{
    public sealed class Passage
    {
        public RunCorridor Corridor; public ManualConnectionDefinition Edge; public GameObject Exit, Entrance;
        public void SetOpen(bool open) { Exit.SetActive(!open); Entrance.SetActive(!open); }
        /// <summary>Between the gates, clear of the first one.</summary>
        public bool Contains(Vector3 position)
        {
            Vector3 local = position - Corridor.From; float along = Vector3.Dot(local, Corridor.Direction), aside = Vector3.Dot(local, Vector3.Cross(Vector3.up, Corridor.Direction));
            return along > RunMapGeometry.GateOffset + 1f && along < Corridor.Length + 2f && Mathf.Abs(aside) <= Corridor.Width * .5f;
        }
    }

    private const float SightDistance = 34f;
    private const int BuildAttempts = 8;
    private readonly GameObject[] _roots; private readonly NoirRoomEncounter[] _encounters;

    public NoirRunPlan Plan { get; }
    public Transform Root { get; }
    public IReadOnlyList<Passage> Passages { get; }
    public double NavigationMilliseconds { get; private set; }
    public NavMeshSurface Navigation { get; private set; }
    /// <summary>Null in the rooms without a fight.</summary>
    public NoirRoomEncounter Encounter(int room) => _encounters[room];
    public Vector3 EntryPoint(int room) => Plan.Rooms[room].Node.Center + Plan.Rooms[room].EntryPoint;
    /// <summary>Past the door, so it can close behind.</summary>
    public bool HasEntered(int room, Vector3 position) => Plan.Rooms[room].Shape.InHall(position - Plan.Rooms[room].Node.Center, 1f);

    /// <summary>
    /// Draws and builds the first map of the chain of <paramref name="seed"/> that is new to <paramref name="profile"/> and that Dante can
    /// walk. Null, with an error in the Console, when no try worked. Nothing is saved here.
    /// </summary>
    public static NoirRunStage BuildFresh(MetaProgressProfile profile, ulong seed, bool requested, NoirTuning tuning, PlayerActor player, Transform parent, out double drawing, out double building)
    {
        ulong asked = seed; drawing = building = 0; RunMapException failure = null; var timer = new System.Diagnostics.Stopwatch();
        for (int attempt = 0; attempt < BuildAttempts; attempt++)
        {
            try
            {
                timer.Restart(); var plan = NoirRunPlan.DrawFresh(profile, seed, tuning, requested, out bool fresh); drawing += timer.Elapsed.TotalMilliseconds; seed = plan.Seed;
                timer.Restart(); var stage = new NoirRunStage(plan, tuning, player, parent); building = timer.Elapsed.TotalMilliseconds;
                Debug.Log("Run noir: semente " + seed + (seed != asked ? " (derivada de " + asked + ")" : "") + ", " + plan.Rooms.Count + " salas, sorteio " + drawing.ToString("0") + " ms, montagem " + building.ToString("0") +
                    " ms (navegação " + stage.NavigationMilliseconds.ToString("0") + " ms)." + (fresh || requested ? "" : " Nenhum mapa inédito: esta run repete uma sequência."), parent);
                return stage;
            }
            catch (RunMapException exception) { failure = exception; Debug.LogWarning("Run noir: semente " + seed + " recusada. " + exception.Message, parent); seed = ProgressionDirector.NextMapSeed(seed); }
        }
        Debug.LogError("Run noir não montada: " + failure?.Message, parent); return null;
    }

    /// <exception cref="RunMapException">The navigation does not reach some place: draw another run.</exception>
    public NoirRunStage(NoirRunPlan plan, NoirTuning tuning, PlayerActor player, Transform parent)
    {
        Plan = plan; Root = new GameObject("Mapa do noir").transform; Root.SetParent(parent, false);
        try
        {
            BuildSolids(tuning);
            Passages = plan.Map.Corridors.Select(BuildPassage).ToList();
            _roots = new GameObject[plan.Rooms.Count]; _encounters = new NoirRoomEncounter[plan.Rooms.Count];
            foreach (var room in plan.Rooms) BuildRoom(room, tuning, player);
        }
        catch { Root.gameObject.SetActive(false); UnityEngine.Object.Destroy(Root.gameObject); throw; }
    }

    /// <summary>Only the rooms near Dante are drawn and updated; the solids and the navigation of all of them stay.</summary>
    public void ShowAround(Vector3 position, int current)
    {
        foreach (var room in Plan.Rooms)
        {
            var bounds = room.Shape.Bounds; Vector3 local = position - room.Node.Center;
            float x = Mathf.Max(0f, bounds.xMin - local.x, local.x - bounds.xMax), z = Mathf.Max(0f, bounds.yMin - local.z, local.z - bounds.yMax);
            bool near = room.Id == current || x * x + z * z < SightDistance * SightDistance; if (_roots[room.Id].activeSelf != near) _roots[room.Id].SetActive(near);
        }
    }

    // ------------------------------------------------------------------ solids

    private void BuildSolids(NoirTuning tuning)
    {
        var solids = new GameObject("Colisores").transform; solids.SetParent(Root, false); var minimum = Vector3.positiveInfinity;
        foreach (var room in Plan.Rooms)
        {
            Vector3 centre = room.Node.Center; minimum = Vector3.Min(minimum, centre + new Vector3(room.Shape.Bounds.xMin, 0f, room.Shape.Bounds.yMin));
            var arena = new GameObject(room.Id + " " + room.Data.name).transform; arena.SetParent(solids, false); arena.position = centre;
            RunMapGeometry.Floor(arena, room.Shape, null); RunMapGeometry.Walls(arena, room.Shape, centre, null);
            foreach (var cover in room.Data.covers)
            {
                var box = RunMapGeometry.Box(arena, "Cobertura", centre + cover.point + Vector3.up * cover.size.y * .5f, cover.size, null); box.transform.rotation = Quaternion.Euler(0f, cover.yaw, 0f);
                var modifier = box.AddComponent<NavMeshModifier>(); modifier.overrideArea = true; modifier.area = 1; // nobody walks on top
            }
            // As thin as in the fixed rooms: the helper stands beside it.
            foreach (var lamp in room.Data.lamps) Post(arena, "Base do poste", lamp, .2f);
            foreach (var sign in room.Data.signs) Post(arena, "Base do letreiro", sign.point, .3f);
            foreach (var hydrant in room.Data.hydrants) Post(arena, "Hidrante", hydrant, .3f);
            if (room.Data.bar is NoirRoomData.Bar bar)
            {
                Block(arena, "Balcão", bar.counter); if (bar.HasStage) Block(arena, "Palco", bar.stage);
                Post(arena, "Guincho", bar.winch.point, .4f);
            }
        }
        foreach (var corridor in Plan.Map.Corridors) RunMapGeometry.Passage(solids, corridor.From, corridor.To, null, null);
        // Dante stopped dead where the corners of four tiles met inside a room, so the tiles are large and start outside the map.
        var navigation = new GameObject("Navegação").transform; navigation.SetParent(Root, false); navigation.position = minimum - new Vector3(12f, 0f, 12f); solids.SetParent(navigation, true);
        var surface = navigation.gameObject.AddComponent<NavMeshSurface>(); surface.overrideTileSize = true; surface.tileSize = 1024;
        surface.collectObjects = CollectObjects.Children; surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms(); var timer = System.Diagnostics.Stopwatch.StartNew(); surface.BuildNavMesh(); Navigation = surface; NavigationMilliseconds = timer.Elapsed.TotalMilliseconds;
        foreach (var room in Plan.Rooms)
        {
            Vector3 centre = room.Node.Center;
            foreach (var spot in room.Data.enemies.SelectMany(g => g.spots)) Reach(EntryPoint(room.Id), centre + spot, room.Id);
            foreach (var edge in Plan.Map.Connections) if (edge.From == room.Id) Reach(EntryPoint(room.Id), EntryPoint(edge.To), room.Id);
        }
    }

    private static void Reach(Vector3 from, Vector3 to, int room)
    {
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 1f, NavMesh.AllAreas) || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            throw new RunMapException("Noir room " + room + ": nobody can walk from " + from + " to " + to + ".");
    }

    private static void Block(Transform arena, string name, in NoirRoomData.Piece piece)
    {
        var box = RunMapGeometry.Box(arena, name, arena.position + piece.point + Vector3.up * piece.size.y * .5f, piece.size, null); box.transform.rotation = Quaternion.Euler(0f, piece.yaw, 0f);
        var modifier = box.AddComponent<NavMeshModifier>(); modifier.overrideArea = true; modifier.area = 1;
    }

    private static void Post(Transform arena, string name, Vector3 at, float radius)
    {
        var post = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") }; post.transform.SetParent(arena, false); post.transform.localPosition = at;
        var collider = post.AddComponent<CapsuleCollider>(); collider.radius = radius; collider.height = 3f; collider.center = Vector3.up * 1.5f;
    }

    // ------------------------------------------------------------------ passages

    private Passage BuildPassage(RunCorridor corridor)
    {
        var root = new GameObject("Passagem " + corridor.EdgeId).transform; root.SetParent(Root, false);
        var look = new GameObject("Arte da passagem").transform; look.SetParent(root, false); look.SetPositionAndRotation((corridor.From + corridor.To) * .5f, Quaternion.LookRotation(corridor.Direction));
        NoirRunArt.DressPassage(look, corridor.Width, corridor.Length);
        var edge = Plan.Map.Connections.Find(e => e.Id == corridor.EdgeId);
        return new Passage
        {
            Corridor = corridor, Edge = edge,
            Exit = Gate(corridor.From + corridor.Direction * RunMapGeometry.GateOffset, edge.From, -corridor.Direction), Entrance = Gate(corridor.To - corridor.Direction * RunMapGeometry.GateOffset, edge.To, corridor.Direction)
        };

        GameObject Gate(Vector3 foot, int room, Vector3 inward)
        {
            var across = Vector3.Cross(Vector3.up, corridor.Direction); var gate = new GameObject("Portão"); gate.transform.SetParent(root, false); gate.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(corridor.Direction));
            RunMapGeometry.Gate(gate.transform, foot, across, null);
            // The door of the bar is the same barrier with another look.
            if (Plan.Rooms[room].Data.bar != null) NoirPropLook.BarDoor(gate.transform, corridor.Width, inward); else NoirRunArt.DressGate(gate.transform, corridor.Width, RunMapGeometry.GateThickness);
            return gate;
        }
    }

    // ------------------------------------------------------------------ rooms

    private void BuildRoom(NoirRunRoom room, NoirTuning tuning, PlayerActor player)
    {
        // Off while it is set up: the encounter reads its data as soon as it wakes.
        var data = room.Data; var go = new GameObject(room.Id + " " + data.name); go.SetActive(false); _roots[room.Id] = go;
        var root = go.transform; root.SetParent(Root, false); root.position = room.Node.Center;
        var lamps = data.lamps.Select((point, i) =>
        {
            var lamp = new GameObject("Poste " + (i + 1)).AddComponent<NoirLamp>(); lamp.transform.SetParent(root, false); lamp.transform.localPosition = point;
            lamp.Configure(tuning.lampRadius); lamp.gameObject.AddComponent<NoirLampVisual>().Configure(lamp); return lamp;
        }).ToArray();
        var hazards = new List<MonoBehaviour>();
        foreach (var p in data.puddles) hazards.Add(NoirRoomArt.Puddle(root, p.point, p.yaw, p.width, p.length, p.startOffset));
        foreach (var track in data.trams)
        {
            var tram = new GameObject("Bonde").AddComponent<NoirTram>(); tram.transform.SetParent(root, false); tram.transform.localPosition = track.point; tram.transform.localRotation = Quaternion.Euler(0f, track.yaw, 0f);
            tram.Configure(tuning, track.length, track.firstWarning, track.interval); tram.gameObject.AddComponent<NoirTramLook>().Configure(tram); hazards.Add(tram);
        }
        foreach (var item in data.signs)
        {
            var sign = new GameObject("Letreiro").AddComponent<NoirSign>(); sign.transform.SetParent(root, false); sign.transform.localPosition = item.point;
            sign.ConfigureDrawn(tuning, item.landing); sign.gameObject.AddComponent<NoirSignLook>().Configure(sign); hazards.Add(sign);
        }
        foreach (var at in data.hydrants) { var hydrant = Prop<NoirHydrant>("Hidrante", at, 0f); hydrant.Configure(tuning); hydrant.gameObject.AddComponent<NoirHydrantLook>().Configure(hydrant); }
        foreach (var piece in data.cars) { var car = Prop<NoirCar>("Carro", piece.point, piece.yaw); car.Configure(tuning); car.gameObject.AddComponent<NoirCarLook>().Configure(car); }
        if (data.bar != null)
        {
            var chandelier = Prop<NoirChandelier>("Lustre", data.bar.winch.point, data.bar.winch.yaw); chandelier.Configure(tuning, data.bar.chandelier.point - data.bar.winch.point, data.bar.chandelier.size.y);
            chandelier.gameObject.AddComponent<NoirChandelierLook>().Configure(chandelier);
            var tables = Prop<NoirBarTables>("Mesas", Vector3.zero, 0f); tables.Configure(data.bar.tables); tables.gameObject.AddComponent<NoirBarTablesLook>().Configure(tables);
        }
        var art = NoirRunArt.DressRoom(root, room.Shape, data, tuning.tram.width);
        if (room.IsFight) { var encounter = _encounters[room.Id] = go.AddComponent<NoirRoomEncounter>(); encounter.ConfigureDrawn(player, tuning, data, lamps, hazards.ToArray(), art); }
        go.SetActive(true);

        T Prop<T>(string label, Vector3 at, float yaw) where T : MonoBehaviour
        {
            var prop = new GameObject(label).AddComponent<T>(); prop.transform.SetParent(root, false); prop.transform.localPosition = at; prop.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); hazards.Add(prop); return prop;
        }
    }
}
