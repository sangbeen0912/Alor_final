using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    // These are project test rules, not verified TFT Set 13 balance values.
    public sealed class ChampionDefinition
    {
        public readonly string Id, Name;
        public readonly int Cost, PoolCopies, Health, Attack, Range;
        public readonly double AttackInterval, Armor;
        public readonly string[] Traits;
        public ChampionDefinition(string id, string name, int cost, int copies, int health,
            int attack, int range, double interval, double armor, params string[] traits)
        {
            Id = id; Name = name; Cost = cost; PoolCopies = copies; Health = health;
            Attack = attack; Range = range; AttackInterval = interval; Armor = armor;
            Traits = (string[])traits.Clone();
        }
    }

    public sealed class TraitDefinition
    {
        public readonly string Id;
        public readonly int[] Thresholds;
        public readonly double HealthPerTier, AttackPerTier;
        public readonly double ShieldPerTier, AttackSpeedPerTier, DistanceAmpPerTier, BurstAttackPerTier;
        public readonly int BurstEvery;
        public TraitDefinition(string id, int[] thresholds, double health, double attack,
            double shield=0,double speed=0,double distanceAmp=0,int burstEvery=0,double burstAttack=0)
        {
            Id=id;Thresholds=(int[])thresholds.Clone();HealthPerTier=health;AttackPerTier=attack;
            ShieldPerTier=shield;AttackSpeedPerTier=speed;DistanceAmpPerTier=distanceAmp;
            BurstEvery=burstEvery;BurstAttackPerTier=burstAttack;
        }
    }

    public sealed class Rules
    {
        public const string Version = "PrototypeRules-1.1-items-traits-no-skills";
        public const bool OriginalVerified = false;
        public readonly Dictionary<string, ChampionDefinition> Champions;
        public readonly Dictionary<string, TraitDefinition> Traits;
        public readonly ItemCatalog Items=ItemCatalog.CreatePrototype();
        public readonly bool StarterItems;
        public readonly string[] StartingItems;
        public readonly string[] ItemRewardCycle={"sword","bow","vest","belt","sigil"};
        public readonly HexBoard Board = new HexBoard(7, 8, 4);
        public readonly int BenchSize = 9, ShopSize = 5, StartingGold = 20, StartingLevel = 3;
        public readonly int MaxLevel = 9, StartingLives = 3, RoundCount = 10;
        public readonly int RerollCost = 2, ExperienceCost = 4, ExperiencePerBuy = 4;
        public readonly int BaseIncome = 5, InterestThreshold = 10, InterestCap = 5;
        public readonly int WinGold = 1, AutomaticExperience = 2, FixedRewardGold = 2;
        public readonly double BattleLimitSeconds = 60;
        // Index = current level; experience needed to reach the next level.
        public readonly int[] ExperienceToNext = { 0, 2, 2, 6, 10, 20, 30, 40, 60, 0 };
        public readonly int[][] ShopWeights = {
            new[]{100,0,0,0,0}, new[]{100,0,0,0,0}, new[]{100,0,0,0,0},
            new[]{75,25,0,0,0}, new[]{55,30,15,0,0}, new[]{45,33,20,2,0},
            new[]{30,40,25,5,0}, new[]{19,30,40,10,1}, new[]{18,25,32,22,3},
            new[]{10,20,25,35,10}
        };

        public Rules(IEnumerable<ChampionDefinition> champions, IEnumerable<TraitDefinition> traits,
            int startingGold = 20, int benchSize = 9, int roundCount = 10, int startingLevel = 3,bool starterItems=false,
            IEnumerable<string> initialItems=null)
        {
            StarterItems=starterItems;
            StartingItems=initialItems==null?(starterItems?ItemRewardCycle.SelectMany(x=>new[]{x,x}).ToArray():new string[0]):initialItems.ToArray();
            if(StartingItems.Any(x=>!Items.Definitions.ContainsKey(x)||!Items.Definitions[x].Component))
                throw new ArgumentException("Starting rewards must be supported components.");
            StartingGold = startingGold; BenchSize = benchSize; RoundCount = roundCount; StartingLevel = startingLevel;
            if (startingGold < 0 || benchSize < 1 || roundCount < 1 || startingLevel < 1 || startingLevel > MaxLevel)
                throw new ArgumentException("Invalid prototype settings.");
            Champions = champions.ToDictionary(x => x.Id, StringComparer.Ordinal);
            Traits = traits.ToDictionary(x => x.Id, StringComparer.Ordinal);
            if (Champions.Count == 0) throw new ArgumentException("Empty champion catalogue.");
            foreach (var c in Champions.Values)
            {
                if (c.Cost < 1 || c.Cost > 5 || c.PoolCopies < 1 || c.Health < 1 ||
                    c.Attack < 1 || c.Range < 1 || c.AttackInterval < .1 || c.Armor < 0)
                    throw new ArgumentException("Invalid champion: " + c.Id);
                foreach (var t in c.Traits)
                    if (!Traits.ContainsKey(t)) throw new ArgumentException("Missing trait: " + t);
            }
            foreach (var t in Traits.Values)
                if (t.Thresholds.Length == 0 || t.Thresholds.Any(x => x < 1) ||
                    !t.Thresholds.SequenceEqual(t.Thresholds.Distinct().OrderBy(x => x)))
                    throw new ArgumentException("Invalid trait thresholds: " + t.Id);
            if (ShopWeights.Length != MaxLevel + 1 || ExperienceToNext.Length != MaxLevel + 1)
                throw new ArgumentException("Invalid level tables.");
            foreach (var weights in ShopWeights)
                if (weights.Length != 5 || weights.Any(x => x < 0) || weights.Sum() != 100)
                    throw new ArgumentException("Invalid shop weights.");
        }

        public static Rules CreatePrototype()
        {
            var traits = new[] {
                new TraitDefinition("Guard",new[]{2,4,6},.15,0,shield:.12),
                new TraitDefinition("Striker",new[]{2,4,6},0,.15,burstEvery:3,burstAttack:.35),
                new TraitDefinition("Ranger",new[]{2,4,6},0,0,speed:.20,distanceAmp:.04)
            };
            var champions = new List<ChampionDefinition>();
            for (int cost = 1; cost <= 5; cost++)
            {
                champions.Add(new ChampionDefinition("guard"+cost, "Guard "+cost, cost,
                    24, 450+cost*120, 35+cost*8, 1, 1.2, 30, "Guard"));
                champions.Add(new ChampionDefinition("striker"+cost, "Striker "+cost, cost,
                    24, 350+cost*90, 50+cost*12, 1, .9, 15, "Striker"));
                champions.Add(new ChampionDefinition("ranger"+cost, "Ranger "+cost, cost,
                    24, 280+cost*70, 45+cost*11, 3, 1.1, 10, "Ranger"));
            }
            return new Rules(champions,traits,starterItems:true);
        }
    }

    public static class RandomStream
    {
        // Explicit integer state makes failed transactions and fixed-seed tests reproducible.
        public static uint Next(ref uint state)
        {
            if (state == 0) state = 0x6D2B79F5u;
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return state;
        }
        public static int Below(ref uint state, int exclusiveMax)
        {
            if (exclusiveMax <= 0) throw new ArgumentOutOfRangeException("exclusiveMax");
            uint bound = (uint)exclusiveMax;
            uint threshold = unchecked(0u - bound) % bound;
            uint n;
            do { n = Next(ref state); } while (n < threshold);
            return (int)(n % bound);
        }
    }
}
