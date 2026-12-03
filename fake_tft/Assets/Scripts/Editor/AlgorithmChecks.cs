using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using TftPrototype.Core;
using TftPrototype.Runtime;

namespace TftPrototype.Verification
{
    // The same checks run in the Unity editor and in the standalone Mono test harness.
    public static class AlgorithmChecks
    {
        private static void Assert(bool value, string message)
        { if (!value) throw new Exception(message); }
        private static void Ok(CommandResult result) { Assert(result.Success, result.Message); }
        private static void Throws(Action action)
        {
            bool threw = false;
            try { action(); } catch (ArgumentException) { threw = true; }
            Assert(threw, "Expected rejected invalid input.");
        }
        private static Rules Fixture(int gold = 10000, int bench = 9, int copies = 100,
            int championCount = 12, int rounds = 10, int level = 3)
        {
            return new Rules(Enumerable.Range(0, championCount).Select(i => new ChampionDefinition(
                "c" + i, "Test " + i, 1, copies, 500, 80, 1, 1, 0, "TestTrait")),
                new[]{new TraitDefinition("TestTrait", new[]{2,4,6}, .1, .1)}, gold, bench, rounds, level);
        }
        private static string Fingerprint(GameState s)
        {
            return string.Join("|", new[] {
                s.Version+","+s.Gold+","+s.Level+","+s.Experience+","+s.Round+","+s.Lives+","+s.Phase+","+s.Streak,
                s.ShopRandom+","+s.EnemyRandom+","+s.NextUnitId+","+s.NextOfferId+","+s.ShopLocked+","+s.LastSettledRound,
                string.Join(",", s.Board), string.Join(",", s.Bench),
                string.Join(",", s.Shop.Select(x => x == null ? "null" : x.Id+":"+x.ChampionId)),
                string.Join(",", s.Units.Values.OrderBy(x => x.Id).Select(x => x.Id+":"+x.ChampionId+":"+x.Star+":"+string.Join("/",x.Equipment))),
                string.Join(",", s.Available.OrderBy(x => x.Key).Select(x => x.Key+":"+x.Value)),
                s.NextItemId+":"+string.Join(",",s.ItemInventory),
                string.Join(",",s.Items.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value.DefinitionId+":"+x.Value.Origin+":"+string.Join("/",x.Value.Components))),
                string.Join(",",s.IssuedComponents.OrderBy(x=>x.Key).Select(x=>x.Key+":"+x.Value)),
                string.Join(",",s.PendingItems.Select(x=>x.DefinitionId+":"+x.Origin)),
                string.Join(";", s.History)
            });
        }
        private static int Acquire(GameSession session, string champion)
        {
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                var s = session.Snapshot;
                var offer = s.Shop.FirstOrDefault(x => x != null && x.ChampionId == champion);
                if (offer != null)
                {
                    Ok(session.Buy(offer.Id, s.Version));
                    return session.Snapshot.Units.Values.Where(x => x.ChampionId == champion).OrderBy(x => x.Id).First().Id;
                }
                Ok(session.Reroll(s.Version));
            }
            throw new Exception("Could not find fixture champion " + champion);
        }
        private static CombatUnit Fighter(int id, int team, int tile, double hp = 100, double ad = 100, int range = 1)
        {
            return new CombatUnit { Id = id, Name = "Test" + id, Team = team, Tile = tile,
                Health = hp, MaxHealth = hp, Attack = ad, Armor = 0, Range = range, AttackInterval = 1 };
        }
        public static string RunAll()
        {
            var tests = new List<KeyValuePair<string, Action>>();
            Action<string, Action> add = (id, action) => tests.Add(new KeyValuePair<string, Action>(id, action));
            add("DATA01 invalid references rejected", () => {
                Throws(() => new Rules(new[]{new ChampionDefinition("bad", "bad", 1, 1, 1, 1, 1, 1, 0, "missing")},
                    new TraitDefinition[0]));
            });
            add("HEX01 symmetric adjacency and distance", () => {
                var board = new HexBoard(7, 8, 4);
                for (int t = 0; t < board.Count; t++)
                {
                    Assert(board.Distance(t,t) == 0, "Nonzero self-distance.");
                    foreach (int n in board.Neighbors(t))
                        Assert(board.Neighbors(n).Contains(t) && board.Distance(t,n) == 1, "Broken neighbor conversion.");
                }
                Assert(board.Neighbors(0).Length == 2, "Corner neighbor count.");
            });
            add("PATH01 shortest path to attack range", () => {
                var board = new HexBoard(7,8,4);
                var path = board.FindAttackPath(49, 0, 2, new HashSet<int>{0,49});
                Assert(path != null && path.Count == board.Distance(49,0)-2, "Not a shortest range path.");
                int prev = 49;
                foreach (int tile in path) { Assert(board.Distance(prev,tile) == 1 && tile != 0, "Invalid path hop."); prev=tile; }
            });
            add("PATH02 blocked path terminates", () => {
                var board = new HexBoard(7,8,4);
                var occupied = new HashSet<int>(board.Neighbors(49)); occupied.Add(0);
                Assert(board.FindAttackPath(49,0,1,occupied) == null, "Escaped an enclosed start.");
            });
            add("TARGET01 nearest valid target and stable tie", () => {
                var board = new HexBoard(7,8,4); var source = Fighter(1,0,30);
                var near = Fighter(3,1,31); var far = Fighter(2,1,0);
                Assert(Battle.FindTarget(board,source,new[]{far,near, Fighter(4,1,6)}).Id == 3, "Best candidate overwritten.");
                var tie = Fighter(2,1,29);
                Assert(Battle.FindTarget(board,source,new[]{near,tie}).Id == 2, "Tie not stable.");
                tie.Health = 0;
                Assert(Battle.FindTarget(board,source,new[]{tie,near}).Id == 3, "Dead target selected.");
            });
            add("TIME01 heap time/phase/sequence ordering", () => {
                var queue = new EventQueue();
                queue.Push(new BattleEvent{Time=5,Phase=1,Sequence=0});
                queue.Push(new BattleEvent{Time=5,Phase=0,Sequence=2});
                queue.Push(new BattleEvent{Time=5,Phase=0,Sequence=1});
                queue.Push(new BattleEvent{Time=1,Phase=1,Sequence=3});
                Assert(queue.Pop().Sequence == 3 && queue.Pop().Sequence == 1 && queue.Pop().Sequence == 2 &&
                    queue.Pop().Sequence == 0, "Incorrect event ordering.");
            });
            add("SHOP01 deterministic independent seeds", () => {
                var a = new GameSession(Fixture(),1308); var b = new GameSession(Fixture(),1308);
                for (int i=0;i<100;i++) { Assert(Fingerprint(a.Snapshot)==Fingerprint(b.Snapshot),"Seed divergence.");
                    Ok(a.Reroll(a.Snapshot.Version)); Ok(b.Reroll(b.Snapshot.Version)); }
            });
            add("SHOP02 reserve last copies and empty pool", () => {
                var session = new GameSession(Fixture(copies:1,championCount:3),1);
                var s = session.Snapshot;
                Assert(s.Shop.Count(x=>x!=null)==3 && s.Available.Values.Sum()==0,"Oversold scarce pool.");
                foreach (var offer in s.Shop.Where(x=>x!=null)) Ok(session.Buy(offer.Id,session.Snapshot.Version));
                Ok(session.Reroll(session.Snapshot.Version));
                Assert(session.Snapshot.Shop.All(x=>x==null),"Exhausted pool should give empty offers.");
                session.Validate(session.Snapshot);
            });
            add("SHOP03 50000 slots across 10000 fixed seeds", () => {
                var rules = Rules.CreatePrototype(); int tier1=0, tier2=0;
                for (uint seed=1;seed<=10000;seed++)
                {
                    var session = new GameSession(rules,seed);
                    foreach (var offer in session.Snapshot.Shop)
                    {
                        Assert(offer!=null,"Unexpected empty offer.");
                        int cost=rules.Champions[offer.ChampionId].Cost;
                        if(cost==1)tier1++; else if(cost==2)tier2++; else throw new Exception("Level 3 invalid tier.");
                    }
                    session.Validate(session.Snapshot);
                }
                double share=tier1/50000.0;
                Assert(share>.735 && share<.765 && tier1+tier2==50000,"Distribution outside predeclared 73.5%-76.5% band: "+share);
            });
            add("BUY01 insufficient gold is fully atomic", () => {
                var session=new GameSession(Fixture(gold:0),3); var s=session.Snapshot; string before=Fingerprint(s);
                Assert(!session.Buy(s.Shop.First(x=>x!=null).Id,s.Version).Success,"Bought without gold.");
                Assert(!session.Reroll(s.Version).Success && Fingerprint(session.Snapshot)==before,"Failure changed state or RNG.");
            });
            add("BUY02 stale version and offer rejected", () => {
                var session=new GameSession(Fixture(),3); var old=session.Snapshot;
                Ok(session.Reroll(old.Version)); string before=Fingerprint(session.Snapshot);
                Assert(!session.Buy(old.Shop[0].Id,old.Version).Success,"Stale version accepted.");
                Assert(!session.Buy(old.Shop[0].Id,session.Snapshot.Version).Success,"Stale offer accepted.");
                Assert(Fingerprint(session.Snapshot)==before,"Stale request changed state.");
            });
            add("MERGE01 chain merge preserves board identity and pool", () => {
                var session=new GameSession(Fixture(championCount:1),4); int root=Acquire(session,"c0");
                Ok(session.Move(root,true,28,session.Snapshot.Version));
                for(int i=1;i<9;i++)Acquire(session,"c0");
                var s=session.Snapshot;
                Assert(s.Units.Count==1 && s.Units[root].Star==3 && s.Board[28]==root,"Incorrect chain merge.");
                session.Validate(s); Ok(session.Sell(root,s.Version));
                Assert(session.Snapshot.Units.Count==0,"Sale did not remove merged unit."); session.Validate(session.Snapshot);
            });
            add("MERGE02 full bench permits immediate merge", () => {
                var session=new GameSession(Fixture(bench:2,championCount:1),5);
                Acquire(session,"c0"); Acquire(session,"c0");
                Assert(session.Snapshot.Bench.All(x=>x!=0),"Fixture not full.");
                Acquire(session,"c0");
                Assert(session.Snapshot.Units.Count==1 && session.Snapshot.Units.Values.First().Star==2,"Full bench merge blocked.");
            });
            add("MERGE03 full bench rejects unrelated purchase atomically", () => {
                var session=new GameSession(Fixture(bench:1,championCount:2),6); Acquire(session,"c0");
                ShopOffer offer=null;
                for(int i=0;i<100 && offer==null;i++) { offer=session.Snapshot.Shop.FirstOrDefault(x=>x!=null && x.ChampionId=="c1");
                    if(offer==null)Ok(session.Reroll(session.Snapshot.Version)); }
                Assert(offer!=null,"Fixture unavailable."); var before=Fingerprint(session.Snapshot);
                Assert(!session.Buy(offer.Id,session.Snapshot.Version).Success,"Full bench purchase accepted.");
                Assert(Fingerprint(session.Snapshot)==before,"Partial full-bench purchase.");
            });
            add("MOVE01 cap rejection, swap, enemy-half rejection", () => {
                var session=new GameSession(Fixture(),7); int[] ids=Enumerable.Range(0,4).Select(i=>Acquire(session,"c"+i)).ToArray();
                for(int i=0;i<3;i++)Ok(session.Move(ids[i],true,28+i,session.Snapshot.Version));
                string before=Fingerprint(session.Snapshot);
                Assert(!session.Move(ids[3],true,31,session.Snapshot.Version).Success && Fingerprint(session.Snapshot)==before,"Board cap failure.");
                Ok(session.Move(ids[3],true,28,session.Snapshot.Version));
                Assert(session.Snapshot.Board[28]==ids[3] && session.Snapshot.Bench.Contains(ids[0]),"Swap lost a unit.");
                Assert(!session.Move(ids[3],true,0,session.Snapshot.Version).Success,"Enemy-half placement accepted.");
            });
            add("TRAIT01 duplicate champions count once; modifiers do not accumulate", () => {
                var session=new GameSession(Fixture(),8); Acquire(session,"c0");Acquire(session,"c0");Acquire(session,"c1");
                int index=28;foreach(int id in session.Snapshot.Units.Keys.OrderBy(x=>x))Ok(session.Move(id,true,index++,session.Snapshot.Version));
                var s=session.Snapshot;var t=TraitSystem.Calculate(session.Rules,s).Single();
                Assert(t.Count==2 && t.Tier==1,"Duplicate inflated synergy.");
                var a=Battle.Create(session.Rules,s.Copy()).Snapshot.Where(x=>x.Team==0).ToArray();
                var b=Battle.Create(session.Rules,s.Copy()).Snapshot.Where(x=>x.Team==0).ToArray();
                Assert(a.All(x=>Math.Abs(x.MaxHealth-550)<.001) && a.Zip(b,(x,y)=>x.MaxHealth==y.MaxHealth).All(x=>x),"Modifier accumulated.");
            });
            add("LEVEL01 exact boundary and maximum cap", () => {
                var session=new GameSession(Fixture(),9);
                Ok(session.BuyExperience(session.Snapshot.Version));Assert(session.Snapshot.Level==3 && session.Snapshot.Experience==4,"Premature level.");
                Ok(session.BuyExperience(session.Snapshot.Version));Assert(session.Snapshot.Level==4 && session.Snapshot.Experience==2,"Wrong XP remainder.");
                while(session.Snapshot.Level<9)Ok(session.BuyExperience(session.Snapshot.Version));
                string before=Fingerprint(session.Snapshot);
                Assert(!session.BuyExperience(session.Snapshot.Version).Success && Fingerprint(session.Snapshot)==before,"Max-level purchase changed state.");
            });
            add("HIT01 same-time mutual kill resolves as draw", () => {
                var battle=new Battle(new HexBoard(7,8,4),new[]{Fighter(1,0,28),Fighter(2,1,29)},10);
                battle.Advance(10);
                Assert(battle.Finished && !battle.PlayerWon && battle.Snapshot.All(x=>!x.Alive),"Mutual kill was order-dependent.");
            });
            add("HIT02 armor and scheduled hit timing", () => {
                var enemy=Fighter(2,1,29,200,1);enemy.Armor=100;
                var battle=new Battle(new HexBoard(7,8,4),new[]{Fighter(1,0,28,1000,100),enemy},10);
                battle.Advance(.299);Assert(battle.Snapshot.Single(x=>x.Id==2).Health==200,"Hit before windup.");
                battle.Advance(.001);Assert(battle.Snapshot.Single(x=>x.Id==2).Health==150,"Armor or hit time incorrect.");
            });
            add("COMBAT01 frame chunk independence and unique occupancy", () => {
                var board=new HexBoard(7,8,4);
                var fighters=new[]{Fighter(1,0,49,500,50),Fighter(2,0,50,500,50),Fighter(3,1,0,500,50),Fighter(4,1,1,500,50)};
                var a=new Battle(board,fighters,30);var b=new Battle(board,fighters,30);
                a.Advance(30);
                for(int i=0;i<3000;i++) { b.Advance(.01);var live=b.Snapshot.Where(x=>x.Alive).ToArray();
                    Assert(live.Select(x=>x.Tile).Distinct().Count()==live.Length,"Duplicate combat occupancy."); }
                Assert(a.Finished && b.Finished && string.Join("|",a.Log)==string.Join("|",b.Log),"Frame-dependent simulation.");
                Assert(a.Snapshot.Zip(b.Snapshot,(x,y)=>x.Health==y.Health && x.Tile==y.Tile).All(x=>x),"Combat state divergence.");
            });
            add("END01 timeout terminates and does not repeat", () => {
                var battle=new Battle(new HexBoard(7,8,4),new[]{Fighter(1,0,28,1000000,1),Fighter(2,1,29,1000000,1)},1);
                battle.Advance(5);int logs=battle.Log.Count;battle.Advance(10);
                Assert(battle.Finished && !battle.PlayerWon && battle.TimeMilliseconds==1000 && battle.Log.Count==logs,"Bad timeout lifecycle.");
                Throws(()=>battle.Advance(double.NaN));
            });
            add("ECON01 interest before payout, lock, settlement once", () => {
                var session=new GameSession(Fixture(gold:20,championCount:1),10);
                int unit=Acquire(session,"c0");Acquire(session,"c0");Acquire(session,"c0"); // 2-star, 17 gold
                Ok(session.Move(unit,true,28,session.Snapshot.Version));Ok(session.ToggleLock(session.Snapshot.Version));
                var before=session.Snapshot;string shop=string.Join(",",before.Shop.Select(x=>x==null?"null":x.Id.ToString()));
                Ok(session.StartBattle(before.Version));session.AdvanceBattle(60);var after=session.Snapshot;
                Assert(after.LastSettledRound==1 && after.Round==2 && after.Gold==26,"Expected 17 + base5 + interest1 + reward2 + win1.");
                Assert(shop==string.Join(",",after.Shop.Select(x=>x==null?"null":x.Id.ToString())),"Locked shop changed.");
                string fingerprint=Fingerprint(after);session.AdvanceBattle(60);Assert(Fingerprint(session.Snapshot)==fingerprint,"Duplicate settlement.");
                Assert(after.Units[unit].Star==2 && after.Board[28]==unit,"Combat changed preparation roster.");
            });
            add("PVE01 entire ten-round campaign reaches terminal state", () => {
                var rules=Fixture(championCount:1);var session=new GameSession(rules,11);
                for(int i=0;i<27;i++)Acquire(session,"c0");
                var ids=session.Snapshot.Units.Keys.OrderBy(x=>x).ToArray();Assert(ids.Length==3,"Expected three 3-stars.");
                for(int i=0;i<ids.Length;i++)Ok(session.Move(ids[i],true,28+i,session.Snapshot.Version));
                int count=0;
                while(session.Snapshot.Phase==GamePhase.Preparation && count<20)
                {
                    Ok(session.StartBattle(session.Snapshot.Version));session.AdvanceBattle(60);count++;session.Validate(session.Snapshot);
                }
                Assert(count==10 && session.Snapshot.Phase==GamePhase.Won && session.Snapshot.LastSettledRound==10,"Campaign did not finish in ten rounds.");
                Assert(!session.StartBattle(session.Snapshot.Version).Success,"Terminal state accepted new battle.");
            });
            add("STATE01 snapshots cannot mutate session", () => {
                var session=new GameSession(Fixture(),12);string before=Fingerprint(session.Snapshot);var copy=session.Snapshot;
                copy.Gold=0;copy.Available.Clear();copy.Shop[0].ChampionId="invalid";copy.Board[0]=123;
                Assert(Fingerprint(session.Snapshot)==before,"Snapshot leaked mutable session state.");
            });
            add("STATE02 mixed command sequences preserve invariants", () => {
                for(uint seed=1;seed<=12;seed++)
                {
                    var session=new GameSession(Fixture(),seed);uint rng=seed;
                    for(int step=0;step<250;step++)
                    {
                        var s=session.Snapshot;switch(RandomStream.Below(ref rng,5))
                        {
                            case 0: session.Reroll(s.Version);break;
                            case 1: var offer=s.Shop[RandomStream.Below(ref rng,5)];if(offer!=null)session.Buy(offer.Id,s.Version);break;
                            case 2: if(s.Units.Count>0)session.Sell(s.Units.Keys.OrderBy(x=>x).First(),s.Version);break;
                            case 3: if(s.Units.Count>0)session.Move(s.Units.Keys.OrderBy(x=>x).Last(),true,28+RandomStream.Below(ref rng,28),s.Version);break;
                            case 4: session.BuyExperience(s.Version);break;
                        }
                        session.Validate(session.Snapshot);
                    }
                }
            });

            add("FIELD01 hex centers, corners, adjacency match drawing", () => {
                var board=new HexBoard(7,8,4);
                for(int tile=0;tile<56;tile++)
                {
                    var point=FieldLayout.TileCenter(tile);
                    Assert(FieldLayout.TileAt(point)==tile,"Wrong center hit.");
                    Assert(!FieldLayout.ContainsHex(new FieldPoint(point.X+FieldLayout.HexWidth*.49,point.Y-51),point,52),"Bounding-box corner accepted as hex.");
                    foreach(int next in board.Neighbors(tile))
                    {
                        var other=FieldLayout.TileCenter(next);double dx=point.X-other.X,dy=point.Y-other.Y;
                        Assert(Math.Abs(Math.Sqrt(dx*dx+dy*dy)-FieldLayout.HexWidth)<.00001,"Visual and logical hex adjacency disagree.");
                    }
                }
                for(int i=0;i<9;i++)Assert(FieldLayout.BenchAt(FieldLayout.Bench(i).Center)==i,"Wrong bench hit.");
                Assert(FieldLayout.TileAt(new FieldPoint(0,0))==-1,"Background treated as tile.");
            });
            add("FIELD02 resize transform keeps pointer on correct tile", () => {
                double[][] screens={new[]{1600.0,1000.0},new[]{1920.0,1080.0},new[]{1280.0,720.0},new[]{800.0,1000.0}};
                foreach(var screen in screens)for(int tile=0;tile<56;tile++)
                {
                    double scale=Math.Min(screen[0]/1600,screen[1]/1000);var p=FieldLayout.TileCenter(tile);
                    var converted=FieldLayout.FromScreen(p.X*scale+(screen[0]-1600*scale)/2,
                        p.Y*scale+(screen[1]-1000*scale)/2,screen[0],screen[1]);
                    Assert(FieldLayout.TileAt(converted)==tile,"Resize drift.");
                }
            });
            add("DRAG01 press does not move; release commits once", () => {
                var session=new GameSession(Fixture(championCount:1),21);int id=Acquire(session,"c0");var drag=new PlacementDrag();
                string before=Fingerprint(session.Snapshot);
                Assert(drag.Begin(session.Snapshot,id)&&Fingerprint(session.Snapshot)==before,"Pickup mutated game state.");
                Ok(drag.Release(session,FieldLayout.TileCenter(28)));
                Assert(!drag.Active&&session.Snapshot.Board[28]==id,"Release did not place unit.");
                string after=Fingerprint(session.Snapshot);
                Assert(drag.Release(session,FieldLayout.TileCenter(29))==null&&Fingerprint(session.Snapshot)==after,"Release committed twice.");
            });
            add("DRAG02 outside release and escape cancel preserve location", () => {
                var session=new GameSession(Fixture(championCount:1),22);int id=Acquire(session,"c0");var drag=new PlacementDrag();
                string before=Fingerprint(session.Snapshot);Assert(drag.Begin(session.Snapshot,id),"Pickup failed.");
                Assert(drag.Release(session,new FieldPoint(20,200))==null&&!drag.Active,"Outside release not cancelled.");
                Assert(Fingerprint(session.Snapshot)==before,"Outside release changed state.");
                drag.Begin(session.Snapshot,id);drag.Cancel();Assert(!drag.Active&&Fingerprint(session.Snapshot)==before,"Cancel changed state.");
            });
            add("DRAG03 occupied destinations exchange; enemy area restores", () => {
                var session=new GameSession(Fixture(),23);int a=Acquire(session,"c0"),b=Acquire(session,"c1");var drag=new PlacementDrag();
                Ok(session.Move(a,true,28,session.Snapshot.Version));int bench=Array.IndexOf(session.Snapshot.Bench,b);
                drag.Begin(session.Snapshot,b);Ok(drag.Release(session,FieldLayout.TileCenter(28)));
                Assert(session.Snapshot.Board[28]==b&&session.Snapshot.Bench[bench]==a,"Drag swap lost a unit.");
                string before=Fingerprint(session.Snapshot);drag.Begin(session.Snapshot,b);
                Assert(!drag.Release(session,FieldLayout.TileCenter(0)).Success&&Fingerprint(session.Snapshot)==before,"Enemy-half drop mutated state.");
                drag.Begin(session.Snapshot,b);Ok(drag.Release(session,FieldLayout.Bench(bench).Center));
                Assert(session.Snapshot.Board[28]==a&&session.Snapshot.Bench[bench]==b,"Board-to-bench swap failed.");
            });
            add("DRAG04 selling releases pool and grants gold once", () => {
                var session=new GameSession(Fixture(championCount:1),24);int id=Acquire(session,"c0");var drag=new PlacementDrag();
                var before=session.Snapshot;drag.Begin(before,id);Ok(drag.Release(session,FieldLayout.SellArea.Center));
                var after=session.Snapshot;
                Assert(!after.Units.ContainsKey(id)&&after.Gold==before.Gold+1&&after.Available["c0"]==before.Available["c0"]+1,"Drag sale not settled.");
                Assert(drag.Release(session,FieldLayout.SellArea.Center)==null,"Sale repeated.");
            });
            add("DRAG05 stale pickup and combat reject release", () => {
                var session=new GameSession(Fixture(championCount:1),25);int id=Acquire(session,"c0");var drag=new PlacementDrag();
                drag.Begin(session.Snapshot,id);Ok(session.Reroll(session.Snapshot.Version));string before=Fingerprint(session.Snapshot);
                Assert(!drag.Release(session,FieldLayout.TileCenter(28)).Success&&Fingerprint(session.Snapshot)==before,"Stale drag applied.");
                Ok(session.Move(id,true,28,session.Snapshot.Version));drag.Begin(session.Snapshot,id);Ok(session.StartBattle(session.Snapshot.Version));
                before=Fingerprint(session.Snapshot);
                Assert(!drag.Release(session,FieldLayout.TileCenter(29)).Success&&Fingerprint(session.Snapshot)==before,"Combat transition accepted drag.");
                Assert(!drag.Begin(session.Snapshot,id),"Combat pickup allowed.");
            });

            ItemTraitChecks.Register(add);
            var report=new List<string>{"TFT algorithm checks", "Rules: "+Rules.Version,
                "OriginalVerified=false; synthetic fixtures; no game build generated", "UTC: "+DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture)};
            int passed=0;var timer=Stopwatch.StartNew();
            foreach(var test in tests)
            {
                try { test.Value();report.Add("PASS "+test.Key);passed++; }
                catch(Exception error) { report.Add("FAIL "+test.Key+" :: "+error); }
            }
            timer.Stop();report.Add("Result: "+passed+"/"+tests.Count+" passed; elapsed="+timer.ElapsedMilliseconds+"ms");
            string text=string.Join(Environment.NewLine,report);
            if(passed!=tests.Count)throw new Exception(text);
            return text;
        }
    }
}
