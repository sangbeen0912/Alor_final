using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    public enum ItemEffect { None, GiantSlayer, ThresholdShield, ThresholdFury, AttackBurn, AttackStacks, AttackHaste, Reflect, Sunfire }

    public struct RecipeKey : IEquatable<RecipeKey>
    {
        public readonly string First, Second;
        public RecipeKey(string a, string b)
        { if (StringComparer.Ordinal.Compare(a,b)<=0) {First=a;Second=b;} else {First=b;Second=a;} }
        public bool Equals(RecipeKey other) {return First==other.First&&Second==other.Second;}
        public override bool Equals(object other) {return other is RecipeKey&&Equals((RecipeKey)other);}
        public override int GetHashCode() {unchecked{return (First.GetHashCode()*397)^Second.GetHashCode();}}
    }
    public sealed class ItemDefinition
    {
        public readonly string Id, Name, Icon, Description, GrantedTrait;
        public readonly bool Component, Unique;
        public readonly double Health, HealthPercent, AttackPercent, AttackSpeed, Armor, DamageAmp, DamageReduction, StartShield;
        public readonly ItemEffect Effect;
        public ItemDefinition(string id,string name,string icon,string description,bool component=false,
            double health=0,double healthPercent=0,double attack=0,double speed=0,double armor=0,
            double amp=0,double reduction=0,double shield=0,ItemEffect effect=ItemEffect.None,string trait=null,bool unique=false)
        {
            Id=id;Name=name;Icon=icon;Description=description;Component=component;Unique=unique;
            Health=health;HealthPercent=healthPercent;AttackPercent=attack;AttackSpeed=speed;Armor=armor;
            DamageAmp=amp;DamageReduction=reduction;StartShield=shield;Effect=effect;GrantedTrait=trait;
        }
    }
    public sealed class ItemCatalog
    {
        public readonly Dictionary<string,ItemDefinition> Definitions;
        public readonly Dictionary<RecipeKey,string> Recipes;
        public ItemCatalog(IEnumerable<ItemDefinition> items,Dictionary<RecipeKey,string> recipes)
        {
            Definitions=items.ToDictionary(x=>x.Id,StringComparer.Ordinal);Recipes=new Dictionary<RecipeKey,string>(recipes);
            foreach(var recipe in Recipes)
                if(!Definitions.ContainsKey(recipe.Key.First)||!Definitions.ContainsKey(recipe.Key.Second)||
                    !Definitions[recipe.Key.First].Component||!Definitions[recipe.Key.Second].Component||
                    !Definitions.ContainsKey(recipe.Value)||Definitions[recipe.Value].Component)
                    throw new ArgumentException("Invalid item recipe.");
        }
        public bool TryRecipe(string a,string b,out string result) {return Recipes.TryGetValue(new RecipeKey(a,b),out result);}
        public static ItemCatalog CreatePrototype()
        {
            // Names/recipe pairs reference the plan where applicable. Every effect and value below is a project test rule.
            var items=new[]{
                new ItemDefinition("sword","대검","검","공격력 +10%",true,attack:.10),
                new ItemDefinition("bow","곡궁","활","공격 속도 +10%",true,speed:.10),
                new ItemDefinition("vest","조끼","갑","방어력 +20",true,armor:20),
                new ItemDefinition("belt","허리띠","체","체력 +150",true,health:150),
                new ItemDefinition("sigil","특성 인장","인","시험용 상징 조합 재료",true),
                new ItemDefinition("deathblade","죽음의 검","죽","공격력 +55%, 피해 증폭 +10%",attack:.55,amp:.10),
                new ItemDefinition("giantslayer","거인 학살자","거","공격력 +15%, 공속 +10%, 피해 증폭 +10%. 최대 체력 2000 이상 적에게 추가 증폭 +20%",attack:.15,speed:.10,amp:.10,effect:ItemEffect.GiantSlayer),
                new ItemDefinition("nightedge","밤의 끝자락","밤","공격력 +10%, 방어력 +20. 생존 체력이 40% 이하가 되면 최대 체력 25% 보호막 (5초, 전투당 1회)",attack:.10,armor:20,effect:ItemEffect.ThresholdShield,unique:true),
                new ItemDefinition("sterak","스테락의 도전","스","체력 +150, 공격력 +15%. 체력 50% 이하에서 체력·공격력 +25% (전투당 1회)",health:150,attack:.15,effect:ItemEffect.ThresholdFury,unique:true),
                new ItemDefinition("redbuff","붉은 덩굴정령","불","공속 +40%, 피해 증폭 +6%. 공격 적중 시 3초간 매초 최대 체력 2% 고정 피해, 회복량 50% 감소",speed:.40,amp:.06,effect:ItemEffect.AttackBurn),
                new ItemDefinition("titan","거인의 결의","결","공속 +10%, 방어력 +20. 공격할 때마다 공격력 +2%, 방어력 +1 (25중첩)",speed:.10,armor:20,effect:ItemEffect.AttackStacks),
                new ItemDefinition("nashor","내셔의 이빨","내","체력 +150, 공속 +20%. 4회 공격마다 5초간 공속 +30% (갱신)",health:150,speed:.20,effect:ItemEffect.AttackHaste),
                new ItemDefinition("bramble","덤불 조끼","덤","방어력 +60, 받는 피해 -8%. 공격 피격 시 인접 적에게 물리 피해 80 (재사용 2초)",armor:60,reduction:.08,effect:ItemEffect.Reflect),
                new ItemDefinition("sunfire","태양불꽃 망토","태","체력 +250, 방어력 +20. 2초마다 2칸 안 가까운 적에게 3초 화상",health:250,armor:20,effect:ItemEffect.Sunfire),
                new ItemDefinition("warmog","워모그의 갑옷","워","체력 +600, 최대 체력 +12%",health:600,healthPercent:.12),
                new ItemDefinition("striker-emblem","타격대 상징","타","공격력 +10%, 타격대 특성 부여 (기본 특성 중복 장착 불가)",attack:.10,trait:"Striker",unique:true),
                new ItemDefinition("ranger-emblem","사수 상징","사","공속 +10%, 사수 특성 부여 (기본 특성 중복 장착 불가)",speed:.10,trait:"Ranger",unique:true),
                new ItemDefinition("guard-emblem","수호자 상징","수","방어력 +20, 수호자 특성 부여 (기본 특성 중복 장착 불가)",armor:20,trait:"Guard",unique:true),
                new ItemDefinition("shield-charm","수호 부적","호","체력 +150, 전투 시작 시 최대 체력 20% 보호막 (8초)",health:150,shield:.20),
                new ItemDefinition("iron-sigil","강철 훈장","훈","체력 +200, 방어력 +30, 받는 피해 -10%",health:200,armor:30,reduction:.10,unique:true)
            };
            var recipes=new Dictionary<RecipeKey,string>();
            Action<string,string,string> add=(a,b,c)=>recipes.Add(new RecipeKey(a,b),c);
            add("sword","sword","deathblade");add("sword","bow","giantslayer");add("sword","vest","nightedge");
            add("sword","belt","sterak");add("bow","bow","redbuff");add("bow","vest","titan");
            add("bow","belt","nashor");add("vest","vest","bramble");add("vest","belt","sunfire");add("belt","belt","warmog");
            add("sigil","sword","striker-emblem");add("sigil","bow","ranger-emblem");add("sigil","vest","guard-emblem");
            add("sigil","belt","shield-charm");add("sigil","sigil","iron-sigil");
            return new ItemCatalog(items,recipes);
        }
    }
    public sealed class OwnedItemInstance
    {
        public int Id;
        public string DefinitionId, Origin;
        public List<string> Components=new List<string>();
        public OwnedItemInstance Copy()
        {var copy=(OwnedItemInstance)MemberwiseClone();copy.Components=new List<string>(Components);return copy;}
    }
    public sealed class PendingItemReward
    {
        public string DefinitionId, Origin;
        public PendingItemReward Copy() {return (PendingItemReward)MemberwiseClone();}
    }

    public static class ItemSystem
    {
        public const int EquipmentLimit=3, InventorySize=25;
        internal static void Issue(GameState state,string component,string origin)
        {
            if(!state.IssuedComponents.ContainsKey(component))state.IssuedComponents[component]=0;
            state.IssuedComponents[component]++;
            state.PendingItems.Add(new PendingItemReward{DefinitionId=component,Origin=origin});
            CollectPending(state);
        }
        internal static void CollectPending(GameState state)
        {
            while(state.PendingItems.Count>0)
            {
                int slot=Array.IndexOf(state.ItemInventory,0);if(slot<0)return;
                var grant=state.PendingItems[0];state.PendingItems.RemoveAt(0);int id=state.NextItemId++;
                state.Items.Add(id,new OwnedItemInstance{Id=id,DefinitionId=grant.DefinitionId,Origin=grant.Origin,
                    Components=new List<string>{grant.DefinitionId}});state.ItemInventory[slot]=id;
            }
        }
        internal static int Combine(Rules rules,GameState state,int first,int second)
        {
            string result;
            if(first==second||!rules.Items.TryRecipe(state.Items[first].DefinitionId,state.Items[second].DefinitionId,out result))
                throw new RuleViolation("These items cannot be combined.");
            var components=state.Items[first].Components.Concat(state.Items[second].Components).ToList();
            state.Items.Remove(first);state.Items.Remove(second);
            int id=state.NextItemId++;
            state.Items.Add(id,new OwnedItemInstance{Id=id,DefinitionId=result,Origin="Craft:"+first+"+"+second,Components=components});
            return id;
        }
        internal static void ReturnToInventory(GameState state,int item)
        {
            int slot=Array.IndexOf(state.ItemInventory,0);
            if(slot<0)throw new RuleViolation("Item inventory is full.");
            state.ItemInventory[slot]=item;
        }
        internal static void CheckEquipment(Rules rules,GameState state,OwnedUnit unit,string definitionId)
        {
            var definition=rules.Items.Definitions[definitionId];
            if(definition.GrantedTrait!=null&&!rules.Traits.ContainsKey(definition.GrantedTrait))
                throw new RuleViolation("This trait is not supported by these rules.");
            if(definition.Unique&&unit.Equipment.Any(id=>state.Items[id].DefinitionId==definitionId))
                throw new RuleViolation("This unique item is already equipped.");
            if(definition.GrantedTrait!=null&&(rules.Champions[unit.ChampionId].Traits.Contains(definition.GrantedTrait)||
                unit.Equipment.Any(id=>rules.Items.Definitions[state.Items[id].DefinitionId].GrantedTrait==definition.GrantedTrait)))
                throw new RuleViolation("This unit already has that trait.");
        }
    }
}
