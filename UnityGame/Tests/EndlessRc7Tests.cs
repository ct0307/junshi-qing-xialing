using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessRc7Tests
{
    private static int passed;
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
        passed++;
    }

    private static BattleSession Game(int revision)
    {
        var db = Load();
        var factory = typeof(BattleSession).GetMethod("CreateEndlessWithRevision", BindingFlags.NonPublic | BindingFlags.Static);
        var s = (BattleSession)factory.Invoke(null, new object[] { db, Map(db), 101, 15, 8, revision });
        s.Start();
        Check(s.HireEndlessOpening(s.Endless.Opening[0]), "合法首将可招募");
        return s;
    }

    private static GameDatabase Load()
    {
        return Json.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
    }

    private static LevelDefinition Map(GameDatabase db)
    {
        return Json.Deserialize<LevelDefinition>(Json.Serialize(db.FindLevel("huangjin")));
    }

    private static object Invoke(BattleSession s, string name, params object[] args)
    {
        MethodInfo method = typeof(BattleSession).GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        Check(method != null, "缺少 RC7 行为入口 " + name);
        return method.Invoke(s, args);
    }

    private static void Version()
    {
        Check(new EndlessDraft(101, 15, 8).ConfigVersion == "v2.0-rc10", "新局应绑定 v2.0-rc10");
        Check(Game(9).Endless.ConfigVersion == "v2.0-rc7", "旧修订保持 RC7");
        for (int revision = 1; revision <= 13; revision++)
            Check(EndlessDraft.IsValidCombatRevision(8, revision), "保留合法修订 " + revision);
        Check(!EndlessDraft.IsValidCombatRevision(8, 14), "拒绝未来修订");
    }

    private static void Progression()
    {
        BattleSession old = Game(8), s = Game(9);
        int h = s.Endless.Roster[0];
        Check(!(bool)Invoke(old, "SetRc7Captain", old.Endless.Roster[0]), "历史修订拒绝立主将");
        uint rng = s.Endless.CardRng.State;
        Check(!(bool)Invoke(s, "SetRc7Captain", -1), "拒绝未上阵候选");
        Check((bool)Invoke(s, "SetRc7Captain", h), "已上阵武将可免费立为主将");
        Check(!(bool)Invoke(s, "SetRc7Captain", h), "只可立一次");
        Check(rng == s.Endless.CardRng.State, "立将不推进抽牌流");
        for (int i = 0; i < 3000 && s.LastCheckpoint == null; i++) s.Tick(1f / 30);
        Check(s.LastCheckpoint != null, "取得自然清波断点");
        var saved = Json.Deserialize<EndlessCheckpoint>(Json.Serialize(s.LastCheckpoint));
        GameDatabase db = Load();
        BattleSession resumed = BattleSession.ContinueEndless(db, Map(db), saved);
        Check(resumed != null && (int)typeof(BattleSession).GetProperty("Rc7CaptainHero").GetValue(resumed, null) == h, "命令冷回放恢复主将");
        saved.Commands[saved.Commands.Length - 1].Arg = -1;
        Check(BattleSession.ContinueEndless(db, Map(db), saved) == null, "拒绝篡改主将命令");
    }

    private static void PurchasesAndTeaching()
    {
        var s = Game(9);
        var d = s.Endless;
        d.Earn(10000);
        int main = d.Roster[0];
        int ally = d.Opening[0];
        Check(s.HireEndlessChoice(ally, 1), "招募传艺队友");
        Check(s.SetEndlessV2FocusHero(main), "聚焦不等同于立将");
        for (int i = 0; i < 3; i++)
        {
            d.V2.DealOffers(d, false);
            Check(s.BuyEndlessV2Offer(0), "付费立招");
        }
        Check(s.EndlessAwaken(1), "主将正式觉醒");
        Check(s.BuyEndlessV2Offer(0), "指定前购第 4 张");
        int paid = d.V2.TotalBuys;
        Check(s.SetRc7Captain(main) && s.Rc7TeachingCount == 1, "立将时追溯四牌");
        Check(!s.ClaimRc7Teaching(main), "主将不能对自己传艺");
        Check(s.ClaimRc7Teaching(ally) && d.V2.Heroes[ally].BasicLearned[0], "传艺从首个合法基础槽开始");
        Check(d.V2.Heroes[ally].Rc7PaidCards == 0 && d.V2.TotalBuys == paid && s.Rc7TeachingCount == 0, "赠招不计入付费牌");
        for (int i = 0; i < 3; i++)
        {
            d.V2.DealOffers(d, false);
            Check(s.BuyEndlessV2Offer(0), "指定后主将付费牌");
        }
        Check(s.Rc7Specialized && d.V2.Rc7CaptainBonusDue == 1, "七牌获得专精，指定后三牌激活额外候选");
        Check(d.V2.Offers.Count(x => x != null && x.HeroId == main) == 2, "额外轮同时给出两张主将牌");
        uint card = d.CardRng.State;
        Check(s.SetEndlessV2FocusHero(ally) && d.CardRng.State == card, "切换聚焦不发牌");
        Check(s.RefreshEndlessV2Offers() && d.V2.Rc7CaptainBonusCounted == 1, "刷新不再次发放名额");
        s.SetEndlessV2FocusHero(main);
        while (d.V2.Heroes[main].Rc7PaidCards < 10)
        {
            d.V2.DealOffers(d, false);
            Check(s.BuyEndlessV2Offer(0), "完成十牌");
        }
        Check(!s.Rc7CaptainHaste && s.Rc7TeachingCount == 1, "两类协力只选一次，队友未醒时发传艺");
    }

    private static void Waves()
    {
        int[] hits = new int[7];
        for (int wave = 8; wave <= 128; wave += 6)
        {
            var original = BattleSession.BuildV2Wave(wave, 9);
            for (int i = 1; i <= 6; i++)
            {
                var trial = BattleSession.BuildV2Wave(wave, 9);
                if (!Rc7SpecialWave.Apply(trial, (Rc7WaveKind)i)) continue;
                hits[i]++;
                Check(original.Groups.Sum(g => g.Count) == trial.Groups.Sum(g => g.Count), "军情保持队伍总数");
                Check(trial.Groups.Sum(g => g.EnemyId == "siege_mauler" ? g.Count : 0) <= 4, "锤兵不突破四名");
                float old = original.Groups.Sum(g => g.HealthScale * g.Count), changed = trial.Groups.Sum(g => g.HealthScale * g.Count);
                Check(Math.Abs(changed - old) <= old * .08001f, "血量变化最多 8%");
            }
        }
        for (int i = 1; i <= 6; i++) Check(hits[i] > 0, "军情候选可执行 " + (Rc7WaveKind)i);
        BattleSession s = Game(9);
        var begin = typeof(BattleSession).GetMethod("Rc7OnBeginWave", BindingFlags.Instance | BindingFlags.NonPublic);
        var setWave = typeof(BattleSession).GetProperty("CurrentWave").GetSetMethod(true);
        var lastDeck = new HashSet<Rc7WaveKind>();
        Rc7WaveKind last = Rc7WaveKind.Normal;
        for (int at = 7; at <= 73; at += 6)
        {
            setWave.Invoke(s, new object[] { at });
            uint card = s.Endless.CardRng.State, recruit = s.Endless.RecruitRng.State;
            begin.Invoke(s, new object[] { BattleSession.BuildV2Wave(at, 9), at });
            bool estimated;
            Rc7WaveKind kind = s.GetRc7Forecast(out estimated);
            if (at == 7) Check(kind == Rc7WaveKind.Cavalry || kind == Rc7WaveKind.Rattan || kind == Rc7WaveKind.NightRaid, "第 8 波仅取三个早期候选");
            Check(kind != last && kind != Rc7WaveKind.Normal, "跨轮不连抽同军情");
            Check(lastDeck.Add(kind), "同轮六种军情各出现一次");
            if (lastDeck.Count == 6) lastDeck.Clear();
            Check(card == s.Endless.CardRng.State && recruit == s.Endless.RecruitRng.State, "军情不消费抽牌与招募随机流");
            last = kind;
        }
    }

    private static void LateChoices()
    {
        var s = Game(9);
        var d = s.Endless;
        var setter = typeof(BattleSession).GetProperty("Rc7DecisionWave").GetSetMethod(true);
        int first = d.Roster[0], second = d.Opening[0];
        d.Earn(1000);
        Check(s.HireEndlessChoice(second, 1), "合练阵容");
        setter.Invoke(s, new object[] { 18 });
        float time = s.Time;
        s.Tick(1f);
        Check(s.Time == time, "军议阻止战斗时钟推进");
        Check(!s.ChooseRc7Upgrade(2, first, first), "合练拒绝同一武将");
        Check(s.ChooseRc7Upgrade(2, first, second), "合练允许两名不同未觉醒者");
        Check(d.V2.Heroes[first].BasicCount == 1 && d.V2.Heroes[second].BasicCount == 1 && d.V2.TotalBuys == 0,
            "合练免费且不占研习");
        setter.Invoke(s, new object[] { 30 });
        Check(!s.ChooseRc7Upgrade(0) && s.ChooseRc7Upgrade(3) && s.Rc7Tactic == 0, "第 30 波必须选，战术在下波生效");
        var begin = typeof(BattleSession).GetMethod("Rc7OnBeginWave", BindingFlags.Instance | BindingFlags.NonPublic);
        begin.Invoke(s, new object[] { BattleSession.BuildV2Wave(31, 9), 31 });
        Check(s.Rc7Tactic == 3, "下一波应用寒锋令");
        setter.Invoke(s, new object[] { 42 });
        Check(!s.ChooseRc7Upgrade(1, first) && !s.ChooseRc7Upgrade(2), "未觉醒者和两人队不适用专属奖励");
        Check(s.ChooseRc7Upgrade(3) && s.Rc7FinalChoice == 3, "条件不足可选全军攻速");
        setter.Invoke(s, new object[] { 48 });
        Check(s.ChooseRc7Upgrade(0) && s.Rc7Tactic == 3, "48 波可保留原战术");
    }

    private static void ContinuousReplay(int revision)
    {
        var s = Game(revision);
        var d = s.Endless;
        int chief = d.Roster[0];
        Check(s.SetRc7Captain(chief), "固定主将回放示例");
        var threats = new List<EnemyUnit>();
        bool usedFocus = false;
        for (int tick = 0; tick < 50000 && s.State == BattleState.Running; tick++)
        {
            if (s.LastCheckpoint != null && s.LastCheckpoint.Wave >= 19 &&
                (revision == 9 || s.Rc8LastStandWave > 0 && s.LastCheckpoint.Wave >= s.Rc8LastStandWave)) break;
            if (d.Pending >= 0) s.EndlessAwaken(1);
            else if (s.Rc7DecisionWave == 18) s.ChooseRc7Upgrade(1, d.Awaken[chief] > 0 ? chief : d.Roster.Find(h => d.Awaken[h] > 0));
            else if (s.Rc7DecisionWave > 0) s.ChooseRc7Upgrade(1, s.Rc7DecisionWave == 42 ? chief : -1);
            else if (s.Rc7TeachingCount > 0 && d.Roster.Exists(h => h != chief && s.Rc7CanTeach(h)))
                s.ClaimRc7Teaching(d.Roster.Find(h => h != chief && s.Rc7CanTeach(h)));
            else if (d.Roster.Count < 5 && d.Opening.Count > 0 && d.Funds >= d.Price &&
                (d.Roster.Count == 1 || d.V2.TotalBuys >= d.Roster.Count))
                s.HireEndlessChoice(d.Opening[0], d.Roster.Count);
            else if (d.Funds >= d.V2.StudyPrice && d.V2.OfferCount > 0)
            {
                int learn = d.Roster.Exists(h => d.Awaken[h] == 0) && d.V2.TotalBuys > 6 ?
                    d.Roster.Find(h => d.Awaken[h] == 0) : chief;
                if (d.V2.FocusHero != learn) s.SetEndlessV2FocusHero(learn);
                int best = Array.FindIndex(d.V2.Offers, x => x != null && x.HeroId == learn);
                if (best < 0 && d.V2.TotalFreeRefreshes > 0) s.RefreshEndlessV2Offers();
                else if (best >= 0) s.BuyEndlessV2Offer(best);
                else
                {
                    int slot = Array.FindIndex(d.V2.Offers, x => x != null);
                    if (slot >= 0) s.BuyEndlessV2Offer(slot);
                }
            }
            if (!usedFocus && s.IsWaveActive && s.CurrentWave >= 6)
            {
                s.GetRc7Threats(threats);
                EnemyUnit boss = threats.Find(e => e.Definition.IsBoss);
                if (boss != null) usedFocus = s.SetRc7FocusEnemy(boss.Id);
            }
            s.Tick(1f / 30f);
            if (tick % 20 == 0) s.DrainEvents();
        }
        Check(usedFocus, "实际首领波发出集火指令");
        Check(s.LastCheckpoint != null && s.LastCheckpoint.Wave >= 19, "自然推进跨过第18波军议");
        if (revision == 10)
        {
            Console.WriteLine("RC8 lastStand=" + s.Rc8LastStandWave + " checkpoint=" + s.LastCheckpoint.Wave + " hp=" + s.CastleHealth);
            Check(s.Rc8LastStandWave >= 21 && s.LastCheckpoint.Wave == s.Rc8LastStandWave && s.CastleHealth == 9, "保护触发后恢复至9点并清波存档");
        }
        var saved = Json.Deserialize<EndlessCheckpoint>(Json.Serialize(s.LastCheckpoint));
        var db = Load();
        BattleSession resumed = BattleSession.ContinueEndless(db, Map(db), saved);
        Check(resumed != null && resumed.LastCheckpoint.Wave == s.LastCheckpoint.Wave, "军情、集火、传艺及军议确定性续关");
        Check(resumed.Rc7DeepStudyHero == s.Rc7DeepStudyHero && resumed.CastleHealth == s.CastleHealth &&
            resumed.Endless.CardRng.State == s.Endless.CardRng.State, "冷续关军事选择、掉血与牌序一致");
        Check(resumed.Rc8LastStandWave == s.Rc8LastStandWave, "保护状态冷启一致");
        saved.Rc7State[revision == 10 ? saved.Rc7State.Length - 1 : 1]++;
        Check(BattleSession.ContinueEndless(db, Map(db), saved) == null, "拒绝篡改 RC7 快照");
    }

    private static BattleSession Breach(int rev, int wave, int hp, params string[] ids)
    {
        var s = Game(rev);
        typeof(BattleSession).GetProperty("CurrentWave").SetValue(s, wave, null);
        typeof(BattleSession).GetProperty("CastleHealth").SetValue(s, hp, null);
        Leak(s, ids);
        return s;
    }

    private static void Leak(BattleSession s, params string[] ids)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var route = ((LevelDefinition)typeof(BattleSession).GetField("level", flags).GetValue(s)).Routes[0];
        foreach (var id in ids)
            typeof(BattleSession).GetMethod("Spawn", flags).Invoke(s, new object[] { EndlessV2Enemies.Get(id), route, 5f, 1f, 100000f, s.CurrentWave });
        typeof(BattleSession).GetMethod("AdvanceEnemies", flags).Invoke(s, new object[] { .033f });
    }

    private static void LastStand()
    {
        Check(Breach(9, 31, 3, "siege_mauler").State == BattleState.Defeat, "旧修订无保护");
        int rev = EndlessDraft.V2CombatRevision;
        Check(Breach(rev, 20, 2, "cavalry").State == BattleState.Defeat, "第20波不保护");
        var s = Breach(rev, 21, 3, "siege_mauler", "cavalry", "infantry");
        Check(s.CastleHealth == 1 && s.LeakedCount == 3 && s.State == BattleState.Running, "同帧连续漏兵保留1点，照计漏兵");
        var events = s.DrainEvents();
        Check(events.Count(x => x.Kind == "rc8_last_stand") == 1 &&
            events.Where(x => x.Kind == "leak").Select(x => x.Amount).SequenceEqual(new float[] { 2, 0, 0 }), "实际扣城事件");
        var clear = typeof(BattleSession).GetMethod("Rc7OnWaveCleared", BindingFlags.NonPublic | BindingFlags.Instance);
        clear.Invoke(s, new object[] { 21 });
        clear.Invoke(s, new object[] { 21 });
        Check(s.CastleHealth == 9 && s.DrainEvents().Count(x => x.Kind == "rc8_repair" && x.Amount == 8) == 1, "清波仅恢复一次");
        typeof(BattleSession).GetProperty("CurrentWave").SetValue(s, 22, null);
        Leak(s, "siege_mauler", "siege_mauler", "infantry");
        Check(s.State == BattleState.Defeat, "下一波不再保护");
        Check(Breach(rev, 30, 7, "boss_dong_zhuo").State == BattleState.Defeat, "副将直接击破");
        Check(Breach(rev, 30, 1, "infantry", "boss_lv_bu").State == BattleState.Defeat, "保护后仍会被主将击破");
        var safe = Breach(rev, 32, 5, "siege_mauler");
        Check(safe.CastleHealth == 1 && !safe.DrainEvents().Any(x => x.Kind == "rc8_last_stand"), "非致命不消耗");
        Leak(safe, "healer");
        Check(safe.CastleHealth == 1 && safe.DrainEvents().Any(x => x.Kind == "rc8_last_stand"), "支援兵触发保护");
    }

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] == "guard") LastStand();
            if (args.Length == 0 || args[0] == "version") Version();
            if (args.Length == 0 || args[0] == "progression") Progression();
            if (args.Length == 0 || args[0] == "purchases") PurchasesAndTeaching();
            if (args.Length == 0 || args[0] == "waves") Waves();
            if (args.Length == 0 || args[0] == "upgrades") LateChoices();
            if (args.Length == 0 || args[0] == "replay") { ContinuousReplay(9); ContinuousReplay(10); }
            Console.WriteLine("EndlessRc7Tests passed=" + passed);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
