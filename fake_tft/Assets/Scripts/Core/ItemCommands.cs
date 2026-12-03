using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    public sealed partial class GameSession
    {
        public CommandResult MoveInventoryItem(int itemId,int destination,int version)
        {
            return Execute(version,"Move inventory item "+itemId,s=>{
                int source=Array.IndexOf(s.ItemInventory,itemId);
                Require(itemId>0&&source>=0,"Item is not in inventory.");
                Require(destination>=0&&destination<s.ItemInventory.Length,"Invalid item destination.");
                int other=s.ItemInventory[destination];s.ItemInventory[destination]=itemId;s.ItemInventory[source]=other;
            });
        }
        public CommandResult CraftItems(int first,int second,int version)
        {
            return Execute(version,"Craft items "+first+" + "+second,s=>{
                int a=Array.IndexOf(s.ItemInventory,first),b=Array.IndexOf(s.ItemInventory,second);
                Require(first>0&&second>0&&first!=second&&a>=0&&b>=0,"Use two different inventory items.");
                int result=ItemSystem.Combine(Rules,s,first,second);
                s.ItemInventory[a]=result;s.ItemInventory[b]=0;
            });
        }
        public CommandResult EquipItem(int itemId,int unitId,int version)
        {
            return Execute(version,"Equip item "+itemId+" on unit "+unitId,s=>{
                int slot=Array.IndexOf(s.ItemInventory,itemId);
                Require(itemId>0&&slot>=0&&s.Items.ContainsKey(itemId),"Item is not in inventory.");
                Require(s.Units.ContainsKey(unitId),"Unit no longer exists.");
                var unit=s.Units[unitId];var incoming=Rules.Items.Definitions[s.Items[itemId].DefinitionId];
                int partner=0;string recipe=null;
                if(incoming.Component)foreach(int equipped in unit.Equipment)
                    if(Rules.Items.TryRecipe(s.Items[equipped].DefinitionId,incoming.Id,out recipe)){partner=equipped;break;}
                if(partner!=0)
                {
                    ItemSystem.CheckEquipment(Rules,s,unit,recipe);
                    int at=unit.Equipment.IndexOf(partner);unit.Equipment[at]=ItemSystem.Combine(Rules,s,partner,itemId);
                }
                else
                {
                    Require(unit.Equipment.Count<ItemSystem.EquipmentLimit,"This unit already has three items.");
                    ItemSystem.CheckEquipment(Rules,s,unit,incoming.Id);unit.Equipment.Add(itemId);
                }
                s.ItemInventory[slot]=0;
            });
        }
        private void ValidateItems(GameState s)
        {
            if(s.ItemInventory.Length!=ItemSystem.InventorySize)throw new InvalidOperationException("Invalid item inventory size.");
            var locations=new HashSet<int>();
            foreach(int id in s.ItemInventory.Where(x=>x!=0))
                if(!s.Items.ContainsKey(id)||!locations.Add(id))throw new InvalidOperationException("Invalid inventory ownership.");
            foreach(var unit in s.Units.Values)
            {
                if(unit.Equipment.Count>ItemSystem.EquipmentLimit)throw new InvalidOperationException("Equipment slots exceeded.");
                var unique=new HashSet<string>();var traits=new HashSet<string>(Rules.Champions[unit.ChampionId].Traits);
                foreach(int id in unit.Equipment)
                {
                    if(!s.Items.ContainsKey(id)||!locations.Add(id))throw new InvalidOperationException("Duplicate/missing equipment.");
                    var d=Rules.Items.Definitions[s.Items[id].DefinitionId];
                    if(d.Unique&&!unique.Add(d.Id))throw new InvalidOperationException("Duplicate unique equipment.");
                    if(d.GrantedTrait!=null&&(!Rules.Traits.ContainsKey(d.GrantedTrait)||!traits.Add(d.GrantedTrait)))
                        throw new InvalidOperationException("Invalid emblem trait.");
                }
            }
            if(locations.Count!=s.Items.Count)throw new InvalidOperationException("Unlocated item instance.");
            var actual=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var pair in s.Items)
            {
                var item=pair.Value;
                if(item.Id!=pair.Key||!Rules.Items.Definitions.ContainsKey(item.DefinitionId)||item.Components.Count==0)
                    throw new InvalidOperationException("Invalid item definition/lineage.");
                foreach(string component in item.Components)
                {
                    if(!Rules.Items.Definitions.ContainsKey(component)||!Rules.Items.Definitions[component].Component)
                        throw new InvalidOperationException("Invalid component lineage.");
                    if(!actual.ContainsKey(component))actual[component]=0;actual[component]++;
                }
            }
            foreach(var pending in s.PendingItems)
            {
                if(!Rules.Items.Definitions.ContainsKey(pending.DefinitionId)||!Rules.Items.Definitions[pending.DefinitionId].Component)
                    throw new InvalidOperationException("Invalid pending reward.");
                if(!actual.ContainsKey(pending.DefinitionId))actual[pending.DefinitionId]=0;actual[pending.DefinitionId]++;
            }
            foreach(string component in actual.Keys.Union(s.IssuedComponents.Keys))
            {
                int count,issued;actual.TryGetValue(component,out count);s.IssuedComponents.TryGetValue(component,out issued);
                if(issued<0||count!=issued)throw new InvalidOperationException("Item component conservation failed: "+component);
            }
        }
    }
}
