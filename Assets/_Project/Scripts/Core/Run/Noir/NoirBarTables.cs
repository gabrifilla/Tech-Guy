using System;
using UnityEngine;

/// <summary>Tables of the bar. They stop nobody: one breaks as soon as somebody touches it or a blow of any kind reaches it. Whole again in a new fight.</summary>
public sealed class NoirBarTables : MonoBehaviour, IRoomHazard, INoirStrikable
{
    private const float LookSeconds = .05f, Touch = .2f;
    private static readonly Collider[] Overlaps = new Collider[16];
    private NoirRoomData.Piece[] _tables = Array.Empty<NoirRoomData.Piece>();
    private bool[] _broken = Array.Empty<bool>();
    private float _wait;

    public int Count => _tables.Length;
    public bool IsBroken(int table) => _broken[table];
    public NoirRoomData.Piece Table(int table) => _tables[table];
    public bool Powered { get; private set; }
    public event Action<int> Broke;
    public event Action Restored;

    public void Configure(NoirRoomData.Piece[] tables) { _tables = tables; _broken = new bool[tables.Length]; }

    public void SetPowered(bool powered)
    {
        Powered = powered; if (!powered) return;
        Array.Clear(_broken, 0, _broken.Length); Restored?.Invoke();
    }

    public void Blow(in GauntletStrikeArea area, NoirBlowSource source)
    { for (int i = 0; i < _tables.Length; i++) if (area.Contains(At(i), Radius(i))) Break(i); }

    // After the fight too: walking over a table always breaks it.
    private void Update()
    {
        if ((_wait -= Time.deltaTime) > 0f || Time.timeScale <= 0f) return;
        _wait = LookSeconds;
        for (int i = 0; i < _tables.Length; i++)
        {
            if (_broken[i]) continue;
            int count = Physics.OverlapSphereNonAlloc(At(i) + Vector3.up * .6f, Radius(i) + Touch, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < count; k++) { var actor = Overlaps[k].GetComponentInParent<Actor>(); if (actor && !actor.IsDead) { Break(i); break; } }
        }
    }

    private Vector3 At(int table) => transform.TransformPoint(_tables[table].point);
    private float Radius(int table) => _tables[table].size.x * .5f;
    private void Break(int table) { if (_broken[table]) return; _broken[table] = true; Broke?.Invoke(table); }
}
