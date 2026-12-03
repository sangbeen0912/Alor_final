using System;
using System.Collections.Generic;
using System.Linq;

namespace TftPrototype.Core
{
    public enum UnitAction { Searching, Moving, Attacking, Waiting, Dead }
    public sealed class CombatUnit
    {
        public int Id, Team, Tile, TargetId, Range,OwnedUnitId,Star,AttackCount,BurstEvery;
        public string Name,ChampionId;
        public double Health, MaxHealth, Attack, Armor, AttackInterval;
        public double BaseHealth,BaseAttack,BaseArmor,BaseAttackPeriod,StaticAttackSpeed,DamageAmp,DamageReduction,DistanceAmp,BurstAttack;
        public List<CombatEquipment> Equipment=new List<CombatEquipment>();
        public List<CombatModifier> Modifiers=new List<CombatModifier>();
        public List<CombatShield> Shields=new List<CombatShield>();
        public BurningEffect Burn;
        public double Shield {get{return Shields.Sum(x=>x.Amount);}}
        public long NextAttackAt, NextMoveAt;
        public UnitAction Action;
        public bool Alive { get { return Health > 0; } }
        public CombatUnit Copy()
        {
            var c=(CombatUnit)MemberwiseClone();c.Equipment=Equipment.Select(x=>x.Copy()).ToList();
            c.Modifiers=Modifiers.Select(x=>x.Copy()).ToList();c.Shields=Shields.Select(x=>x.Copy()).ToList();
            c.Burn=Burn==null?null:Burn.Copy();return c;
        }
    }

