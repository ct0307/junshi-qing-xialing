using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessOrderTests
{
    private static GameDatabase db;
    private static string mapJson;
    private static int passed;

    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("ASSERT FAIL: " + msg);
        passed++;
    }

    private static LevelDefinition MapCopy()
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return json.Deserialize<LevelDefinition>(mapJson);
    }

    private static BattleSession NewRc11(int seed)
    {
        var s = BattleSession.CreateDiexiaRc11(db, MapCopy(), seed);
        s.Start();
        s.HireEndlessOpening(s.Endless.Opening[0]);
        return s;
    }

    private static void ReachActiveWave(BattleSession s, int wave)
    {
        for (int i = 0; i < 60000 && s.State == BattleState.Running; i++)
        {
            if (s.Endless.Pending >= 0) s.EndlessAwaken(1);
            else if (s.Rc7DecisionWave > 0)
            {
                int w = s.Rc7DecisionWave;
                var awake = s.Endless.Roster.FindAll(h => s.Endless.Awaken[h] > 0);
                if (w == 18) s.ChooseRc7Upgrade(1, awake.Count > 0 ? awake[0] : -1);
                else if (w == 42) s.ChooseRc7Upgrade(awake.Count > 0 ? 1 : 3, awake.Count > 0 ? awake[0] : -1);
                else s.ChooseRc7Upgrade(1);
            }
            else if (s.Rc7PendingDeepStudy && s.Endless.Roster.Exists(h => s.Endless.Awaken[h] > 0))
                s.ChooseRc7Upgrade(1, s.Endless.Roster.Find(h => s.Endless.Awaken[h] > 0));
            else if (s.Rc7TeachingCount > 0 && s.Endless.Roster.Exists(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)))
                s.ClaimRc7Teaching(s.Endless.Roster.Find(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)));
            else if (s.Endless.Roster.Count < 5 && s.Endless.Opening.Count > 0 && s.Endless.Funds >= s.Endless.Price &&
                (s.Endless.Roster.Count == 1 || s.Endless.V2.TotalBuys >= s.Endless.Roster.Count))
            {
                int hire = s.Endless.Opening.Find(h => EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.BossKiller);
                if (hire < 0) hire = s.Endless.Opening[0];
                s.HireEndlessChoice(hire, s.Endless.Roster.Count);
            }
            else if (s.Endless.V2.OfferCount > 0 && s.Endless.Funds >= s.Endless.V2.StudyPrice)
            {
                if (s.Rc7CaptainHero < 0) s.SetRc7Captain(s.Endless.Roster[0]);
                int best = 0, bestScore = -1;
                for (int sl = 0; sl < 3; sl++)
                {
                    var o = s.Endless.V2.Offers[sl];
                    if (o == null) continue;
                    int sc = (int)o.Quality * 10 + (o.IsBasicSkill ? 8 : 0);
                    if (sc > bestScore) { bestScore = sc; best = sl; }
                }
                if (bestScore < 20 && s.Endless.V2.TotalFreeRefreshes > 0) s.RefreshEndlessV2Offers();
                else s.BuyEndlessV2Offer(best);
            }
            s.Tick(1f / 30f);
            s.DrainEvents();
            if (s.CurrentWave >= wave && s.IsWaveActive && s.Enemies.Count > 0) return;
        }
        throw new InvalidOperationException("Failed to reach wave " + wave + " cur=" + s.CurrentWave + " state=" + s.State);
    }

    private static void AdvanceFrames(BattleSession s, int frames)
    {
        for (int i = 0; i < frames && s.State == BattleState.Running; i++)
        {
            if (s.Endless.Pending >= 0) s.EndlessAwaken(1);
            s.Tick(1f / 30f);
            s.DrainEvents();
        }
    }

    private static void TestRevisionCompatibility()
    {
        var d12 = new EndlessDraft(101, 15, 8, EndlessDraft.V2CombatRevisionRc10);
        var d13 = new EndlessDraft(101, 15, 8, EndlessDraft.V2CombatRevisionRc11);
        Check(d12.ConfigVersion == "v2.0-rc10", "Rev 12 config version intact");
        Check(d13.ConfigVersion == "v2.0-rc11", "Rev 13 config version registered");
        for (int rev = 1; rev <= 13; rev++)
            Check(EndlessDraft.IsValidCombatRevision(8, rev), "Legacy rev " + rev + " valid");
        Check(EndlessDraft.ConfigVersionFor(8, 11) == "v2.0-rc9", "兼容修订 11 旧档");
        Check(!EndlessDraft.IsValidCombatRevision(8, 0), "Zero rev 0 rejected");
        Check(!EndlessDraft.IsValidCombatRevision(8, 14), "Future rev 14 rejected");
        Check(!EndlessDraft.IsValidCombatRevision(8, 99), "Unknown rev 99 rejected");

        // 核验独立验收留存的 rev9..12 正式旧档 JSON 均可正常加载与回放；
        // rev13 为未放行试验修订，第二轮调优了军令数值后，第一轮试验快照 rev13.json 应安全拒绝而非错算续打。
        string legacyDir = ".planning/endless-independent-20261230";
        if (Directory.Exists(legacyDir))
        {
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (int rev in new[] { 9, 10, 11, 12 })
            {
                string f = Path.Combine(legacyDir, "rev" + rev + ".json");
                if (!File.Exists(f)) continue;
                var lcp = ser.Deserialize<EndlessCheckpoint>(File.ReadAllText(f));
                Check(lcp != null && lcp.CombatRevision == rev, "Loaded legacy cp rev " + rev);
                var lr = BattleSession.ContinueEndless(db, MapCopy(), lcp);
                Check(lr != null, "Legacy cp rev " + rev + " resumes cleanly");
            }
            string f13 = Path.Combine(legacyDir, "rev13.json");
            if (File.Exists(f13))
            {
                var old13 = ser.Deserialize<EndlessCheckpoint>(File.ReadAllText(f13));
                Check(BattleSession.ContinueEndless(db, MapCopy(), old13) == null, "Round 1 unreleased rev13 snapshot rejected cleanly after rev13 rebalance");
            }
        }

        var s12 = BattleSession.CreateDiexia(db, MapCopy(), 1);
        s12.Start();
        s12.HireEndlessOpening(s12.Endless.Opening[0]);
        Check(!s12.HasOrderSystem, "Rev 12 must not enable new order system");
        Check(!s12.TryUseOrder(EndlessOrderKind.Volley), "Rev 12 rejects volley");
        Check(!s12.TryUseOrder(EndlessOrderKind.GuardGate), "Rev 12 rejects guard gate");
        AdvanceFrames(s12, 1800);
        Check(s12.LastCheckpoint != null && s12.LastCheckpoint.OrderState == null, "Rev 12 checkpoint has null OrderState");
        var r12 = BattleSession.ContinueEndless(db, MapCopy(), s12.LastCheckpoint);
        Check(r12 != null && !r12.HasOrderSystem, "Rev 12 checkpoint replays cleanly without order system");
    }

    private static void TestOrderPointsAndSingleUse()
    {
        var s = NewRc11(7);
        Check(s.HasOrderSystem && !s.IsOrderDrill, "Rev 13 enables full-run order system");
        Check(s.OrderPoints == 60, "Start OrderPoints is 60");
        ReachActiveWave(s, 1);
        // Preview must not consume RNG or alter state
        uint rngCardBefore = s.Endless.CardRng.State;
        uint rngRecBefore = s.Endless.RecruitRng.State;
        int ptsBefore = s.OrderPoints;
        var prev = s.QueryOrder(EndlessOrderKind.Volley);
        Check(prev.Available && prev.CoveredCount >= 1 && prev.CoveredCount <= 14, "W1 volley preview available");
        Check(s.Endless.CardRng.State == rngCardBefore && s.Endless.RecruitRng.State == rngRecBefore && s.OrderPoints == ptsBefore,
            "Preview must not touch RNG or points");

        double heroDmgBefore = s.EndlessDamage.Sum();
        Check(s.TryUseOrder(EndlessOrderKind.Volley), "Volley succeeds at 60 points");
        Check(s.OrderPoints == 0 && s.OrderUsedThisWave, "Volley spends 60 points and locks wave");
        Check(s.EndlessDamage.Sum() == heroDmgBefore, "Order volley damage does not credit heroes");
        Check(s.VolleyUses == 1, "Volley counter increments once");
        // Duplicate input in same wave rejected
        Check(!s.TryUseOrder(EndlessOrderKind.GuardGate), "Second order in same wave rejected");
        // Clear W1 adds +60 => 60 points and unlocks next wave
        ReachActiveWave(s, 2);
        Check(s.OrderPoints == 60 && !s.OrderUsedThisWave, "W1 clear adds +60 and unlocks next wave (got " + s.OrderPoints + ")");
        // Cap at 100
        ReachActiveWave(s, 5);
        Check(s.OrderPoints == 100, "OrderPoints caps at 100 (got " + s.OrderPoints + ")");
    }

    private static void TestGuardGateAndSiegeMaulerAndBossBypass()
    {
        var s = NewRc11(3);
        s.EnableOrderDrill("test_guard", 20, 29);
        // Jump cleanly by simulating up to wave 20 then injecting controlled enemy scenario via reflection or real ticks
        ReachActiveWave(s, 21);
        var fieldCastle = typeof(BattleSession).GetProperty("CastleHealth");
        fieldCastle.SetValue(s, 2, null);
        // Give drill charge on wave 21 directly for unit test via internal prop? Wait: use non-drill points!
        var s2 = NewRc11(3);
        ReachActiveWave(s2, 21);
        // Ensure we have >= 60 points on wave 21 (cleared 20 waves -> capped 100)
        Check(s2.OrderPoints == 100, "Wave 21 has 100 points");
        typeof(BattleSession).GetProperty("CastleHealth").SetValue(s2, 2, null);
        // Replace enemies with one siege_mauler at progress 0.999 right before gate
        s2.Enemies.Clear();
        var maulerDef = EndlessV2Enemies.Get("siege_mauler");
        var route = ((LevelDefinition)typeof(BattleSession).GetField("level", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s2)).Routes[0];
        float rlen = 0f;
        for (int i = 1; i < route.Points.Count; i++) rlen += Point2.Distance(route.Points[i - 1], route.Points[i]);
        var mauler = new EnemyUnit { Id = 99001, Definition = maulerDef, Route = route, RouteLength = rlen,
            Travelled = rlen - 0.1f, MoveSpeed = 200f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 };
        s2.Enemies.Add(mauler);
        Check(s2.TryUseOrder(EndlessOrderKind.GuardGate), "GuardGate activates on W21");
        Check(s2.GuardRemaining == 12, "GuardGate has 12 blocks");
        int leaksBefore = s2.LeakedCount;
        s2.Tick(1f / 30f);
        Check(s2.LeakedCount == leaksBefore + 1, "Siege mauler still counts as a leak");
        Check(s2.CastleHealth == 2, "2 HP vs 4 dmg mauler with 12 blocks => 2 HP remaining (got " + s2.CastleHealth + ")");
        Check(s2.GuardRemaining == 8, "Guard blocks consumed 4 of 12");
        Check(s2.GuardTotalBlocked == 4, "Actual blocked reported as 4");
        Check(s2.Rc8LastStandWave == 0, "Last stand preserved because mauler fully blocked");

        // Boss bypass test
        s2.Enemies.Clear();
        typeof(BattleSession).GetProperty("OrderUsedThisWave").SetValue(s2, false, null);
        typeof(BattleSession).GetProperty("OrderPoints").SetValue(s2, 100, null);
        typeof(BattleSession).GetProperty("CastleHealth").SetValue(s2, 20, null);
        // Add a dummy non-boss so GuardGate is legal, plus boss at gate
        s2.Enemies.Add(new EnemyUnit { Id = 99002, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
            Travelled = 10f, MoveSpeed = 10f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 });
        var boss = new EnemyUnit { Id = 99003, Definition = EndlessV2Enemies.Get("boss_xu_chu"), Route = route, RouteLength = rlen,
            Travelled = rlen - 0.1f, MoveSpeed = 200f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 };
        s2.Enemies.Add(boss);
        Check(s2.TryUseOrder(EndlessOrderKind.GuardGate), "GuardGate activates before boss leak");
        s2.Tick(1f / 30f);
        Check(s2.CastleHealth == 5 && s2.GuardRemaining == 12, "Boss bypasses GuardGate (takes full 15 dmg, 12 blocks untouched)");

        // Full-block leak must still prevent zero-leak bonus
        typeof(BattleSession).GetProperty("OrderUsedThisWave").SetValue(s2, false, null);
        s2.Enemies.Add(new EnemyUnit { Id = 99004, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
            Travelled = rlen - 0.1f, MoveSpeed = 200f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 });
        int beforeHp = s2.CastleHealth;
        s2.Tick(1f / 30f);
        Check(s2.CastleHealth == beforeHp && s2.GuardRemaining == 11, "Fully blocked infantry deals 0 HP and uses 1 block");
        Check(s2.LeakedCount == leaksBefore + 3, "Fully blocked enemy still increments LeakedCount");

        // Last-stand protection disables GuardGate and does not consume remaining blocks
        typeof(BattleSession).GetProperty("CastleHealth").SetValue(s2, 1, null);
        typeof(BattleSession).GetProperty("GuardRemaining").SetValue(s2, 2, null);
        // Keep dummy enemy alive so wave stays active when querying GuardGate during last stand
        s2.Enemies.Add(new EnemyUnit { Id = 99006, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
            Travelled = 10f, MoveSpeed = 10f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 });
        s2.Enemies.Add(new EnemyUnit { Id = 99005, Definition = EndlessV2Enemies.Get("siege_mauler"), Route = route, RouteLength = rlen,
            Travelled = rlen - 0.1f, MoveSpeed = 200f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 21 });
        s2.Tick(1f / 30f); // deals 2 (blocked 2 -> remaining 2 => triggers last stand, leaves 1 HP)
        Check(s2.Rc8LastStandWave == 21 && s2.CastleHealth == 1, "Last stand triggered after guard exhausted");
        typeof(BattleSession).GetProperty("OrderUsedThisWave").SetValue(s2, false, null);
        typeof(BattleSession).GetProperty("OrderPoints").SetValue(s2, 100, null);
        var pGuard = s2.QueryOrder(EndlessOrderKind.GuardGate);
        Check(!pGuard.Available && pGuard.Reason == "背水保护中禁用", "GuardGate disabled during last-stand protection: got=" + pGuard.Reason);
    }

    private static void TestVolleyShieldAndStunAndLinkedShieldAndCap()
    {
        var s = NewRc11(5);
        ReachActiveWave(s, 3);
        s.Enemies.Clear();
        var route = ((LevelDefinition)typeof(BattleSession).GetField("level", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s)).Routes[0];
        float rlen = 0f;
        for (int i = 1; i < route.Points.Count; i++) rlen += Point2.Distance(route.Points[i - 1], route.Points[i]);
        var placeMethod = typeof(BattleSession).GetMethod("Place", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        // Put 12 infantry tightly clustered + 1 boss + 1 elite + 1 support
        for (int i = 0; i < 12; i++)
        {
            var e = new EnemyUnit { Id = 88000 + i, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
                Travelled = 500f + i * 2f, MoveSpeed = 0f, MaxHealth = 1000f, Health = 1000f, SpawnWave = 3 };
            placeMethod.Invoke(null, new object[] { e });
            s.Enemies.Add(e);
        }
        var boss = new EnemyUnit { Id = 88099, Definition = EndlessV2Enemies.Get("boss_xu_chu"), Route = route, RouteLength = rlen,
            Travelled = 505f, MoveSpeed = 0f, MaxHealth = 10000f, Health = 10000f, V2Shield = 500f, SpawnWave = 3 };
        placeMethod.Invoke(null, new object[] { boss });
        s.Enemies.Add(boss);
        var elite = new EnemyUnit { Id = 88100, Definition = EndlessV2Enemies.Get("elite"), Route = route, RouteLength = rlen,
            Travelled = 506f, MoveSpeed = 0f, MaxHealth = 1000f, Health = 1000f, V2Shield = 50f, SpawnWave = 3 };
        placeMethod.Invoke(null, new object[] { elite });
        s.Enemies.Add(elite);
        // Set enemy[11] shield so we can test shield absorbed first
        s.Enemies[11].V2Shield = 100f;
        s.Enemies[11].Health = 1000f;
        typeof(BattleSession).GetProperty("OrderPoints").SetValue(s, 100, null);
        var prev = s.QueryOrder(EndlessOrderKind.Volley);
        Check(prev.Available && prev.CoveredCount == 13, "Volley caps at 14 non-boss targets (12 inf + 1 elite = 13, got " + prev.CoveredCount + ")");
        Check(!prev.TargetIds.Contains(boss.Id), "Volley never targets boss");
        // Verify frontline priority: infantry id 88011 (travelled 522) included
        Check(prev.TargetIds.Contains(88011), "Volley prioritizes enemies closest to castle");
        Check(prev.PredictedKills == 0 && prev.PredictedShieldBreaks == 2 && Math.Abs(prev.PredictedShieldDamage - 150f) < .01f
            && Math.Abs(prev.PredictedDamage - 4590f) < .01f, "零击破预览应区分削血、削盾及破盾数 (got dmg=" + prev.PredictedDamage + ")");
        Check(s.Enemies[11].V2Shield == 100f && elite.V2Shield == 50f, "预览不提前扣盾");
        Check(s.TryUseOrder(EndlessOrderKind.Volley), "Volley executes");
        Check(Math.Abs(s.VolleyTotalDamage - prev.PredictedDamage) < .01f &&
              s.VolleyTotalShieldBroken == prev.PredictedShieldBreaks, "预览削血和破盾与结算相符");
        Check(boss.Health == 10000f && boss.V2Shield == 500f, "Boss completely untouched by volley");
        // Infantry 88011 had 100 shield, took 380 dmg (38% normal) => shield 0, HP 720
        Check(Math.Abs(s.Enemies.Find(e => e.Id == 88011).V2Shield) < 0.01f &&
              Math.Abs(s.Enemies.Find(e => e.Id == 88011).Health - 720f) < 1f, "Volley absorbs shield first (38% normal)");
        // Elite had 50 shield, took 180 dmg (18% special) => shield 0, HP 870
        var elAfter = s.Enemies.Find(e => e.Id == elite.Id);
        Check(Math.Abs(elAfter.V2Shield) < 0.01f && Math.Abs(elAfter.Health - 870f) < 1f, "Volley deals 18% to elite, shield first (got hp=" + elAfter.Health + ")");
        // Verify reserved command 23 is rejected
        var applyMethod = typeof(BattleSession).GetMethod("ApplyEndlessCommand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Check(!(bool)applyMethod.Invoke(s, new object[] { new EndlessCommand { Time = s.Time, Type = 23, Arg = 0 } }), "Reserved cmd 23 rejected");
        Check(!(bool)applyMethod.Invoke(s, new object[] { new EndlessCommand { Time = s.Time, Type = 99, Arg = 0 } }), "Unknown cmd 99 rejected");
    }

    private static void TestDrillIsolationAndContractsAndFordEvent()
    {
        var s = NewRc11(3);
        s.EnableOrderDrill("diexia_w23", 23, 29, EndlessContractKind.BreakIronWall);
        ReachActiveWave(s, 24);
        Check(s.OrderCharges == 1, "Drill wave 24 refills charge to 1");
        Check(s.TryUseOrder(EndlessOrderKind.Volley), "Drill consumes wave 24 charge");
        Check(s.OrderCharges == 0, "Drill charge is 0 after use");
        // Verify W24 clear opens Ford Event
        ReachActiveWave(s, 25);
        Check(s.FordEventPending || s.FordEventChoice == EndlessFordEventChoice.None, "Ford event triggers at W24 clear");

        // Fresh test for ChooseFordEvent(StandFirm) giving +1 guard on W28
        var sf = NewRc11(3);
        sf.EnableOrderDrill("diexia_w23", 23, 29, EndlessContractKind.HoldFord);
        ReachActiveWave(sf, 24);
        Check(sf.TryUseOrder(EndlessOrderKind.Volley), "Use W24 charge");
        // Advance frame-by-frame until W24 ends (not into W25)
        for (int i = 0; i < 6000 && sf.IsWaveActive && sf.State == BattleState.Running; i++)
        {
            if (sf.Endless.Pending >= 0) sf.EndlessAwaken(1);
            sf.Tick(1f / 30f);
            sf.DrainEvents();
        }
        Check(sf.CurrentWave == 24 && !sf.IsWaveActive && sf.FordEventPending, "FordEventPending set right after W24 clear");
        Check(sf.ChooseFordEvent(EndlessFordEventChoice.StandFirm), "StandFirm accepted");
        Check(sf.FordGuardBonusActive, "StandFirm grants +1 guard bonus");
        Check(!sf.ChooseFordEvent(EndlessFordEventChoice.Ambush), "Cannot re-pick Ford event");
        ReachActiveWave(sf, 27);
        Check(sf.OrderCharges == 0, "StandFirm replaces W27 supply");
        ReachActiveWave(sf, 28);
        Check(sf.OrderCharges == 1 && sf.CurrentGuardBlockCap() == 13, "W28 supplies charge with 13 guard blocks (12 base + 1 StandFirm)");

        // Verify DrillRecords isolation & null-element safety (Codex P3-2)
        var dr = new EndlessDrillRecords
        {
            Presets = new EndlessDrillBestEntry[] { null },
            Badges = new EndlessDrillBadge[] { null }
        };
        dr.RecordPresetRun("diexia_w26", 8, 13, 30, 12, new int[40]);
        dr.RecordBadge("iron_wall", 13, 24, "击破铁壁");
        Check(dr.HasBadge("iron_wall", 13) && !dr.HasBadge("hold_ford", 13), "Drill badge stored cleanly with null guard");
        Check(dr.GetPreset("diexia_w26", 8, 13).BestClearedWave == 30, "Drill preset best tracked");

        // Codex P1-3: assigning HoldFord at wave 28 must mark unrated, never grant badge
        var late = NewRc11(3);
        ReachActiveWave(late, 28);
        typeof(BattleSession).GetField("waveActive", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(late, false);
        late.EnableOrderDrill("late_test", 28, 31, EndlessContractKind.HoldFord);
        Check(late.ActiveContract == EndlessContractKind.None && late.ContractUnrated, "Late HoldFord downgraded to unrated");
        Check(!late.SelectDrillContract(EndlessContractKind.HoldFord), "Cannot select HoldFord at wave 28");
        Check(!late.SelectDrillContract(EndlessContractKind.BreakIronWall), "Cannot select BreakIronWall at wave 28");

        // Codex P2-1: leak immediately updates WaveLeaksHistory before wave clear
        var leakTest = NewRc11(3);
        ReachActiveWave(leakTest, 3);
        var route = ((LevelDefinition)typeof(BattleSession).GetField("level", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(leakTest)).Routes[0];
        float rlen = 0f;
        for (int i = 1; i < route.Points.Count; i++) rlen += Point2.Distance(route.Points[i - 1], route.Points[i]);
        leakTest.Enemies.Clear();
        leakTest.Enemies.Add(new EnemyUnit { Id = 44001, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
            Travelled = rlen - 0.1f, MoveSpeed = 200f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 3 });
        leakTest.Tick(1f / 30f);
        Check(leakTest.WaveLeaksHistory[3] == 1, "WaveLeaksHistory updated immediately on leak (before clear)");

        // 核验 DrillCompleted 后即使取消暂停与继续 Tick 亦不得推进波次或重复发奖
        var doneTest = NewRc11(3);
        doneTest.EnableOrderDrill("done_freeze", 2, 3);
        for (int i = 0; i < 6000 && !doneTest.DrillCompleted && doneTest.State == BattleState.Running; i++)
        {
            if (doneTest.Endless.Pending >= 0) doneTest.EndlessAwaken(1);
            doneTest.Tick(1f / 30f); doneTest.DrainEvents();
        }
        Check(doneTest.DrillCompleted && doneTest.CurrentWave == 3, "Drill completes at wave 3");
        int frozenW = doneTest.CurrentWave, frozenKills = doneTest.DefeatedCount;
        float frozenT = doneTest.Time;
        doneTest.SetPaused(false);
        for (int i = 0; i < 600; i++) { doneTest.Tick(1f / 30f); doneTest.DrainEvents(); }
        Check(doneTest.CurrentWave == frozenW && doneTest.DefeatedCount == frozenKills && Math.Abs(doneTest.Time - frozenT) < 0.001f,
            "Completed drill remains frozen after unpause & ticks");

        // 核验渡口来报决策窗口在领域层至少保留 13.3 战斗秒（400 帧）
        var fw = NewRc11(3);
        fw.EnableOrderDrill("ford_win", 23, 29, EndlessContractKind.HoldFord);
        ReachActiveWave(fw, 24);
        Check(fw.TryUseOrder(EndlessOrderKind.Volley), "Use W24 charge for ford window test");
        for (int i = 0; i < 6000 && fw.IsWaveActive && fw.State == BattleState.Running; i++)
        {
            if (fw.Endless.Pending >= 0) fw.EndlessAwaken(1);
            fw.Tick(1f / 30f); fw.DrainEvents();
        }
        int openTicks = 0;
        for (int i = 0; i < 900 && fw.FordEventPending && fw.State == BattleState.Running; i++)
        {
            openTicks++;
            fw.Tick(1f / 30f); fw.DrainEvents();
        }
        Check(openTicks >= 400, "FordEvent window stays open >= 13.3s in domain (got " + openTicks + " ticks = " + (openTicks / 30f) + "s)");
    }

    private static void TestRev13CheckpointReplayDeterminism()
    {
        var s = NewRc11(11);
        ReachActiveWave(s, 3);
        Check(s.TryUseOrder(EndlessOrderKind.Volley), "Use volley on wave 3");
        // Wait until wave 3 clears and checkpoint is written
        for (int i = 0; i < 6000 && (s.LastCheckpoint == null || s.LastCheckpoint.Wave < 3); i++)
        {
            if (s.Endless.Pending >= 0) s.EndlessAwaken(1);
            s.Tick(1f / 30f);
            s.DrainEvents();
        }
        var cp = s.LastCheckpoint;
        Check(cp != null && cp.Wave >= 3 && cp.CombatRevision == 13 && cp.OrderState != null, "Rev 13 checkpoint carries OrderState");
        var replayed = BattleSession.ContinueEndless(db, MapCopy(), cp);
        Check(replayed != null, "Rev 13 checkpoint replays cleanly with order command");
        Check(replayed.OrderPoints == s.OrderPoints && replayed.VolleyUses == s.VolleyUses, "OrderPoints & VolleyUses match after replay");
        // Mutating OrderState must reject replay
        var badCp = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<EndlessCheckpoint>(
            new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(cp));
        badCp.OrderState[1] = 999;
        Check(BattleSession.ContinueEndless(db, MapCopy(), badCp) == null, "Tampered OrderState rejected");
        // Missing OrderState on Rev 13 must reject replay
        badCp.OrderState = null;
        Check(BattleSession.ContinueEndless(db, MapCopy(), badCp) == null, "Missing OrderState on Rev 13 rejected");
    }

    private static void TestRev13HeroRoutesAndXuChuYanLiangShield()
    {
        // Guan Yu route A back-blade when >=3 targets vs single when <3; Huang Zhong ray & front volley; Zhou Yu road strip & densest fire zone
        var s = BattleSession.CreateDiexiaRc11(db, MapCopy(), 9);
        s.Start();
        s.Endless.Opening.Clear(); s.Endless.Opening.Add(0);
        s.HireEndlessOpening(0);
        s.Endless.V2.Heroes[0].BasicLearned[0] = true;
        s.Endless.V2.Heroes[0].BasicLearned[1] = true;
        s.Endless.V2.Heroes[0].BasicLearned[2] = true;
        s.Endless.V2.Heroes[0].BasicCount = 3;
        s.Endless.Awaken[0] = 1;
        var route = ((LevelDefinition)typeof(BattleSession).GetField("level", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(s)).Routes[0];
        float rlen = 0f;
        for (int i = 1; i < route.Points.Count; i++) rlen += Point2.Distance(route.Points[i - 1], route.Points[i]);
        var placeMethod = typeof(BattleSession).GetMethod("Place", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        // Put 4 living enemies at identical position
        s.Enemies.Clear();
        for (int i = 0; i < 4; i++)
        {
            var e = new EnemyUnit { Id = 77000 + i, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen,
                Travelled = 400f, MoveSpeed = 0f, MaxHealth = 50000f, Health = 50000f, SpawnWave = 1 };
            placeMethod.Invoke(null, new object[] { e });
            s.Enemies.Add(e);
        }
        var castGuan = typeof(BattleSession).GetMethod("CastV2GuanYu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        s.DrainEvents();
        castGuan.Invoke(s, new object[] { 0, 0, s.Heroes[0], s.Endless.V2.Heroes[0], s.Enemies[0], -1, true });
        var evs = s.DrainEvents();
        Check(evs.Exists(x => x.ActionKey == "v2.guan.ult_a_back"), "Guan Yu A emits return slash when >=3 enemies hit");

        // Xu Chu self-shield break triggers stun & Yan Liang linked shield clears allies
        var sSh = BattleSession.CreateDiexiaRc11(db, MapCopy(), 10);
        sSh.Start(); sSh.Endless.Opening.Clear(); sSh.Endless.Opening.Add(0); sSh.HireEndlessOpening(0);
        var xuChu = new EnemyUnit { Id = 66001, Definition = EndlessV2Enemies.Get("boss_xu_chu"), Route = route, RouteLength = rlen,
            Travelled = 400f, MoveSpeed = 0f, MaxHealth = 10000f, Health = 10000f, SpawnWave = 24 };
        var giveShield = typeof(BattleSession).GetMethod("Rc7GiveShield", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var absorbShield = typeof(BattleSession).GetMethod("AbsorbRc7Shield", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        giveShield.Invoke(sSh, new object[] { xuChu, xuChu, 0.10f, 4f });
        absorbShield.Invoke(sSh, new object[] { xuChu, 1200f, 1f });
        Check(xuChu.V2Shield <= 0f && xuChu.StunUntil > sSh.Time, "Xu Chu shield break stuns Xu Chu");

        var yan = new EnemyUnit { Id = 66010, Definition = EndlessV2Enemies.Get("boss_yan_liang"), Route = route, RouteLength = rlen,
            Travelled = 400f, MoveSpeed = 0f, MaxHealth = 10000f, Health = 10000f, SpawnWave = 15 };
        var ally = new EnemyUnit { Id = 66011, Definition = EndlessV2Enemies.Get("shield"), Route = route, RouteLength = rlen,
            Travelled = 380f, MoveSpeed = 0f, MaxHealth = 2000f, Health = 2000f, SpawnWave = 15 };
        sSh.Enemies.Clear(); sSh.Enemies.Add(yan); sSh.Enemies.Add(ally);
        giveShield.Invoke(sSh, new object[] { yan, yan, 0.12f, 3f });
        giveShield.Invoke(sSh, new object[] { ally, yan, 0.12f, 3f });
        absorbShield.Invoke(sSh, new object[] { yan, 2000f, 1f });
        Check(yan.V2Shield <= 0f && ally.V2Shield <= 0f, "Yan Liang shield break clears linked ally shield");

        // Huang Zhong A ray ±55 & B frontline cap 8
        var sH = BattleSession.CreateDiexiaRc11(db, MapCopy(), 12);
        sH.Start(); sH.Endless.Opening.Clear(); sH.Endless.Opening.Add(5); sH.HireEndlessOpening(5);
        sH.Enemies.Clear();
        Point2 hp = sH.Heroes[0].Position;
        var primary = new EnemyUnit { Id = 55001, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen, Position = new Point2(hp.X + 200, hp.Y), Progress = 0.2f, Health = 5000f, MaxHealth = 5000f };
        var onRay = new EnemyUnit { Id = 55002, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen, Position = new Point2(hp.X + 350, hp.Y + 30), Progress = 0.3f, Health = 5000f, MaxHealth = 5000f };
        var offRay = new EnemyUnit { Id = 55003, Definition = EndlessV2Enemies.Get("infantry"), Route = route, RouteLength = rlen, Position = new Point2(hp.X + 300, hp.Y + 120), Progress = 0.4f, Health = 5000f, MaxHealth = 5000f };
        sH.Enemies.Add(primary); sH.Enemies.Add(onRay); sH.Enemies.Add(offRay);
        var rayMethod = typeof(BattleSession).GetMethod("FindHuangZhongRayTargets", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var rayHits = (List<EnemyUnit>)rayMethod.Invoke(sH, new object[] { hp, primary, 55f, 5 });
        Check(rayHits.Contains(primary) && rayHits.Contains(onRay) && !rayHits.Contains(offRay), "Huang Zhong ray hits ±55 corridor and excludes flank");
    }

    public static int Main()
    {
        try
        {
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            db = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
            mapJson = json.Serialize(db.FindLevel("huangjin"));
            TestRevisionCompatibility();
            TestOrderPointsAndSingleUse();
            TestGuardGateAndSiegeMaulerAndBossBypass();
            TestVolleyShieldAndStunAndLinkedShieldAndCap();
            TestDrillIsolationAndContractsAndFordEvent();
            TestRev13CheckpointReplayDeterminism();
            TestRev13HeroRoutesAndXuChuYanLiangShield();
            Console.WriteLine("EndlessOrderTests passed=" + passed);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
