using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    public sealed class UnitStats
    {
        public double Health,Attack,Armor,AttackSpeed,AttackInterval,DamageAmp,DamageReduction,ShieldPercent,DistanceAmp;
        public int BurstEvery;
        public double BurstAttack;
    }
    public static class StatResolver
    {
        // Rebuild from immutable definitions; preparing/hovering repeatedly cannot accumulate bonuses.
        public static UnitStats Resolve(Rules rules,GameState state,OwnedUnit unit,List<TraitSummary> traits=null)
        {
            var champion=rules.Champions[unit.ChampionId];double growth=Math.Pow(1.8,unit.Star-1);
            double healthPercent=0,attackPercent=0,flatHealth=0;
            var stats=new UnitStats{Armor=champion.Armor};
            bool deployed=Array.IndexOf(state.Board,unit.Id)>=0;
            var effective=TraitSystem.EffectiveTraits(rules,state,unit);
            if(deployed)foreach(var active in (traits??TraitSystem.Calculate(rules,state)).Where(t=>t.Tier>0&&effective.Contains(t.Id)))
            {
                var trait=rules.Traits[active.Id];int tier=active.Tier;
                healthPercent+=trait.HealthPerTier*tier;attackPercent+=trait.AttackPerTier*tier;
                stats.AttackSpeed+=trait.AttackSpeedPerTier*tier;stats.ShieldPercent+=trait.ShieldPerTier*tier;
                stats.DistanceAmp+=trait.DistanceAmpPerTier*tier;
                if(trait.BurstEvery>0){stats.BurstEvery=trait.BurstEvery;stats.BurstAttack+=trait.BurstAttackPerTier*tier;}
            }
            foreach(int id in unit.Equipment)
            {
                var item=rules.Items.Definitions[state.Items[id].DefinitionId];
                flatHealth+=item.Health;healthPercent+=item.HealthPercent;attackPercent+=item.AttackPercent;
                stats.Armor+=item.Armor;stats.AttackSpeed+=item.AttackSpeed;stats.DamageAmp+=item.DamageAmp;
                stats.DamageReduction+=item.DamageReduction;stats.ShieldPercent+=item.StartShield;
            }
            stats.Health=(champion.Health*growth+flatHealth)*(1+healthPercent);
            stats.Attack=champion.Attack*growth*(1+attackPercent);
            stats.DamageReduction=Math.Min(.75,stats.DamageReduction);
            stats.AttackInterval=champion.AttackInterval/(1+stats.AttackSpeed);
            return stats;
        }
    }
}
