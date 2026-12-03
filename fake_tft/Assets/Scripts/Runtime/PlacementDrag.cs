using System;
using TftPrototype.Core;

namespace TftPrototype.Runtime
{
    // No state mutation on pickup. Commit exactly once when the left button is released.
    public sealed class PlacementDrag
    {
        public int UnitId { get; private set; }
        public int Version { get; private set; }
        public bool Active { get { return UnitId != 0; } }
        public bool Begin(GameState state, int unitId)
        {
            if (Active || state.Phase != GamePhase.Preparation || unitId == 0 ||
                !state.Units.ContainsKey(unitId) ||
                (Array.IndexOf(state.Board, unitId) < 0 && Array.IndexOf(state.Bench, unitId) < 0)) return false;
            UnitId = unitId; Version = state.Version; return true;
        }
        public CommandResult Release(GameSession session, FieldPoint pointer)
        {
            if (!Active) return null;
            int id = UnitId, version = Version; Cancel();
            if (FieldLayout.SellArea.Contains(pointer)) return session.Sell(id, version);
            int tile = FieldLayout.TileAt(pointer);
            if (tile >= 0) return session.Move(id, true, tile, version);
            int bench = FieldLayout.BenchAt(pointer);
            if (bench >= 0) return session.Move(id, false, bench, version);
            return null;
        }
        public void Cancel() { UnitId = 0; Version = 0; }
    }
}
