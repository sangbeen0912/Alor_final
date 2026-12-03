using System;
using System.Linq;

namespace TftPrototype.Core
{
    public sealed class CombatEquipment
    {
        public int ItemId,Stacks;
        public ItemDefinition Definition;
        public bool Triggered;
        public long CooldownUntil;
        public CombatEquipment Copy(){return (CombatEquipment)MemberwiseClone();}
    }
    public sealed class CombatModifier
    {
        public string Id;
        public double AttackPercent,AttackSpeed,Armor,HealthPercent;
        public long ExpiresAt=long.MaxValue;
        public CombatModifier Copy(){return (CombatModifier)MemberwiseClone();}
    }
    public sealed class CombatShield
    {
        public string Source;
        public double Amount;
        public long ExpiresAt;
        public CombatShield Copy(){return (CombatShield)MemberwiseClone();}
    }
    public sealed class BurningEffect
    {
        public int Source;
        public double Damage;
        public long NextTick,ExpiresAt;
        public BurningEffect Copy(){return (BurningEffect)MemberwiseClone();}
    }
    public sealed partial class Battle
    {
        private static void InitializeBaselines(CombatUnit unit)
        {
            unit.BaseHealth=unit.MaxHealth;unit.BaseAttack=unit.Attack;unit.BaseArmor=unit.Armor;
            if(unit.BaseAttackPeriod<=0)unit.BaseAttackPeriod=unit.AttackInterval;
        }
        private static void Recalculate(CombatUnit unit)
        {
            double oldMax=unit.MaxHealth;
            unit.MaxHealth=unit.BaseHealth*(1+unit.Modifiers.Sum(x=>x.HealthPercent));
            unit.Health=Math.Min(unit.MaxHealth,unit.Health+Math.Max(0,unit.MaxHealth-oldMax));
            unit.Attack=unit.BaseAttack*(1+unit.Modifiers.Sum(x=>x.AttackPercent));
            unit.Armor=unit.BaseArmor+unit.Modifiers.Sum(x=>x.Armor);
            unit.AttackInterval=unit.BaseAttackPeriod/(1+unit.StaticAttackSpeed+unit.Modifiers.Sum(x=>x.AttackSpeed));
        }
        private void SetModifier(CombatUnit unit,CombatModifier modifier)
        {
            unit.Modifiers.RemoveAll(x=>x.Id==modifier.Id);unit.Modifiers.Add(modifier);Recalculate(unit);
        }
        private void AddShield(CombatUnit unit,string source,double amount,long duration)
        {
            unit.Shields.RemoveAll(x=>x.Source==source);
            unit.Shields.Add(new CombatShield{Source=source,Amount=amount,ExpiresAt=TimeMilliseconds+duration});
            WriteLog("#"+unit.Id+" shield +"+amount.ToString("F1"));
        }
        private void ApplyBurn(CombatUnit source,CombatUnit target)
        {
            if(!target.Alive)return;
            double damage=target.MaxHealth*.02;
            if(target.Burn==null)target.Burn=new BurningEffect{Source=source.Id,Damage=damage,NextTick=TimeMilliseconds+1000,ExpiresAt=TimeMilliseconds+3000};
            else
            {
                target.Burn.ExpiresAt=Math.Max(target.Burn.ExpiresAt,TimeMilliseconds+3000);
                if(damage>target.Burn.Damage){target.Burn.Damage=damage;target.Burn.Source=source.Id;}
            }
        }
        public double Heal(int unitId,double amount)
        {
            if(double.IsNaN(amount)||double.IsInfinity(amount)||amount<0)throw new ArgumentOutOfRangeException("amount");
            CombatUnit unit;if(Finished||!units.TryGetValue(unitId,out unit)||!unit.Alive)return 0;
            if(unit.Burn!=null&&unit.Burn.ExpiresAt>=TimeMilliseconds)amount*=.5;
            double actual=Math.Min(amount,unit.MaxHealth-unit.Health);unit.Health+=actual;return actual;
        }
        private void TickEffects()
        {
            foreach(var unit in units.Values.Where(x=>x.Alive).OrderBy(x=>x.Id))
            {
                if(unit.Modifiers.RemoveAll(x=>x.ExpiresAt<=TimeMilliseconds)>0)Recalculate(unit);
                unit.Shields.RemoveAll(x=>x.ExpiresAt<=TimeMilliseconds||x.Amount<=0);
                if(unit.Burn!=null)
                {
                    if(unit.Burn.ExpiresAt<TimeMilliseconds)unit.Burn=null;
                    else if(unit.Burn.NextTick<=TimeMilliseconds)
                    {
                        Schedule(new BattleEvent{Time=TimeMilliseconds,Phase=0,Source=unit.Burn.Source,Target=unit.Id,
                            Damage=unit.Burn.Damage,TrueDamage=true,Tag="burn"});
                        unit.Burn.NextTick+=1000;
                    }
                }
                foreach(var item in unit.Equipment.Where(x=>x.Definition.Effect==ItemEffect.Sunfire&&x.CooldownUntil<=TimeMilliseconds))
                {
                    var target=FindTarget(board,unit,units.Values.Where(x=>board.Distance(unit.Tile,x.Tile)<=2));
                    if(target!=null){ApplyBurn(unit,target);item.CooldownUntil=TimeMilliseconds+2000;}
                }
            }
            if(TimeMilliseconds<limit)Schedule(new BattleEvent{Time=TimeMilliseconds+100,Phase=-1});
        }
        private void ScheduleAttack(CombatUnit source,CombatUnit target,long hitAt)
        {
            source.AttackCount++;
            double amp=source.DamageAmp+source.DistanceAmp*board.Distance(source.Tile,target.Tile);
            amp+=source.Equipment.Count(x=>x.Definition.Effect==ItemEffect.GiantSlayer&&target.MaxHealth>=2000)*.20;
            double damage=source.Attack*(1+amp);
            Schedule(new BattleEvent{Time=hitAt,Phase=0,Source=source.Id,Target=target.Id,Damage=damage,CanProc=true,Tag="attack"});
            if(source.BurstEvery>0&&source.AttackCount%source.BurstEvery==0)
                Schedule(new BattleEvent{Time=hitAt,Phase=0,Source=source.Id,Target=target.Id,Damage=damage*source.BurstAttack,Tag="trait burst"});
            foreach(var item in source.Equipment)
            {
                string key="item:"+item.ItemId;
                if(item.Definition.Effect==ItemEffect.AttackStacks)
                {
                    item.Stacks=Math.Min(25,item.Stacks+1);
                    SetModifier(source,new CombatModifier{Id=key,AttackPercent=item.Stacks*.02,Armor=item.Stacks});
                }
                if(item.Definition.Effect==ItemEffect.AttackHaste&&source.AttackCount%4==0)
                    SetModifier(source,new CombatModifier{Id=key,AttackSpeed=.30,ExpiresAt=TimeMilliseconds+5000});
            }
        }
        private void OnBasicHit(BattleEvent hit)
        {
            var source=units[hit.Source];var target=units[hit.Target];
            if(target.Alive&&source.Equipment.Any(x=>x.Definition.Effect==ItemEffect.AttackBurn))ApplyBurn(source,target);
            if(!target.Alive)return;
            foreach(var item in target.Equipment.Where(x=>x.Definition.Effect==ItemEffect.Reflect&&x.CooldownUntil<=TimeMilliseconds))
            {
                item.CooldownUntil=TimeMilliseconds+2000;
                foreach(var enemy in units.Values.Where(x=>x.Alive&&x.Team!=target.Team&&board.Distance(x.Tile,target.Tile)<=1))
                    Schedule(new BattleEvent{Time=TimeMilliseconds+100,Phase=0,Source=target.Id,Target=enemy.Id,Damage=80,Tag="reflect"});
            }
        }
        private void CheckThresholdEffects(CombatUnit unit)
        {
            foreach(var item in unit.Equipment.Where(x=>!x.Triggered))
            {
                if(item.Definition.Effect==ItemEffect.ThresholdShield&&unit.Health<=unit.MaxHealth*.40)
                {item.Triggered=true;AddShield(unit,"item:"+item.ItemId,unit.MaxHealth*.25,5000);}
                if(item.Definition.Effect==ItemEffect.ThresholdFury&&unit.Health<=unit.MaxHealth*.50)
                {
                    item.Triggered=true;SetModifier(unit,new CombatModifier{Id="item:"+item.ItemId,HealthPercent=.25,AttackPercent=.25});
                    WriteLog("#"+unit.Id+" fury activated");
                }
            }
        }
    }
}
