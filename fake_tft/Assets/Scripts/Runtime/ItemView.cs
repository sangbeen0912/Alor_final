using System;
using System.Linq;
using TftPrototype.Core;
using UnityEngine;

namespace TftPrototype.Runtime
{
    public sealed partial class PrototypeGame
    {
        private FieldPoint currentPointer;
        private ItemDefinition hoveredEquipment;
        private string TraitDescription(TraitSummary active)
        {
            var t=session.Rules.Traits[active.Id];int tier=active.Tier;
            if(active.Id=="Guard")return "체력 +"+(t.HealthPerTier*tier*100).ToString("F0")+"% · 시작 보호막 "+(t.ShieldPerTier*tier*100).ToString("F0")+"%";
            if(active.Id=="Striker")return "공격력 +"+(t.AttackPerTier*tier*100).ToString("F0")+"%\n3회마다 추가 피해 "+(t.BurstAttackPerTier*tier*100).ToString("F0")+"%";
            return "공속 +"+(t.AttackSpeedPerTier*tier*100).ToString("F0")+"% · 거리당 피해 +"+(t.DistanceAmpPerTier*tier*100).ToString("F0")+"%";
        }
        private void DrawItemIcon(Rect rect,ItemDefinition item,bool highlighted=false)
        {
            Color color=item.GrantedTrait!=null?new Color(.73f,.48f,.9f):item.Component?new Color(.60f,.67f,.73f):Gold;
            Fill(rect,highlighted?new Color(.15f,.17f,.19f):Ink);Border(rect,highlighted?Ally:color);
            Label(rect,item.Icon,new GUIStyle(centered){fontSize=rect.width<20?9:19},color);
        }
        private void DrawEquipment(Vector2 point,ItemDefinition[] items)
        {
            for(int i=0;i<items.Length;i++)
            {
                Rect rect=new Rect(point.x+27,point.y-21+i*15,13,13);DrawItemIcon(rect,items[i]);
                if(rect.Contains(VectorOf(currentPointer)))hoveredEquipment=items[i];
            }
        }
        private void DrawItems(GameState state,FieldPoint pointer)
        {
            int count=state.ItemInventory.Count(x=>x!=0);
            Label(new Rect(40,470,244,26),"아이템   "+count+" / "+ItemSystem.InventorySize,small,Muted);
            ItemDefinition hovered=hoveredEquipment;
            int hoverSlot=FieldLayout.ItemAt(pointer);
            for(int slot=0;slot<state.ItemInventory.Length;slot++)
            {
                int id=state.ItemInventory[slot];Rect rect=RectOf(FieldLayout.ItemSlot(slot));
                if(id==0){if(itemDrag.Active){Fill(rect,Ink);Border(rect,new Color(.13f,.17f,.20f));}continue;}
                var definition=session.Rules.Items.Definitions[state.Items[id].DefinitionId];
                Color old=GUI.color;if(itemDrag.ItemId==id)GUI.color=new Color(1,1,1,.22f);
                DrawItemIcon(rect,definition,hoverSlot==slot);GUI.color=old;
                if(hoverSlot==slot)hovered=definition;
            }
            if(state.PendingItems.Count>0)Label(new Rect(40,750,270,24),"보상 대기 "+state.PendingItems.Count+"개 · 빈칸이 생기면 수령",new GUIStyle(small){fontSize=12},Gold);
            if(settings)return;
            ItemDefinition incoming=null;
            if(itemDrag.Active&&state.Items.ContainsKey(itemDrag.ItemId))
                incoming=session.Rules.Items.Definitions[state.Items[itemDrag.ItemId].DefinitionId];
            string preview=null;
            if(incoming!=null)
            {
                string result;
                if(hovered!=null&&session.Rules.Items.TryRecipe(incoming.Id,hovered.Id,out result))preview=result;
                int tile=FieldLayout.TileAt(pointer),bench=FieldLayout.BenchAt(pointer);
                int unit=tile>=0?state.Board[tile]:bench>=0?state.Bench[bench]:0;
                if(unit!=0)foreach(int item in state.Units[unit].Equipment)
                    if(session.Rules.Items.TryRecipe(incoming.Id,state.Items[item].DefinitionId,out result)){preview=result;break;}
                hovered=preview==null?incoming:session.Rules.Items.Definitions[preview];
            }
            if(hovered==null)return;
            Fill(new Rect(1250,250,318,280),Ink);Border(new Rect(1250,250,318,280),Gold);
            Label(new Rect(1270,266,278,32),(preview==null?"":"조합 → ")+hovered.Name,text,Gold);
            Label(new Rect(1270,310,278,138),hovered.Description,new GUIStyle(text){fontSize=16,wordWrap=true,alignment=TextAnchor.UpperLeft});
            Label(new Rect(1270,458,278,24),"시험용 효과 · 기물당 최대 3개",small,Muted);
            Label(new Rect(1270,490,278,26),incoming!=null?"기물: 장착 / 보관함 재료: 조합":"좌클릭을 누른 채 드래그",new GUIStyle(small){fontSize=13},Muted);
        }
    }
}
