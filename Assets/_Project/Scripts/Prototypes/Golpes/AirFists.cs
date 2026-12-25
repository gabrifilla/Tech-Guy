#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>Soco de Ar: fists that leave a blow, cross enemies and stop at walls.</summary>
internal sealed class AirFists
{
    private sealed class Fist
    {
        public int Id; public GolpeAttack Attack; public Vector3 Position, Direction;
        public float Multiplier, Width, Speed, Left, Drag; public bool Ended;
    }
    private static Collider[] _found = new Collider[64];
    // Skin: a fist always stops short of the wall, or the next ray would start inside it and see nothing.
    private const float Height = 1f, Skin = .05f;

    private readonly List<Fist> _fists = new List<Fist>();
    private readonly Stack<Fist> _spare = new Stack<Fist>();
    private readonly GolpeSignals _signals;
    private readonly PlantedCharges _charges;
    private readonly GolpePushes _pushes;
    private readonly AsuraTargetScanner _scanner = new AsuraTargetScanner();
    private int _nextId;

    public AirFists(GolpeSignals signals, PlantedCharges charges, GolpePushes pushes)
    {
        _signals = signals; _charges = charges; _pushes = pushes;
        signals.ReadFist = (int id, out Vector3 position) =>
        { foreach (var fist in _fists) if (fist.Id == id && !fist.Ended) { position = fist.Position; return true; } position = default; return false; };
    }

    public int Count => _fists.Count;

    public void Throw(GolpeAttack attack, GolpeRow row, int count, float multiplier, Vector3 feet, Vector3 forward)
    {
        for (int i = 0; i < count; i++)
        {
            // Straight ahead first, then one to each side: a fan of 3, or a full circle of 8.
            float angle = row.spread * ((i + 1) / 2) * (i % 2 == 1 ? 1f : -1f);
            var fist = _spare.Count > 0 ? _spare.Pop() : new Fist();
            fist.Id = ++_nextId; fist.Attack = attack; fist.Direction = Quaternion.AngleAxis(angle, Vector3.up) * forward; fist.Ended = false;
            fist.Position = feet + Vector3.up * Height; fist.Multiplier = multiplier; fist.Left = row.range;
            fist.Width = attack.Weight.FistWidth; fist.Speed = attack.Weight.FistSpeed; fist.Drag = attack.Weight.Drag;
            attack.Hold(); _fists.Add(fist);
            _signals.Raise(new AirFistBorn(fist.Id, attack.Slot, fist.Position, fist.Direction, fist.Width, fist.Speed, row.range, attack.Weight.Heavy));
        }
    }

    public void Tick(float delta, GolpesTuning tuning)
    {
        for (int i = 0; i < _fists.Count; i++) if (!_fists[i].Ended) Advance(_fists[i], delta, tuning);
        Sweep();
    }

    public void Clear()
    {
        for (int i = 0; i < _fists.Count; i++) if (!_fists[i].Ended) End(_fists[i], AirFistEndReason.Cancelled);
    }

    // Ended fists leave the list only here, so a Clear in the middle of a tick is safe.
    public void Sweep()
    {
        for (int i = _fists.Count - 1; i >= 0; i--)
            if (_fists[i].Ended) { _fists[i].Attack = null; _spare.Push(_fists[i]); _fists.RemoveAt(i); }
    }

    private void Advance(Fist fist, float delta, GolpesTuning tuning)
    {
        if (!fist.Attack.Live) { End(fist, AirFistEndReason.Cancelled); return; }
        float wanted = Mathf.Min(fist.Speed * delta, fist.Left), clear = GolpeWalls.Clear(fist.Position, fist.Direction, wanted + Skin);
        bool wall = clear < wanted + Skin - .0001f; float step = wall ? Mathf.Max(0f, clear - Skin) : wanted;
        Vector3 from = fist.Position, half = new Vector3(fist.Width * .5f, 1.2f, step * .5f + .3f);
        fist.Position += fist.Direction * step; fist.Left -= step;
        int count; Vector3 center = from + fist.Direction * (step * .5f); var turn = Quaternion.LookRotation(fist.Direction);
        while ((count = Physics.OverlapBoxNonAlloc(center, half, _found, turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)) == _found.Length)
            _found = new Collider[_found.Length * 2];
        for (int i = 0; i < count && !fist.Ended; i++)
        {
            var enemy = _found[i].GetComponentInParent<Actor>();
            if (!AsuraTargetScanner.IsTarget(enemy) || fist.Attack.FistDone.Contains(enemy)) continue;
            Vector3 chest = enemy.transform.position; chest.y = from.y;
            if (!_scanner.HasLine(from, chest) || !fist.Attack.TakeFistHit()) continue;
            fist.Attack.FistDone.Add(enemy);
            fist.Attack.StrikeWithFist(enemy, fist.Multiplier, fist.Direction);
            _signals.Raise(new AirFistHit(fist.Id, enemy, chest, fist.Direction));
            if (fist.Ended) return;
            _pushes.Add(enemy, fist.Direction, fist.Drag, fist.Drag / fist.Speed, tuning.pushOnHeavy);
            _charges.Plant(fist.Attack, enemy, fist.Attack.ChargesPerFist, tuning);
        }
        if (fist.Ended) return;
        if (wall) End(fist, AirFistEndReason.Wall); else if (fist.Left <= .0001f) End(fist, AirFistEndReason.Range);
    }

    private void End(Fist fist, AirFistEndReason reason)
    {
        fist.Ended = true; fist.Attack.Release();
        _signals.Raise(new AirFistEnd(fist.Id, fist.Position, reason));
    }
}
#endif
