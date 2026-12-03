using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    internal sealed class RuleViolation : Exception
    { public RuleViolation(string message) : base(message) { } }

    public sealed partial class GameSession
    {
        public readonly Rules Rules;
        private GameState current;
        public GameState Snapshot { get { return current.Copy(); } }
        public Battle Battle { get; private set; }

        public GameSession(Rules rules, uint seed)
        {
            Rules = rules;
            current = new GameState {
                Gold = rules.StartingGold, Level = rules.StartingLevel, Lives = rules.StartingLives,
                Board = new int[rules.Board.Count], Bench = new int[rules.BenchSize],
                Shop = new ShopOffer[rules.ShopSize], ShopRandom = seed ^ 0xA341316Cu,
                EnemyRandom = seed ^ 0xC8013EA4u, Phase = GamePhase.Preparation
            };
            foreach (var c in rules.Champions.Values) current.Available[c.Id] = c.PoolCopies;
            for(int i=0;i<rules.StartingItems.Length;i++)ItemSystem.Issue(current,rules.StartingItems[i],"Starter:"+i);
            RefreshShop(current);
            current.History.Add(Rules.Version + "; seed=" + seed + "; OriginalVerified=false");
            Validate(current);
        }

        private CommandResult Execute(int version, string description, Action<GameState> operation,
            GamePhase allowed = GamePhase.Preparation)
        {
            if (version != current.Version) return new CommandResult(false, "State changed; try again.", current.Version);
            if (current.Phase != allowed) return new CommandResult(false, "Action unavailable in this phase.", current.Version);
            var next = current.Copy();
            try
            {
                operation(next);
                ItemSystem.CollectPending(next);
                Validate(next);
                next.Version++;
                next.History.Add("v" + next.Version + " R" + next.Round + " " + description);
                if (next.History.Count > 200) next.History.RemoveAt(0);
                current = next;
                return new CommandResult(true, description, next.Version);
            }
            catch (RuleViolation error) { return new CommandResult(false, error.Message, current.Version); }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new RuleViolation(message); }

        // Cost weights are renormalized over nonempty tiers in this prototype.
        // Each slot immediately reserves a physical copy before drawing the next slot.
        private void RefreshShop(GameState state)
        {
            foreach (var offer in state.Shop)
                if (offer != null) state.Available[offer.ChampionId]++;
            Array.Clear(state.Shop, 0, state.Shop.Length);
            var ordered = Rules.Champions.Values.OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            var weights = Rules.ShopWeights[state.Level];
            for (int slot = 0; slot < state.Shop.Length; slot++)
            {
                var remaining = new int[5];
                foreach (var c in ordered) remaining[c.Cost - 1] += state.Available[c.Id];
                int total = 0;
                for (int tier = 0; tier < 5; tier++) if (remaining[tier] > 0) total += weights[tier];
                if (total == 0) continue;
                int roll = RandomStream.Below(ref state.ShopRandom, total), chosen = -1;
                for (int tier = 0; tier < 5; tier++)
                {
                    if (remaining[tier] == 0) continue;
                    roll -= weights[tier];
                    if (roll < 0) { chosen = tier + 1; break; }
                }
                int copy = RandomStream.Below(ref state.ShopRandom, remaining[chosen - 1]);
                foreach (var c in ordered)
                {
                    if (c.Cost != chosen) continue;
                    copy -= state.Available[c.Id];
                    if (copy >= 0) continue;
                    state.Available[c.Id]--;
                    state.Shop[slot] = new ShopOffer { Id = state.NextOfferId++, ChampionId = c.Id };
                    break;
                }
            }
        }

        public CommandResult Reroll(int version)
        {
            return Execute(version, "Reroll", s => {
                Require(s.Gold >= Rules.RerollCost, "Not enough gold.");
                s.Gold -= Rules.RerollCost; RefreshShop(s);
            });
        }
        public CommandResult ToggleLock(int version)
        { return Execute(version, "Toggle shop lock", s => s.ShopLocked = !s.ShopLocked); }

        public CommandResult Buy(int offerId, int version)
        {
            return Execute(version, "Buy offer " + offerId, s => {
                int slot = Array.FindIndex(s.Shop, x => x != null && x.Id == offerId);
                Require(slot >= 0, "Offer no longer exists.");
                var definition = Rules.Champions[s.Shop[slot].ChampionId];
                Require(s.Gold >= definition.Cost, "Not enough gold.");
                var unit = new OwnedUnit { Id = s.NextUnitId++, ChampionId = definition.Id, Star = 1 };
                s.Units.Add(unit.Id, unit); s.Shop[slot] = null; s.Gold -= definition.Cost;
                ResolveMerges(s);
                // The purchased unit can be consumed by an immediate/chain merge even on a full bench.
                foreach (var unplaced in s.Units.Keys.OrderBy(x => x).ToArray())
                {
                    if (Array.IndexOf(s.Board, unplaced) >= 0 || Array.IndexOf(s.Bench, unplaced) >= 0) continue;
                    int empty = Array.IndexOf(s.Bench, 0);
                    Require(empty >= 0, "Bench full and purchase does not create space.");
                    s.Bench[empty] = unplaced;
                }
            });
        }
        private int MergePriority(GameState s, OwnedUnit unit)
        {
            int board = Array.IndexOf(s.Board, unit.Id);
            if (board >= 0) return board;
            int bench = Array.IndexOf(s.Bench, unit.Id);
            return bench >= 0 ? Rules.Board.Count + bench : int.MaxValue;
        }
        private void ResolveMerges(GameState s)
        {
            bool changed;
            do
            {
                changed = false;
                foreach (var c in Rules.Champions.Keys.OrderBy(x => x, StringComparer.Ordinal))
                    for (int star = 1; star < 3; star++)
                    {
                        var candidates = s.Units.Values.Where(u => u.ChampionId == c && u.Star == star)
                            .OrderBy(u => MergePriority(s, u)).ThenBy(u => u.Id).Take(3).ToArray();
                        if (candidates.Length != 3) continue;
                        candidates[0].Star++;
                        for (int i = 1; i < 3; i++)
                        {
                            foreach(int itemId in candidates[i].Equipment)
                            {
                                bool keep=candidates[0].Equipment.Count<ItemSystem.EquipmentLimit;
                                if(keep)try{ItemSystem.CheckEquipment(Rules,s,candidates[0],s.Items[itemId].DefinitionId);}
                                    catch(RuleViolation){keep=false;}
                                if(keep)candidates[0].Equipment.Add(itemId);else ItemSystem.ReturnToInventory(s,itemId);
                            }
                            ClearLocation(s, candidates[i].Id); s.Units.Remove(candidates[i].Id);
                        }
                        changed = true;
                    }
            } while (changed);
        }
        private static void ClearLocation(GameState s, int id)
        {
            int p = Array.IndexOf(s.Board, id); if (p >= 0) s.Board[p] = 0;
            p = Array.IndexOf(s.Bench, id); if (p >= 0) s.Bench[p] = 0;
        }
        public CommandResult Sell(int unitId, int version)
        {
            return Execute(version, "Sell unit " + unitId, s => {
                Require(s.Units.ContainsKey(unitId), "Unit no longer exists.");
                var unit = s.Units[unitId];
                s.Gold += Rules.Champions[unit.ChampionId].Cost * unit.Copies;
                s.Available[unit.ChampionId] += unit.Copies;
                foreach(int item in unit.Equipment)ItemSystem.ReturnToInventory(s,item);
                ClearLocation(s, unitId); s.Units.Remove(unitId);
            });
        }
        public CommandResult Move(int unitId, bool toBoard, int destination, int version)
        {
            return Execute(version, "Move unit " + unitId + (toBoard ? " to tile " : " to bench ") + destination, s => {
                Require(s.Units.ContainsKey(unitId), "Unit no longer exists.");
                int[] target = toBoard ? s.Board : s.Bench;
                Require(destination >= 0 && destination < target.Length, "Invalid destination.");
                Require(!toBoard || Rules.Board.IsPlayerTile(destination), "Use the lower four rows.");
                int index = Array.IndexOf(s.Board, unitId);
                int[] source = s.Board;
                if (index < 0) { source = s.Bench; index = Array.IndexOf(s.Bench, unitId); }
                Require(index >= 0, "Unit has no location.");
                int other = target[destination];
                source[index] = other; target[destination] = unitId;
                Require(s.Board.Count(x => x != 0) <= s.Level, "Board unit limit reached.");
            });
        }
        private void AddExperience(GameState s, int amount)
        {
            s.Experience += amount;
            while (s.Level < Rules.MaxLevel && s.Experience >= Rules.ExperienceToNext[s.Level])
            { s.Experience -= Rules.ExperienceToNext[s.Level]; s.Level++; }
            if (s.Level == Rules.MaxLevel) s.Experience = 0;
        }
        public CommandResult BuyExperience(int version)
        {
            return Execute(version, "Buy experience", s => {
                Require(s.Level < Rules.MaxLevel, "Maximum level reached.");
                Require(s.Gold >= Rules.ExperienceCost, "Not enough gold.");
                s.Gold -= Rules.ExperienceCost; AddExperience(s, Rules.ExperiencePerBuy);
            });
        }

        public CommandResult StartBattle(int version)
        {
            Battle planned = null;
            var result = Execute(version, "Start battle", s => {
                Require(s.Board.Any(x => x != 0), "Place at least one unit.");
                planned = Battle.Create(Rules, s);
                s.Phase = GamePhase.Combat;
            });
            if (result.Success) Battle = planned;
            return result;
        }
        public void AdvanceBattle(double seconds)
        {
            if (current.Phase != GamePhase.Combat || Battle == null) return;
            Battle.Advance(seconds);
            if (!Battle.Finished) return;
            var result = Execute(current.Version, "Settle round " + current.Round, s => {
                Require(s.LastSettledRound != s.Round, "Round already settled.");
                s.Phase = GamePhase.Settlement;
                int settledRound = s.Round;
                bool won = Battle.PlayerWon;
                int interest = Math.Min(Rules.InterestCap, s.Gold / Rules.InterestThreshold);
                s.Streak = won ? Math.Max(0, s.Streak) + 1 : Math.Min(0, s.Streak) - 1;
                int streakGold = Math.Min(3, Math.Abs(s.Streak) / 2);
                int income = Rules.BaseIncome + interest + streakGold + Rules.FixedRewardGold + (won ? Rules.WinGold : 0);
                s.Gold += income;
                s.History.Add("R" + settledRound + " " + (won ? "WIN" : "LOSS/DRAW") +
                    "; income=" + income + " (base=" + Rules.BaseIncome + ", interest=" + interest +
                    ", streak=" + streakGold + ", reward=" + Rules.FixedRewardGold + ")");
                if (!won) s.Lives--;
                s.LastSettledRound = settledRound;
                ItemSystem.Issue(s,Rules.ItemRewardCycle[(settledRound-1)%Rules.ItemRewardCycle.Length],"Round:"+settledRound);
                AddExperience(s, Rules.AutomaticExperience);
                if (s.Lives <= 0 || (s.Round == Rules.RoundCount && !won)) s.Phase = GamePhase.Lost;
                else if (s.Round == Rules.RoundCount) s.Phase = GamePhase.Won;
                else
                {
                    s.Round++;
                    if (!s.ShopLocked) RefreshShop(s);
                    s.Phase = GamePhase.Preparation;
                }
            }, GamePhase.Combat);
            if (!result.Success) throw new InvalidOperationException(result.Message);
        }

        public void Validate(GameState s)
        {
            if (s.Gold < 0 || s.Level < 1 || s.Level > Rules.MaxLevel || s.Experience < 0 ||
                s.Lives < 0 || s.Round < 1 || s.Round > Rules.RoundCount ||
                s.Board.Length != Rules.Board.Count || s.Bench.Length != Rules.BenchSize || s.Shop.Length != Rules.ShopSize)
                throw new InvalidOperationException("Invalid player state.");
            var locations = new HashSet<int>();
            for (int i = 0; i < s.Board.Length; i++)
                if (s.Board[i] != 0 && !Rules.Board.IsPlayerTile(i)) throw new InvalidOperationException("Enemy-half placement.");
            foreach (int id in s.Board.Concat(s.Bench).Where(x => x != 0))
                if (!s.Units.ContainsKey(id) || !locations.Add(id)) throw new InvalidOperationException("Invalid/duplicate location.");
            if (locations.Count != s.Units.Count || s.Board.Count(x => x != 0) > s.Level)
                throw new InvalidOperationException("Unit ownership/placement mismatch.");
            foreach (var unit in s.Units.Values)
                if (unit.Id <= 0 || unit.Star < 1 || unit.Star > 3 || !Rules.Champions.ContainsKey(unit.ChampionId))
                    throw new InvalidOperationException("Invalid unit definition.");
            var offers = new HashSet<int>();
            foreach (var offer in s.Shop.Where(x => x != null))
                if (!Rules.Champions.ContainsKey(offer.ChampionId) || !offers.Add(offer.Id))
                    throw new InvalidOperationException("Invalid shop offer.");
            foreach (var c in Rules.Champions.Values)
            {
                int free;
                if (!s.Available.TryGetValue(c.Id, out free) || free < 0) throw new InvalidOperationException("Negative/missing pool.");
                int reserved = s.Shop.Count(x => x != null && x.ChampionId == c.Id);
                int owned = s.Units.Values.Where(x => x.ChampionId == c.Id).Sum(x => x.Copies);
                if (free + reserved + owned != c.PoolCopies) throw new InvalidOperationException("Pool conservation failed: " + c.Id);
            }
            ValidateItems(s);
        }
    }
}
