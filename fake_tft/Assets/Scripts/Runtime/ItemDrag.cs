using TftPrototype.Core;

namespace TftPrototype.Runtime
{
    public sealed class ItemDrag
    {
        public int ItemId {get;private set;}
        public int Version {get;private set;}
        public bool Active {get{return ItemId!=0;}}
        public bool Begin(GameState state,int slot)
        {
            if(Active||state.Phase!=GamePhase.Preparation||slot<0||slot>=state.ItemInventory.Length||state.ItemInventory[slot]==0)return false;
            ItemId=state.ItemInventory[slot];Version=state.Version;return true;
        }
        public CommandResult Release(GameSession session,FieldPoint pointer)
        {
            if(!Active)return null;
            int id=ItemId,version=Version;Cancel();var state=session.Snapshot;
            int tile=FieldLayout.TileAt(pointer),bench=FieldLayout.BenchAt(pointer),slot=FieldLayout.ItemAt(pointer);
            int unit=tile>=0?state.Board[tile]:bench>=0?state.Bench[bench]:0;
            if(unit!=0)return session.EquipItem(id,unit,version);
            if(slot<0||state.ItemInventory[slot]==id)return null;
            return state.ItemInventory[slot]==0?session.MoveInventoryItem(id,slot,version):session.CraftItems(id,state.ItemInventory[slot],version);
        }
        public void Cancel(){ItemId=0;Version=0;}
    }
}
