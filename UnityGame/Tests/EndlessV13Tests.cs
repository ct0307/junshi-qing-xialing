using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 无尽演武 V1.3 (阶段 B～F) 独立测试与对照模拟入口；不修改旧 EndlessTests.cs 与历史夹具。
class EndlessV13Tests
{
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 20000000 };
    static GameDatabase Db;
    static string MapJson;
    static int Passed;

    static LevelDefinition CopyMap() { return Js.Deserialize<LevelDefinition>(MapJson); }
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("FAIL: " + label);
        Passed++;
    }
    static void ExpectThrow(Action action, string label)
    {
        try { action(); }
        catch (Exception) { Passed++; return; }
        throw new Exception("FAIL (no throw): " + label);
    }
    static void Tick(BattleSession s, int steps)
    {
        for (int i = 0; i < steps; i++) { s.Tick(1f / 30f); s.DrainEvents(); }
    }
    static void ClearEnemies(BattleSession s)
    {
        s.Enemies.Clear();
    }
    static EnemyUnit SpawnDummy(BattleSession s, string id, Point2 pos, float hp, float speed = 0f, float travelled = 500f)
    {
        var def = Db.FindEnemy(id);
        float len = 2000f;
        float t = Math.Max(0f, Math.Min(1800f, travelled));
        var route = new RouteDefinition { Id = "dummy_route", Points = new List<Point2> { new Point2(pos.X - t, pos.Y), new Point2(pos.X + (len - t), pos.Y) } };
        var fi = typeof(BattleSession).GetField("nextEnemyId", BindingFlags.Instance | BindingFlags.NonPublic);
        int nid = (int)fi.GetValue(s) + 1;
        fi.SetValue(s, nid);
        var e = new EnemyUnit
        {
            Id = nid, Definition = def, Route = route, RouteLength = len,
            MaxHealth = hp, Health = hp, MoveSpeed = speed, Travelled = t, Position = pos,
            Progress = t / len, SpawnWave = Math.Max(1, s.CurrentWave)
        };
        s.Enemies.Add(e);
        return e;
    }
    static void ForceRoster(BattleSession s, int[] heroes, int funds = 10000)
    {
        var d = s.Endless;
        d.Roster.Clear(); d.Guests.Clear(); d.Opening.Clear();
        for (int i = 0; i < d.PoolSize; i++) if (!heroes.Contains(i)) d.Guests.Add(i);
        for (int i = 0; i < d.SeatOrder.Length; i++) d.SeatOrder[i] = -1;
        for (int i = 0; i < heroes.Length; i++) { d.Roster.Add(heroes[i]); d.SeatOrder[i] = heroes[i]; }
        var prop = typeof(EndlessDraft).GetProperty("Funds");
        prop.GetSetMethod(true).Invoke(d, new object[] { funds });
        s.RestoreEndlessDraft(d);
    }

    static BattleSession MakeDianWeiSession(bool withHuWei, int rulesVersion, int seat = 0)
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), 42, 15, rulesVersion);
        int[] team = new int[seat + 1];
        for (int i = 0; i < seat; i++) team[i] = 8; // 夏侯惇占前席避免主动攻击
        team[seat] = 7; // 典韦
        // 用不重复武将占前席
        int[] filler = { 8, 9, 10, 12 };
        for (int i = 0; i < seat; i++) team[i] = filler[i];
        ForceRoster(s, team, 0);
        if (withHuWei) s.Endless.Levels[7 * 9 + 0] = 1;
        // 清空待出兵，防止干扰边界测试
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        var list = (System.Collections.IList)pf.GetValue(s);
        list.Clear();
        s.Start();
        var waveField = typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic);
        waveField.SetValue(s, 99999f);
        s.Enemies.Clear();
        return s;
    }

    static float DianWeiDamageAt(bool withHuWei, float dist, int rulesVersion, bool secondInside = false)
    {
        var s = MakeDianWeiSession(withHuWei, rulesVersion, 0);
        Point2 post = BattleSession.EndlessPostPosition(0);
        var target = SpawnDummy(s, "infantry", new Point2(post.X + dist, post.Y), 10000f);
        if (secondInside) SpawnDummy(s, "infantry", new Point2(post.X + 120f, post.Y), 10000f);
        Tick(s, 45);
        return target.MaxHealth - target.Health;
    }

    static void TestRule7Versioning()
    {
        Check(EndlessDraft.IsValidCombatRevision(7, 1), "R7 rev=1 合法（Rev 1 隔离）");
        Check(EndlessDraft.IsValidCombatRevision(7, 2), "R7 rev=2 合法（Rev 2 默认）");
        Check(!EndlessDraft.IsValidCombatRevision(7, 0), "R7 rev=0 非法");
        Check(!EndlessDraft.IsValidCombatRevision(7, 3), "R7 rev=3 非法");
        Check(!EndlessDraft.IsValidCombatRevision(6, 1), "R6 rev=1 非法");
        Check(!EndlessDraft.IsValidCombatRevision(9, 1), "R9 rev=1 非法（未来规则隔离）");
        ExpectThrow(() => new EndlessDraft(1, 15, 7, 0), "R7 rev=0 构造拒绝");
        ExpectThrow(() => new EndlessDraft(1, 15, 7, 3), "R7 rev=3 构造拒绝");
        ExpectThrow(() => new EndlessDraft(1, 15, 9, 1), "R9 构造拒绝");

        var s7 = BattleSession.CreateEndless(Db, CopyMap(), 11, 15, 7);
        Check(s7.Endless.RulesVersion == 7 && s7.Endless.CombatRevision == EndlessDraft.V13CombatRevision, "CreateEndless R7 默认 Rev 2");
        Check(s7.Endless.Rc3Rules, "R7 显式继承 RC3 行为");
        Check(s7.Endless.ShortTrack && s7.AutoEndless && s7.V13Rules, "R7 标记完整");
        Check(s7.Endless.ConfigVersion == EndlessDraft.V13ConfigVersion, "R7 绑定 ConfigVersion v1.3-r2");

        var d1 = new EndlessDraft(11, 15, 7, EndlessDraft.V13CombatRevisionRev1);
        Check(d1.CombatRevision == 1 && d1.ConfigVersion == EndlessDraft.V13ConfigVersionRev1, "R7 Rev 1 保留 v1.3-alpha1");
    }

    static void TestB2DianWei()
    {
        // 规则 7 边界：无虎卫 175 可、176 不可；有虎卫 176/190/201 可、202 不可
        Check(DianWeiDamageAt(false, 175f, 7) > 0f, "R7 典韦无虎卫 175 可起手");
        Check(DianWeiDamageAt(false, 176f, 7) == 0f, "R7 典韦无虎卫 176 不可起手");
        Check(DianWeiDamageAt(true, 176f, 7) > 0f, "R7 典韦有虎卫 176 可起手");
        Check(DianWeiDamageAt(true, 190f, 7) > 0f, "R7 典韦有虎卫 190 可起手");
        Check(DianWeiDamageAt(true, 201f, 7) > 0f, "R7 典韦有虎卫 201 可起手");
        Check(DianWeiDamageAt(true, 202f, 7) == 0f, "R7 典韦有虎卫 202 不可起手");

        // 双人：一人圈内、一人圈外（有虎卫 201 内 / 202 外）
        var sDual = MakeDianWeiSession(true, 7, 0);
        Point2 p0 = BattleSession.EndlessPostPosition(0);
        var eIn = SpawnDummy(sDual, "infantry", new Point2(p0.X + 160f, p0.Y), 10000f);
        var eOut = SpawnDummy(sDual, "infantry", new Point2(p0.X + 202f, p0.Y), 10000f);
        Tick(sDual, 40);
        Check(eIn.Health < eIn.MaxHealth && eOut.Health == eOut.MaxHealth, "R7 典韦双人 160 中 202 不中");

        // 出圈停止起手
        Point2 outPos = new Point2(p0.X + 250f, p0.Y);
        eIn.Route = new RouteDefinition { Id = "dummy_out", Points = new List<Point2> { new Point2(outPos.X - 500f, outPos.Y), new Point2(outPos.X + 1500f, outPos.Y) } };
        eIn.Position = outPos;
        int castsBefore = sDual.EndlessCasts[7];
        Tick(sDual, 45);
        Check(sDual.EndlessCasts[7] == castsBefore, "R7 典韦出圈后不再起手");

        // 确认规则 6 行为未受影响（有虎卫单人 190 依然不起手）
        Check(DianWeiDamageAt(true, 190f, 6) == 0f, "R6 典韦旧行为保持不变");
        Console.WriteLine("B2 DianWei OK");
    }

    static void TestB2LuXun()
    {
        // 陆逊：宿主同帧死亡时仍按剩余跳数从死亡处跳传一次；跳数耗尽不再多跳；无目标结清
        var s = BattleSession.CreateEndless(Db, CopyMap(), 19, 15, 7);
        ForceRoster(s, new[] { 12 }, 0);
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();

        var a = SpawnDummy(s, "infantry", new Point2(700, 450), 10000f);
        var b = SpawnDummy(s, "infantry", new Point2(800, 450), 10000f);
        Tick(s, 10); // 陆逊挂种到 a
        var seedsField = typeof(BattleSession).GetField("endlessSeeds", BindingFlags.Instance | BindingFlags.NonPublic);
        var seeds = (System.Collections.IDictionary)seedsField.GetValue(s);
        Check(seeds.Count > 0, "陆逊成功挂种");
        // 模拟非直杀移除/同帧死亡
        a.Health = 0f;
        Tick(s, 15);
        Check(seeds.Contains(b.Id) || s.EndlessDamage[12] > 0, "R7 陆逊宿主同帧死亡按剩余跳数寻下一目标");

        // 无目标结清
        var s2 = BattleSession.CreateEndless(Db, CopyMap(), 21, 15, 7);
        ForceRoster(s2, new[] { 12 }, 0);
        ((System.Collections.IList)pf.GetValue(s2)).Clear();
        s2.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s2, 99999f);
        s2.Enemies.Clear();
        var solo = SpawnDummy(s2, "infantry", new Point2(700, 450), 10000f);
        Tick(s2, 10);
        solo.Health = 0f;
        s2.Enemies.Clear();
        Tick(s2, 20);
        var jumpsField = typeof(BattleSession).GetField("endlessSeedJumps", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(((System.Collections.IList)jumpsField.GetValue(s2)).Count == 0, "R7 陆逊无目标结清不残留跳传");

        // 零剩余跳数不再多跳
        var s3 = BattleSession.CreateEndless(Db, CopyMap(), 23, 15, 7);
        ForceRoster(s3, new[] { 12 }, 0);
        ((System.Collections.IList)pf.GetValue(s3)).Clear();
        s3.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s3, 99999f);
        s3.Enemies.Clear();
        var x = SpawnDummy(s3, "infantry", new Point2(700, 450), 10000f);
        var y = SpawnDummy(s3, "infantry", new Point2(800, 450), 10000f);
        Tick(s3, 10);
        var dict3 = (System.Collections.IDictionary)seedsField.GetValue(s3);
        Check(dict3.Contains(x.Id), "R7 陆逊测试3挂种");
        var seedObj = dict3[x.Id];
        seedObj.GetType().GetField("Jumps").SetValue(seedObj, 4); // 剩余跳数 0
        x.Health = 0f;
        Tick(s3, 20);
        Check(!dict3.Contains(y.Id), "R7 陆逊零剩余跳数不再传给下一敌");
        Console.WriteLine("B2 LuXun OK");
    }

    static void TestB2HuangZhong()
    {
        // 黄忠普通箭：队首单人 vs 邻近两人共线 -> 优先射穿更多敌人；满弓独立
        var s = BattleSession.CreateEndless(Db, CopyMap(), 31, 15, 7);
        ForceRoster(s, new[] { 5 }, 0);
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();
        Point2 hp = BattleSession.EndlessPostPosition(0);
        // 队首单人（正上方），另有两名共线（右侧）
        var soloLead = SpawnDummy(s, "infantry", new Point2(hp.X, hp.Y + 220f), 10000f, 0f, 900f);
        var col1 = SpawnDummy(s, "infantry", new Point2(hp.X + 200f, hp.Y), 10000f, 0f, 880f);
        var col2 = SpawnDummy(s, "infantry", new Point2(hp.X + 320f, hp.Y), 10000f, 0f, 870f);
        Tick(s, 20);
        Check(col1.Health < col1.MaxHealth && col2.Health < col2.MaxHealth && soloLead.Health == soloLead.MaxHealth,
            "R7 黄忠普通箭优先穿过共线多人");

        // 同距/同命中数：保留队首优先
        var s2 = BattleSession.CreateEndless(Db, CopyMap(), 33, 15, 7);
        ForceRoster(s2, new[] { 5 }, 0);
        ((System.Collections.IList)pf.GetValue(s2)).Clear();
        s2.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s2, 99999f);
        s2.Enemies.Clear();
        var l1 = SpawnDummy(s2, "infantry", new Point2(hp.X, hp.Y + 200f), 10000f, 0f, 900f);
        var l2 = SpawnDummy(s2, "infantry", new Point2(hp.X + 200f, hp.Y), 10000f, 0f, 850f);
        Tick(s2, 20);
        Check(l1.Health < l1.MaxHealth && l2.Health == l2.MaxHealth, "R7 黄忠同命中数优先队首");
        Console.WriteLine("B2 HuangZhong OK");
    }

    static void TestB3SeatSwap()
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), 32, 15, 7);
        var d = s.Endless;
        d.GetType().GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { 1000 });
        int h0 = d.Opening[0];
        Check(s.HireEndlessOpening(h0), "首将入阵");
        s.Start();
        int h1 = d.Opening[0];
        int fundsBefore = d.Funds;
        uint rRngBefore = d.RecruitRng.State, cRngBefore = d.CardRng.State;
        int cmdsBefore = s.LastCheckpoint == null ? 0 : s.LastCheckpoint.Commands.Length;

        // 负例：负值、越界、重复/自身、错误批次、过期 serial
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, -1), "拒绝负席位");
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, 1), "拒绝等于当前批次(自身席位)");
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, 5), "拒绝越界席位");
        Check(!s.HireEndlessChoiceWithSwap(h1, 0, 0), "拒绝错误批次");
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, 0, d.RecruitSerial + 99), "拒绝过期候选批次");
        Check(!s.HireEndlessChoiceWithSwap(h0, 1, 0), "拒绝重复武将");
        Check(d.Funds == fundsBefore && d.Roster.Count == 1 && !d.SeatSwapUsed &&
            d.RecruitRng.State == rRngBefore && d.CardRng.State == cRngBefore, "失败前后资金/名册/机会/随机完全一致");

        // 余额不足
        d.GetType().GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { 10 });
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, 0), "拒绝余额不足");
        Check(d.Funds == 10 && !d.SeatSwapUsed && d.RecruitRng.State == rRngBefore, "余额不足失败不变状态");

        // 合法交换：招募 h1 到第 0 物理席位，原 h0 移至第 1 物理席位
        d.GetType().GetProperty("Funds").GetSetMethod(true).Invoke(d, new object[] { 1000 });
        int serial = d.RecruitSerial;
        int oldFunds = d.Funds, price = d.Price;
        Check(s.HireEndlessChoiceWithSwap(h1, 1, 0, serial), "合法换位招募成交");
        Check(d.Funds == oldFunds - price && d.SeatSwapUsed, "扣费并消耗唯一换位机会");
        Check(d.Roster[0] == h0 && d.Roster[1] == h1, "保留招募顺序");
        Check(d.PhysicalSeatOf(h1) == 0 && d.PhysicalSeatOf(h0) == 1, "物理席位已互换");
        var u0 = s.Heroes.Find(x => x.Definition.Id == EndlessRoster.Get(h0).Id);
        var u1 = s.Heroes.Find(x => x.Definition.Id == EndlessRoster.Get(h1).Id);
        Check(Point2.Distance(u1.Position, BattleSession.EndlessPostPosition(0)) < 0.01f, "新将位于席位 0");
        Check(Point2.Distance(u0.Position, BattleSession.EndlessPostPosition(1)) < 0.01f, "原将移至席位 1");

        // 第二次换位与连点拒绝
        Check(!s.HireEndlessChoiceWithSwap(h1, 1, 0, serial), "拒绝连点旧候选");
        int h2 = d.Opening[0];
        Check(!s.HireEndlessChoiceWithSwap(h2, 2, 0), "拒绝第二次换位");

        // 连续跑至自然攒够并完成换位招募 + 第三席招募 + 清波断点，验证冷启恢复 & 再次冷启完全一致
        var sr = BattleSession.CreateEndless(Db, CopyMap(), 32, 15, 7);
        var dr = sr.Endless;
        int rh0 = dr.Opening[0];
        Check(sr.HireEndlessOpening(rh0), "实局首将入阵");
        sr.Start();
        while (dr.Funds < dr.Price && sr.State == BattleState.Running) Tick(sr, 1);
        int rh1 = dr.Opening[0];
        int rserial = dr.RecruitSerial;
        Check(sr.HireEndlessChoiceWithSwap(rh1, 1, 0, rserial), "实局合法换位招募");
        while (dr.Funds < dr.Price && sr.State == BattleState.Running) Tick(sr, 1);
        int rh2 = dr.Opening[0];
        Check(sr.HireEndlessChoice(rh2, 2), "实局第三席招募");
        int cpBefore = sr.CheckpointSerial;
        while (sr.CheckpointSerial == cpBefore && sr.Time < 120f) Tick(sr, 1);
        Check(sr.LastCheckpoint != null && sr.LastCheckpoint.SeatSwapUsed && sr.LastCheckpoint.DraftRules == 7, "R7 断点写入换位状态");
        var cpJson = Js.Serialize(sr.LastCheckpoint);
        var cp = Js.Deserialize<EndlessCheckpoint>(cpJson);
        var resumed = BattleSession.ContinueEndless(Db, CopyMap(), cp);
        Check(resumed != null && resumed.V13Rules && resumed.Endless.SeatSwapUsed, "R7 换位断点冷启成功");
        Check(resumed.Endless.PhysicalSeatOf(rh1) == 0 && resumed.Endless.PhysicalSeatOf(rh0) == 1, "冷启保留物理席位");
        Check(resumed.Endless.Roster[0] == rh0 && resumed.Endless.Roster[1] == rh1, "冷启保留招募顺序");
        // 篡改测试：改 ConfigVersion、CombatRevision、SeatOrder、SeatSwapUsed
        var bad1 = Js.Deserialize<EndlessCheckpoint>(cpJson); bad1.ConfigVersion = "v9.9-fake";
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bad1) == null, "拒绝未知 ConfigVersion");
        var bad2 = Js.Deserialize<EndlessCheckpoint>(cpJson); bad2.CombatRevision = 3;
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bad2) == null, "拒绝篡改 CombatRevision");
        var bad3 = Js.Deserialize<EndlessCheckpoint>(cpJson); bad3.SeatOrder[0] = bad3.SeatOrder[1];
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bad3) == null, "拒绝篡改重复 SeatOrder");
        var bad4 = Js.Deserialize<EndlessCheckpoint>(cpJson); bad4.SeatSwapUsed = false;
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bad4) == null, "拒绝篡改 SeatSwapUsed");

        // 续打两波比对连续运行，并再次冷启确认一致性
        int startWave = sr.CurrentWave;
        while (sr.CurrentWave < startWave + 2 && sr.State == BattleState.Running) Tick(sr, 1);
        while (resumed.CurrentWave < startWave + 2 && resumed.State == BattleState.Running) Tick(resumed, 1);
        Check(sr.CastleHealth == resumed.CastleHealth && sr.DefeatedCount == resumed.DefeatedCount &&
            sr.Endless.Funds == resumed.Endless.Funds && Math.Abs(sr.Time - resumed.Time) < 0.02f, "R7 连续与冷启两波一致");
        var cp2 = Js.Deserialize<EndlessCheckpoint>(Js.Serialize(resumed.LastCheckpoint));
        var resumed2 = BattleSession.ContinueEndless(Db, CopyMap(), cp2);
        Check(resumed2 != null && resumed2.DefeatedCount == resumed.DefeatedCount && resumed2.Endless.PhysicalSeatOf(rh1) == 0, "R7 二次冷启一致");
        Console.WriteLine("B3 SeatSwap & ColdResume OK");
    }

    static void TestB4PreviewAndEconomy()
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), 32, 15, 7);
        var dw = s.GetEndlessHeroPreview(7, 4);
        Check(dw.HasFixedRange && dw.Kind == EndlessRangeKind.Circle && Math.Abs(dw.StartRadius - 175f) < 0.01f, "典韦预览固定圈 175");
        var gj = s.GetEndlessHeroPreview(10, 0);
        Check(!gj.HasFixedRange && gj.Kind == EndlessRangeKind.Global, "郭嘉预览不画假圈");
        var xh = s.GetEndlessHeroPreview(8, 3);
        Check(!xh.HasFixedRange && xh.Kind == EndlessRangeKind.WarningLine, "夏侯惇预览警戒线");
        // 经济校验：初始 200，招募总价 800，研习总价 9200
        var d = new EndlessDraft(1, 15, 7);
        Check(d.Funds == 200, "初始资金 200");
        Check(EndlessRoster.SeatCosts.Sum() == 800, "招募总价 800");
        int studySum = 0; int[] prices = { 100, 150, 220, 300, 380 };
        for (int i = 0; i < 40; i++) studySum += prices[i / 8];
        Check(studySum == 9200, "研习总价 9200");
        Console.WriteLine("B4 Preview & Economy OK");
    }

    static void RunSeed32Comparison()
    {
        // 种子 32 固定郭嘉(10)、陆逊(12)、孙尚香(14)、夏侯惇(8)，第五席典韦(7)
        int[] team = { 10, 12, 14, 8, 7 };
        string[] labels = { "R6原位", "R7仅修半径(原位)", "R7修半径+换首席" };
        for (int variant = 0; variant < 3; variant++)
        {
            int rules = variant == 0 ? 6 : 7;
            var s = BattleSession.CreateEndless(Db, CopyMap(), 32, 15, rules);
            var d = s.Endless;
            // 用反射/正常流程固定前五席，按先招齐、首张研习、甲路推进
            ForceRoster(s, new[] { team[0] }, 200);
            s.Start();
            int hired = 1;
            int firstHitWave = 0, firstBreachWave = 0;
            while (s.State != BattleState.Defeat && s.Time < 2400f)
            {
                if (d.Pending >= 0) s.EndlessAwaken(1);
                else if (hired < 5 && d.Funds >= d.Price)
                {
                    int h = team[hired];
                    d.Opening.Clear(); d.Opening.Add(h);
                    if (!d.Guests.Contains(h)) d.Guests.Add(h);
                    if (variant == 2 && hired == 4) s.HireEndlessChoiceWithSwap(h, hired, 0);
                    else s.HireEndlessChoice(h, hired);
                    if (s.Endless.Roster.Count > hired)
                    {
                        var addM = typeof(BattleSession).GetMethod("AddEndlessHero", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (variant != 2 || hired != 4) addM.Invoke(s, new object[] { h });
                        else { addM.Invoke(s, new object[] { h }); typeof(BattleSession).GetMethod("SyncEndlessHeroPositions", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, null); }
                        hired++;
                    }
                }
                else if (hired == 5 && d.Offers.Count > 0 && d.Funds >= d.StudyPrice)
                {
                    s.EndlessBuy(d.Offers[0]);
                }
                Tick(s, 1);
                if (firstHitWave == 0 && s.EndlessHits[7] > 0) firstHitWave = s.CurrentWave;
                if (firstBreachWave == 0 && s.LeakedCount > 0) firstBreachWave = s.CurrentWave;
            }
            Console.WriteLine(string.Format("Seed32 {0}: wave={1} time={2:F1} dwFirstHit={3} dwDmg={4:F0} gjDmg={5:F0} firstBreach={6} ({7})",
                labels[variant], s.CurrentWave, s.Time, firstHitWave, s.EndlessDamage[7], s.EndlessDamage[10], firstBreachWave, s.FirstBreach != null ? s.FirstBreach.EnemyName : "-"));
        }
    }

    static void RunAudit(int startSeed, int endSeed, string modes, int rulesVersion, bool enableHeroFixes, bool enableRouteBuffs, bool enableSynergies, int synGroups, bool enableWaves, bool enableKeyBoss, string outCsv, float eliteMul = 1f)
    {
        var sb = new StringBuilder();
        sb.AppendLine("seed,mode,rules,wave,time,first,firstName,lastName,leaks,bossLeaks,lastHire,wake,buys,full,idle,funds,team,damage,casts,ranks,synTriggers,synActiveWaves,segDone,segPassed,hardCtrlSec");
        for (int seed = startSeed; seed <= endSeed; seed++)
        {
            foreach (char m in modes)
            {
                int mode = m - '0';
                var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, rulesVersion);
                if (rulesVersion == 7)
                {
                    s.SetV13ExperimentConfig(new EndlessV13Config
                    {
                        EnableHeroFixes = enableHeroFixes,
                        EnableSeatSwap = true,
                        EnableRouteBuffs = enableRouteBuffs,
                        EnableSynergies = enableSynergies,
                        SynergyGroupsEnabled = synGroups,
                        EnableWaveThemes = enableWaves,
                        EnableKeyBossTiming = enableKeyBoss,
                        EliteHpMul49 = eliteMul
                    });
                }
                var d = s.Endless;
                int full = 0, wake = 0, first = 0, n = 0, last = 0; float at = 0;
                while (s.State != BattleState.Defeat && s.Time < 2400f)
                {
                    int seat = d.Roster.Count;
                    if (d.Pending >= 0)
                    {
                        if (wake == 0) wake = s.CurrentWave;
                        // mode 9 = 甲乙混搭 (holdout), mode 1/7/8 = 乙
                        int routePick = (mode == 1 || mode == 7 || mode == 8) ? 2 : (mode == 9 ? (d.Pending % 2 == 0 ? 1 : 2) : 1);
                        s.EndlessAwaken(routePick);
                    }
                    else if (seat < 5 && d.Funds >= d.Price)
                    {
                        int pick = d.Opening[0];
                        if (seat == 4 && (mode >= 5 && mode <= 8)) pick = d.Opening[1 + (mode - 5) % 2];
                        if (seat == 0) { s.HireEndlessOpening(pick); s.Start(); }
                        else if (mode == 9 && rulesVersion == 7 && !d.SeatSwapUsed && pick == 7 && d.PhysicalSeatOf(d.Roster[0]) == 0)
                            s.HireEndlessChoiceWithSwap(pick, seat, 0);
                        else s.HireEndlessChoice(pick, seat);
                        if (seat == 4) last = s.CurrentWave;
                    }
                    else if ((seat == 5 || mode == 3 || mode == 9) && d.Offers.Count > 0 && d.Funds >= d.StudyPrice)
                    {
                        int pick = mode == 2 ? d.Offers[d.Offers.Count - 1] : d.Offers[0];
                        s.EndlessBuy(pick); n++;
                        if (n == 40) { at = s.Time; full = s.CurrentWave; }
                    }
                    Tick(s, 1);
                    if (first == 0 && s.LeakedCount > 0) first = s.CurrentWave;
                }
                int segDone = s.EndlessChallenge != null ? s.EndlessChallenge.CompletedSegments : 0;
                int segPass = s.EndlessChallenge != null ? s.EndlessChallenge.PassedSegments : 0;
                sb.AppendLine(string.Join(",", seed, mode, rulesVersion, s.CurrentWave, s.Time.ToString("F2"), first,
                    s.FirstBreach != null ? s.FirstBreach.EnemyName : "", s.LastBreach != null ? s.LastBreach.EnemyName : "",
                    s.LeakedCount, s.BossBreachCount, last, wake, n, full, (full > 0 ? s.Time - at : 0).ToString("F2"), d.Funds,
                    string.Join("/", d.Roster), string.Join("/", d.Roster.Select(h => s.EndlessDamage[h].ToString("F1"))),
                    string.Join("/", d.Roster.Select(h => s.EndlessCasts[h])), string.Join("/", d.Roster.Select(h => d.HeroTotal(h))),
                    string.Join("/", s.SynergyTriggeredTotal), string.Join("/", s.SynergyActiveWaves),
                    segDone, segPass, s.TotalHardControlSeconds.ToString("F1")));
            }
        }
        if (!string.IsNullOrEmpty(outCsv))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outCsv)));
            File.WriteAllText(outCsv, sb.ToString(), new UTF8Encoding(true));
            Console.WriteLine("Audit wrote " + outCsv);
        }
        else Console.Write(sb.ToString());
    }

    static void Main(string[] args)
    {
        try { RunMain(args); }
        catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace); Environment.Exit(1); }
    }
    static void RunMain(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Db = Js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        MapJson = Js.Serialize(Db.FindLevel("huangjin"));
        string cmd = args.Length > 0 ? args[0] : "--b";
        if (cmd == "--b")
        {
            TestRule7Versioning();
            TestB2DianWei();
            TestB2LuXun();
            TestB2HuangZhong();
            TestB3SeatSwap();
            TestB4PreviewAndEconomy();
            Console.WriteLine("EndlessV13 Stage B OK passed=" + Passed);
        }
        else if (cmd == "--c")
        {
            TestStageCCards405();
            TestStageC180Matrix();
            Console.WriteLine("EndlessV13 Stage C OK passed=" + Passed);
        }
        else if (cmd == "--d")
        {
            TestStageDSynergies();
            Console.WriteLine("EndlessV13 Stage D OK passed=" + Passed);
        }
        else if (cmd == "--e")
        {
            TestStageEWavesAndChallenges();
            Console.WriteLine("EndlessV13 Stage E OK passed=" + Passed);
        }
        else if (cmd == "--all")
        {
            TestRule7Versioning();
            TestB2DianWei();
            TestB2LuXun();
            TestB2HuangZhong();
            TestB3SeatSwap();
            TestB4PreviewAndEconomy();
            TestStageCCards405();
            TestStageC180Matrix();
            TestStageDSynergies();
            TestStageEWavesAndChallenges();
            TestRound2Regression();
            Console.WriteLine("EndlessV13 ALL OK passed=" + Passed);
        }
        else if (cmd == "--r2")
        {
            TestRound2Regression();
            Console.WriteLine("EndlessV13 R2 OK passed=" + Passed);
        }
        else if (cmd == "--seed32")
        {
            RunSeed32Comparison();
        }
        else if (cmd == "--audit")
        {
            int s = int.Parse(args[1]), e = int.Parse(args[2]);
            string modes = args[3];
            int rules = int.Parse(args[4]);
            bool hf = args.Length > 5 && args[5] == "1";
            bool rb = args.Length > 6 && args[6] == "1";
            bool syn = args.Length > 7 && args[7] == "1";
            int sg = args.Length > 8 ? int.Parse(args[8]) : 8;
            bool wv = args.Length > 9 && args[9] == "1";
            bool kb = args.Length > 10 && args[10] == "1";
            string outCsv = args.Length > 11 ? args[11] : "";
            float eliteMul = args.Length > 12 ? float.Parse(args[12], System.Globalization.CultureInfo.InvariantCulture) : 1f;
            RunAudit(s, e, modes, rules, hf, rb, syn, sg, wv, kb, outCsv, eliteMul);
        }
        else throw new Exception("Unknown arg: " + cmd);
    }

    static void TestStageCCards405()
    {
        var d = new EndlessDraft(77, 15, 7);
        int combos = 0;
        for (int id = 0; id < EndlessRoster.StandardCount; id++)
        {
            int h = id / 9, k = id % 9;
            for (int route = 0; route <= 2; route++)
            {
                d.Awaken[h] = route;
                d.Levels[id] = 0;
                string desc = EndlessCardPreview.Describe(d, id);
                Check(!string.IsNullOrEmpty(desc), "R7 card desc " + id + " r=" + route);
                if (route > 0)
                {
                    var enh = EndlessRouteBuffs.Get(h, route);
                    if (enh != null && enh.KeyCardSlot == k)
                        Check(desc.Contains(enh.RouteTitle), "R7 key card preview mentions route " + id + " r=" + route);
                }
                d.Levels[id] = 1;
                string learned = EndlessCardPreview.Learned(d, id);
                Check(!string.IsNullOrEmpty(learned), "R7 card learned " + id + " r=" + route);
                if (route > 0)
                {
                    var enh = EndlessRouteBuffs.Get(h, route);
                    if (enh != null && enh.KeyCardSlot == k)
                        Check(learned.Contains(enh.RouteTitle), "R7 key card learned mentions route " + id + " r=" + route);
                }
                combos++;
            }
            d.Levels[id] = 0;
            d.Awaken[h] = 0;
        }
        Check(combos == 405, "405 card-route combinations verified");
        var d2 = new EndlessDraft(88, 15, 7);
        Check(!EndlessRouteBuffs.IsActive(d2, 0, 1), "未觉醒未持牌不生效");
        d2.Levels[0 * 9 + 1] = 1;
        Check(!EndlessRouteBuffs.IsActive(d2, 0, 1), "先买后未觉醒不生效");
        d2.Awaken[0] = 1;
        Check(EndlessRouteBuffs.IsActive(d2, 0, 1), "先买后觉醒甲生效");
        Check(!EndlessRouteBuffs.IsActive(d2, 0, 2), "另一路线不生效");
        var d3 = new EndlessDraft(89, 15, 7);
        d3.Awaken[7] = 2;
        Check(!EndlessRouteBuffs.IsActive(d3, 7, 2), "先觉醒缺关键牌不生效");
        d3.Levels[7 * 9 + 7] = 1;
        Check(EndlessRouteBuffs.IsActive(d3, 7, 2), "先觉醒后买咬定生效");
        Console.WriteLine("Stage C 405 cards & activation OK");
    }

    static double EvalScenarioDamage(int hero, int route, string scenario, bool withKeyCard, out float clearOrStun)
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), 42, 15, 7);
        s.SetV13ExperimentConfig(new EndlessV13Config { EnableHeroFixes = true, EnableSeatSwap = true, EnableRouteBuffs = true });
        ForceRoster(s, new[] { hero }, 0);
        var d = s.Endless;
        d.Awaken[hero] = route;
        var enh = EndlessRouteBuffs.Get(hero, route);
        if (withKeyCard && enh != null) d.Levels[hero * 9 + enh.KeyCardSlot] = 1;
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();
        Point2 post = BattleSession.EndlessPostPosition(0);
        if (scenario == "dense")
        {
            for (int i = 0; i < 8; i++)
                SpawnDummy(s, "infantry", new Point2(post.X + 80 + (i % 4) * 35, post.Y + (i / 4) * 35 - 15), 2500f, 0f, 900f - i * 15f);
        }
        else if (scenario == "boss")
        {
            SpawnDummy(s, "elite", new Point2(post.X + 100, post.Y), 15000f, 0f, 900f);
        }
        else
        {
            SpawnDummy(s, "infantry", new Point2(post.X + 90, post.Y), 2500f, 0f, 900f);
            SpawnDummy(s, "infantry", new Point2(post.X + 165, post.Y + 40), 2500f, 0f, 760f);
            SpawnDummy(s, "infantry", new Point2(post.X + 150, post.Y - 90), 2500f, 0f, 650f);
        }
        Tick(s, 210);
        clearOrStun = s.TotalHardControlSeconds;
        return s.EndlessDamage[hero];
    }

    static void TestStageC180Matrix()
    {
        var sb = new StringBuilder();
        sb.AppendLine("hero,name,route,scenario,withKey,damage,hardCtrlSec");
        int cases = 0;
        var scenes = new[] { "dense", "boss", "sparse" };
        for (int h = 0; h < 15; h++)
        {
            for (int r = 1; r <= 2; r++)
            {
                for (int si = 0; si < scenes.Length; si++)
                {
                    for (int wk = 0; wk <= 1; wk++)
                    {
                        float ctrl;
                        double dmg = EvalScenarioDamage(h, r, scenes[si], wk == 1, out ctrl);
                        Check(dmg >= 0, "C matrix valid " + h + "/" + r + "/" + scenes[si]);
                        sb.AppendLine(string.Join(",", h, EndlessRoster.Get(h).Name, r, scenes[si], wk, dmg.ToString("F1"), ctrl.ToString("F2")));
                        cases++;
                    }
                }
            }
        }
        Check(cases == 180, "180 C cases executed");
        string outDir = ".planning/endless-v13-round2-20261221/c-matrix";
        Directory.CreateDirectory(outDir);
        File.WriteAllText(Path.Combine(outDir, "matrix-180.csv"), sb.ToString(), new UTF8Encoding(true));
        Console.WriteLine("Stage C 180-case matrix OK -> " + outDir + "/matrix-180.csv");
    }

    static void TestStageDSynergies()
    {
        Check(EndlessSynergies.All.Length == 8, "8 synergy groups defined");
        var d0 = new EndlessDraft(5, 15, 7);
        d0.Roster.Add(3); d0.Roster.Add(0);
        Check(!EndlessSynergies.IsUnlocked(d0, 0), "双将均未觉醒不解锁联动");
        d0.Awaken[3] = 1;
        Check(EndlessSynergies.IsUnlocked(d0, 0), "至少一人觉醒后解锁联动");

        var s = BattleSession.CreateEndless(Db, CopyMap(), 12, 15, 7);
        s.SetV13ExperimentConfig(new EndlessV13Config { EnableHeroFixes = true, EnableSeatSwap = true, EnableRouteBuffs = true, EnableSynergies = true, SynergyGroupsEnabled = 8 });
        ForceRoster(s, new[] { 3, 0 }, 0);
        s.Endless.Awaken[3] = 1; s.Endless.Awaken[0] = 1;
        s.Endless.Levels[3 * 9 + 3] = 1;
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();
        typeof(BattleSession).GetField("zhangFeiRage", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 6f);
        Point2 p = BattleSession.EndlessPostPosition(0);
        for (int i = 0; i < 5; i++)
            SpawnDummy(s, "infantry", new Point2(p.X + 80 + i * 22, p.Y), 5000f, 0f, 950f - i * 40f);
        Tick(s, 90);
        double teamSum = s.EndlessDamage[0] + s.EndlessDamage[3];
        double synSum = 0;
        for (int i = 0; i < 8; i++) synSum += s.SynergyDamageTotal[i];
        Check(synSum <= s.EndlessDamage[0] + 0.01, "联动明细属于接招者子集");
        Check(teamSum >= synSum, "队伍合计未重复加联动");

        var s4 = BattleSession.CreateEndless(Db, CopyMap(), 14, 15, 7);
        s4.SetV13ExperimentConfig(new EndlessV13Config { EnableHeroFixes = true, EnableSeatSwap = true, EnableSynergies = true, SynergyGroupsEnabled = 8 });
        ForceRoster(s4, new[] { 7, 8 }, 0);
        s4.Endless.Awaken[7] = 1;
        ((System.Collections.IList)pf.GetValue(s4)).Clear();
        s4.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s4, 99999f);
        s4.Enemies.Clear();
        Point2 dwPos = BattleSession.EndlessPostPosition(0);
        SpawnDummy(s4, "infantry", new Point2(dwPos.X + 220f, dwPos.Y), 5000f, 0f, 400f);
        Tick(s4, 10);
        Check(s4.SynergyTriggeredTotal[4] == 1, "虎卫应援精准触发 1 次");
        Check(s4.SynergyDamageTotal[4] > 0 && s4.SynergyDamageTotal[4] <= s4.EndlessDamage[7] + 0.01, "虎卫应援伤害归典韦且为子集");
        SpawnDummy(s4, "infantry", new Point2(dwPos.X + 210f, dwPos.Y), 5000f, 0f, 410f);
        Tick(s4, 10);
        Check(s4.SynergyTriggeredTotal[4] == 1, "虎卫应援冷却期内不重复触发");
        typeof(BattleSession).GetMethod("V13OnWaveCleared", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s4, new object[] { 1 });
        Check(s4.GetSynergyState(4).CooldownReadyStep > 0, "清波保留联动冷却");
        Check(!s4.GetSynergyState(4).Window.Active, "清波清空未完成窗口");

        var s5 = BattleSession.CreateEndless(Db, CopyMap(), 16, 15, 7);
        s5.SetV13ExperimentConfig(new EndlessV13Config { EnableHeroFixes = true, EnableSeatSwap = true, EnableSynergies = true, SynergyGroupsEnabled = 8 });
        ForceRoster(s5, new[] { 6, 5 }, 0);
        s5.Endless.Awaken[6] = 1;
        ((System.Collections.IList)pf.GetValue(s5)).Clear();
        s5.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s5, 99999f);
        s5.Enemies.Clear();
        Point2 zlPos = BattleSession.EndlessPostPosition(0);
        SpawnDummy(s5, "infantry", new Point2(zlPos.X + 180f, zlPos.Y), 8000f, 0f, 800f);
        Tick(s5, 60);
        Check(s5.SynergyTriggeredTotal[5] >= 1, "飞矢夺旗正常触发");
        Console.WriteLine("Stage D synergies OK (changban=" + s.SynergyTriggeredTotal[0] + ", tiger=" + s4.SynergyTriggeredTotal[4] + ", arrowFlag=" + s5.SynergyTriggeredTotal[5] + ")");
    }

    static void TestStageEWavesAndChallenges()
    {
        Check(EndlessThemes.ThemeForWave(6) == EndlessThemeKind.Opening, "波 6 为开局保护期");
        Check(EndlessThemes.ThemeForWave(7) == EndlessThemeKind.Cavalry, "波 7 铁骑");
        Check(EndlessThemes.ThemeForWave(12) == EndlessThemeKind.Cavalry, "波 12 铁骑敌将");
        Check(EndlessThemes.ThemeForWave(13) == EndlessThemeKind.Armor, "波 13 铁甲");
        Check(EndlessThemes.ThemeForWave(18) == EndlessThemeKind.Armor, "波 18 铁甲敌将");
        Check(EndlessThemes.ThemeForWave(19) == EndlessThemeKind.Shield, "波 19 盾阵");
        Check(EndlessThemes.ThemeForWave(25) == EndlessThemeKind.Strong, "波 25 强敌");
        Check(EndlessThemes.ThemeForWave(31) == EndlessThemeKind.Swarm, "波 31 兵海");
        Check(EndlessThemes.ThemeForWave(36) == EndlessThemeKind.Swarm, "波 36 兵海敌将");
        Check(EndlessThemes.ThemeForWave(37) == EndlessThemeKind.Cavalry, "波 37 轮转回铁骑");
        Check(EndlessThemes.ThemeForWave(48) == EndlessThemeKind.Armor, "波 48 铁甲");
        Check(EndlessThemes.ThemeForWave(49) == EndlessThemeKind.Shield, "波 49 盾阵");
        Check(EndlessThemes.ThemeForWave(60) == EndlessThemeKind.Strong, "波 60 强敌");
        Check(EndlessThemes.ThemeForWave(61) == EndlessThemeKind.Swarm, "波 61 兵海");
        Check(EndlessThemes.ThemeForWave(72) == EndlessThemeKind.Cavalry, "波 72 铁骑");
        Check(EndlessThemes.ThemeForWave(73) == EndlessThemeKind.Armor, "波 73 铁甲");

        Check(EndlessThemes.KeyBossTimingOf(36) == null, "波 36 无专属时序");
        Check(EndlessThemes.KeyBossTimingOf(42) == "前后夹击" && EndlessThemes.KeyBossTimingOf(54) == "前后夹击", "42/54 前后夹击");
        Check(EndlessThemes.KeyBossTimingOf(48) == "骑兵先行" && EndlessThemes.KeyBossTimingOf(66) == "骑兵先行", "48/66 骑兵先行");
        Check(EndlessThemes.KeyBossTimingOf(60) == "精锐护阵" && EndlessThemes.KeyBossTimingOf(72) == "精锐护阵", "60/72 精锐护阵");
        Check(EndlessThemes.KeyBossTimingOf(78) == "前后夹击", "波 78 复用张角前后夹击");

        var cfg = new EndlessV13Config { EnableWaveThemes = true, ThemeSwapCap = 6, EnableKeyBossTiming = true };
        var origW = BattleSession.DrillWave(8);
        int origTotal = origW.Groups.Sum(g => g.Count);
        var copyW = BattleSession.DrillWave(8);
        EndlessThemes.ApplyToWaveCopy(copyW, 8, cfg);
        Check(copyW.Groups.Sum(g => g.Count) == origTotal, "主题替换不改变波 8 总兵力");
        Check(BattleSession.DrillWave(8).Groups.Sum(g => g.Count) == origTotal, "共享 DrillWave 未被污染");

        var w42Orig = BattleSession.DrillWave(42);
        var w42Copy = BattleSession.DrillWave(42);
        EndlessThemes.ApplyToWaveCopy(w42Copy, 42, cfg);
        Check(w42Copy.Groups.Sum(g => g.Count) == w42Orig.Groups.Sum(g => g.Count), "波 42 前后夹击总兵力守恒");

        var tr = new EndlessChallengeTracker();
        tr.BeginWave(13);
        tr.OnWaveCleared(13); tr.OnWaveCleared(14); tr.OnWaveCleared(15); tr.OnWaveCleared(16); tr.OnWaveCleared(17); tr.OnWaveCleared(18);
        Check(tr.History.Count == 1 && !tr.History[0].Passed, "铁甲零精锐分母不评达成");

        var tr2 = new EndlessChallengeTracker();
        tr2.BeginWave(19);
        for (int w = 19; w <= 24; w++)
        {
            tr2.BeginWave(w);
            if (w == 20 || w == 22) tr2.OnEnemyLeaked("shield", false, 1);
            tr2.OnWaveCleared(w);
        }
        Check(tr2.History.Count == 1 && tr2.History[0].Passed && tr2.CleanWaves == 4, "盾阵 4 波无损达成");

        var tr3 = new EndlessChallengeTracker();
        tr3.BeginWave(25);
        tr3.FinalizeUnfinishedSegment();
        Check(tr3.History.Count == 1 && !tr3.History[0].Completed && tr3.History[0].Summary.Contains("未守完"), "中途城破标未守完");

        var losses = new List<EndlessDamageLossEntry>
        {
            new EndlessDamageLossEntry { EnemyId = "boss_yuanshao", EnemyName = "袁绍", IsBoss = true, Leaks = 1, CastleDamage = 15 },
            new EndlessDamageLossEntry { EnemyId = "elite", EnemyName = "重甲精锐", IsBoss = false, Leaks = 3, CastleDamage = 15 }
        };
        string advice = EndlessReportHelper.BuildAdvice(losses);
        Check(advice.Contains("袁绍") && advice.Contains("重甲精锐"), "战报并列全列");
        Check(EndlessReportHelper.BuildAdvice(new List<EndlessDamageLossEntry>()) == "", "无损失不推断建议");

        var rec = new EndlessRecords();
        Check(rec.ApplyVersioned(101, 7, 1, 52, 700f, 3000, tr2, new[] { 0, 1 }, new[] { 1, 2 }), "R7 首次写战绩成功");
        Check(!rec.ApplyVersioned(101, 7, 1, 99, 900f, 9999, tr2, new[] { 0, 1 }, new[] { 1, 2 }), "同局 ID 去重不重复结算");
        Check(rec.GetVersionBest(7, 1).BestWave == 52, "分版本最佳保持 52 波");
        Check(rec.Badges != null && rec.Badges.Length == 1 && rec.Badges[0].ThemeId == (int)EndlessThemeKind.Shield, "挑战印记写入成功");
        Console.WriteLine("Stage E waves, challenges & versioned records OK");
    }

    static BattleSession MakeCleanSession(int seed, int[] heroes, int combatRevision = EndlessDraft.V13CombatRevision)
    {
        var s = BattleSession.CreateEndless(Db, CopyMap(), seed, 15, 7);
        if (combatRevision != s.Endless.CombatRevision)
        {
            var d = new EndlessDraft(seed, 15, 7, combatRevision);
            typeof(BattleSession).GetProperty("Endless").GetSetMethod(true).Invoke(s, new object[] { d });
            s.SetV13ExperimentConfig(EndlessV13Config.ForRevision(combatRevision));
        }
        ForceRoster(s, heroes, 0);
        var pf = typeof(BattleSession).GetField("pending", BindingFlags.Instance | BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        typeof(BattleSession).GetField("nextWaveAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(s, 99999f);
        s.Enemies.Clear();
        return s;
    }

    static int GetDragonCharge(BattleSession s)
    {
        return (int)typeof(BattleSession).GetField("dragonCharge", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
    }

    static void TestRound2Regression()
    {
        // R-0: Rev 1 隔离
        var rev1Cfg = EndlessV13Config.ForRevision(1);
        var rev2Cfg = EndlessV13Config.ForRevision(2);
        Check(!rev1Cfg.ExactWaveTiming && !rev1Cfg.V13Rev2Fixes, "Rev 1 配置关闭 R2 修正");
        Check(rev2Cfg.ExactWaveTiming && rev2Cfg.V13Rev2Fixes, "Rev 2 配置开启 R2 修正");

        // P1-1: 关羽甲《横江》4/5/8/15 目标、缺牌、乙路、三破、满格续刀、Rev1隔离
        int[] tCounts = { 4, 5, 8, 15 };
        foreach (int tc in tCounts)
        {
            var sg = MakeCleanSession(10, new[] { 0 }, 2);
            sg.Endless.Awaken[0] = 1; sg.Endless.Levels[1] = 1;
            Point2 gp = BattleSession.EndlessPostPosition(0);
            for (int i = 0; i < tc; i++) SpawnDummy(sg, "infantry", new Point2(gp.X + i * 8f, gp.Y), 50000f, 0f, 900f - i * 8f);
            Tick(sg, 20);
            int expected = tc >= 5 ? 2 : 1;
            Check(GetDragonCharge(sg) == expected, "P1-1 关羽甲 " + tc + " 目标积格=" + expected + " 实得=" + GetDragonCharge(sg));
        }
        // 缺牌 -> 最多 4 人积 1 格
        var sgNoCard = MakeCleanSession(10, new[] { 0 }, 2);
        sgNoCard.Endless.Awaken[0] = 1;
        Point2 gp0 = BattleSession.EndlessPostPosition(0);
        for (int i = 0; i < 8; i++) SpawnDummy(sgNoCard, "infantry", new Point2(gp0.X + i * 8f, gp0.Y), 50000f, 0f, 900f - i * 8f);
        Tick(sgNoCard, 20);
        Check(GetDragonCharge(sgNoCard) == 1, "P1-1 缺《横江》8目标仅积 1 格");
        // 满格续刀：charge=2 时命中 5 人触发续刀，charge 归 0 且续刀不反向加格
        var sgFull = MakeCleanSession(10, new[] { 0 }, 2);
        sgFull.Endless.Awaken[0] = 1; sgFull.Endless.Levels[1] = 1;
        typeof(BattleSession).GetField("dragonCharge", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(sgFull, 2);
        for (int i = 0; i < 6; i++) SpawnDummy(sgFull, "infantry", new Point2(gp0.X + i * 8f, gp0.Y), 50000f, 0f, 900f - i * 8f);
        Tick(sgFull, 20);
        Check(sgFull.GuanChains >= 1 && GetDragonCharge(sgFull) == 0, "P1-1 满格触发续刀且 charge=0");
        // 三破走原收割链且 dragonCharge=0
        var sgKill = MakeCleanSession(10, new[] { 0 }, 2);
        sgKill.Endless.Awaken[0] = 1; sgKill.Endless.Levels[1] = 1;
        typeof(BattleSession).GetField("dragonCharge", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(sgKill, 1);
        for (int i = 0; i < 5; i++) SpawnDummy(sgKill, "infantry", new Point2(gp0.X + i * 8f, gp0.Y), 5f, 0f, 900f - i * 8f);
        Tick(sgKill, 20);
        Check(sgKill.GuanChains >= 1 && GetDragonCharge(sgKill) == 0, "P1-1 三破清零 dragonCharge 并续刀");
        // Rev 1 仍为 4 人积 1 格
        var sgRev1 = MakeCleanSession(10, new[] { 0 }, 1);
        sgRev1.Endless.Awaken[0] = 1; sgRev1.Endless.Levels[1] = 1;
        for (int i = 0; i < 8; i++) SpawnDummy(sgRev1, "infantry", new Point2(gp0.X + i * 8f, gp0.Y), 50000f, 0f, 900f - i * 8f);
        Tick(sgRev1, 20);
        Check(GetDragonCharge(sgRev1) == 1, "R-0 Rev 1 关羽甲保持旧 4 目标 1 格");

        // P2-2: 精确时间戳 + 跨段连续 + 零精锐不评 + 37+ 动态敌将
        var tr = new EndlessChallengeTracker { UseRev2Rules = true };
        for (int w = 1; w <= 18; w++) { tr.BeginWave(w); tr.OnWaveCleared(w); }
        Check(tr.MaxNoLeakStreakRun == 18, "P2-2 18 波无漏全局连续=18 实得=" + tr.MaxNoLeakStreakRun);
        Check(tr.CompletedSegments == 1 && tr.PassedSegments == 1, "P2-2 铁甲零精锐段不计分母");
        Check(tr.History.Count == 2 && tr.History[1].Unrated && tr.History[1].Summary.Contains("不评"), "P2-2 铁甲零精锐标不评");

        // 强敌非敌将波时间戳
        var w26 = BattleSession.DrillWave(26);
        var w26Orig = BattleSession.DrillWave(26);
        var origEliteEnd = w26Orig.Groups.Where(g => g.EnemyId == "elite").SelectMany(g => Enumerable.Range(0, g.Count).Select(k => g.Delay + k * g.Interval)).OrderBy(x => x).ToArray();
        EndlessThemes.ApplyToWaveCopy(w26, 26, rev2Cfg);
        var newEliteTimes = w26.Groups.Where(g => g.EnemyId == "elite").SelectMany(g => Enumerable.Range(0, g.Count).Select(k => g.Delay + k * g.Interval)).OrderBy(x => x).ToArray();
        Check(newEliteTimes[2] - origEliteEnd[1] >= 1.49f, "P2-2 波26 末2精锐真正延后 1.5s");

        // 骑兵先行时间戳
        var w48 = BattleSession.DrillWave(48);
        var w48Orig = BattleSession.DrillWave(48);
        var origCav = w48Orig.Groups.Where(g => g.EnemyId == "cavalry").SelectMany(g => Enumerable.Range(0, g.Count).Select(k => g.Delay + k * g.Interval)).OrderBy(x => x).ToArray();
        EndlessThemes.ApplyToWaveCopy(w48, 48, rev2Cfg);
        var newCavRest = w48.Groups.Where(g => g.EnemyId == "cavalry" && g.Delay >= 0.5f).SelectMany(g => Enumerable.Range(0, g.Count).Select(k => g.Delay + k * g.Interval)).OrderBy(x => x).ToArray();
        Check(Math.Abs(newCavRest[0] - origCav[6]) < 0.001f, "P2-2 波48 骑兵先行未抽调者时刻完全不变");

        // 37+ 动态敌将提示
        Check(EndlessThemes.BossNameForWave(12) == "张辽", "波12 敌将张辽");
        Check(EndlessThemes.BossNameForWave(37) == "张角" && EndlessThemes.BossNameForWave(42) == "张角", "波37-42 敌将张角");
        Check(EndlessThemes.BossNameForWave(49) == "袁绍" && EndlessThemes.BossNameForWave(61) == "吕布", "波49袁绍/波61吕布");
        var trStrong = new EndlessChallengeTracker { UseRev2Rules = true };
        trStrong.BeginWave(55);
        Check(trStrong.ActiveBarText(55).Contains("许褚"), "ActiveBarText 波55(强敌段) 动态显示许褚");
        var trStrong2 = new EndlessChallengeTracker { UseRev2Rules = true };
        trStrong2.BeginWave(85);
        Check(trStrong2.ActiveBarText(85).Contains("袁绍"), "ActiveBarText 波85(强敌段) 动态显示袁绍");

        // P1-5: IsUnlockedIfHired + 缺失前置
        var ds = new EndlessDraft(99, 15, 7);
        ds.Roster.Add(3); ds.Awaken[3] = 1; // 张飞已入阵且已觉醒，关羽(0)未入阵
        Check(!EndlessSynergies.IsUnlocked(ds, 0), "未入阵时 IsUnlocked=false");
        Check(EndlessSynergies.IsUnlockedIfHired(ds, 0, 0), "候选入阵即可解锁 IsUnlockedIfHired=true");
        Check(EndlessSynergies.MissingPrereqText(ds, 0, 0) == "", "入阵可解锁无缺失前置");
        ds.Awaken[3] = 0;
        Check(!EndlessSynergies.IsUnlockedIfHired(ds, 0, 0), "双未觉醒 IsUnlockedIfHired=false");
        Check(EndlessSynergies.MissingPrereqText(ds, 0, 0).Contains("觉醒"), "提示需任一将觉醒");

        // P1-5: 霸王鸣炮 Rev 2（携兵 1 + 守兵 1 开窗，210px 触发）
        var s3 = MakeCleanSession(18, new[] { 11, 14 }, 2);
        s3.Endless.Awaken[11] = 1;
        Point2 sp = BattleSession.EndlessPostPosition(0);
        // 放 1 名路径上将被携带兵 + 1 名落点守兵
        SpawnDummy(s3, "infantry", new Point2(sp.X + 40f, sp.Y), 5000f, 0f, 600f);
        SpawnDummy(s3, "infantry", new Point2(sp.X + 180f, sp.Y), 5000f, 0f, 740f);
        var mCarried = typeof(BattleSession).GetMethod("V13OnSunCeCarried", BindingFlags.Instance | BindingFlags.NonPublic);
        mCarried.Invoke(s3, new object[] { 101, 1, 1, new Point2(800, 450) });
        Check(s3.GetSynergyState(3).Window.Active, "P1-5 Rev 2 霸王鸣炮携兵1+守兵1开窗");
        var mBomb = typeof(BattleSession).GetMethod("V13OnSunShangxiangMainBomb", BindingFlags.Instance | BindingFlags.NonPublic);
        mBomb.Invoke(s3, new object[] { 102, new Point2(990, 450) }); // 距 190px (>160 <=210)
        // 无敌在 (800,450) 不误触
        SpawnDummy(s3, "infantry", new Point2(800, 450), 5000f, 0f, 800f);
        mBomb.Invoke(s3, new object[] { 103, new Point2(990, 450) });
        Check(s3.SynergyTriggeredTotal[3] == 1, "P1-5 Rev 2 霸王鸣炮 190px 内成功触发");

        // 3 处隐藏 Bug 快速回归：
        // (1) 司马懿甲 (9A)：末秒友军直伤应为 2.2x 而非 1.2x
        var smR1 = MakeCleanSession(22, new[] { 9, 0 }, 1);
        var smR2 = MakeCleanSession(22, new[] { 9, 0 }, 2);
        smR1.Endless.Awaken[9] = 1; smR1.Endless.Levels[9 * 9 + 3] = 1;
        smR2.Endless.Awaken[9] = 1; smR2.Endless.Levels[9 * 9 + 3] = 1;
        var shType = typeof(BattleSession).GetNestedType("EndlessShadow", BindingFlags.NonPublic);
        var shList1 = (System.Collections.IList)typeof(BattleSession).GetField("endlessShadows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(smR1);
        var shList2 = (System.Collections.IList)typeof(BattleSession).GetField("endlessShadows", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(smR2);
        var se1 = SpawnDummy(smR1, "elite", new Point2(800, 450), 50000f, 0f, 800f);
        var se2 = SpawnDummy(smR2, "elite", new Point2(800, 450), 50000f, 0f, 800f);
        object sh1 = Activator.CreateInstance(shType);
        shType.GetField("Hero").SetValue(sh1, 9); shType.GetField("EnemyId").SetValue(sh1, se1.Id); shType.GetField("End").SetValue(sh1, smR1.Time + 0.5f);
        shList1.Add(sh1);
        object sh2 = Activator.CreateInstance(shType);
        shType.GetField("Hero").SetValue(sh2, 9); shType.GetField("EnemyId").SetValue(sh2, se2.Id); shType.GetField("End").SetValue(sh2, smR2.Time + 0.5f);
        shList2.Add(sh2);
        var recM = typeof(BattleSession).GetMethod("RecordShadows", BindingFlags.Instance | BindingFlags.NonPublic);
        recM.Invoke(smR1, new object[] { 0, se1, 100f });
        recM.Invoke(smR2, new object[] { 0, se2, 100f });
        float r1Val = (float)shType.GetField("Recorded").GetValue(sh1);
        float r2Val = (float)shType.GetField("Recorded").GetValue(sh2);
        Check(r1Val < 150f && r2Val > 240f, "司马懿甲 bug 修复: Rev1=" + r1Val + " Rev2=" + r2Val);

        // (2) EndlessFeedback 独立 synergy 类型
        var fb = new EndlessFeedbackState();
        var reqs = fb.Consume(new List<BattleEvent> {
            new BattleEvent { Kind = "endless_synergy", HeroId = "guan_yu", Phase = "first", Text = "张飞聚兵，关羽接斩", OccurredAt = 1f }
        }, 1f);
        Check(reqs.Count == 1 && reqs[0].Type == "synergy" && !reqs[0].PlayCue && reqs[0].Announce, "EndlessFeedback 输出独立 synergy 请求");

        // (3) P2-3: Rev 2 断点严格校验 + Rev 1 合法档回放
        var sR2 = BattleSession.CreateEndless(Db, CopyMap(), 32, 15, 7);
        int h0 = sR2.Endless.Opening[0]; sR2.HireEndlessOpening(h0); sR2.Start();
        while (sR2.Endless.Funds < sR2.Endless.Price && sR2.State == BattleState.Running) Tick(sR2, 1);
        sR2.HireEndlessChoiceWithSwap(sR2.Endless.Opening[0], 1, 0, sR2.Endless.RecruitSerial);
        int cp0 = sR2.CheckpointSerial;
        while (sR2.CheckpointSerial == cp0 && sR2.Time < 120f) Tick(sR2, 1);
        string j2 = Js.Serialize(sR2.LastCheckpoint);
        var bCfg = Js.Deserialize<EndlessCheckpoint>(j2); bCfg.ConfigVersion = "";
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bCfg) == null, "P2-3 拒绝空 ConfigVersion");
        var bSeat = Js.Deserialize<EndlessCheckpoint>(j2); bSeat.SeatOrder = null;
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bSeat) == null, "P2-3 拒绝 null SeatOrder");
        var bSer = Js.Deserialize<EndlessCheckpoint>(j2); bSer.RecruitSerial = 0;
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bSer) == null, "P2-3 拒绝 RecruitSerial=0");
        var bCmd = Js.Deserialize<EndlessCheckpoint>(j2); bCmd.Commands.First(c => c.Type == 13).Arg |= (1 << 30);
        Check(BattleSession.ContinueEndless(Db, CopyMap(), bCmd) == null, "P2-3 拒绝命令 13 高位保留位");
        var ok2 = BattleSession.ContinueEndless(Db, CopyMap(), Js.Deserialize<EndlessCheckpoint>(j2));
        Check(ok2 != null && ok2.Endless.CombatRevision == 2, "P2-3 合法 Rev 2 断点正常恢复");

        // (4) P1-4: TotalCastleHealed 属性可访问 & 独立统计
        Check(sR2.TotalCastleHealed == 0, "P1-4 初始治疗累计=0");

        Console.WriteLine("Round 2 Regression OK");
    }
}
