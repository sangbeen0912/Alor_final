using System;
using System.Linq;
using TftPrototype.Core;
using TftPrototype.Runtime;

namespace TftPrototype.Verification
{
    public static class ItemTraitChecks
    {
        private static void Check(bool result,string message){if(!result)throw new Exception(message);}
        private static void Ok(CommandResult result){Check(result!=null&&result.Success,result==null?"Missing result":result.Message);}
        private static void Near(double actual,double expected,string message)
        {Check(Math.Abs(actual-expected)<.0001,message+" actual="+actual+" expected="+expected);}
        private static GameSession Session(string[] items=null)
        {
            var data=Rules.CreatePrototype();return new GameSession(new Rules(data.Champions.Values,data.Traits.Values,
                startingGold:100000,starterItems:true,initialItems:items),71);
        }
        private static int Buy(GameSession session,string champion)
        {
            for(int i=0;i<2000;i++)
            {
                var s=session.Snapshot;var offer=s.Shop.FirstOrDefault(x=>x!=null&&x.ChampionId==champion);
                if(offer!=null){int id=s.NextUnitId;Ok(session.Buy(offer.Id,s.Version));return session.Snapshot.Units.ContainsKey(id)?id:
                    session.Snapshot.Units.Values.Where(x=>x.ChampionId==champion).OrderBy(x=>x.Id).First().Id;}
                Ok(session.Reroll(s.Version));
            }
            throw new Exception("Fixture champion not found.");
        }
        private static int Item(GameSession session,string definition)
        {return session.Snapshot.ItemInventory.First(id=>id!=0&&session.Snapshot.Items[id].DefinitionId==definition);}
        private static int Craft(GameSession session,string a,string b)
        {
            var s=session.Snapshot;int first=Item(session,a),second=s.ItemInventory.First(id=>id!=0&&id!=first&&s.Items[id].DefinitionId==b);
            int result=s.NextItemId;Ok(session.CraftItems(first,second,s.Version));return result;
        }
        private static string State(GameSession session)
        {
            var s=session.Snapshot;
            return s.Version+"|"+s.Gold+"|"+s.NextItemId+"|"+s.NextUnitId+"|"+s.ShopRandom+"|"+
                string.Join(",",s.ItemInventory)+"|"+string.Join(",",s.Board)+"|"+string.Join(",",s.Bench)+"|"+
                string.Join(";",s.Units.Values.OrderBy(x=>x.Id).Select(x=>x.Id+":"+x.Star+":"+string.Join(",",x.Equipment)))+"|"+
                string.Join(";",s.Items.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value.DefinitionId+":"+string.Join(",",x.Value.Components)))+"|"+
                string.Join(";",s.PendingItems.Select(x=>x.Origin+":"+x.DefinitionId));
        }
        private static CombatUnit Fighter(int id,int team,int tile,double hp=1000000,double attack=1,double interval=10,params string[] items)
        {
            var catalog=ItemCatalog.CreatePrototype();
            return new CombatUnit{Id=id,Team=team,Tile=tile,Name="Fixture",Health=hp,MaxHealth=hp,Attack=attack,Range=1,
                AttackInterval=interval,Equipment=items.Select((x,i)=>new CombatEquipment{ItemId=id*10+i+1,Definition=catalog.Definitions[x]}).ToList()};
        }
        private static Battle BattleOf(params CombatUnit[] units){return new Battle(new HexBoard(7,8,4),units,60);}
        public static void Register(Action<string,Action> add)
        {
            add("ITEM01 all fifteen recipes are unordered and complete",()=>{
                var catalog=ItemCatalog.CreatePrototype();string[] parts={"sword","bow","vest","belt","sigil"};int count=0;
                for(int i=0;i<parts.Length;i++)for(int j=i;j<parts.Length;j++)
                {
                    string a,b=null;Check(catalog.TryRecipe(parts[i],parts[j],out a)&&catalog.TryRecipe(parts[j],parts[i],out b),"Missing recipe.");
                    Check(a==b&&!catalog.Definitions[a].Component,"Order-dependent recipe.");count++;
                }
                Check(count==15&&catalog.Recipes.Count==15,"Recipe catalogue size.");
            });
            add("ITEM02 craft consumes two instances and preserves lineage",()=>{
                var session=Session();int result=Craft(session,"sword","sword");var s=session.Snapshot;
                Check(s.Items.Count==9&&s.Items[result].DefinitionId=="deathblade"&&s.Items[result].Components.Count==2,"Invalid craft result.");
                session.Validate(s);string before=State(session);
                Check(!session.CraftItems(result,result,s.Version).Success&&State(session)==before,"Self-craft was not atomic.");
                Check(!session.CraftItems(result,Item(session,"bow"),s.Version).Success&&State(session)==before,"Completed item combined again.");
            });
            add("ITEM03 equip component auto-combines without double stats",()=>{
                var session=Session();int unit=Buy(session,"guard1");
                Ok(session.EquipItem(Item(session,"sword"),unit,session.Snapshot.Version));
                Ok(session.EquipItem(Item(session,"sword"),unit,session.Snapshot.Version));var s=session.Snapshot;
                Check(s.Units[unit].Equipment.Count==1&&s.Items[s.Units[unit].Equipment[0]].DefinitionId=="deathblade","Auto-combine failed.");
                Near(StatResolver.Resolve(session.Rules,s,s.Units[unit]).Attack,43*1.55,"Components double-counted.");session.Validate(s);
            });
            add("ITEM04 full slots reject new item but permit component completion",()=>{
                var session=Session(new[]{"sword","bow","vest","vest","belt","belt","sigil","sigil"});int unit=Buy(session,"guard1");
                int armor=Craft(session,"vest","vest"),health=Craft(session,"belt","belt"),medal=Craft(session,"sigil","sigil");
                Ok(session.EquipItem(Item(session,"sword"),unit,session.Snapshot.Version));
                Ok(session.EquipItem(armor,unit,session.Snapshot.Version));Ok(session.EquipItem(health,unit,session.Snapshot.Version));
                string before=State(session);Check(!session.EquipItem(medal,unit,session.Snapshot.Version).Success&&State(session)==before,"Slot overflow.");
                Ok(session.EquipItem(Item(session,"bow"),unit,session.Snapshot.Version));
                Check(session.Snapshot.Units[unit].Equipment.Count==3,"Combining on full slots added slot.");session.Validate(session.Snapshot);
            });
            add("ITEM05 unique and natural trait conflicts roll back",()=>{
                var session=Session(new[]{"sword","vest","sword","vest","sigil","sword"});int unit=Buy(session,"striker1");
                int first=Craft(session,"sword","vest"),second=Craft(session,"sword","vest");
                Ok(session.EquipItem(first,unit,session.Snapshot.Version));string before=State(session);
                Check(!session.EquipItem(second,unit,session.Snapshot.Version).Success&&State(session)==before,"Unique duplicate allowed.");
                int emblem=Craft(session,"sigil","sword");before=State(session);
                Check(!session.EquipItem(emblem,unit,session.Snapshot.Version).Success&&State(session)==before,"Natural trait duplicate allowed.");
            });
            add("ITEM06 selling returns all equipment; full inventory is atomic",()=>{
                var session=Session();int unit=Buy(session,"guard1");int item=Craft(session,"sword","sword");
                Ok(session.EquipItem(item,unit,session.Snapshot.Version));Ok(session.Sell(unit,session.Snapshot.Version));
                Check(session.Snapshot.ItemInventory.Contains(item),"Sale destroyed equipment.");session.Validate(session.Snapshot);
                var full=Session(Enumerable.Repeat("sword",26).ToArray());unit=Buy(full,"guard1");
                Ok(full.EquipItem(Item(full,"sword"),unit,full.Snapshot.Version));string before=State(full);
                Check(full.Snapshot.PendingItems.Count==0&&full.Snapshot.ItemInventory.All(x=>x!=0),"Full inventory fixture invalid.");
                Check(!full.Sell(unit,full.Snapshot.Version).Success&&State(full)==before,"Full-inventory sale partially applied.");
            });
            add("ITEM07 unit merge keeps three and returns overflow",()=>{
                var session=Session();int a=Buy(session,"guard1"),b=Buy(session,"guard1");
                int[] gear={Craft(session,"sword","sword"),Craft(session,"bow","bow"),Craft(session,"vest","vest"),Craft(session,"belt","belt"),Craft(session,"sigil","sigil")};
                for(int i=0;i<gear.Length;i++)Ok(session.EquipItem(gear[i],i<3?a:b,session.Snapshot.Version));
                Buy(session,"guard1");var s=session.Snapshot;Check(s.Units.Count==1&&s.Units[a].Star==2&&s.Units[a].Equipment.SequenceEqual(gear.Take(3)),"Merge inheritance invalid.");
                Check(gear.Skip(3).All(id=>s.ItemInventory.Contains(id)),"Overflow items lost.");session.Validate(s);
            });
            add("ITEM08 overflow rewards remain pending and claim exactly once",()=>{
                var session=Session(Enumerable.Repeat("sword",28).ToArray());Check(session.Snapshot.PendingItems.Count==3,"Pending grant missing.");
                Craft(session,"sword","sword");Check(session.Snapshot.PendingItems.Count==2&&session.Snapshot.ItemInventory.All(x=>x!=0),"Pending claim incorrect.");
                session.Validate(session.Snapshot);
                var s=session.Snapshot;s.Items.Values.First().Components.Clear();Check(session.Snapshot.Items.Values.All(x=>x.Components.Count>0),"Item snapshot leaked.");
            });
            add("ITEM09 stale equip and combat inputs are rejected",()=>{
                var session=Session();int unit=Buy(session,"guard1"),item=Item(session,"sword"),version=session.Snapshot.Version;
                Ok(session.ToggleLock(version));string before=State(session);
                Check(!session.EquipItem(item,unit,version).Success&&State(session)==before,"Stale equip applied.");
                Ok(session.Move(unit,true,28,session.Snapshot.Version));Ok(session.StartBattle(session.Snapshot.Version));before=State(session);
                Check(!session.EquipItem(item,unit,session.Snapshot.Version).Success&&State(session)==before,"Combat equip applied.");
            });
            add("ITEM10 drag combines, equips, moves, cancels and releases once",()=>{
                var session=Session();int unit=Buy(session,"guard1");var drag=new ItemDrag();var s=session.Snapshot;
                int first=Array.IndexOf(s.ItemInventory,Item(session,"sword"));int second=s.ItemInventory.Select((id,index)=>new{id,index}).First(x=>x.id!=s.ItemInventory[first]&&x.id!=0&&s.Items[x.id].DefinitionId=="sword").index;
                Check(drag.Begin(s,first),"Item pickup failed.");Ok(drag.Release(session,FieldLayout.ItemSlot(second).Center));
                int result=Item(session,"deathblade");first=Array.IndexOf(session.Snapshot.ItemInventory,result);
                drag.Begin(session.Snapshot,first);Ok(drag.Release(session,FieldLayout.Bench(Array.IndexOf(session.Snapshot.Bench,unit)).Center));
                Check(session.Snapshot.Units[unit].Equipment.Contains(result)&&!drag.Active&&drag.Release(session,FieldLayout.Bench(0).Center)==null,"Equip release repeated.");
                first=Array.IndexOf(session.Snapshot.ItemInventory,Item(session,"bow"));drag.Begin(session.Snapshot,first);
                Ok(drag.Release(session,FieldLayout.ItemSlot(24).Center));Check(session.Snapshot.ItemInventory[24]!=0,"Inventory move failed.");
                string before=State(session);drag.Begin(session.Snapshot,24);Check(drag.Release(session,new FieldPoint(0,0))==null&&State(session)==before,"Outside drop changed items.");
            });
            add("TRAIT02 emblem on later duplicate contributes to union",()=>{
                var session=Session(new[]{"sigil","sword"});int a=Buy(session,"guard1"),b=Buy(session,"guard1"),c=Buy(session,"striker1");
                int emblem=Craft(session,"sigil","sword");Ok(session.EquipItem(emblem,b,session.Snapshot.Version));
                int tile=28;foreach(int unit in new[]{a,b,c})Ok(session.Move(unit,true,tile++,session.Snapshot.Version));
                var s=session.Snapshot;var traits=TraitSystem.Calculate(session.Rules,s);
                Check(traits.Single(x=>x.Id=="Guard").Count==1&&traits.Single(x=>x.Id=="Striker").Count==2,"Emblem union skipped duplicate.");
                Check(StatResolver.Resolve(session.Rules,s,s.Units[b]).BurstEvery==3,"Emblem did not enable combat effect.");
                Ok(session.Move(b,false,0,s.Version));Check(TraitSystem.Calculate(session.Rules,session.Snapshot).Single(x=>x.Id=="Striker").Tier==0,"Removing emblem carrier did not deactivate trait.");
            });
            add("TRAIT03 guard shield and item stats use common resolver",()=>{
                var session=Session();int a=Buy(session,"guard1"),b=Buy(session,"guard2");int warmog=Craft(session,"belt","belt");
                Ok(session.EquipItem(warmog,a,session.Snapshot.Version));Ok(session.Move(a,true,28,session.Snapshot.Version));Ok(session.Move(b,true,29,session.Snapshot.Version));
                var s=session.Snapshot;var stats=StatResolver.Resolve(session.Rules,s,s.Units[a]);Near(stats.Health,(570+600)*1.27,"Static stat order.");
                var battle=Battle.Create(session.Rules,s);var unit=battle.Snapshot.Single(x=>x.OwnedUnitId==a);
                Near(unit.MaxHealth,stats.Health,"Combat/inspector disagreement.");Near(unit.Shield,stats.Health*.12,"Guard shield missing.");
                var again=Battle.Create(session.Rules,s.Copy()).Snapshot.Single(x=>x.OwnedUnitId==a);Near(again.MaxHealth,unit.MaxHealth,"Stats accumulated across battles.");
            });
            add("TRAIT04 striker third attack creates one bonus hit",()=>{
                var source=Fighter(1,0,28,10000,100,1);source.BurstEvery=3;source.BurstAttack=.35;
                var battle=BattleOf(source,Fighter(2,1,29,10000,1,10));battle.Advance(2.3);
                Near(battle.Snapshot.Single(x=>x.Id==2).Health,9665,"Third attack bonus incorrect.");Check(battle.Log.Count(x=>x.Contains("trait burst"))==1,"Recursive burst.");
            });
            add("TRAIT05 ranger speed and distance amp affect damage",()=>{
                var session=Session(new string[0]);int a=Buy(session,"ranger1"),b=Buy(session,"ranger2");
                Ok(session.Move(a,true,28,session.Snapshot.Version));Ok(session.Move(b,true,29,session.Snapshot.Version));
                var s=session.Snapshot;var stats=StatResolver.Resolve(session.Rules,s,s.Units[a]);Near(stats.AttackInterval,1.1/1.2,"Ranger speed.");Near(stats.DistanceAmp,.04,"Ranger distance bonus.");
                var source=Fighter(1,0,28,10000,100,10);source.Range=3;source.DistanceAmp=.04;
                var battle=BattleOf(source,Fighter(2,1,30,10000,1,10));battle.Advance(.3);
                // A ten-second attack has a three-second windup.
                battle.Advance(2.7);Near(battle.Snapshot.Single(x=>x.Id==2).Health,9892,"Distance damage.");
            });
            add("EFFECT01 shields absorb, expire, and do not persist to owned state",()=>{
                var source=Fighter(1,0,28,10000,1,10);source.Shields.Add(new CombatShield{Source="test",Amount=1000,ExpiresAt=8000});
                var battle=BattleOf(source,Fighter(2,1,29,10000,100,1));battle.Advance(.3);
                var unit=battle.Snapshot.Single(x=>x.Id==1);Near(unit.Health,10000,"Shield did not absorb.");Near(unit.Shield,900,"Shield consumption.");
                battle.Advance(7.7);Near(battle.Snapshot.Single(x=>x.Id==1).Shield,0,"Shield did not expire.");
            });
            add("EFFECT02 attack stacks cap and do not recursively proc",()=>{
                var battle=BattleOf(Fighter(1,0,28,1000000,100,1,"titan"),Fighter(2,1,29));battle.Advance(30);
                var unit=battle.Snapshot.Single(x=>x.Id==1);Check(unit.Equipment.Single().Stacks==25,"Stack cap.");Near(unit.Attack,150,"Stack attack.");Near(unit.Armor,25,"Stack armor.");
                var copy=battle.Snapshot.Single(x=>x.Id==1);copy.Modifiers.Clear();Check(battle.Snapshot.Single(x=>x.Id==1).Modifiers.Count==1,"Combat modifier snapshot leaked.");
            });
            add("EFFECT03 temporary attack haste expires to baseline",()=>{
                var battle=BattleOf(Fighter(1,0,28,1000000,1,10,"nashor"),Fighter(2,1,29));battle.Advance(30.1);
                Near(battle.Snapshot.Single(x=>x.Id==1).AttackInterval,10/1.3,"Haste did not activate.");battle.Advance(5);
                Near(battle.Snapshot.Single(x=>x.Id==1).AttackInterval,10,"Haste did not expire.");
            });
            add("EFFECT04 threshold shield activates once and expires",()=>{
                var bearer=Fighter(1,0,28,1000,1,10,"nightedge");bearer.Health=301;
                var battle=BattleOf(bearer,Fighter(2,1,29,10000,1,1));battle.Advance(.3);
                var unit=battle.Snapshot.Single(x=>x.Id==1);Near(unit.Health,300,"Threshold fixture damage.");Near(unit.Shield,250,"Threshold shield.");
                Check(unit.Equipment.Single().Triggered,"Threshold not consumed.");
                battle.Advance(5);Near(battle.Snapshot.Single(x=>x.Id==1).Shield,0,"Threshold shield did not expire.");
            });
            add("EFFECT05 threshold fury grows health and attack once",()=>{
                var battle=BattleOf(Fighter(1,0,28,1000,100,10,"sterak"),Fighter(2,1,29,10000,600,1));battle.Advance(.3);
                var unit=battle.Snapshot.Single(x=>x.Id==1);Near(unit.MaxHealth,1250,"Fury max health.");Near(unit.Health,650,"Fury added health.");Near(unit.Attack,125,"Fury attack.");
            });
            add("EFFECT06 burn true damage ticks three times without self-trigger",()=>{
                var target=Fighter(2,1,29,10000,1,10);target.Armor=100;
                var battle=BattleOf(Fighter(1,0,28,100000,100,3.3,"redbuff"),target);
                // Launch at 0, hit at 1s, burn at 2/3/4s; the next attack hits after this window.
                battle.Advance(4);var unit=battle.Snapshot.Single(x=>x.Id==2);
                Near(unit.Health,9350,"Expected one 50-damage attack plus three 200-damage burns.");
                Near(battle.Heal(2,100),50,"Burn healing reduction.");
                Check(battle.Log.Count(x=>x.Contains(" burn "))==3,"Burn tick count or recursive trigger.");
            });
            add("EFFECT07 reflection cannot trigger reflection",()=>{
                var battle=BattleOf(Fighter(1,0,28,1000,1,1,"bramble"),Fighter(2,1,29,1000,1,1,"bramble"));battle.Advance(.4);
                Check(battle.Log.Count(x=>x.Contains("reflect"))==2,"Reflection recursed.");
                Near(battle.Snapshot[0].Health,919,"Reflection damage.");
            });
            add("EFFECT08 sunfire applies nearby burn and giant slayer amplifies",()=>{
                var battle=BattleOf(Fighter(1,0,28,10000,1,10,"sunfire"),Fighter(2,1,29,10000,1,10));battle.Advance(0);
                Check(battle.Snapshot.Single(x=>x.Id==2).Burn!=null,"Sunfire did not apply.");
                battle=BattleOf(Fighter(1,0,28,10000,100,1,"giantslayer"),Fighter(2,1,29,2000,1,10));battle.Advance(.3);
                Near(battle.Snapshot.Single(x=>x.Id==2).Health,1880,"Giant-slayer threshold damage.");
            });
        }
    }
}
