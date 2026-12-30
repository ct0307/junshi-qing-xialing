using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static partial class EndlessRc7Audit
{
    private static readonly string[] Strategies = { "NoRefresh", "SmartReroll", "FocusCarry", "MixRandom", "FixedCaptain", "Balanced" };
    private static readonly int[] AnchorA = { 0, 2, 5, 10 }, AnchorB = { 1, 6, 7, 12 };
    private static readonly List<EnemyUnit> EmptyThreats = new List<EnemyUnit>();
    private static string mapJson;
    private static GameDatabase database;
    private static string auditRoad = "original";
    private static int auditRevision = EndlessDraft.V2CombatRevisionRc10;
    private static bool auditPerRunRandom;
    private static bool auditDumpCommands;

    private sealed class Trial
    {
        public int Seed, Captain = -1, Route, Team;
        public string Strategy, Variant = "auto";
        public int[] FixedRoster;
    }

    private static List<Trial> Plan(string mode, int from, int to, int hero)
    {
        var trials = new List<Trial>();
        for (int seed = from; seed <= to; seed++)
        {
            if (mode == "strategies")
            {
                foreach (string strategy in Strategies)
                {
                    var trial = new Trial { Seed = seed, Strategy = strategy };
                    if (strategy == "FixedCaptain" || strategy == "Balanced")
                    {
                        int pairedCaptain = (seed - 1) % EndlessRoster.MaxPool;
                        trial.FixedRoster = GetRoster(pairedCaptain, out trial.Team);
                        if (strategy == "FixedCaptain") trial.Captain = pairedCaptain;
                    }
                    trials.Add(trial);
                }
            }
            else if (mode == "heroes")
            {
                for (int h = 0; h < EndlessRoster.MaxPool; h++)
                {
                    if (hero >= 0 && h != hero) continue;
                    int team;
                    int[] roster = GetRoster(h, out team);
                    for (int route = 1; route <= 2; route++)
                        trials.Add(new Trial { Seed = seed, Strategy = "FixedCaptain", Captain = h, Route = route, Team = team, FixedRoster = roster });
                }
            }
            else if (mode == "controls")
            {
                int captain = (seed - 1) % EndlessRoster.MaxPool, team;
                int[] roster = GetRoster(captain, out team);
                foreach (string variant in new[] { "manual", "ordinary" })
                    trials.Add(new Trial { Seed = seed, Strategy = "FixedCaptain", Captain = captain, Team = team, FixedRoster = roster, Variant = variant });
            }
            else throw new ArgumentException("unknown audit mode " + mode);
        }
        return trials;
    }

    private static int[] GetRoster(int hero, out int team)
    {
        team = Array.IndexOf(AnchorA, hero) < 0 ? 0 : 1;
        return new[] { hero }.Concat(team == 0 ? AnchorA : AnchorB).ToArray();
    }

    private sealed class TrialResult
    {
        public string Row;
        public readonly List<string> Waves = new List<string>();
        public readonly List<string> Bosses = new List<string>();
        public readonly List<string> Upgrades = new List<string>();
        public readonly List<string> Commands = new List<string>();
    }

    private sealed class BossRow
    {
        public string Id;
        public bool Deputy;
        public int Wave, Warnings, Casts, Interrupts, Broken, Leaked, CastleDamage;
        public float Spawn, FirstWarning = -1f, FirstCast = -1f, Resolved = -1f;
    }

    private static int ScoreOffer(V2Offer offer)
    {
        if (offer == null) return -1;
        if (offer.Quality == EndlessV2Quality.Mythic) return 36;
        if (offer.Quality == EndlessV2Quality.Precious) return 22;
        int score = offer.IsBasicSkill ? 8 : (int)offer.Quality * 3;
        var affix = offer.IsBasicSkill ? null : EndlessV2Defs.FindAffix(offer.AffixId);
        if (affix != null && (affix.Kind == EndlessV2StatKind.BossEliteDamagePct ||
            affix.Kind == EndlessV2StatKind.ArmorPenAndBossPct)) score += 5;
        return score;
    }

    private static bool BudgetedRefresh(int paid, int free, int score, int funds, int price, bool awakened, int threshold)
    {
        if (free > 0 && score < 20) return true;
        return paid == 0 && score < threshold && awakened && funds >= price + 20;
    }

    private static string QuoteCsv(string str)
    {
        return string.IsNullOrEmpty(str) ? "" : "\"" + str.Replace("\"", "\"\"") + "\"";
    }

    private static string Csv(params object[] fields)
    {
        return string.Join(",", fields.Select(x => x is string ? QuoteCsv((string)x) : Convert.ToString(x, CultureInfo.InvariantCulture)));
    }

    private static void PutInRecruitRange(EndlessDraft d, int hero)
    {
        if (!d.Opening.Contains(hero))
        {
            d.Opening[d.Opening.Count - 1] = hero;
        }
    }

    private static TrialResult RunTrial(Trial trial, EndlessRng rng)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var map = json.Deserialize<LevelDefinition>(mapJson);
        bool diexia = auditRoad == "diexia";
        var s = diexia
            ? (auditRevision >= EndlessDraft.V2CombatRevisionRc11 ? BattleSession.CreateDiexiaRc11(database, map, trial.Seed) : BattleSession.CreateDiexia(database, map, trial.Seed))
            : BattleSession.CreateEndless(database, map, trial.Seed, 15, 8);
        if (trial.Variant == "ordinary") s.SetRc7SpecialWavesEnabledForAudit(false);
        var d = s.Endless;
        string strat = trial.Strategy;
        var result = new TrialResult();
        string key = trial.Seed + "/" + strat + "/" + trial.Variant + "/" + trial.Captain + "/" + trial.Route;
        s.Start();
        int first = trial.FixedRoster == null ? d.Opening[0] : trial.FixedRoster[0];
        PutInRecruitRange(d, first);
        if (!s.HireEndlessOpening(first)) throw new InvalidOperationException("非法首将 " + key);
        int refreshes = 0, paid = 0, free = 0, firstWake = 0, fullWake = 0, lastWave = 0, firstTwelve = 0;
        int waveStartBuys = 0, waveStartCastle = 0, waveStartLeaks = 0, lateNormal = 0, buyNormal = 0, lateBoss = 0, buyBoss = 0;
        int lastClosedWave = 0, lastAutoId = 0, manualOrders = 0, purchases = 0;
        Rc7WaveKind lastWaveKind = Rc7WaveKind.Normal;
        var bosses = new Dictionary<int, BossRow>();
        var threats = trial.Variant == "manual" ? new List<EnemyUnit>(2) : EmptyThreats;
        bool qualityPolicy = strat == "SmartReroll" || strat == "FixedCaptain" || strat == "Balanced";

        for (int tick = 0; tick < 38 * 60 * 30 && s.State == BattleState.Running; tick++)
        {
            if (d.Pending >= 0)
            {
                int route = strat == "MixRandom" ? 1 + rng.Next(2) :
                    d.Pending == trial.Captain && trial.Route > 0 ? trial.Route : 1 + trial.Seed % 2;
                s.EndlessAwaken(route);
                if (firstWake == 0) firstWake = Math.Max(1, s.CurrentWave);
                if (fullWake == 0 && d.Roster.Count == 5 && d.Roster.TrueForAll(h => d.Awaken[h] > 0)) fullWake = s.CurrentWave;
            }
            else if (s.Rc7DecisionWave > 0)
                MakeDecision(s, trial, key, result);
            else if (s.Rc7PendingDeepStudy && d.Roster.Exists(h => d.Awaken[h] > 0))
                s.ChooseRc7Upgrade(1, d.Roster.Find(h => d.Awaken[h] > 0));
            else if (s.Rc7TeachingCount > 0 && d.Roster.Exists(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h)))
            {
                int recipient = d.Roster.Where(h => h != s.Rc7CaptainHero && s.Rc7CanTeach(h))
                    .OrderByDescending(h => d.V2.Heroes[h].BasicCount).First();
                s.ClaimRc7Teaching(recipient);
            }
            else if (d.Roster.Count < 5 && d.Opening.Count > 0 && d.Funds >= d.Price &&
                (d.Roster.Count == 1 || d.V2.TotalBuys >= d.Roster.Count))
            {
                int pick = d.Opening[0];
                if (trial.FixedRoster != null)
                {
                    pick = trial.FixedRoster[d.Roster.Count];
                    PutInRecruitRange(d, pick);
                }
                else if (strat == "SmartReroll" && !d.Roster.Exists(IsBossKiller) && d.Opening.Exists(IsBossKiller))
                    pick = d.Opening.Find(IsBossKiller);
                s.HireEndlessChoice(pick, d.Roster.Count);
            }
            else if (d.V2.OfferCount > 0 && d.Funds >= d.V2.StudyPrice)
            {
                int carry = trial.Captain;
                if (strat == "FocusCarry")
                    carry = d.Roster.Exists(IsBossKiller) ? d.Roster.Find(IsBossKiller) : d.Roster[0];
                if (s.Rc7CaptainHero < 0 &&
                    (trial.Captain >= 0 || (strat == "FocusCarry" && (IsBossKiller(carry) || d.Roster.Count == 5))))
                    s.SetRc7Captain(carry);
                bool awaken = d.Roster.Exists(h => d.Awaken[h] > 0);
                int want = carry;
                if (strat == "Balanced" || strat == "SmartReroll" || (strat == "FixedCaptain" && purchases >= 12))
                    want = d.Roster.Exists(h => d.Awaken[h] == 0) ? d.Roster.Find(h => d.Awaken[h] == 0) :
                        d.Roster.Exists(IsBossKiller) ? d.Roster.Find(IsBossKiller) : d.Roster[0];
                if (want >= 0 && want != d.V2.FocusHero) s.SetEndlessV2FocusHero(want);
                int pick = 0, score = -1;
                bool outsideQuota = false;
                if (qualityPolicy)
                {
                    bool focusQuota = strat == "FixedCaptain" && purchases < 12 && firstTwelve < 7;
                    for (int i = 0; i < d.V2.Offers.Length; i++)
                    {
                        V2Offer offer = d.V2.Offers[i];
                        if (offer == null) continue;
                        int offerScore = ScoreOffer(offer);
                        bool priority = focusQuota ? offer.HeroId == trial.Captain :
                            strat == "Balanced" && purchases < 12 && d.Awaken[offer.HeroId] == 0;
                        if (priority) offerScore += 100;
                        if (offerScore > score) { score = offerScore; pick = i; }
                    }
                    outsideQuota = focusQuota && (d.V2.Offers[pick] == null || d.V2.Offers[pick].HeroId != trial.Captain);
                    int baseScore = score % 100;
                    bool canRefresh = BudgetedRefresh(d.V2.PaidRefreshIndex, d.V2.TotalFreeRefreshes, outsideQuota ? 0 : baseScore,
                        d.Funds, d.V2.StudyPrice, awaken, 18);
                    if (strat == "FixedCaptain" || strat == "Balanced")
                    {
                        // 同预算对照共用累计限额，每完成四次研习可用一次赠券，每八次可花 20 军功。
                        int cost = d.V2.NextRefreshCost;
                        canRefresh = canRefresh && (cost == 0 ? free < 1 + purchases / 4 : paid + cost <= 20 * (purchases / 8));
                    }
                    if (strat == "SmartReroll" && awaken && d.V2.PaidRefreshIndex == 1 && baseScore <= 6 &&
                        d.Funds >= d.V2.StudyPrice + 40) canRefresh = true;
                    if (canRefresh)
                    {
                        int cost = d.V2.NextRefreshCost;
                        if (s.RefreshEndlessV2Offers())
                        {
                            if (cost == 0) free++; else paid += cost;
                            refreshes++;
                            pick = -1;
                        }
                    }
                }
                else if (strat == "MixRandom") { pick = rng.Next(3); if (d.V2.Offers[pick] == null) pick = 0; }
                else if (strat == "FocusCarry")
                {
                    int slot = Array.FindIndex(d.V2.Offers, x => x != null && x.HeroId == carry);
                    if (slot >= 0) pick = slot;
                }
                else
                {
                    int slot = Array.FindIndex(d.V2.Offers, x => x != null && x.IsBasicSkill);
                    if (slot >= 0) pick = slot;
                }
                if (pick >= 0)
                {
                    V2Offer buy = d.V2.Offers[pick];
                    if (s.BuyEndlessV2Offer(pick))
                    {
                        if (purchases < 12 && buy.HeroId == trial.Captain) firstTwelve++;
                        purchases++;
                    }
                }
            }

            if (trial.Variant == "manual" && tick % 5 == 0 && s.Rc7FocusEnemyId == 0 && s.IsWaveActive)
            {
                s.GetRc7Threats(threats);
                EnemyUnit threat = threats.Find(e => e.Id != lastAutoId &&
                    ((e.WarningUntil > s.Time && (e.Definition.Id == "boss_dong_zhuo" || e.Definition.Id == "boss_sima_yi" ||
                        e.Definition.Id == "boss_guan_yu" || e.Definition.Id == "boss_hua_xiong")) ||
                     (e.V2Shield > 0f && (e.Definition.Id == "boss_xu_chu" || e.Definition.Id == "boss_yan_liang"))));
                if (threat != null && s.SetRc7FocusEnemy(threat.Id)) { lastAutoId = threat.Id; manualOrders++; }
            }
            s.Tick(1f / 30f);
            if (lastWave != s.CurrentWave)
            {
                if (lastWave > 0)
                {
                    int count = d.V2.TotalBuys - waveStartBuys;
                    bool bossWave = EndlessV2Enemies.BossCount(lastWave) > 0;
                    if (lastWave > 30)
                    {
                        if (bossWave) { lateBoss++; buyBoss += count; }
                        else { lateNormal++; buyNormal += count; }
                    }
                    result.Waves.Add(Csv(key, lastWave, lastWaveKind.ToString(), bossWave ? 1 : 0,
                        1, count, waveStartCastle - s.CastleHealth, s.LeakedCount - waveStartLeaks, d.CardRng.State));
                }
                lastWave = s.CurrentWave;
                lastWaveKind = s.LastRc7WaveKind;
                waveStartBuys = d.V2.TotalBuys;
                waveStartCastle = s.CastleHealth;
                waveStartLeaks = s.LeakedCount;
            }
            if (s.LastCheckpoint != null && s.LastCheckpoint.Wave > lastClosedWave) lastClosedWave = s.LastCheckpoint.Wave;
            if (tick % 20 == 0) ReadBossEvents(s, bosses);
        }
        ReadBossEvents(s, bosses);
        bool defeat = s.State == BattleState.Defeat;
        if (lastWave > lastClosedWave)
            result.Waves.Add(Csv(key, lastWave, s.LastRc7WaveKind.ToString(), EndlessV2Enemies.BossCount(lastWave) > 0 ? 1 : 0,
                0, d.V2.TotalBuys - waveStartBuys, waveStartCastle - s.CastleHealth, s.LeakedCount - waveStartLeaks, d.CardRng.State));
        foreach (var boss in bosses.Values)
            result.Bosses.Add(Csv(key, boss.Wave, boss.Id, boss.Deputy ? 1 : 0, boss.Spawn, boss.FirstWarning, boss.FirstCast,
                boss.Warnings, boss.Casts, boss.Interrupts, boss.Broken, boss.Leaked, boss.CastleDamage,
                boss.Resolved >= 0 ? boss.Resolved - boss.Spawn : -1));
        if (auditDumpCommands && s.LastCheckpoint != null && s.LastCheckpoint.Commands != null)
        {
            foreach (EndlessCommand cmd in s.LastCheckpoint.Commands)
                result.Commands.Add(Csv(key, auditRoad, auditRevision, cmd.Time, cmd.Type, cmd.Arg));
        }
        result.Row = Csv(key, trial.Seed, strat, trial.Variant, trial.Captain, trial.Route, trial.Team, defeat ? "defeat" : "timeout",
            defeat ? lastWave : 0, lastClosedWave, s.Time, s.CastleHealth, d.V2.TotalBuys, firstTwelve, refreshes, paid, free,
            firstWake, fullWake, s.LeakedCount, s.DefeatedCount, defeat && s.LastBreach != null ? s.LastBreach.EnemyName : "",
            lateNormal, buyNormal, lateBoss, buyBoss, s.EndlessDamage.Sum(), s.Rc7OverkillDamage.Sum(), s.Rc7SuccessfulRetargets, manualOrders, s.Rc8LastStandWave,
            auditRoad, auditRevision, s.FirstLeakWave);
        return result;
    }

    private static bool IsBossKiller(int hero) { return EndlessV2Defs.HeroSpecialty[hero] == V2HeroSpecialty.BossKiller; }

    private static void MakeDecision(BattleSession s, Trial trial, string key, TrialResult result)
    {
        int wave = s.Rc7DecisionWave, option, a = -1, b = -1;
        var d = s.Endless;
        var awakened = d.Roster.FindAll(h => d.Awaken[h] > 0);
        bool hasLegal = true;
        if (wave == 18)
        {
            option = trial.Captain >= 0 || trial.Seed % 2 == 0 ? 1 : 2;
            if (option == 1)
            {
                hasLegal = awakened.Count > 0;
                a = awakened.Contains(trial.Captain) ? trial.Captain : awakened.Count > 0 ? awakened[0] : -1;
            }
            else
            {
                List<int> eligible = d.Roster.FindAll(s.Rc7CanTeach);
                hasLegal = eligible.Count == 2 || eligible.Count > 2;
                if (eligible.Count > 0) a = eligible[0];
                if (eligible.Count > 1) b = eligible[1];
            }
        }
        else if (wave == 42)
        {
            if (awakened.Count == 0) { option = 3; hasLegal = false; }
            else if (trial.Seed % 2 == 0 || d.Roster.Count < 3)
            {
                option = 1;
                a = awakened.Contains(trial.Captain) ? trial.Captain : awakened[0];
            }
            else option = 2;
        }
        else option = wave > 42 && trial.Seed % 2 == 0 ? 0 : 1 + trial.Seed % 3;
        if (!s.ChooseRc7Upgrade(option, a, b)) throw new InvalidOperationException("非法波间决策 " + key + " " + wave);
        result.Upgrades.Add(Csv(key, wave, option, a, b, hasLegal ? 1 : 0));
    }

    private static void ReadBossEvents(BattleSession s, Dictionary<int, BossRow> bosses)
    {
        foreach (BattleEvent e in s.DrainEvents())
        {
            if (e.Kind == "boss_spawn")
            {
                var unit = s.Enemies.Find(x => x.Id == e.TargetEnemyId);
                string id = unit != null ? unit.Definition.Id : e.Text.Replace("登场", "");
                bosses[e.TargetEnemyId] = new BossRow { Id = id, Wave = unit != null ? unit.SpawnWave : s.CurrentWave,
                    Deputy = unit != null && EndlessV2Enemies.IsDeputy(id), Spawn = e.OccurredAt };
            }
            BossRow boss;
            if (!bosses.TryGetValue(e.TargetEnemyId, out boss)) continue;
            switch (e.Kind)
            {
                case "rc7_warning":
                    if (boss.Warnings++ == 0) boss.FirstWarning = e.OccurredAt;
                    break;
                case "rc7_cast":
                    if (boss.Casts++ == 0) boss.FirstCast = e.OccurredAt;
                    break;
                case "rc7_interrupt": boss.Interrupts++; break;
                case "rc7_shield_break": boss.Broken++; break;
                case "rc7_boss_kill": boss.Resolved = e.OccurredAt; break;
                case "leak": boss.Resolved = e.OccurredAt; boss.Leaked++; boss.CastleDamage += (int)e.Amount; break;
            }
        }
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--self-test") { TestAuditPlan(); return 0; }
            string mode = args[0], path = args[3];
            int from = int.Parse(args[1]), to = int.Parse(args[2]), parallelism = int.Parse(args[4]);
            int hero = args.Length > 5 ? int.Parse(args[5]) : -1;
            if (args.Length > 6 && !string.IsNullOrEmpty(args[6])) auditRoad = args[6];
            if (args.Length > 7 && !string.IsNullOrEmpty(args[7])) auditRevision = int.Parse(args[7]);
            if (args.Length > 8 && args[8] == "per-run") auditPerRunRandom = true;
            if (args.Length > 9 && args[9] == "dump-commands") auditDumpCommands = true;
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            database = json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
            mapJson = json.Serialize(database.FindLevel("huangjin"));
            List<Trial> trials = Plan(mode, from, to, hero);
            var results = new TrialResult[trials.Count];
            if (auditPerRunRandom)
            {
                Parallel.For(0, trials.Count, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, i =>
                {
                    var policyRng = new EndlessRng(unchecked((uint)(trials[i].Seed * 2654435761u + 98765u)));
                    results[i] = RunTrial(trials[i], policyRng);
                });
            }
            else
            {
                var work = Enumerable.Range(0, trials.Count).Where(i => trials[i].Strategy != "MixRandom")
                    .Select(i => new[] { i }).ToList();
                work.Add(Enumerable.Range(0, trials.Count).Where(i => trials[i].Strategy == "MixRandom").ToArray());
                Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, slice =>
                {
                    var policyRng = new EndlessRng(98765u);
                    foreach (int i in slice) results[i] = RunTrial(trials[i], policyRng);
                });
            }
            Directory.CreateDirectory(path);
            File.WriteAllLines(Path.Combine(path, "runs.csv"), new[] { "key,seed,strategy,variant,captain,route,team,result,deathWave,cleared,t,castle,buys,firstTwelve,refreshes,paid,free,firstWake,fullWake,leaks,kills,deathEnemy,lateNormal,buyNormal,lateBoss,buyBoss,effective,overkill,retargets,orders,lastStandWave,road,revision,firstLeakWave" }.Concat(results.Select(x => x.Row)));
            File.WriteAllLines(Path.Combine(path, "waves.csv"), new[] { "key,wave,kind,boss,cleared,buys,castleLost,leaks,cardRng" }.Concat(results.SelectMany(x => x.Waves)));
            File.WriteAllLines(Path.Combine(path, "bosses.csv"), new[] { "key,wave,boss,deputy,spawn,firstWarning,firstCast,warnings,casts,interrupts,broken,leaked,castleLost,aliveSeconds" }.Concat(results.SelectMany(x => x.Bosses)));
            File.WriteAllLines(Path.Combine(path, "upgrades.csv"), new[] { "key,wave,option,hero,secondHero,fullLegal" }.Concat(results.SelectMany(x => x.Upgrades)));
            if (auditDumpCommands)
                File.WriteAllLines(Path.Combine(path, "commands.csv"), new[] { "key,road,revision,time,type,arg" }.Concat(results.SelectMany(x => x.Commands)));
            Console.WriteLine("RC7_AUDIT " + mode + " road=" + auditRoad + " rev=" + auditRevision + " runs=" + results.Length + " seeds=" + from + "-" + to + " " + path);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