    internal sealed class BattleEvent
    {
        public long Time, Sequence;
        public int Phase, Source, Target;
        public double Damage;
        public bool CanProc,TrueDamage;
        public string Tag;
    }
    // Small stable binary min-heap: no dependency on a particular Unity/.NET PriorityQueue API.
    internal sealed class EventQueue
    {
        private readonly List<BattleEvent> heap = new List<BattleEvent>();
        public int Count { get { return heap.Count; } }
        private static bool Before(BattleEvent a, BattleEvent b)
        {
            if (a.Time != b.Time) return a.Time < b.Time;
            if (a.Phase != b.Phase) return a.Phase < b.Phase;
            return a.Sequence < b.Sequence;
        }
        public BattleEvent Peek() { return heap[0]; }
        public void Push(BattleEvent item)
        {
            heap.Add(item); int i = heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2; if (!Before(item, heap[p])) break;
                heap[i] = heap[p]; i = p;
            }
            heap[i] = item;
        }
        public BattleEvent Pop()
        {
            var result = heap[0]; var last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return result;
            int i = 0;
            while (i * 2 + 1 < heap.Count)
            {
                int child = i * 2 + 1;
                if (child + 1 < heap.Count && Before(heap[child + 1], heap[child])) child++;
                if (!Before(heap[child], last)) break;
                heap[i] = heap[child]; i = child;
            }
            heap[i] = last; return result;
        }
    }

    public sealed partial class Battle
    {
        private readonly HexBoard board;
        private readonly Dictionary<int, CombatUnit> units;
        private readonly EventQueue events = new EventQueue();
        private readonly long limit;
        private long sequence;
        private double requestedMilliseconds;
        public long TimeMilliseconds { get; private set; }
        public int PathSearches { get; private set; }
        public int PeakQueueSize { get; private set; }
        public bool Finished { get; private set; }
        public bool PlayerWon { get; private set; }
        public string Result { get; private set; }
        public readonly List<string> Log = new List<string>();
        public CombatUnit[] Snapshot { get { return units.Values.OrderBy(x => x.Id).Select(x => x.Copy()).ToArray(); } }

        public Battle(HexBoard board, IEnumerable<CombatUnit> combatants, double limitSeconds)
        {
            this.board = board; limit = (long)(limitSeconds * 1000);
            units = combatants.ToDictionary(x => x.Id, x => x.Copy());
            if (limit <= 0 || units.Count == 0 || units.Values.Select(x => x.Tile).Distinct().Count() != units.Count)
                throw new ArgumentException("Invalid battle layout or time limit.");
            foreach (var u in units.Values)
                if (u.Id <= 0 || (u.Team != 0 && u.Team != 1) || !board.IsValid(u.Tile) ||
                    u.Health <= 0 || u.Health > u.MaxHealth || u.Attack <= 0 || u.Armor < 0 || u.Range < 1 || u.AttackInterval <= 0)
                    throw new ArgumentException("Invalid battle unit: " + u.Id);
            foreach(var u in units.Values)InitializeBaselines(u);
            Schedule(new BattleEvent{Time=0,Phase=-1});
            Schedule(new BattleEvent { Time = 0, Phase = 1 });
        }

        public static Battle Create(Rules rules, GameState state)
        {
            var fighters = new List<CombatUnit>();
            var traits = TraitSystem.Calculate(rules, state);
            int battleId = 1;
            for (int tile = 0; tile < state.Board.Length; tile++)
            {
                int ownedId = state.Board[tile]; if (ownedId == 0) continue;
                var owned = state.Units[ownedId]; var c = rules.Champions[owned.ChampionId];
                var stats=StatResolver.Resolve(rules,state,owned,traits);
                var unit=MakeUnit(c,battleId++,0,tile,owned.Star,1,1);unit.OwnedUnitId=owned.Id;
                unit.Health=unit.MaxHealth=stats.Health;unit.Attack=stats.Attack;unit.Armor=stats.Armor;
                unit.AttackInterval=stats.AttackInterval;unit.BaseAttackPeriod=c.AttackInterval;
                unit.StaticAttackSpeed=stats.AttackSpeed;unit.DamageAmp=stats.DamageAmp;unit.DamageReduction=stats.DamageReduction;
                unit.DistanceAmp=stats.DistanceAmp;unit.BurstEvery=stats.BurstEvery;unit.BurstAttack=stats.BurstAttack;
                if(stats.ShieldPercent>0)unit.Shields.Add(new CombatShield{Source="start",Amount=stats.Health*stats.ShieldPercent,ExpiresAt=8000});
                unit.Equipment=owned.Equipment.Select(id=>new CombatEquipment{ItemId=id,Definition=rules.Items.Definitions[state.Items[id].DefinitionId]}).ToList();
                fighters.Add(unit);
            }
            // Deliberately generated encounters, not the original 30 TFT PvE rounds.
            int count = Math.Min(8, 1 + state.Round / 2), cost = Math.Min(5, 1 + state.Round / 3);
            var choices = rules.Champions.Values.Where(c => c.Cost == cost).OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            if (choices.Length == 0) choices = rules.Champions.Values.OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
            int[] spawn = { 10, 9, 11, 8, 12, 7, 13, 3 };
            for (int i = 0; i < count; i++)
            {
                var c = choices[RandomStream.Below(ref state.EnemyRandom, choices.Length)];
                fighters.Add(MakeUnit(c, battleId++, 1, spawn[i], state.Round >= 7 ? 2 : 1, 1, 1));
            }
            return new Battle(rules.Board, fighters, rules.BattleLimitSeconds);
        }
        private static CombatUnit MakeUnit(ChampionDefinition c, int id, int team, int tile, int star, double hp, double ad)
        {
            double growth = Math.Pow(1.8, star - 1);
            return new CombatUnit { Id = id, Name = c.Name + " " + new string('*', star),ChampionId=c.Id,Star=star, Team = team,
                Tile = tile, Health = c.Health * growth * hp, MaxHealth = c.Health * growth * hp,
                Attack = c.Attack * growth * ad, Armor = c.Armor, Range = c.Range, AttackInterval = c.AttackInterval };
        }
        private void Schedule(BattleEvent e)
        { e.Sequence = sequence++; events.Push(e); PeakQueueSize = Math.Max(PeakQueueSize, events.Count); }
        private void WriteLog(string message)
        {
            Log.Add((TimeMilliseconds / 1000.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "s " + message);
            if (Log.Count > 300) Log.RemoveAt(0);
        }
        public void Advance(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException("seconds");
            if (Finished) return;
            requestedMilliseconds += seconds * 1000;
            long until = (long)Math.Floor(Math.Min(limit,requestedMilliseconds + .00001));
            while (!Finished && events.Count > 0 && events.Peek().Time <= until)
            {
                TimeMilliseconds = events.Peek().Time;
                if(events.Peek().Phase==-1){events.Pop();TickEffects();}
                else if (events.Peek().Phase == 0) ApplySimultaneousHits();
                else { events.Pop(); Step(); }
                if(events.Count==0||events.Peek().Time!=TimeMilliseconds)CheckEnd();
            }
        }
        // Equal-time hits are calculated against the same pre-hit live set and committed together.
        private void ApplySimultaneousHits()
        {
            var damage = new Dictionary<int, double>();var hits=new List<BattleEvent>();
            while (events.Count > 0 && events.Peek().Time == TimeMilliseconds && events.Peek().Phase == 0)
            {
                var hit = events.Pop(); var target = units[hit.Target];
                if (!target.Alive) continue;
                double value = hit.TrueDamage?hit.Damage:hit.Damage*100/(100+target.Armor)*(1-target.DamageReduction);
                if (!damage.ContainsKey(target.Id)) damage[target.Id] = 0;
                damage[target.Id] += value;
                hits.Add(hit);
                WriteLog("#" + hit.Source + " "+(hit.Tag??"hit")+" #" + target.Id + " for " + value.ToString("F1"));
            }
            foreach (var pair in damage.OrderBy(x => x.Key))
            {
                var unit=units[pair.Key];double remaining=pair.Value;
                foreach(var shield in unit.Shields.OrderBy(x=>x.ExpiresAt).ThenBy(x=>x.Source,StringComparer.Ordinal))
                {double absorbed=Math.Min(shield.Amount,remaining);shield.Amount-=absorbed;remaining-=absorbed;}
                unit.Shields.RemoveAll(x=>x.Amount<=0);unit.Health=Math.Max(0,unit.Health-remaining);
                if (!unit.Alive) { unit.Action = UnitAction.Dead; WriteLog("#" + unit.Id + " dies"); }
            }
            foreach(var hit in hits.Where(x=>x.CanProc))OnBasicHit(hit);
            foreach(var unit in units.Values.Where(x=>x.Alive).OrderBy(x=>x.Id))CheckThresholdEffects(unit);
        }
        public static CombatUnit FindTarget(HexBoard board, CombatUnit source, IEnumerable<CombatUnit> candidates,
            HashSet<int> excluded = null)
        {
            CombatUnit best = null;
            foreach (var candidate in candidates)
            {
                if (!candidate.Alive || candidate.Team == source.Team || (excluded != null && excluded.Contains(candidate.Id))) continue;
                int distance = board.Distance(source.Tile, candidate.Tile);
                if (best == null || distance < board.Distance(source.Tile, best.Tile) ||
                    (distance == board.Distance(source.Tile, best.Tile) && candidate.Id < best.Id)) best = candidate;
            }
            return best;
        }
        private void Step()
        {
            if (TimeMilliseconds >= limit) return;
            var alive = units.Values.Where(x => x.Alive).OrderBy(x => x.Id).ToArray();
            var occupied = new HashSet<int>(alive.Select(x => x.Tile));
            var intentions = new List<KeyValuePair<CombatUnit, int>>();
            foreach (var unit in alive)
            {
                CombatUnit target;
                units.TryGetValue(unit.TargetId, out target);
                if (target == null || !target.Alive || target.Team == unit.Team) target = FindTarget(board, unit, alive);
                var rejected = new HashSet<int>();
                List<int> path = null;
                while (target != null && board.Distance(unit.Tile, target.Tile) > unit.Range)
                {
                    PathSearches++;
                    path = board.FindAttackPath(unit.Tile, target.Tile, unit.Range, occupied);
                    if (path != null) break;
                    rejected.Add(target.Id); target = FindTarget(board, unit, alive, rejected);
                }
                unit.TargetId = target == null ? 0 : target.Id;
                if (target == null) { unit.Action = UnitAction.Waiting; continue; }
                if (board.Distance(unit.Tile, target.Tile) <= unit.Range)
                {
                    unit.Action = UnitAction.Attacking;
                    if (unit.NextAttackAt > TimeMilliseconds) continue;
                    long interval = Math.Max(100, (long)Math.Ceiling(unit.AttackInterval * 10) * 100);
                    long windup = Math.Max(100, (long)Math.Ceiling(interval * .3 / 100) * 100);
                    ScheduleAttack(unit,target,TimeMilliseconds+windup);
                    unit.NextAttackAt = TimeMilliseconds + interval;
                    unit.NextMoveAt = TimeMilliseconds + windup;
                }
                else if (path != null && path.Count > 0 && unit.NextMoveAt <= TimeMilliseconds)
                { intentions.Add(new KeyValuePair<CombatUnit, int>(unit, path[0])); unit.Action = UnitAction.Moving; }
                else unit.Action = UnitAction.Waiting;
            }
            // Conservative policy: cannot enter a tile occupied at step start, including swaps.
            // Contested empty destinations rotate priority each step, then use stable unit IDs.
            var reserved = new HashSet<int>();
            int pivot = alive.Length == 0 ? 0 : (int)(TimeMilliseconds / 100 % alive.Length);
            var rank = alive.Select((u, index) => new {u.Id, Rank = (index - pivot + alive.Length) % alive.Length})
                .ToDictionary(x => x.Id, x => x.Rank);
            foreach (var intent in intentions.OrderBy(x => rank[x.Key.Id]))
            {
                if (occupied.Contains(intent.Value) || !reserved.Add(intent.Value))
                { intent.Key.Action = UnitAction.Waiting; intent.Key.NextMoveAt = TimeMilliseconds + 100; continue; }
                intent.Key.Tile = intent.Value; intent.Key.NextMoveAt = TimeMilliseconds + 400;
            }
            if (alive.Select(x => x.Tile).Distinct().Count() != alive.Length)
                throw new InvalidOperationException("Combat occupancy collision.");
            Schedule(new BattleEvent { Time = TimeMilliseconds + 100, Phase = 1 });
        }
        private void CheckEnd()
        {
            bool player = units.Values.Any(x => x.Team == 0 && x.Alive);
            bool enemy = units.Values.Any(x => x.Team == 1 && x.Alive);
            if (player && enemy && TimeMilliseconds < limit) return;
            Finished = true; PlayerWon = player && !enemy;
            Result = PlayerWon ? "Victory" : !player && enemy ? "Defeat" : "Draw / time limit";
            WriteLog(Result);
        }
    }
}
