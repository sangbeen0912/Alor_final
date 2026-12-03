using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    public enum GamePhase { Preparation, Combat, Settlement, Won, Lost }
    public sealed class OwnedUnit
    {
        public int Id, Star;
        public string ChampionId;
        public List<int> Equipment=new List<int>();
        public OwnedUnit Copy() {var c=(OwnedUnit)MemberwiseClone();c.Equipment=new List<int>(Equipment);return c;}
        public int Copies { get { return Star == 1 ? 1 : Star == 2 ? 3 : 9; } }
    }
    public sealed class ShopOffer
    {
        public int Id;
        public string ChampionId;
        public ShopOffer Copy() { return (ShopOffer)MemberwiseClone(); }
    }
    public sealed class GameState
    {
        public int Version, Gold, Level, Experience, Round = 1, Lives;
        public int Streak, NextUnitId = 1, NextOfferId = 1, LastSettledRound;
        public uint ShopRandom, EnemyRandom;
        public bool ShopLocked;
        public GamePhase Phase;
        public Dictionary<int, OwnedUnit> Units = new Dictionary<int, OwnedUnit>();
        public Dictionary<string, int> Available = new Dictionary<string, int>(StringComparer.Ordinal);
        public int[] Board, Bench;
        public ShopOffer[] Shop;
        public List<string> History = new List<string>();
        public int NextItemId=1;
        public Dictionary<int,OwnedItemInstance> Items=new Dictionary<int,OwnedItemInstance>();
        public int[] ItemInventory=new int[ItemSystem.InventorySize];
        public List<PendingItemReward> PendingItems=new List<PendingItemReward>();
        public Dictionary<string,int> IssuedComponents=new Dictionary<string,int>(StringComparer.Ordinal);
        public GameState Copy()
        {
            var c = (GameState)MemberwiseClone();
            c.Units = Units.ToDictionary(x => x.Key, x => x.Value.Copy());
            c.Available = new Dictionary<string, int>(Available, StringComparer.Ordinal);
            c.Board = (int[])Board.Clone(); c.Bench = (int[])Bench.Clone();
            c.Shop = Shop.Select(x => x == null ? null : x.Copy()).ToArray();
            c.History = new List<string>(History);
            c.Items=Items.ToDictionary(x=>x.Key,x=>x.Value.Copy());
            c.ItemInventory=(int[])ItemInventory.Clone();c.PendingItems=PendingItems.Select(x=>x.Copy()).ToList();
            c.IssuedComponents=new Dictionary<string,int>(IssuedComponents,StringComparer.Ordinal);
            return c;
        }
    }
    public sealed class CommandResult
    {
        public readonly bool Success;
        public readonly string Message;
        public readonly int Version;
        public CommandResult(bool success, string message, int version)
        { Success = success; Message = message; Version = version; }
    }
    public sealed class TraitSummary
    {
        public string Id;
        public int Count, Tier;
    }
    public static class TraitSystem
    {
        public static List<TraitSummary> Calculate(Rules rules, GameState state)
        {
            var contribution = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (int id in state.Board.Where(x => x != 0))
            {
                var champion = rules.Champions[state.Units[id].ChampionId];
                foreach (var trait in EffectiveTraits(rules,state,state.Units[id]))
                {
                    if (!contribution.ContainsKey(trait)) contribution[trait] = new HashSet<string>();
                    contribution[trait].Add(champion.Id);
                }
            }
            return rules.Traits.Values.OrderBy(x => x.Id, StringComparer.Ordinal).Select(t => {
                int count = contribution.ContainsKey(t.Id) ? contribution[t.Id].Count : 0;
                return new TraitSummary { Id = t.Id, Count = count, Tier = t.Thresholds.Count(n => count >= n) };
            }).ToList();
        }
        public static string[] EffectiveTraits(Rules rules,GameState state,OwnedUnit unit)
        {
            return rules.Champions[unit.ChampionId].Traits.Concat(unit.Equipment.Select(id=>
                rules.Items.Definitions[state.Items[id].DefinitionId].GrantedTrait).Where(x=>x!=null)).Distinct().ToArray();
        }
    }
}
