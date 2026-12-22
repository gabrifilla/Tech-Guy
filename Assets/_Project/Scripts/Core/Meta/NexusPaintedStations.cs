using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Etapa 5N · N3 (15/11/2026): the Nexus stations (pedestals, gate, dummy, archive, cabinet, terminal) wear the painting of
/// the room they stand in, projected exactly like the room's floor and walls, so they stop reading as gray boxes over the
/// art. It runs one frame after the scene starts because the cabinet and the terminal build their parts in Start.
/// What carries state, glows or moves stays 3D: text labels, the weapon models, emissive or unlit parts (portal rings,
/// status lights, the active terminal screen), the cabinet's artifacts and anything that belongs to a character.
/// Only shared materials of scene instances are swapped; no asset is changed.
/// </summary>
public sealed class NexusPaintedStations : MonoBehaviour
{
    [System.Serializable]
    public struct RoomPainting
    {
        public NexusRoom Room;
        public Material Painting;
    }

    [SerializeField] private RoomPainting[] _rooms = new RoomPainting[0];
    [SerializeField] private Transform[] _stations = new Transform[0];
    [Tooltip("A renderer stays 3D when its own name or one of its parents' names contains any of these.")]
    [SerializeField] private string[] _keep3D = { "Weapon display", "artefato", "screen", "Label", "indicator", "Figure", "Desconhecido" };

    public int PaintedCount { get; private set; }
    public bool Applied { get; private set; }

    public void Configure(RoomPainting[] rooms, Transform[] stations)
    { _rooms = rooms ?? new RoomPainting[0]; _stations = stations ?? new Transform[0]; }

    private IEnumerator Start()
    {
        yield return null; // the cabinet and the terminal build their parts in their own Start
        Apply();
    }

    public void Apply()
    {
        PaintedCount = 0;
        var renderers = new List<MeshRenderer>();
        foreach (var station in _stations)
        {
            if (!station) continue;
            station.GetComponentsInChildren(false, renderers);
            foreach (var renderer in renderers)
            {
                if (!ShouldPaint(renderer)) continue;
                var painting = PaintingFor(renderer.bounds.center);
                if (!painting) continue;
                var shared = renderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++) shared[i] = painting;
                renderer.sharedMaterials = shared;
                PaintedCount++;
            }
        }
        Applied = true;
    }

    /// <summary>The painting of the room that holds the point; a passage between rooms takes the nearest room's.</summary>
    private Material PaintingFor(Vector3 point)
    {
        Material nearest = null; float best = float.PositiveInfinity;
        foreach (var entry in _rooms)
        {
            if (!entry.Room || !entry.Painting) continue;
            if (entry.Room.Contains(point, .5f)) return entry.Painting;
            float distance = Vector3.ProjectOnPlane(point - entry.Room.transform.position, Vector3.up).sqrMagnitude;
            if (distance < best) { best = distance; nearest = entry.Painting; }
        }
        return nearest;
    }

    private bool ShouldPaint(MeshRenderer renderer)
    {
        if (!renderer.enabled || renderer.GetComponent<TextMesh>()) return false;
        if (renderer.GetComponentInParent<Actor>()) return false;
        if (renderer.GetComponentInParent<NexusRoom>()) return false; // the room surfaces already carry the painting
        // Station roots themselves are not name-checked ("Armário de Artefatos" would match "artefato").
        for (var t = renderer.transform; t && System.Array.IndexOf(_stations, t) < 0; t = t.parent)
            foreach (var keep in _keep3D)
                if (!string.IsNullOrEmpty(keep) && t.name.IndexOf(keep, System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        foreach (var material in renderer.sharedMaterials)
        {
            if (!material) return false;
            // Only plain lit surfaces become painting; unlit and emissive parts are the glows and status lights.
            if (material.shader.name != "Universal Render Pipeline/Lit") return false;
            if (material.IsKeywordEnabled("_EMISSION")) return false;
        }
        return true;
    }
}
