using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessTests
{
    private static int passed;
    private static void Check(bool ok, string label)
    {
        if (!ok) { Console.WriteLine("FAIL " + label); throw new Exception(label); }
        passed++;
    }
    private static bool SameState(EndlessDraft a, EndlessDraftState s)
    {
        return a.Funds == s.Funds && a.Pending == s.Pending && a.OfferSerial == s.OfferSerial && a.RulesVersion == s.RulesVersion &&
            a.RecruitRng.State == s.RecruitState && a.CardRng.State == s.CardState &&
            a.Levels.SequenceEqual(s.Levels) && a.Offers.SequenceEqual(s.Offers) && a.Guests.SequenceEqual(s.Guests) && a.Roster.SequenceEqual(s.Roster);
    }
    private static EndlessDraft FindOpening(int hero, int pool, int maxSeed = 600)
    {
        for (int seed = 0; seed < maxSeed; seed++)
        {
            var d = new EndlessDraft(seed, pool, 2);
            if (d.Opening.Contains(hero)) return d;
        }
        throw new Exception("未找到含目标武将的开局 seed=" + hero);
    }
    private static void DraftChecks()
    {
        Check(EndlessRoster.Heroes.Length == 15, "十五将");
        var ids = new HashSet<string>(); var cards = new HashSet<string>();
        for (int h = 0; h < 15; h++)
        {
            Check(EndlessRoster.Get(h).Cards.Length == 9 && EndlessRoster.Get(h).Details.Length == 9, "每将九牌");
            Check(EndlessRoster.Get(h).Ultimates.Length == 2 && EndlessRoster.Get(h).Legends.Length == 2, "每将双觉醒");
            ids.Add(EndlessRoster.Get(h).Id);
            for (int k = 0; k < 9; k++) cards.Add(EndlessRoster.Get(h).Cards[k]);
        }
        Check(ids.Count == 15 && cards.Count == 135, "135种专属牌唯一");
        var aws = new HashSet<string>();
        for (int h = 0; h < 15; h++) { aws.Add(EndlessRoster.Get(h).Ultimates[0]); aws.Add(EndlessRoster.Get(h).Ultimates[1]); }
        Check(aws.Count == 30, "30种觉醒唯一");
        foreach (int pool in new[] { 3, 7, 11, 15 })
        {
            for (int seed = 0; seed < 24; seed++)
            {
                var d = new EndlessDraft(seed, pool, 2);
                Check(d.Opening.Count == 3 && d.Opening.Distinct().Count() == 3, "开局三选一");
                Check(d.Guests.Count == pool - 3 && !d.Guests.Intersect(d.Opening).Any(), "未选两人回增援池");
                var snap = d.Capture();
                int outsider = 0; while (d.Opening.Contains(outsider)) outsider++; Check(!d.HireOpening(outsider) && SameState(d, snap), "非法主将不改状态");
                int lead = d.Opening[0];
                Check(d.HireOpening(lead) && d.Funds == 100 && d.Roster[0] == lead, "主将扣100");
                Check(d.Guests.Count == pool - 1 && !d.Guests.Contains(lead), "已选主将不在增援池");
                Check(d.Offers.Count == 3 && d.Offers.Distinct().Count() == 3, "首抽三张不同");
                Check(d.Offers.All(x => d.Roster.Contains(x / 9)), "首抽归属主将");
                Check(d.Offers.Any(x => EndlessRoster.IsAction(x % 9)) && d.Offers.All(x => d.IsLegal(x)), "首抽保底动作牌");
                Check(d.Price == 100, "第二席100");
                snap = d.Capture();
                Check(!d.Buy(-1) && !d.Buy(99999) && SameState(d, snap), "非法牌不改状态");
                d.Earn(3000);
                int expectSeats = Math.Min(pool, 5);
                for (int seat = 2; seat <= expectSeats; seat++)
                {
                    int beforePrice = EndlessRoster.SeatCosts[seat - 1];
                    Check(d.Price == beforePrice, "第" + seat + "席价格" + beforePrice);
                    var priorGuests = new List<int>(d.Guests);
                    int hired = d.HireNext();
                    Check(hired >= 0 && d.Roster.Count == seat && d.Roster[seat - 1] == hired, "第" + seat + "席招募");
                    Check(d.Guests.Count == priorGuests.Count - 1 && !d.Guests.Contains(hired), "增援等概率无放回");
                }
                if (expectSeats == 5)
                {
                    Check(d.Price == -1, "满编不再收费");
                    snap = d.Capture();
                    Check(d.HireNext() == -1 && SameState(d, snap), "第六席拒绝");
                    Check(d.Guests.Count == pool - 5, "满编余下未上阵者");
                }
                else
                {
                    snap = d.Capture();
                    Check(d.HireNext() == -1 && SameState(d, snap), "池空拒绝");
                }
                // 同一名单顺序不影响已购牌归属
                var orderA = new List<int>(d.Roster);
                Check(d.CardLevel(lead, 0) == 0 && d.Roster.Count == expectSeats, "席位与牌归属分离");
                var offersBefore = new List<int>(d.Offers); var guestsBefore = new List<int>(d.Guests); var rngBefore = d.RecruitRng.State;
                int fundsBefore = d.Funds;
                if (d.CanRefresh)
                {
                    Check(d.Refresh() && d.Funds == fundsBefore - 20, "重抽扣20");
                    Check(d.Guests.SequenceEqual(guestsBefore) && d.RecruitRng.State == rngBefore, "重抽不动增援");
                    Check(d.Offers.Count == 3 && d.Offers.Distinct().Count() == 3 && d.Offers.Exists(x => !offersBefore.Contains(x)), "重抽替换至少一张");
                }
                // 关闭再打开不换牌：恢复快照候选一致
                var restored = EndlessDraft.Restore(d.Capture());
                Check(restored != null && restored.Offers.SequenceEqual(d.Offers) && restored.Funds == d.Funds && restored.Roster.SequenceEqual(d.Roster), "恢复不换牌");
            }
        }
        // 无军功时拒绝购牌与重抽，不推进随机状态
        {
            var z = new EndlessDraft(11, 15, 2); z.HireOpening(z.Opening[0]);
            Check(z.Buy(z.Offers[0]) && z.Funds == 0, "花光开局军功");
            var zs = z.Capture();
            Check(!z.Buy(z.Offers[0]) && !z.Refresh() && SameState(z, zs), "无军功拒绝交易且状态不变");
        }
        // 首抽重抽保底动作牌
        for (int seed = 0; seed < 40; seed++)
        {
            var d = new EndlessDraft(seed, 15, 2); d.HireOpening(d.Opening[0]);
            if (!d.CanRefresh) continue;
            Check(d.Refresh() && d.Offers.Any(x => EndlessRoster.IsAction(x % 9)), "首次重抽保留动作牌");
        }
        // 同一候选连续点击只成交一次
        {
            var d = new EndlessDraft(5, 15, 2); d.HireOpening(d.Opening[0]); d.Earn(200);
            int id = d.Offers[0]; Check(d.Buy(id), "正常购牌");
            var snap = d.Capture(); Check(!d.Buy(id) && SameState(d, snap), "重复点击拒绝");
        }
        // 前置与觉醒补足：独立期望表，不能用“已有前置定义”自证。
        int[][] prereqCases = {
            new[]{1,6,5,-1,2,1}, new[]{1,7,5,-1,2,1}, new[]{1,8,3,-1,1,2},
            new[]{3,4,3,-1,1,2}, new[]{5,8,6,7,2,1}, new[]{7,8,7,-1,2,1},
            new[]{8,5,4,-1,1,2}, new[]{9,8,6,-1,2,1}, new[]{12,7,6,-1,2,1},
            new[]{13,8,7,-1,2,1}, new[]{14,7,6,-1,2,1}
        };
        foreach (int[] c in prereqCases)
        {
            int h = c[0], k = c[1], need = c[2], alt = c[3], right = c[4], wrong = c[5];
            var d = FindOpening(h, 15); d.HireOpening(h);
            int id = h * 9 + k;
            Check(EndlessRoster.Prerequisite(h, k) == need, "前置定义 " + h + ":" + k);
            d.Levels[h * 9 + need] = 0; d.Awaken[h] = 0;
            Check(!EndlessRoster.MeetsPrerequisite(d, h, k) && !d.IsLegal(id), "缺前置拒绝 " + h + ":" + k);
            d.Levels[h * 9 + need] = 1;
            Check(EndlessRoster.MeetsPrerequisite(d, h, k) && d.IsLegal(id), "前置牌放行 " + h + ":" + k);
            d.Levels[h * 9 + need] = 0;
            if (alt >= 0)
            {
                d.Levels[h * 9 + alt] = 1;
                Check(EndlessRoster.MeetsPrerequisite(d, h, k) && d.IsLegal(id), "替代牌放行 " + h + ":" + k);
                d.Levels[h * 9 + alt] = 0;
            }
            d.Awaken[h] = right;
            Check(EndlessRoster.MeetsPrerequisite(d, h, k) && d.IsLegal(id), "正确觉醒补足 " + h + ":" + k);
            d.Awaken[h] = wrong;
            Check(!EndlessRoster.MeetsPrerequisite(d, h, k) && !d.IsLegal(id), "错误觉醒拒绝 " + h + ":" + k);
        }
        // 首抽动作白名单：每将至少两项无前置且能直接产生动作变化的新招。
        for (int h = 0; h < 15; h++)
        {
            int count = 0;
            for (int k = 3; k < 9; k++)
            {
                if (!EndlessRoster.IsActionWhitelist(h, k)) continue;
                count++;
                Check(EndlessRoster.Prerequisite(h, k) < 0, "首抽白名单无前置 " + h + ":" + k);
            }
            Check(count >= 2, "每将至少两项首抽动作牌 " + h);
        }
        // 前置由觉醒补齐与动作真正重叠必须分开：依赖牌不误标，重复动作要标追加收益。
        int[][] prereqOnly = { new[]{1,8,1}, new[]{3,4,1}, new[]{7,8,2}, new[]{8,5,1}, new[]{9,8,2}, new[]{12,7,2} };
        foreach (int[] c in prereqOnly)
        {
            var d = FindOpening(c[0], 15); d.HireOpening(c[0]); d.Awaken[c[0]] = c[2];
            Check(EndlessRoster.MeetsPrerequisite(d, c[0], c[1]), "觉醒补齐前置 " + c[0] + ":" + c[1]);
            Check(!EndlessRoster.OverlapWithAwaken(d, c[0], c[1]), "依赖牌不误标重叠 " + c[0] + ":" + c[1]);
            Check(EndlessRoster.CardDetail(d, c[0] * 9 + c[1]) == EndlessRoster.Get(c[0]).Details[c[1]], "依赖牌牌面不加追加收益 " + c[0] + ":" + c[1]);
        }
        int[][] overlaps = { new[]{0,4,1}, new[]{1,3,1}, new[]{3,6,1}, new[]{5,3,1}, new[]{6,8,2}, new[]{7,5,1}, new[]{10,6,2}, new[]{13,6,2}, new[]{14,7,2} };
        foreach (int[] c in overlaps)
        {
            var d = FindOpening(c[0], 15); d.HireOpening(c[0]); d.Awaken[c[0]] = c[2];
            Check(EndlessRoster.OverlapWithAwaken(d, c[0], c[1]), "真实重叠标记 " + c[0] + ":" + c[1]);
            Check(EndlessRoster.CardDetail(d, c[0] * 9 + c[1]).Length > EndlessRoster.Get(c[0]).Details[c[1]].Length, "重叠牌面写追加收益 " + c[0] + ":" + c[1]);
        }
        // 每将可达全部九牌十五阶与一种觉醒，觉醒互斥且只触发一次。
        for (int h = 0; h < 15; h++)
        {
            var d = FindOpening(h, 15); Check(d.HireOpening(h), "可达招募");
            d.Earn(100000);
            int guard = 0, awakenCount = 0;
            while (guard++ < 4000)
            {
                if (d.Pending >= 0)
                {
                    Check(!d.ChooseAwaken(0) && !d.ChooseAwaken(3), "非法觉醒选择拒绝");
                    var snap = d.Capture();
                    Check(!d.Buy(d.Offers.Count > 0 ? d.Offers[0] : 0) && SameState(d, snap), "待觉醒拒绝购牌");
                    Check(d.ChooseAwaken(h % 2 + 1), "觉醒选择");
                    awakenCount++;
                }
                if (d.Awaken[h] > 0 && d.HeroTotal(h) == 15) break;
                int pick = -1;
                foreach (int id in d.Offers) if (d.IsLegal(id)) { pick = id; break; }
                if (pick < 0) break;
                Check(d.Buy(pick), "购牌 " + h);
            }
            Check(awakenCount == 1 && d.Awaken[h] > 0, "觉醒只触发一次 " + h);
            Check(d.HeroTotal(h) == 15, "满十五阶 " + h + " got=" + d.HeroTotal(h));
            for (int k = 0; k < 9; k++) Check(d.Levels[h * 9 + k] == (k < 3 ? 3 : 1), "牌阶上限 " + h + ":" + k);
            Check(!d.CanRefresh || d.Candidates().Count > 3, "满阶后无多余候选可重抽或仍合法");
        }
        Console.WriteLine("draft checks passed=" + passed);
    }

    private static void DraftRepairChecks()
    {
        // 旧版回放保留固定顺序：三人中选第二人，第二席仍是原第一人。
        for (int seed = 0; seed < 8; seed++)
        {
            var legacy = new EndlessDraft(seed, 15, 1);
            int[] opening = legacy.Opening.ToArray();
            Check(legacy.HireOpening(opening[1]), "旧规则选第二人");
            Check(legacy.HireNext() == opening[0], "旧规则固定增援顺序 seed=" + seed);
        }
        // 新规则从当前未上阵者均匀抽取；固定展示与主将后，其余十四人都可到达。
        var reached = new HashSet<int>();
        var nextSet = new HashSet<int>();
        for (int seed = 0; seed < 2000; seed++)
        {
            var d = new EndlessDraft(seed, 15, 2);
            d.Opening.Clear(); d.Opening.Add(0); d.Opening.Add(1); d.Opening.Add(2);
            Check(d.HireOpening(1), "固定展示选人");
            var identity = new EndlessDraft(seed, 15, 2);
            identity.Opening.Clear(); identity.Opening.Add(0); identity.Opening.Add(1); identity.Opening.Add(2);
            identity.HireOpening(1);
            int h = d.HireNext();
            Check(h >= 0 && h != 1, "新规则增援合法");
            reached.Add(h); nextSet.Add(h);
            Check(identity.HireNext() == h, "同种子同展示增援一致");
        }
        Check(nextSet.Count > 1, "新规则不再固定取原首名");
        Check(reached.Count == 14, "固定展示后十四人皆可到达 got=" + reached.Count);
        // 失败或重抽不推进增援随机序列；连续十次重抽不改援将。
        {
            var d = FindOpening(0, 15); Check(d.HireOpening(0), "首购保护开局");
            d.Earn(2000);
            Check(d.HireNext() >= 0, "先增援第二席");
            var guests = new List<int>(d.Guests); uint recruit = d.RecruitRng.State;
            for (int i = 0; i < 10; i++) Check(d.Refresh(), "连续重抽 " + i);
            Check(d.Guests.SequenceEqual(guests) && d.RecruitRng.State == recruit, "十次重抽不动援将");
            // 第二席已入阵且尚无付费强化，重抽仍应保留白名单动作牌。
            Check(d.Offers.Any(x => EndlessRoster.IsActionWhitelist(x / 9, x % 9)), "增援后首购仍保底动作牌");
        }
        {
            var d = new EndlessDraft(11, 15, 2); Check(d.HireOpening(d.Opening[0]), "增援余额夹具");
            Check(d.Buy(d.Offers[0]), "花光增援军功");
            var snap = d.Capture();
            Check(d.HireNext() == -1 && SameState(d, snap), "余额不足拒绝增援且状态不变");
        }
        // 首抽后待觉醒、满级和余额不足均不改钱或随机状态。
        {
            var d = FindOpening(0, 15); Check(d.HireOpening(0), "待觉醒夹具");
            d.Earn(10000);
            int guard = 0;
            while (d.Pending < 0 && guard++ < 500)
            {
                int pick = -1;
                foreach (int id in d.Offers) if (d.IsLegal(id)) { pick = id; break; }
                if (pick < 0) { Check(d.Refresh(), "六阶前补牌"); continue; }
                Check(d.Buy(pick), "真实交易链购至六阶");
            }
            Check(d.Pending >= 0, "真实交易链到达六阶");
            var snap = d.Capture();
            Check(!d.Buy(d.Offers[0]) && !d.Refresh() && SameState(d, snap), "待觉醒拒绝交易且状态不变");
            Check(d.ChooseAwaken(1), "选择觉醒");
        }
        // 同一三级牌按钮在下一轮仍出现时，旧候选轮次点击必须拒绝。
        {
            var d = new EndlessDraft(5, 15, 2); Check(d.HireOpening(d.Opening[0]), "旧点击夹具");
            d.Earn(1000);
            int id = d.Offers[0], revision = d.OfferSerial;
            Check(d.Buy(id, revision), "按轮次成交");
            if (!d.Offers.Contains(id)) d.Offers.Add(id);
            int before = d.Funds;
            Check(!d.Buy(id, revision) && d.Funds == before, "下一轮同卡拒绝旧按钮");
        }
        Console.WriteLine("draft repair checks passed=" + passed);
    }

    private static int OpeningSeed(int hero,int pool=15)
    {
        for(int seed=0;seed<600;seed++){var d=new EndlessDraft(seed, pool, 2);if(d.Opening.Contains(hero))return seed;}
        throw new Exception("无开局种子 "+hero);
    }
    private static readonly string[] PrimaryKinds={"endless_cut","endless_pierce","endless_fire","endless_roar","endless_charge","endless_arrow","endless_fan","endless_spin","endless_counter","endless_shadow","endless_frost","endless_rush","endless_seed","endless_leap","endless_bomb"};
    private static void RunSolo(JavaScriptSerializer js,GameDatabase db,string template,int hero,int awaken,float seconds,out double[] damage,out string kinds)
    {
        int seed=OpeningSeed(hero);
        var s=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),seed,15, 4);
        Check(s.HireEndlessOpening(hero),"单将招募");
        var d=s.Endless;
        // 基础、甲、乙必须用同一名册和同一六阶配牌，未觉醒对照只差觉醒本身。
        d.Levels[hero*9]=3;d.Levels[hero*9+1]=3;if(awaken>0)d.Awaken[hero]=awaken;
        Check(s.RestoreEndlessDraft(d),"单将六阶配置恢复");
        s.Start();
        var seen=new HashSet<string>();
        int steps=(int)(seconds*10);
        for(int i=0;i<steps && s.State==BattleState.Running;i++)
        {
            s.Tick(.1f);
            foreach(var e in s.DrainEvents())seen.Add(e.Kind);
            if(s.EndlessDamage[hero]>1e12)throw new Exception("伤害溢出");
        }
        damage=(double[])s.EndlessDamage.Clone();
        kinds=string.Join(",",seen.ToArray());
        Check(s.EndlessCasts[hero]>0,"招式出手 "+hero);
        Check(s.EndlessDamage[hero]>0,"造成伤害 "+hero);
        string expected=PrimaryKinds[hero]; if(hero==0 && awaken==1) expected="endless_dragon"; if(hero==5 && awaken>0) expected="endless_volley";
        Check(seen.Contains(expected),"基础招式事件 "+EndlessRoster.Get(hero).Name+" -> "+expected+" 实际 "+kinds);
        Check(s.EndlessKills.Sum()==s.DefeatedCount,"击破归属守恒 "+hero+" kills="+s.EndlessKills.Sum()+" defeated="+s.DefeatedCount);
        Check(s.DefeatedCount>0,"击破数 "+EndlessRoster.Get(hero).Name+" "+s.DefeatedCount);
    }
    private static void BattleChecks(JavaScriptSerializer js,GameDatabase db,string template)
    {
        double[][] baseDmg=new double[15][];
        for(int h=0;h<15;h++)
        {
            double[] d0,d1,d2;string k0,k1,k2;
            RunSolo(js,db,template,h,0,40f,out d0,out k0);
            RunSolo(js,db,template,h,1,40f,out d1,out k1);
            RunSolo(js,db,template,h,2,40f,out d2,out k2);
            baseDmg[h]=d0;
            Console.WriteLine("solo {0,-15} base={1,10:F0} aw1={2,10:F0} aw2={3,10:F0}  kinds: {4}",
                EndlessRoster.Get(h).Name,d0[h],d1[h],d2[h],k0);
            // 总伤只作冒烟；觉醒是否生效由各将固定敌群用例按独有事件与实扣验收，不能拿总伤差冒充机制成立。
            Check(d1[h]>0 && d2[h]>0 && k1.Length>0 && k2.Length>0,"觉醒局可运行 "+h);
            if(h==11) Check(k2.Contains("endless_overlord_thrust") && k2.Contains("endless_overlord_land") &&
                !k1.Contains("endless_overlord_thrust"),"江东小霸王须有三刺与重落");
        }
        // 五人混编：五名真实武将同局，各自出手、伤害与席位独立。
        {
            int seed=OpeningSeed(0);
            var s=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),seed,15, 4);
            var d=s.Endless;
            Check(s.HireEndlessOpening(0),"混编主将");
            d.Earn(2000);
            Check(s.HireEndlessNext(),"混编第二");
            Check(s.HireEndlessNext(),"混编第三");
            Check(s.HireEndlessNext(),"混编第四");
            Check(s.HireEndlessNext(),"混编第五");
            Check(s.Heroes.Count==5 && d.Roster.Count==5,"五人同场");
            Check(s.HireEndlessNext()==false,"第六人拒绝");
            for(int i=0;i<5;i++){s.Endless.Levels[d.Roster[i]*9]=2;d.Awaken[d.Roster[i]]=1;d.Levels[d.Roster[i]*9+1]=2;}
            s.RestoreEndlessDraft(d);s.Start();
            for(int i=0;i<900;i++){s.Tick(.1f);s.DrainEvents();if(s.State!=BattleState.Running)break;}
            int active=0;
            for(int i=0;i<d.Roster.Count;i++){int h=d.Roster[i];if(s.EndlessCasts[h]>0 && s.EndlessDamage[h]>0)active++;}
            Check(active==5,"五将均出手造成伤害");
            Check(s.EndlessKills.Sum()==s.DefeatedCount,"混编击破守恒");
            Console.WriteLine("mixed roster=[{0}] casts=[{1}] damage=[{2}] kills={3} wave={4}",
                string.Join(",",d.Roster.Select(x=>EndlessRoster.Get(x).Name).ToArray()),string.Join(",",s.EndlessCasts.Take(15)),string.Join(",",s.EndlessDamage.Select(x=>((long)x).ToString()).ToArray()),s.DefeatedCount,s.CurrentWave);
        }
        Console.WriteLine("battle checks passed="+passed);
    }


    private static string RunCard(JavaScriptSerializer js,GameDatabase db,string template,int hero,int[] levels,int awaken,float seconds,int partner,out double dmg,out int casts)
    {
        var s=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),OpeningSeed(hero),15, 4);
        s.Endless.Roster.Clear();
        if(partner>=0 && partner!=hero)s.Endless.Roster.Add(partner);
        s.Endless.Roster.Add(hero);
        for(int k=0;k<9;k++)s.Endless.Levels[hero*9+k]=levels[k];
        s.Endless.Awaken[hero]=awaken;
        Check(s.RestoreEndlessDraft(s.Endless),"牌效恢复");
        s.Start();
        var seen=new Dictionary<string,double[]>();
        int steps=(int)(seconds*10);
        for(int i=0;i<steps && s.State==BattleState.Running;i++)
        {
            s.Tick(.1f);
            foreach(var e in s.DrainEvents())
            {
                double[] v;if(!seen.TryGetValue(e.Kind,out v)){v=new double[3];seen[e.Kind]=v;}
                v[0]++;v[1]+=e.OccurredAt;v[2]+=e.Amount;
            }
        }
        dmg=0;for(int i=0;i<15;i++)dmg+=s.EndlessDamage[i];
        casts=s.EndlessCasts[hero];
        var keys=new List<string>(seen.Keys);keys.Sort();
        var parts=new List<string>();foreach(var k in keys)parts.Add(k+":"+seen[k][0]+":"+seen[k][1].ToString("F2")+":"+seen[k][2].ToString("F2"));
        return string.Join("|",parts.ToArray());
    }
    private static void CardDiffChecks(JavaScriptSerializer js,GameDatabase db,string template)
    {
        int fails=0,total=0;
        for(int h=0;h<15;h++)
        {
            for(int k=0;k<9;k++)
            {
                int need=EndlessRoster.Prerequisite(h,k);
                int[] b=new int[9];
                if(need>=0)b[need]=1;
                int[] t=(int[])b.Clone();
                t[k]=k<3?3:1;
                int partner=(h==9 && (k==3||k==4||k==7))?0:-1;
                double bd,td;int bc,tc;
                string be=RunCard(js,db,template,h,b,0,45f,partner,out bd,out bc);
                string te=RunCard(js,db,template,h,t,0,45f,partner,out td,out tc);
                total++;
                bool diff=Math.Abs(bd-td)>0.01||bc!=tc||be!=te;
                if(!diff){fails++;Console.WriteLine("CARD NO DIFF "+EndlessRoster.Get(h).Name+" "+k+" "+EndlessRoster.Get(h).Cards[k]+" dmg="+bd);}
            }
        }
        Console.WriteLine("card diff checked="+total+" fails="+fails);
        if(fails>0)throw new Exception("牌效无差异 "+fails);
    }

    private static bool RunStrategy(JavaScriptSerializer js,GameDatabase db,string template,int seed,bool mainFirst,float limit,bool verbose)
    {
        var s=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),seed,15, 4);
        var d=s.Endless;
        Check(s.HireEndlessOpening(s.Endless.Opening[0]),"长局开局");
        s.Start();
        float nextSnap=180f;int firstFull=-1,firstAwake=-1,firstFullAwaken=-1;double lastDmg=0;
        int steps=(int)(limit*10);
        for(int i=0;i<steps && s.State==BattleState.Running;i++)
        {
            if(d.Pending>=0){Check(d.ChooseAwaken(1),"长局觉醒");}
            int seat=d.Roster.Count;
            bool mainGrowing=mainFirst && d.Awaken[d.Roster[0]]==0;
            bool wantHire=!mainGrowing;
            if(wantHire && seat<5 && d.Funds>=d.Price && d.Guests.Count>0)
            {
                s.HireEndlessNext();
                seat=d.Roster.Count;mainGrowing=mainFirst && d.Awaken[d.Roster[0]]==0;wantHire=!mainGrowing;
            }
            bool savingForHire=wantHire && seat<5;
            if(d.Pending<0 && d.Funds>=100 && d.Offers.Count>0 && (!savingForHire || d.Funds>=d.Price+100))
            {
                int pick=-1,best=int.MaxValue;
                foreach(int id in d.Offers)
                {
                    if(!d.IsLegal(id))continue;
                    if(mainGrowing && id/9!=d.Roster[0])continue;
                    int cost=EndlessRoster.CardCost;
                    if(cost<=d.Funds && cost<best){best=cost;pick=id;}
                }
                if(pick>=0){d.Buy(pick);if(d.Pending>=0){Check(d.ChooseAwaken(1),"长局觉醒");}}
                else if(mainGrowing && d.CanRefresh && d.Funds>=120){Check(d.Refresh(),"长局重抽");}
            }
            if(d.Roster.Count==5 && firstFull<0)firstFull=(int)s.Time;
            for(int h=0;h<15;h++)if(d.Roster.Contains(h) && d.Awaken[h]>0 && firstAwake<0)firstAwake=(int)s.Time;
            if(firstFull>=0 && firstAwake>=0 && d.Roster.TrueForAll(h=>d.HeroTotal(h)>=15 && d.Awaken[h]>0) && firstFullAwaken<0)firstFullAwaken=(int)s.Time;
            s.Tick(.1f);
            foreach(var ev in s.DrainEvents()){if(ev.Kind=="leak" && verbose && s.Time<nextSnap+1)Console.WriteLine("  leak wave="+s.CurrentWave+" at "+s.Time.ToString("F1"));}
            if(verbose && s.Time>=nextSnap)
            {
                Console.WriteLine("  t={0,5:F0} wave={1,3} castle={2,2} funds={3,5} full={4} levels=[{5}] aw=[{6}] kills={7} leaks={8} dmg+={9:F0}",
                    s.Time,s.CurrentWave,s.CastleHealth,d.Funds,firstFull,string.Join(",",d.Roster.ConvertAll(h=>d.HeroTotal(h).ToString()).ToArray()),
                    string.Join("",d.Roster.ConvertAll(h=>d.Awaken[h].ToString()).ToArray()),s.DefeatedCount,s.LeakedCount,s.EndlessDamage.Sum()-lastDmg);
                lastDmg=s.EndlessDamage.Sum();nextSnap+=180f;
            }
        }
        Console.WriteLine("long seed={0} strategy={1} end={2} time={3:F0} wave={4} castle={5} kills={6} leaks={7} funds={8} full={9} firstAwake={10} allMax={11} roster=[{12}]",
            seed,mainFirst?"main":"rush",s.State,s.Time,s.CurrentWave,s.CastleHealth,s.DefeatedCount,s.LeakedCount,d.Funds,firstFull,firstAwake,firstFullAwaken,string.Join(",",d.Roster.ConvertAll(h=>EndlessRoster.Get(h).Name).ToArray()));
        return s.State==BattleState.Defeat;
    }
    private static void LongChecks(JavaScriptSerializer js,GameDatabase db,string template,int seeds,float limit)
    {
        for(int seed=0;seed<seeds;seed++)
        {
            RunStrategy(js,db,template,seed,false,limit,false);
            RunStrategy(js,db,template,seed,true,limit,false);
        }
    }

    private static void NextCheckpoint(BattleSession session, int prior)
    {
        for(int i=0;i<18000 && session.CheckpointSerial<=prior && session.State==BattleState.Running;i++)
        { session.Tick(1f/30); session.DrainEvents(); }
        Check(session.State==BattleState.Running && session.CheckpointSerial>prior,"安全清波断点可达");
    }

    private static void GuoJiaBreakChecks(JavaScriptSerializer js,GameDatabase db,string template)
    {
        // 给寒风留下足够血量存活至碎冰，以免普通小兵首击即死而误判无觉醒效果。
        var tough=js.Deserialize<GameDatabase>(js.Serialize(db));
        foreach(var foe in tough.Enemies) foe.MaxHealth*=12;
        foreach(bool manual in new[]{false,true})
        {
            var s=BattleSession.CreateEndless(tough,js.Deserialize<LevelDefinition>(template),OpeningSeed(10),15, 4);
            Check(s.HireEndlessOpening(10),"郭嘉夹具招募");
            s.Endless.Awaken[10]=2;s.Endless.Levels[10*9+6]=1;
            Check(s.RestoreEndlessDraft(s.Endless),"郭嘉裂玉和觉醒夹具");
            s.Start();
            for(int i=0;i<600 && s.Enemies.Count<4;i++){s.Tick(1f/30);s.DrainEvents();}
            Check(s.Enemies.Count>=4,"碎玉惊雷群体夹具");
            var method=typeof(BattleSession).GetMethod("AddFrost",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var near=s.Enemies.Take(4).ToArray();
            foreach(var enemy in near)
            {
                method.Invoke(s,new object[]{enemy,true,false});
                method.Invoke(s,new object[]{enemy,true,false});
            }
            if(manual)
            {
                var focus=near[0].Position;
                focus.Y=Math.Max(118,Math.Min(900,focus.Y));
                Check(s.SetEndlessFocus(focus,0),"选郭嘉按住霜区");
                s.ClearEndlessFocus(true);
                s.ClearEndlessFocus(true);
            }
            var events=new List<BattleEvent>();
            for(int i=0;i<70;i++){s.Tick(1f/30);events.AddRange(s.DrainEvents());}
            Check(events.Any(x=>x.Kind=="endless_shatter_ring"),"碎玉惊雷出现独立逐圈事件 "+manual);
            Check(events.Any(x=>x.Kind=="endless_thunder"),"累计裂纹出现独立冰锥落点 "+manual);
            Check(events.Count(x=>x.Kind=="endless_thunder")<=3,"落冰锥三次上限 "+manual);
        }
        Console.WriteLine("RC1 Guo Jia: natural/manual shatter, rings and capped icicles");
    }

    private static RouteDefinition TestRoute()
    {
        return new RouteDefinition { Id = "endless_test_route", Points = new List<Point2> { new Point2(1700, 640), new Point2(200, 640) } };
    }
    private static RouteDefinition RayRoute(BattleSession s, float length)
    {
        Point2 p = s.Heroes[0].Position;
        return new RouteDefinition { Id = "endless_ray_route", Points = new List<Point2> { p, new Point2(p.X + length, p.Y) } };
    }
    private static RouteDefinition HeroRoute(BattleSession s, float right, float left)
    {
        Point2 p = s.Heroes[0].Position;
        return new RouteDefinition { Id = "endless_hero_route", Points = new List<Point2> { new Point2(p.X + right, p.Y), new Point2(p.X - left, p.Y) } };
    }
    private static void SetPrivate(object target, string field, object value)
    {
        typeof(BattleSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
    private static object GetPrivate(object target, string field)
    {
        return typeof(BattleSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }
    private static void StopWaves(BattleSession s)
    {
        SetPrivate(s, "nextWaveAt", 10000000f);
        var pending = GetPrivate(s, "pending") as IList;
        if (pending != null) pending.Clear();
        s.Enemies.Clear();
    }
    private static BattleSession FixedBattle(JavaScriptSerializer js, GameDatabase db, string template, int hero, int awaken, int[] levels)
    {
        var s = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), OpeningSeed(hero), 15, 4);
        Check(s.HireEndlessOpening(hero), "固定场景招募 " + hero);
        for (int k = 0; k < 9; k++) s.Endless.Levels[hero * 9 + k] = levels[k];
        s.Endless.Awaken[hero] = awaken;
        Check(s.RestoreEndlessDraft(s.Endless), "固定场景恢复 " + hero);
        s.Start(); StopWaves(s); s.DrainEvents();
        return s;
    }
    private static EnemyUnit SpawnFixed(BattleSession s, GameDatabase db, RouteDefinition route, float health, float travelled)
    {
        return SpawnFixedDef(s, db, "infantry", route, health, travelled);
    }
    private static EnemyUnit SpawnFixedDef(BattleSession s, GameDatabase db, string definitionId, RouteDefinition route, float health, float travelled)
    {
        var spawn = typeof(BattleSession).GetMethod("Spawn", BindingFlags.Instance | BindingFlags.NonPublic);
        var enemy = (EnemyUnit)spawn.Invoke(s, new object[] { db.FindEnemy(definitionId), route, 1f, 0f, travelled, 0 });
        enemy.MaxHealth = health; enemy.Health = health; enemy.MoveSpeed = 0f;
        return enemy;
    }
    private static bool CastFixed(BattleSession s, int hero)
    {
        var cast = typeof(BattleSession).GetMethod("CastEndless", BindingFlags.Instance | BindingFlags.NonPublic);
        return (bool)cast.Invoke(s, new object[] { hero });
    }
    private static List<BattleEvent> TickFor(BattleSession s, float seconds)
    {
        var events = new List<BattleEvent>();
        int steps = (int)Math.Ceiling(seconds * 30f);
        for (int i = 0; i < steps && s.State == BattleState.Running; i++) { s.Tick(1f / 30f); events.AddRange(s.DrainEvents()); }
        return events;
    }
    // 分步推进并收集指定标签的动作对象，用于核对真实命中集合而非总伤。
    private static List<BattleEvent> TickForCollect(BattleSession s, float seconds, string label, List<object> collected)
    {
        var events = new List<BattleEvent>();
        int steps = (int)Math.Ceiling(seconds * 30f);
        for (int i = 0; i < steps && s.State == BattleState.Running; i++)
        {
            s.Tick(1f / 30f); events.AddRange(s.DrainEvents());
            if (label == null || collected == null) continue;
            var actions = GetPrivate(s, "endlessActions") as IList;
            if (actions == null) continue;
            foreach (object a in actions)
            {
                if ((string)a.GetType().GetField("Label").GetValue(a) != label) continue;
                bool seen = false;
                for (int n = 0; n < collected.Count; n++) if (ReferenceEquals(collected[n], a)) { seen = true; break; }
                if (!seen) collected.Add(a);
            }
        }
        return events;
    }
    private static HashSet<int> ActionHit(object action)
    {
        return action == null ? new HashSet<int>() : (HashSet<int>)action.GetType().GetField("Hit").GetValue(action);
    }
    private static float ActionFloat(object action, string field)
    {
        return (float)action.GetType().GetField(field).GetValue(action);
    }
    private static void AddFixedBombSign(BattleSession s, Point2 at, float radius, float power, float life)
    {
        var list = GetPrivate(s, "endlessBombSigns") as IList;
        var type = typeof(BattleSession).GetNestedType("EndlessBombSign", BindingFlags.NonPublic);
        object sign = Activator.CreateInstance(type, true);
        type.GetField("At").SetValue(sign, at);
        type.GetField("Radius").SetValue(sign, radius);
        type.GetField("Power").SetValue(sign, power);
        type.GetField("End").SetValue(sign, s.Time + life);
        list.Add(sign);
    }
    private static void ForceBuy(EndlessDraft d, int id)
    {
        d.Offers.Clear(); d.Offers.Add(id);
        Check(d.Buy(id), "强制购买 " + EndlessRoster.CardName(id));
    }
    private static void ForceBuyLevels(EndlessDraft d, int id, int levels)
    {
        for (int i = 0; i < levels; i++) ForceBuy(d, id);
    }
    private static double FixedNormalizedDamage(JavaScriptSerializer js, GameDatabase db, string template, int hero, int card, int cardLevel)
    {
        int[] levels = new int[9]; levels[card] = cardLevel;
        var s = FixedBattle(js, db, template, hero, 0, levels);
        SpawnFixed(s, db, TestRoute(), 100000f, 420f);
        Check(CastFixed(s, hero), "单牌夹具出手 " + hero + ":" + card);
        TickFor(s, .8f);
        double scale = 1.0 + .055 * cardLevel;
        return s.EndlessDamage[hero] / scale;
    }
    private static int SeedStacks(BattleSession s, int enemyId)
    {
        var dict = GetPrivate(s, "endlessSeeds") as IDictionary;
        if (dict == null || !dict.Contains(enemyId)) return -1;
        var seed = dict[enemyId];
        return (int)seed.GetType().GetField("Stacks").GetValue(seed);
    }
    private static void MissingCardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 两张“缺”牌：只比较专属威力，除以通用的每阶 5.5% 总倍率，不能靠买阶假通过。
        int[][] damageCards = { new[] { 0, 2 }, new[] { 5, 1 } };
        foreach (int[] c in damageCards)
        {
            double baseline = FixedNormalizedDamage(js, db, template, c[0], c[1], 0);
            for (int level = 1; level <= 3; level++)
            {
                double got = FixedNormalizedDamage(js, db, template, c[0], c[1], level);
                double expect = baseline * (1.0 + .3 * level);
                Check(Math.Abs(got - expect) <= expect * .01, "专属逐级三成 " + EndlessRoster.Get(c[0]).Cards[c[1]] + " L" + level + " got=" + got.ToString("F2") + " expect=" + expect.ToString("F2"));
            }
        }
        // 典韦咬定只能由咬定牌触发，铁腕不能再冒充；主手命中后挂撕伤。
        foreach (bool bite in new[] { false, true })
        {
            int[] levels = new int[9]; levels[2] = bite ? 0 : 3; levels[7] = bite ? 1 : 0;
            var s = FixedBattle(js, db, template, 7, 0, levels);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 860f);
            SetPrivate(s, "dianStacks", 6);
            Check(CastFixed(s, 7), "咬定夹具出手 " + bite);
            var events = TickFor(s, .9f);
            Check(events.Any(x => x.Kind == "endless_bleed") == bite, "咬定归属只认本牌 " + bite);
        }
        // 典韦血战：撕伤跳数才溅射邻敌，邻近敌军必须真实扣血。
        foreach (bool blood in new[] { false, true })
        {
            int[] levels = new int[9]; levels[7] = 1; levels[8] = blood ? 1 : 0;
            var s = FixedBattle(js, db, template, 7, 0, levels);
            var route = HeroRoute(s, 1000f, 600f);
            var target = SpawnFixed(s, db, route, 100000f, 860f);
            var neighbor = SpawnFixed(s, db, route, 100000f, 760f);
            float healthBefore = neighbor.Health;
            SetPrivate(s, "dianStacks", 6);
            Check(CastFixed(s, 7), "血战夹具出手 " + blood);
            TickFor(s, 1.0f);
            Check(blood ? neighbor.Health < healthBefore : Math.Abs(neighbor.Health - healthBefore) < .01f,
                "血战只为撕伤溅射 " + blood + " hp=" + neighbor.Health);
        }
        // 陆逊积薪：一次火种在灼烧跳数上叠薪，不需要重复施放。
        foreach (bool wage in new[] { false, true })
        {
            int[] levels = new int[9]; levels[6] = wage ? 1 : 0;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 12), "积薪夹具出手 " + wage);
            TickFor(s, .8f);
            int stacks = SeedStacks(s, foe.Id);
            Check(stacks == (wage ? 2 : 1), "积薪跟随灼烧跳数 " + wage + " stacks=" + stacks);
        }
        // 关羽甲：同根刀势跨段累计六破只震一次，3+3 与 4+2 各一次。
        foreach (int[] split in new[] { new[] { 3, 3 }, new[] { 4, 2 }, new[] { 3, 2 } })
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 0, 1, levels);
            var route = TestRoute();
            for (int i = 0; i < split[0]; i++) SpawnFixed(s, db, route, 40f, 390f - i * 20f);
            Check(CastFixed(s, 0), "龙震夹具出手 " + split[0] + "+" + split[1]);
            TickFor(s, .45f);
            for (int i = 0; i < split[1]; i++) SpawnFixed(s, db, route, 40f, 300f - i * 20f);
            var events = TickFor(s, 1.0f);
            bool blast = events.Any(x => x.Kind == "endless_blast" && x.Text == "龙震");
            Check(blast == (split[0] + split[1] >= 6), "跨段六破龙震 " + split[0] + "+" + split[1]);
        }
        Console.WriteLine("missing card checks passed=" + passed);
    }
    private static BattleSession FixedRoster(JavaScriptSerializer js, GameDatabase db, string template, int[] heroes)
    {
        var s = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), OpeningSeed(heroes[0]), 15, 4);
        s.Endless.Roster.Clear();
        foreach (int h in heroes) s.Endless.Roster.Add(h);
        Check(s.RestoreEndlessDraft(s.Endless), "固定阵容恢复");
        s.Start(); StopWaves(s); s.DrainEvents();
        return s;
    }
    private static void FreezeCasts(BattleSession s)
    {
        var ready = (float[])GetPrivate(s, "readyEndless");
        for (int i = 0; i < ready.Length; i++) ready[i] = 1000000f;
    }
    private static object ShadowState(BattleSession s, int enemyId)
    {
        var list = GetPrivate(s, "endlessShadows") as IList;
        if (list == null) return null;
        foreach (object sh in list) if ((int)sh.GetType().GetField("EnemyId").GetValue(sh) == enemyId) return sh;
        return null;
    }
    private static double ShadowRecorded(BattleSession s, int enemyId)
    {
        object sh = ShadowState(s, enemyId);
        return sh == null ? -1 : (float)sh.GetType().GetField("Recorded").GetValue(sh);
    }
    private static void InvokeEndlessHit(BattleSession s, int hero, EnemyUnit enemy, float power, bool record, string tag)
    {
        var hit = typeof(BattleSession).GetMethod("EndlessHit", BindingFlags.Instance | BindingFlags.NonPublic);
        hit.Invoke(s, new object[] { hero, enemy, power, record, tag });
    }
    private static void BatchBChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 探路只折向一次：无击杀也转向，且不会再排出一张探路。
        foreach (bool probe in new[] { false, true })
        {
            int[] levels = new int[9]; levels[5] = probe ? 1 : 0;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            var route = TestRoute();
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, route, 100000f, 540f + i * 20f);
            Check(CastFixed(s, 1), "探路夹具出手 " + probe);
            var events = TickFor(s, 1.15f);
            Check(events.Count(x => x.Kind == "endless_pierce") == (probe ? 2 : 1), "探路不依赖击杀且只一次 " + probe);
            Check(((IList)GetPrivate(s, "endlessActions")).Count == 0, "探路后队列结清 " + probe);
        }
        // 夹击从主骑派生一次，不能再次召夹击；停发新根后队列必须归零。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 10f);
            Check(CastFixed(s, 4), "夹击夹具出手");
            var events = TickFor(s, 1.6f);
            Check(events.Count(x => x.Kind == "endless_charge") == 2, "夹击只派生一支迎击骑");
            Check(((IList)GetPrivate(s, "endlessActions")).Count == 0, "夹击队列结清");
        }
        // 张辽无预警不再 0.32 秒连挂：四轮挂旗应只出两次伏兵。
        {
            var s = FixedBattle(js, db, template, 6, 1, new int[9]);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            var events = TickFor(s, 11f);
            int flags = events.Count(x => x.Kind == "endless_flag");
            int ambush = events.Count(x => x.Kind == "endless_blast" && x.Text == "逍遥伏兵");
            Check(flags == 4, "张辽无预警四轮挂旗 got=" + flags);
            Check(ambush == 2, "张辽无预警两轮一次伏兵 got=" + ambush);
        }
        // 张辽乙：按威胁选两名去重并排除旗主，末击自带扫队首；单敌不补两次空袭。
        {
            var s = FixedBattle(js, db, template, 6, 2, new int[9]);
            Point2 hp = s.Heroes[0].Position;
            var routes = new[]
            {
                new RouteDefinition { Id = "h06_a", Points = new List<Point2> { hp, new Point2(hp.X + 600f, hp.Y) } },
                new RouteDefinition { Id = "h06_b", Points = new List<Point2> { hp, new Point2(hp.X, hp.Y + 600f) } },
                new RouteDefinition { Id = "h06_c", Points = new List<Point2> { hp, new Point2(hp.X - 500f, hp.Y + 500f) } },
                new RouteDefinition { Id = "h06_d", Points = new List<Point2> { hp, new Point2(hp.X + 500f, hp.Y + 500f) } }
            };
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, routes[i], 100000f, 380f);
            Check(CastFixed(s, 6), "八百破阵夹具出手");
            int flag = (int)GetPrivate(s, "zhangLiaoExtra");
            var flagEnemy = s.Enemies.FirstOrDefault(x => x.Id == flag);
            var events = TickFor(s, 1.8f);
            var picks = events.Where(x => x.Kind == "endless_fan" && x.Text == "破阵").ToList();
            Check(picks.Count == 2 && flagEnemy != null && picks.All(x => Point2.Distance(x.Position, flagEnemy.Position) > 2f), "八百破阵两只并排除旗主");
            Check(events.Any(x => x.Kind == "endless_slash" && x.Text == "乱阵"), "八百破阵末击扫队首");
        }
        {
            var s = FixedBattle(js, db, template, 6, 2, new int[9]);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            Check(CastFixed(s, 6), "八百破阵单敌夹具出手");
            var events = TickFor(s, 1.8f);
            Check(!events.Any(x => x.Kind == "endless_fan" && x.Text == "破阵"), "单敌不补两次空袭");
        }
        // 张辽移旗：任意友军击杀旗主，有牌把旗转到下一目标一次；无牌不转；转到后不再连转。
        {
            var s = FixedRoster(js, db, template, new[] { 6, 0 });
            s.Endless.Levels[6 * 9 + 6] = 1;
            var route = RayRoute(s, 600f);
            var other = new RouteDefinition { Id = "h06_transfer", Points = new List<Point2> { s.Heroes[0].Position, new Point2(s.Heroes[0].Position.X, s.Heroes[0].Position.Y + 600f) } };
            var first = SpawnFixed(s, db, route, 100000f, 380f);
            var second = SpawnFixed(s, db, other, 100000f, 380f);
            Check(CastFixed(s, 6), "移旗夹具挂旗");
            int flagId = (int)GetPrivate(s, "zhangLiaoExtra");
            var holder = flagId == first.Id ? first : second;
            var rest = flagId == first.Id ? second : first;
            s.DrainEvents();
            InvokeEndlessHit(s, 0, holder, 1000000f, false, "cut");
            var moved = s.DrainEvents();
            Check(moved.Any(x => x.Kind == "endless_flag" && x.Text == "移旗" && x.TargetEnemyId == rest.Id), "任意友军击杀旗主转旗一次");
            InvokeEndlessHit(s, 0, rest, 1000000f, false, "cut");
            var again = s.DrainEvents();
            Check(!again.Any(x => x.Kind == "endless_flag" && x.Text == "移旗"), "同一旗不连续转旗");
        }
        // 司马懿只记录有效直伤：100 实扣多 30；火伤、影印结算不记；合谋按不同武将计。
        foreach (bool direct in new[] { false, true })
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "影印记录夹具出手");
            FreezeCasts(s);
            if (direct) InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - (direct ? 100 : 0)) < .01, "影印直伤记录 " + direct);
        }
        // 司马懿甲：末秒双记；前两秒只单记。
        foreach (int aw in new[] { 0, 1 })
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            s.Endless.Awaken[9] = aw;
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "末秒双记夹具出手 " + aw);
            FreezeCasts(s);
            TickFor(s, 2.1f);
            InvokeEndlessHit(s, 9, foe, 100f, true, "cut");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - (aw == 1 ? 200 : 100)) < .01, "末秒双记 " + aw);
        }
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            s.Endless.Levels[9 * 9 + 3] = 1;
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "借刀夹具出手");
            FreezeCasts(s);
            InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
            InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - 225) < .01, "借刀只首笔加权");
        }
        foreach (bool twoSources in new[] { false, true })
        {
            var s = FixedRoster(js, db, template, twoSources ? new[] { 9, 0, 11 } : new[] { 9, 0 });
            s.Endless.Levels[9 * 9 + 4] = 1;
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "合谋夹具出手");
            FreezeCasts(s);
            InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
            InvokeEndlessHit(s, twoSources ? 11 : 0, foe, 100f, true, "cut");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - (twoSources ? 220 : 200)) < .01, "合谋按不同武将计 " + twoSources);
        }
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "影印污染夹具出手");
            FreezeCasts(s);
            InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
            InvokeEndlessHit(s, 9, foe, 100f, true, "shadowburst");
            InvokeEndlessHit(s, 0, foe, 100f, false, "fire");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - 100) < .01, "影印/火伤/未记录伤害不污染");
        }
        {
            double[] settled = new double[2];
            for (int i = 0; i < 2; i++)
            {
                var s = FixedRoster(js, db, template, new[] { 9, 0 });
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
                Check(CastFixed(s, 9), "影印结算夹具出手 " + i);
                FreezeCasts(s);
                if (i == 1) InvokeEndlessHit(s, 0, foe, 100f, true, "cut");
                var events = TickFor(s, 3.2f);
                settled[i] = events.Where(x => x.Kind == "endless_shadowburst").Select(x => (double)x.Amount).DefaultIfEmpty(-1).First();
            }
            Check(settled[0] > 0 && Math.Abs(settled[1] - settled[0] - 30) < .05,
                "100 实扣使影印多 30 got=" + settled[1].ToString("F2") + " base=" + settled[0].ToString("F2"));
        }
        Console.WriteLine("batch B checks passed=" + passed);
    }

    private static void InvokeAddFrost(BattleSession s, EnemyUnit e, bool natural)
    {
        var method = typeof(BattleSession).GetMethod("AddFrost", BindingFlags.Instance | BindingFlags.NonPublic);
        method.Invoke(s, new object[] { e, natural, false });
    }
    private static void BatchCDChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 黄忠：基础重箭只贯穿一人；穿杨多穿一人；百步在第五个实际命中处爆开。
        foreach (bool pierce in new[] { false, true })
        {
            int[] levels = new int[9]; levels[3] = pierce ? 1 : 0;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            Point2 hp = s.Heroes[0].Position;
            s.SetEndlessFocus(new Point2(hp.X + 560f, hp.Y), 0);
            var route = HeroRoute(s, 1000f, 100f);
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, route, 100000f, 800f - i * 100f);
            Check(CastFixed(s, 5), "黄忠贯穿夹具出手 " + pierce);
            var events = TickFor(s, .8f);
            int arrowHits = events.Count(x => x.Kind == "hit" && x.HeroId == "huang_zhong");
            Check(arrowHits == (pierce ? 3 : 2), "重箭贯穿一人/穿杨 +1 got=" + arrowHits);
        }
        {
            var s = FixedBattle(js, db, template, 5, 1, new int[9]);
            Point2 hp = s.Heroes[0].Position;
            s.SetEndlessFocus(new Point2(hp.X + 650f, hp.Y), 0);
            var route = HeroRoute(s, 1000f, 100f);
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 900f - i * 100f);
            Check(CastFixed(s, 5), "百步第五爆夹具出手");
            var events = TickFor(s, .9f);
            int beforeBurst = events.TakeWhile(x => !(x.Kind == "endless_blast" && x.Text == "百步")).Count(x => x.Kind == "hit" && x.HeroId == "huang_zhong");
            var burst = events.FirstOrDefault(x => x.Kind == "endless_blast" && x.Text == "百步");
            Check(beforeBurst == 5, "满弓命中上限与第五爆同步 got=" + beforeBurst);
            Check(burst != null && Math.Abs(burst.Position.X - (hp.X + 500f)) < 2f && Math.Abs(burst.Position.Y - hp.Y) < 2f,
                "满弓第五个实际命中处爆开");
        }
        {
            var s = FixedBattle(js, db, template, 5, 2, new int[9]);
            Point2 hp = s.Heroes[0].Position;
            s.SetEndlessFocus(new Point2(hp.X + 300f, hp.Y), 0);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 100f), 100000f, 700f);
            Check(CastFixed(s, 5), "万箭归心单敌夹具出手");
            var events = TickFor(s, 1.1f);
            Check(events.Count(x => x.Kind == "endless_arrow" && x.Text == "归心") == 2, "单敌补两支衰减副箭");
        }
        // 典韦：一名近敌只能一层，离群每秒两层，攒劲延缓；满层自带副手。
        {
            var s = FixedBattle(js, db, template, 7, 0, new int[9]);
            FreezeCasts(s);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 900f);
            TickFor(s, 2f);
            Check((int)GetPrivate(s, "dianStacks") == 1, "一名近敌不自动叠满六层");
        }
        {
            var s = FixedBattle(js, db, template, 7, 0, new int[9]);
            FreezeCasts(s);
            var route = HeroRoute(s, 1000f, 600f);
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 850f + i * 25f);
            TickFor(s, .2f);
            Check((int)GetPrivate(s, "dianStacks") == 6, "六名近敌六层");
            s.Enemies.Clear();
            TickFor(s, 1.0f);
            Check((int)GetPrivate(s, "dianStacks") <= 4, "离群基础每秒掉两层");
        }
        {
            int[] levels = new int[9]; levels[1] = 3;
            var s = FixedBattle(js, db, template, 7, 0, levels);
            FreezeCasts(s);
            var route = HeroRoute(s, 1000f, 600f);
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 850f + i * 25f);
            TickFor(s, .2f);
            s.Enemies.Clear();
            TickFor(s, 1.0f);
            Check((int)GetPrivate(s, "dianStacks") >= 5, "攒劲延缓衰减且分级");
        }
        {
            var s = FixedBattle(js, db, template, 7, 0, new int[9]);
            FreezeCasts(s);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 900f);
            SetPrivate(s, "dianStacks", 6);
            Check(CastFixed(s, 7), "双戟副手夹具出手");
            var events = TickFor(s, .25f);
            Check(events.Count(x => x.Kind == "endless_double") == 1, "满层自带副手");
            Check(events.Count(x => x.Kind == "endless_spin") == 1, "副手不冒充主手");
        }
        // 典韦甲：只有第八次主手开启旋转，旋转七圈不自计数；乙：六次主手实中后先撕伤再挂伤。
        {
            var s = FixedBattle(js, db, template, 7, 1, new int[9]);
            FreezeCasts(s);
            var route = HeroRoute(s, 1000f, 600f);
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 850f + i * 25f);
            SetPrivate(s, "dianStacks", 6);
            var events = new List<BattleEvent>();
            for (int i = 0; i < 8; i++) { Check(CastFixed(s, 7), "恶来主手 " + i); FreezeCasts(s); events.AddRange(TickFor(s, .3f)); }
            events.AddRange(TickFor(s, 1.2f));
            Check(events.Count(x => x.Kind == "endless_whirl" && x.Text == "古之恶来") == 7, "第八主手才开七圈旋转");
            Check((int)GetPrivate(s, "dianMainHits") == 0, "旋转副段不计主手");
        }
        {
            var s = FixedBattle(js, db, template, 7, 2, new int[9]);
            FreezeCasts(s);
            var route = HeroRoute(s, 1000f, 600f);
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 850f + i * 25f);
            SetPrivate(s, "dianStacks", 6);
            var events = new List<BattleEvent>();
            for (int i = 0; i < 6; i++) { Check(CastFixed(s, 7), "辕门主手 " + i); FreezeCasts(s); events.AddRange(TickFor(s, .3f)); }
            events.AddRange(TickFor(s, .5f));
            Check(events.Count(x => x.Kind == "endless_bleed" && (x.Text == "辕门撕伤" || x.Text == "辕门挂伤")) == 2, "六次主手实中后撕伤再挂伤");
        }
        // 郭嘉：普通敌真正冻结一秒，凝露只延长霜痕不延长冻结。
        {
            int[] levels = new int[9]; levels[1] = 3;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            foe.MoveSpeed = 50f;
            InvokeAddFrost(s, foe, true);
            InvokeAddFrost(s, foe, true);
            Check(foe.StunUntil - s.Time <= 1.02f && foe.StunUntil > s.Time, "冻结一秒且凝露不改冻结时长");
            float before = foe.Travelled;
            TickFor(s, .5f);
            Check(Math.Abs(foe.Travelled - before) < .01f, "冻结期间普通敌不移动");
        }
        // 郭嘉甲：自然碎冰向队尾送路径寒风，派生风不再生风。
        {
            var s = FixedBattle(js, db, template, 10, 1, new int[9]);
            FreezeCasts(s);
            var route = TestRoute();
            var host = SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 700f);
            InvokeAddFrost(s, host, true);
            InvokeAddFrost(s, host, true);
            var events = TickFor(s, 1.6f);
            Check(events.Any(x => x.Kind == "endless_frost" && x.Text == "千里冰封"), "自然碎冰向队尾送千里冰封");
            Check(events.Count(x => x.Kind == "endless_frost" && x.Text == "千里冰封") == 1, "派生寒风不再生风");
        }
        // 孙尚香：弹跳/齐发不触发追弹；枭姬单敌三弹合一；仅预热不触发一炮定音。
        {
            var s = FixedBattle(js, db, template, 14, 1, new int[9]);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            foe.MaxHealth = 100000f; foe.Health = 20000f;
            Check(CastFixed(s, 14), "枭姬单敌夹具出手");
            var events = TickFor(s, 1.0f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "枭姬连珠·合一"), "单敌三弹合一");
        }
        foreach (bool aw in new[] { false, true })
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 14, aw ? 2 : 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            foe.MaxHealth = 100000f; foe.Health = 10000f;
            var events = new List<BattleEvent>();
            for (int i = 0; i < 3; i++)
            {
                Check(CastFixed(s, 14), "火签夹具出手 " + i);
                events.AddRange(TickFor(s, .7f));
            }
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音") == (aw ? 3 : 0), "仅乙三签合爆且三签各爆一次 " + aw);
        }
        // 孙尚香乙：三签不重叠只各爆一次，重叠另加一次震荡；两处圆形区域才计重叠。
        foreach (bool overlap in new[] { false, true })
        {
            var s = FixedBattle(js, db, template, 14, 2, new int[9]);
            FreezeCasts(s);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            var events = new List<BattleEvent>();
            for (int i = 0; i < 3; i++)
            {
                var at = overlap ? new Point2(900f, 500f) : new Point2(650f + i * 300f, 500f);
                s.SetEndlessFocus(at, 0);
                Check(CastFixed(s, 14), "定音重叠夹具 " + overlap + " " + i);
                FreezeCasts(s);
                events.AddRange(TickFor(s, .7f));
            }
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音") == 3, "三签各爆一次 " + overlap);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音·震荡") == (overlap ? 1 : 0), "仅真实重叠补一次震荡 " + overlap);
        }
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            SpawnFixed(s, db, TestRoute(), 100000f, 430f);
            Check(CastFixed(s, 14), "齐发夹具出手");
            var events = TickFor(s, 1.1f);
            Check(events.Count(x => x.Kind == "endless_bomb" && x.Text == "齐发") == 1, "齐发只在有牌时追加第二弹");
        }
        Console.WriteLine("batch C/D checks passed=" + passed);
    }

    private static void BatchCChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 张飞：壮胆只加蓄怒不拉兵；擒阵才按道路投影向心牵引。
        foreach (bool pull in new[] { false, true })
        {
            int[] levels = new int[9]; if (pull) levels[3] = 1; else levels[0] = 3;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            var foe = SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 900f);
            SetPrivate(s, "zhangFeiRage", 6f);
            s.SetEndlessFocus(new Point2(s.Heroes[0].Position.X + 150f, s.Heroes[0].Position.Y), 0);
            TickFor(s, 1.3f);
            Check(pull ? foe.Travelled < 899.5f : Math.Abs(foe.Travelled - 900f) < .01f, "壮胆不拉兵/擒阵向心 " + pull);
        }
        {
            int[] levels = new int[9]; levels[3] = 1; levels[4] = 1;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 900f);
            SetPrivate(s, "zhangFeiRage", 6f);
            s.SetEndlessFocus(new Point2(s.Heroes[0].Position.X + 150f, s.Heroes[0].Position.Y), 0);
            var events = TickFor(s, 1.5f);
            Check(!events.Any(x => x.Kind == "endless_collide"), "单人碰撞不无条件增伤");
        }
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 3, 2, levels);
            SpawnFixed(s, db, HeroRoute(s, 1000f, 600f), 100000f, 900f);
            SetPrivate(s, "zhangFeiRage", 6f);
            s.SetEndlessFocus(new Point2(s.Heroes[0].Position.X + 150f, s.Heroes[0].Position.Y), 0);
            var events = TickFor(s, 2.1f);
            Check(events.Count(x => x.Kind == "endless_echo") == 2, "震脚不重复派生声震九军 echo=" + events.Count(x => x.Kind == "endless_echo"));
        }
        // 马超：超过 90% 进度的敌人不被位移拉回；弯道路外敌不在里程扫掠内。
        {
            var s = FixedBattle(js, db, template, 4, 0, new int[9]);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            foe.Travelled = foe.RouteLength * .95f;
            float before = foe.Travelled;
            var shift = typeof(BattleSession).GetMethod("ShiftEnemy", BindingFlags.Instance | BindingFlags.NonPublic);
            shift.Invoke(s, new object[] { foe, 10f });
            Check(foe.Travelled >= before - .01f, "过 90% 进度不被拉回");
        }
        {
            var s = FixedBattle(js, db, template, 4, 0, new int[9]);
            var routeA = TestRoute();
            var routeB = new RouteDefinition { Id = "endless_off_route", Points = new List<Point2>(routeA.Points) };
            SpawnFixed(s, db, routeA, 100000f, 420f);
            var off = SpawnFixed(s, db, routeB, 100000f, 380f);
            Check(CastFixed(s, 4), "沿路扫掠夹具出手");
            var events = TickFor(s, 1.2f);
            Check(!events.Any(x => x.Kind == "hit" && x.TargetEnemyId == off.Id), "弦线外敌不命中");
        }
        // 马超甲：首骑立旗，无后骑补一骑，首个后骑穿旗才生双骑；有援军时由援军穿旗，旗只消费一次。
        {
            var s = FixedBattle(js, db, template, 4, 1, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 4), "西凉铁骑无援军夹具出手");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_charge" && x.Text == "铁骑") == 3, "无援军时补一后骑再唤双骑");
        }
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 4, 1, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 4), "西凉铁骑有援军夹具出手");
            var events = TickFor(s, 1.2f);
            int aid = events.FindIndex(x => x.Kind == "endless_charge" && x.Text == "援军");
            int iron = events.FindIndex(x => x.Kind == "endless_charge" && x.Text == "铁骑");
            Check(aid >= 0 && iron > aid, "有援军时由援军穿旗唤双骑");
        }
        // 马超乙：全程回返并有接应骑相遇震地；有夹击牌时扩大相遇震圈，不再另起夹击链。
        {
            var s = FixedBattle(js, db, template, 4, 2, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 4), "铁骑回环夹具出手");
            var events = TickFor(s, 1.6f);
            Check(events.Any(x => x.Kind == "endless_charge" && x.Text == "接应"), "乙补全程回返接应骑");
            Check(events.Any(x => x.Kind == "endless_tremor" && x.Text == "铁骑相遇"), "回环与接应骑真实相遇震地");
            Check(!events.Any(x => x.Kind == "endless_charge" && x.Text == "夹击"), "乙不另起夹击链");
        }
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 4, 2, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 4), "铁骑回环夹击夹具出手");
            var events = TickFor(s, 1.6f);
            var meet = events.FirstOrDefault(x => x.Kind == "endless_tremor" && x.Text == "铁骑相遇");
            Check(meet != null && meet.SkillRange > 110f, "夹击牌扩大相遇震圈");
            Check(!events.Any(x => x.Kind == "endless_charge" && x.Text == "夹击"), "扩大震圈不另起夹击链");
        }
        // 赵云：七进七出两名高血敌只挣一次续突，不刷满七段；长坂回龙在带印返刺位置溅射。
        {
            var s = FixedBattle(js, db, template, 1, 2, new int[9]);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 430f);
            Check(CastFixed(s, 1), "七进七出双敌夹具出手");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_dash") == 1, "双高血敌不刷满七段 dash=" + events.Count(x => x.Kind == "endless_dash"));
        }
        {
            var s = FixedBattle(js, db, template, 1, 1, new int[9]);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 430f);
            Check(CastFixed(s, 1), "长坂回龙夹具出手");
            var events = TickFor(s, 1.0f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "枪印溅射") == 2, "带印返刺逐敌溅射");
        }
        // 周瑜：空场按住指定点可合法预铺，不必等敌人出现；只有赤壁牌才追加爆点。
        {
            var s = FixedBattle(js, db, template, 2, 0, new int[9]);
            Check(s.SetEndlessFocus(new Point2(1000f, 500f), 0), "周瑜空场选点");
            TickFor(s, 2.5f);
            Check(s.Enemies.Count == 0 && s.EndlessCasts[2] > 0, "无目标合法预铺火场");
        }
        foreach (bool redCliff in new[] { false, true })
        {
            int[] levels = new int[9]; levels[6] = redCliff ? 1 : 0;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 2), "赤壁爆点夹具出手 " + redCliff);
            var events = TickFor(s, .8f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "赤壁") == redCliff, "赤壁才追加爆点 " + redCliff);
        }
        {
            var s = FixedBattle(js, db, template, 2, 1, new int[9]);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 2), "封江标记夹具出手");
            FreezeCasts(s);
            TickFor(s, 1.0f);
            var doused = GetPrivate(s, "dousedUntilEndless") as IDictionary;
            Check(doused != null && !doused.Contains(foe.Id), "普通灼烧不自动续 45% 标记");
        }
        // 张飞：长坂当阳只收半秒后新入圈者，再收拢并按新增人数爆发。
        {
            var s = FixedBattle(js, db, template, 3, 1, new int[9]);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SetPrivate(s, "zhangFeiRage", 6f);
            TickFor(s, .55f);
            SpawnFixed(s, db, route, 100000f, 450f);
            var events = TickFor(s, .65f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "当阳收拢"), "半秒后新入圈者被第二次收拢并爆发");
        }
        Console.WriteLine("batch C checks passed=" + passed);
    }

    private static void BatchDChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 孙策乙：已购的急停、三叠、定鼎仍生效；无霸王枪时三叠也由第三刺追加冲击。
        {
            int[] levels = new int[9]; levels[5] = 1; levels[7] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 11, 2, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 11), "江东小霸王打牌夹具出手");
            var events = TickFor(s, 1.4f);
            Check(events.Any(x => x.Kind == "endless_land" && x.Text == "急停"), "乙中急停仍生效");
            Check(events.Any(x => x.Kind == "endless_land" && x.Text == "三叠"), "乙中三叠第三刺仍追加冲击");
            Check(events.Count(x => x.Kind == "endless_overlord_thrust" && x.Text.StartsWith("江东小霸王")) == 3, "乙仍三次刺击");
            Check(foe.ArmorBreakUntil > s.Time, "乙中定鼎仍破甲");
        }
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 11, 2, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 11), "江东小霸王霸王枪夹具出手");
            var events = TickFor(s, 1.4f);
            Check(events.Any(x => x.Kind == "endless_overlord_thrust" && x.Text == "霸王枪·追刺"), "乙中霸王枪仍追刺");
        }
        // 夏侯惇乙：三圈优先记名者，不因释放后出现更靠前目标而重取普通目标。
        {
            var s = FixedBattle(js, db, template, 8, 2, new int[9]);
            FreezeCasts(s);
            var route = TestRoute();
            var first = SpawnFixed(s, db, route, 100000f, 420f);
            var release = typeof(BattleSession).GetMethod("ReleaseXiahou", BindingFlags.Instance | BindingFlags.NonPublic);
            release.Invoke(s, new object[] { 9 });
            SpawnFixed(s, db, route, 100000f, 600f);
            var events = TickFor(s, .8f);
            var eyes = events.Where(x => x.Kind == "endless_counter" && x.Text == "独眼").ToList();
            Check(eyes.Count == 3 && eyes.All(x => Point2.Distance(x.Position, first.Position) < 2f), "独眼三圈优先记名者");
        }
        // 孙策：带 0/1/4 人撞 3 人，横江破阵额外震为 0/1/3；目标不混入携带组。
        foreach (int carriedCount in new[] { 0, 1, 4 })
        {
            int[] levels = new int[9]; levels[3] = carriedCount == 4 ? 1 : 0;
            var s = FixedBattle(js, db, template, 11, 1, levels);
            Point2 hp = s.Heroes[0].Position;
            var route = RayRoute(s, 1200f);
            s.SetEndlessFocus(new Point2(hp.X + 700f, hp.Y), 0);
            SpawnFixed(s, db, route, 100000f, 700f);
            if (carriedCount == 1) SpawnFixed(s, db, route, 100000f, 450f);
            if (carriedCount == 4)
                for (int i = 0; i < 4; i++) SpawnFixed(s, db, route, 100000f, 200f + i * 100f);
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 990f + i * 15f);
            Check(CastFixed(s, 11), "横江破阵夹具出手 " + carriedCount);
            var events = TickFor(s, .8f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "横江破阵") == (carriedCount == 0 ? 0 : carriedCount == 1 ? 1 : 3),
                "携兵与守兵一对一 " + carriedCount);
        }
        // 孙策：三叠不依赖霸王枪，直接做连续三刺。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 11, 0, levels);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 430f);
            Check(CastFixed(s, 11), "三叠夹具出手");
            var events = TickFor(s, 1.1f);
            Check(events.Count(x => x.Kind == "endless_land" && x.Text == "三叠") == 3, "三叠独立三刺");
        }
        // 陆逊：焚阵只在耗尽时炸一次；满三薪等一秒，松手可提前。
        foreach (bool exhaust in new[] { false, true })
        {
            int[] levels = new int[9]; levels[8] = exhaust ? 1 : 0;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 12), "焚阵夹具出手 " + exhaust);
            FreezeCasts(s);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            var seed = seeds[foe.Id];
            seed.GetType().GetField("Jumps").SetValue(seed, 4);
            InvokeEndlessHit(s, 12, foe, 1000000f, false, "test");
            var events = TickFor(s, .6f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "焚阵") == exhaust, "焚阵耗尽一次 " + exhaust);
        }
        {
            int[] levels = new int[9];
            var s = FixedBattle(js, db, template, 12, 2, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 12), "夷陵定时夹具出手");
            FreezeCasts(s);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            var seed = seeds[foe.Id];
            seed.GetType().GetField("Stacks").SetValue(seed, 3);
            var first = TickFor(s, .5f);
            Check(!first.Any(x => x.Kind == "endless_blast" && x.Text.StartsWith("夷陵伏火")), "满三薪不立即双爆");
            var later = TickFor(s, 1.1f);
            Check(later.Count(x => x.Kind == "endless_blast" && x.Text.StartsWith("夷陵伏火")) == 2, "满三薪等一秒双爆");
        }
        {
            int[] levels = new int[9];
            var s = FixedBattle(js, db, template, 12, 2, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 12), "夷陵手动夹具出手");
            FreezeCasts(s);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            var seed = seeds[foe.Id];
            seed.GetType().GetField("Stacks").SetValue(seed, 3);
            s.SetEndlessFocus(foe.Position, 0);
            s.ClearEndlessFocus(true);
            var manual = TickFor(s, .45f);
            Check(manual.Count(x => x.Kind == "endless_blast" && x.Text.StartsWith("夷陵伏火")) == 2, "松手提前双爆");
        }
        // 陆逊甲：第三跳在同一时刻爆出主链最近三名宿主的真实位置。
        {
            var s = FixedBattle(js, db, template, 12, 1, new int[9]);
            FreezeCasts(s);
            var route = TestRoute();
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, route, 20f, 420f + i * 50f);
            Check(CastFixed(s, 12), "火烧连营夹具出手");
            var events = TickFor(s, 3.2f);
            var blasts = events.Where(x => x.Kind == "endless_blast" && x.Text == "连营").ToList();
            Check(blasts.Count == 3, "第三跳爆出三圈连营");
            Check(blasts.Select(x => x.OccurredAt).Distinct().Count() == 1, "三圈连营同一时刻");
        }
        // 甘宁：半血下续站，最多五站；铃只登记真实站点，不写目标 0。
        foreach (bool low in new[] { false, true })
        {
            var s = FixedBattle(js, db, template, 13, 0, new int[9]);
            var route = TestRoute();
            float health = low ? 49000f : 60000f;
            for (int i = 0; i < 5; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f).Health = health;
            Check(CastFixed(s, 13), "跳袭续站夹具出手 " + low);
            var events = TickFor(s, 1.6f);
            Check(events.Count(x => x.Kind == "endless_leap") == (low ? 5 : 3), "半血下续站并封顶五站 " + low);
        }
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 13, 0, levels);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f);
            Check(CastFixed(s, 13), "挂铃夹具出手");
            TickFor(s, 1.0f);
            var bells = GetPrivate(s, "ganBells") as IDictionary;
            Check(bells != null && !bells.Contains(0), "铃不写入目标 0");
        }
        // 甘宁甲：每站蓄层，不再是每站按序号增伤；无精锐时在末站集中兑现一次。
        {
            var s = FixedBattle(js, db, template, 13, 1, new int[9]);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f);
            Check(CastFixed(s, 13), "百骑蓄层夹具出手");
            var actions = GetPrivate(s, "endlessActions") as IList;
            var powers = new List<float>();
            foreach (object a in actions)
            {
                var t = a.GetType();
                if ((string)t.GetField("Label").GetValue(a) == "跳袭") powers.Add((float)t.GetField("Power").GetValue(a));
            }
            Check(powers.Count == 3 && powers.Distinct().Count() == 1, "每站蓄层不按序号抬高单站伤害");
            var events = TickFor(s, 1.4f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "百骑劫营") == 1, "无精锐末站集中兑现一次");
        }
        {
            var s = FixedBattle(js, db, template, 13, 1, new int[9]);
            var route = TestRoute();
            var elite = SpawnFixedDef(s, db, "elite", route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 440f);
            SpawnFixed(s, db, route, 100000f, 460f);
            s.SetEndlessFocus(elite.Position, 0);
            Check(CastFixed(s, 13), "百骑首个精锐夹具出手");
            var actions = GetPrivate(s, "endlessActions") as IList;
            int firstTarget = 0;
            foreach (object a in actions)
            {
                var t = a.GetType();
                if ((string)t.GetField("Label").GetValue(a) == "跳袭") { firstTarget = (int)t.GetField("TargetEnemyId").GetValue(a); break; }
            }
            Check(firstTarget == elite.Id, "精英位于首站");
            var events = TickFor(s, .4f);
            Check((int)GetPrivate(s, "ganAwCharge") == 1 && (bool)GetPrivate(s, "ganAwPaid"), "首个精锐在首站集中兑现一次");
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "百骑劫营") == 1, "首站集中兑现只有一次爆");
        }
        // 甘宁乙：无回营牌也能返程，沿途与起点留铃，按站点逆序连线截击。
        {
            var s = FixedBattle(js, db, template, 13, 2, new int[9]);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f);
            Check(CastFixed(s, 13), "锦帆夜袭夹具出手");
            var events = TickFor(s, 1.6f);
            Check(events.Count(x => x.Kind == "endless_leap" && x.Text == "铃响") == 4, "三站加起点各留一铃");
            Check(events.Count(x => x.Kind == "endless_land" && (x.Text == "回程" || x.Text == "回营")) == 4, "无回营牌也逆序返程");
            Check(events.Count(x => x.Kind == "endless_cut" && x.Text == "截江") == 3, "按逆序站点连线截击");
        }
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "宿主死亡位置夹具出手");
            FreezeCasts(s);
            var place = typeof(BattleSession).GetMethod("Place", BindingFlags.Static | BindingFlags.NonPublic);
            foe.Travelled += 120f; place.Invoke(null, new object[] { foe });
            float deathX = foe.Position.X, deathY = foe.Position.Y;
            InvokeEndlessHit(s, 0, foe, 1000000f, false, "cut");
            var events = TickFor(s, 3.3f);
            var burst = events.FirstOrDefault(x => x.Kind == "endless_shadowburst");
            Check(burst != null && Point2.Distance(burst.Position, new Point2(deathX, deathY)) < 2f, "无迁印时在宿主死亡位置结算");
        }
        {
            var s = FixedRoster(js, db, template, new[] { 9, 0 });
            s.Endless.Levels[9 * 9 + 7] = 1;
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 9), "迁印夹具出手");
            FreezeCasts(s);
            var next = SpawnFixed(s, db, TestRoute(), 100000f, 440f);
            InvokeEndlessHit(s, 0, foe, 1000000f, false, "cut");
            var events = TickFor(s, 2.2f);
            var burst = events.FirstOrDefault(x => x.Kind == "endless_shadowburst");
            Check(burst != null && Point2.Distance(burst.Position, next.Position) < 2f, "任意友军击杀宿主迁印一次到邻近目标");
        }
        Console.WriteLine("batch D checks passed=" + passed);
    }

    private static void CombinationChecks()
    {
        int count = 0;
        var draw = typeof(EndlessDraft).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int a = 0; a < 15; a++)
            for (int b = a + 1; b < 15; b++)
                for (int c = b + 1; c < 15; c++)
                    for (int d = c + 1; d < 15; d++)
                        for (int e = d + 1; e < 15; e++)
                        {
                            int[] team = { a, b, c, d, e };
                            var draft = new EndlessDraft(a * 31 + b * 17 + c * 7 + d + e, 15, 2);
                            draft.Roster.Clear();
                            var ids = new HashSet<string>();
                            for (int i = 0; i < 5; i++)
                            {
                                draft.Roster.Add(team[i]);
                                var def = EndlessRoster.Get(team[i]);
                                Check(def.Index == team[i], "组合定义下标 " + team[i]);
                                Check(ids.Add(def.Id), "组合定义唯一 " + def.Id);
                            }
                            Check(draft.Price == -1, "五人满编无价格");
                            var snap = draft.Capture();
                            Check(draft.HireNext() == -1 && SameState(draft, snap), "第六人拒绝不改状态");
                            draw.Invoke(draft, null);
                            Check(draft.Offers.Count == 3 && draft.Offers.Distinct().Count() == 3, "组合抽牌三张不同");
                            Check(draft.Offers.All(x => draft.Roster.Contains(x / 9) && draft.IsLegal(x)), "组合抽牌归属与合法");
                            count++;
                        }
        Check(count == 3003, "十五选五组合数 got=" + count);
        Console.WriteLine("combination checks passed=" + passed + " total=" + count);
    }

    private static object EndlessActionByLabel(BattleSession s, string label)
    {
        var list = GetPrivate(s, "endlessActions") as IList;
        if (list == null) return null;
        foreach (object a in list)
            if ((string)a.GetType().GetField("Label").GetValue(a) == label) return a;
        return null;
    }
    private static bool HasZhaoMark(BattleSession s, int enemyId)
    {
        var marks = GetPrivate(s, "zhaoMarks") as IDictionary;
        return marks != null && marks.Contains(enemyId);
    }
    private static List<object> EndlessActionsByLabel(BattleSession s, string label)
    {
        var list = new List<object>();
        var actions = GetPrivate(s, "endlessActions") as IList;
        if (actions == null) return list;
        foreach (object a in actions)
            if ((string)a.GetType().GetField("Label").GetValue(a) == label) list.Add(a);
        return list;
    }
    private static float ModifyEndlessPower(BattleSession s, object action, EnemyUnit e, float power)
    {
        var method = typeof(BattleSession).GetMethod("ModifyEndlessPower", BindingFlags.Instance | BindingFlags.NonPublic);
        return (float)method.Invoke(s, new object[] { action, e, power });
    }
    private static List<string> InFlightActions(BattleSession s)
    {
        var list = new List<string>();
        var actions = GetPrivate(s, "endlessActions") as IList;
        if (actions == null) return list;
        foreach (object a in actions)
        {
            var t = a.GetType();
            list.Add(t.GetField("Kind").GetValue(a) + ":" +
                ((float)t.GetField("Start").GetValue(a)).ToString("F3") + ":" +
                ((float)t.GetField("End").GetValue(a)).ToString("F3"));
        }
        return list;
    }
    private static void InFlightCheckpointChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        BattleSession original = null;
        for (int seed = 0; seed < 600 && original == null; seed++)
        {
            var candidate = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), seed, 15, 4);
            if (!candidate.HireEndlessOpening(0)) continue;
            if (!candidate.Endless.Offers.Contains(3) || !candidate.EndlessBuy(3)) continue;
            original = candidate;
        }
        Check(original != null, "找到满一阶倒卷的固定种子");
        original.Start();
        EndlessCheckpoint cp = null;
        for (int step = 0; step < 12000 && original.State == BattleState.Running; step++)
        {
            original.Tick(1f / 30f);
            original.DrainEvents();
            cp = original.LastCheckpoint;
            if (cp != null && original.Enemies.Count == 0 && InFlightActions(original).Any(x => x.StartsWith("back:")))
                break;
            cp = null;
        }
        Check(cp != null, "清波时捕获仍在途的倒卷动作");
        var expected = InFlightActions(original);
        var resumed = BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), cp);
        Check(resumed != null, "清波在途断点冷启可回放");
        Check(InFlightActions(resumed).SequenceEqual(expected), "冷启完整还原在途动作");
        for (int step = 0; step < 40; step++)
        {
            original.Tick(1f / 30f); resumed.Tick(1f / 30f);
            original.DrainEvents(); resumed.DrainEvents();
        }
        Check(resumed.EndlessDamage.SequenceEqual(original.EndlessDamage) &&
            resumed.DefeatedCount == original.DefeatedCount && resumed.CastleHealth == original.CastleHealth &&
            resumed.CurrentWave == original.CurrentWave, "在途动作结清后双方账目一致");
        Console.WriteLine("in-flight checkpoint passed: time=" + cp.Time.ToString("F2") + " actions=" + expected.Count);
    }

    private static void H00CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 关羽 k0/k1：固定宽度与长度只改几何。
        foreach (int card in new[] { 0, 1 })
        {
            float[] lengths = new float[2];
            float[] widths = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[card] = lv;
                var s = FixedBattle(js, db, template, 0, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 420f);
                Check(CastFixed(s, 0), "长虹横江夹具 " + card + " " + lv);
                var cut = EndlessActionByLabel(s, "横斩");
                var t = cut.GetType();
                var from = (Point2)t.GetField("From").GetValue(cut);
                var to = (Point2)t.GetField("To").GetValue(cut);
                lengths[lv] = Point2.Distance(from, to);
                widths[lv] = (float)t.GetField("Width").GetValue(cut);
            }
            if (card == 0) Check(lengths[1] > lengths[0] + 30f, "长虹延长远端");
            else Check(widths[1] > widths[0] + 20f, "横江加宽侧翼");
        }
        // 关羽 k3：回斩沿首刀路径倒放。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 0, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "倒卷夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Any(x => x.Kind == "endless_back" && x.Text == "倒卷"), "倒卷回斩生成");
        }
        // 关羽 k4：三破只缩短下一刀间隔，不再扩首刀命中数。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[4] = lv;
                var s = FixedBattle(js, db, template, 0, 0, levels);
                for (int i = 0; i < 3; i++) SpawnFixed(s, db, TestRoute(), 20f, 420f - i * 10f);
                Check(CastFixed(s, 0), "过关提速夹具 " + lv);
                TickFor(s, .6f);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[0];
            }
            Check(ready[1] < ready[0] - .2f, "三破缩短下一刀间隔");
        }
        // 关羽 k5：重甲/首领额外倍率，同血普通不享受。
        {
            float[] ratio = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[5] = lv;
                var s = FixedBattle(js, db, template, 0, 0, levels);
                var route = TestRoute();
                var normal = SpawnFixed(s, db, route, 100000f, 420f);
                var heavy = SpawnFixedDef(s, db, "elite", route, 100000f, 430f);
                Check(CastFixed(s, 0), "开山夹具 " + lv);
                var cut = EndlessActionByLabel(s, "横斩");
                float power = (float)cut.GetType().GetField("Power").GetValue(cut);
                ratio[lv] = ModifyEndlessPower(s, cut, heavy, power) / ModifyEndlessPower(s, cut, normal, power);
            }
            Check(Math.Abs(ratio[0] - 1f) < .01f && ratio[1] > 1.4f, "开山只加权重甲首领");
        }
        // 关羽 k6：刀尾一次余威震荡。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 0, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "余威夹具");
            var events = TickFor(s, .7f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "余威"), "余威刀尾震荡");
        }
        // 关羽 k7：低血目标斩旗，阈值两侧对照。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 0, 0, levels);
            var route = TestRoute();
            var low = SpawnFixed(s, db, route, 100000f, 420f);
            var high = SpawnFixed(s, db, route, 100000f, 430f);
            low.Health = 20000f; high.Health = 40000f;
            Check(CastFixed(s, 0), "斩旗夹具");
            var cut = EndlessActionByLabel(s, "横斩");
            float power = (float)cut.GetType().GetField("Power").GetValue(cut);
            Check(ModifyEndlessPower(s, cut, low, power) / ModifyEndlessPower(s, cut, high, power) > 1.9f, "斩旗只加倍低血");
        }
        // 关羽 k8：每段实际首个命中吃不移加成；第二人不再吃。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 0, 0, levels);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 410f);
            Check(CastFixed(s, 0), "不移夹具");
            var events = TickFor(s, .7f);
            var hits = events.Where(x => x.Kind == "hit" && x.HeroId == "guan_yu").ToList();
            Check(hits.Count >= 2 && hits[0].Amount > hits[1].Amount * 1.5, "不移只加首击");
        }
        // 关羽乙：只有一名高血首领时，双斩与刀气均出现且不依赖击杀。
        {
            var s = FixedBattle(js, db, template, 0, 2, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "单刀赴会夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Any(x => x.Kind == "endless_duel" && x.Text == "单刀"), "单刀交叉双斩可见");
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "刀气"), "单刀收势刀气不依赖击杀");
        }
    }

    private static void H01CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 赵云 k0/k1：银胆只延长前端，展翼只加宽枪路。
        foreach (int card in new[] { 0, 1 })
        {
            float[] lengths = new float[2];
            float[] widths = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[card] = lv;
                var s = FixedBattle(js, db, template, 1, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 1), "银胆展翼夹具 " + card + " " + lv);
                var sp = EndlessActionByLabel(s, "穿阵枪");
                var t = sp.GetType();
                var from = (Point2)t.GetField("From").GetValue(sp);
                var to = (Point2)t.GetField("To").GetValue(sp);
                lengths[lv] = Point2.Distance(from, to);
                widths[lv] = (float)t.GetField("Width").GetValue(sp);
            }
            if (card == 0) Check(lengths[1] > lengths[0] + 40f, "银胆延长枪线前端");
            else Check(widths[1] > widths[0] + 12f, "展翼加宽枪路两侧");
        }
        // 赵云 k2：疾风三档缩短间隔。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv == 0 ? 0 : 3;
                var s = FixedBattle(js, db, template, 1, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 1), "疾风夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[1];
            }
            Check(ready[1] < ready[0] - .15f, "疾风三档缩短施放间隔");
        }
        // 赵云 k3/k4：回马枪与留影分别为返刺和原线补影，不混为同一段。
        foreach (int card in new[] { 3, 4 })
        {
            int[] levels = new int[9]; levels[card] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 1), "回马留影夹具 " + card);
            var events = TickFor(s, 1.4f);
            if (card == 3) Check(events.Any(x => x.Kind == "endless_return" && x.Text == "回马枪"), "回马枪生成返刺");
            else Check(events.Any(x => x.Kind == "endless_echo" && x.Text == "留影"), "留影原线补一次");
        }
        // 赵云 k6：直刺末端不炸，探路折点才出一次游龙。
        foreach (bool probe in new[] { false, true })
        {
            int[] levels = new int[9]; levels[6] = 1;
            if (probe) levels[5] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, TestRoute(), 100000f, 500f + i * 10f);
            Check(CastFixed(s, 1), "游龙夹具 " + probe);
            var events = TickFor(s, 1.5f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "游龙") == (probe ? 1 : 0), "游龙只落真实折点 " + probe);
        }
        // 赵云 k7：破围给一次免费转向，不上首枪命中数，也不无限再转。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, TestRoute(), 100000f, 500f + i * 10f);
            Check(CastFixed(s, 1), "破围夹具");
            var events = TickFor(s, 1.4f);
            Check(events.Count(x => x.Kind == "endless_dash") == 1, "破围只给一次免费转向");
        }
        // 赵云 k8：返刺消耗同根枪印；dash 不额外消耗。
        {
            int[] levels = new int[9]; levels[3] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 1), "逆鳞返刺夹具");
            FreezeCasts(s);
            TickFor(s, .45f);
            Check(HasZhaoMark(s, foe.Id), "回马枪前已挂同根枪印");
            TickFor(s, .6f);
            Check(!HasZhaoMark(s, foe.Id), "返刺消耗同根枪印");
        }
        {
            int[] levels = new int[9]; levels[7] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            var route = TestRoute();
            var a = SpawnFixed(s, db, route, 100000f, 500f);
            var b = SpawnFixed(s, db, route, 100000f, 510f);
            SpawnFixed(s, db, route, 100000f, 520f);
            SpawnFixed(s, db, route, 100000f, 530f);
            Check(CastFixed(s, 1), "逆鳞 dash 夹具");
            FreezeCasts(s);
            var events = TickFor(s, 1.4f);
            Check(events.Any(e => e.Kind == "endless_zhao_mark") && !events.Any(e => e.Kind == "endless_zhao_mark_break"), "dash 不额外消耗枪印");
            Check(!HasZhaoMark(s, a.Id) && !HasZhaoMark(s, b.Id), "无返刺的 dash 结束后收回失效印");
        }
    }

    private static void H02CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 周瑜 k0 东风：只扩火圈半径。
        {
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 2, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 2), "东风夹具 " + lv);
                var fire = EndlessActionByLabel(s, "落火");
                radius[lv] = (float)fire.GetType().GetField("Radius").GetValue(fire);
            }
            Check(radius[1] > radius[0] + 15f, "东风扩大火圈半径");
        }
        // 周瑜 k1 余温：延长火场到期时间。
        {
            float[] duration = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 2, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                float t = s.Time;
                Check(CastFixed(s, 2), "余温夹具 " + lv);
                var fires = GetPrivate(s, "endlessFires") as IList;
                duration[lv] = (float)fires[0].GetType().GetField("End").GetValue(fires[0]) - t;
            }
            Check(duration[1] > duration[0] + .4f, "余温延长火场");
        }
        // 周瑜 k2 添薪：只核每跳灼烧增伤，并按通用阶位归一。
        {
            float[] dmg = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 2, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 2), "添薪夹具 " + lv);
                FreezeCasts(s);
                TickFor(s, .3f);
                var tick = TickFor(s, .2f);
                dmg[lv] = tick.Where(x => x.Kind == "hit" && x.TargetEnemyId == foe.Id).Select(x => x.Amount).DefaultIfEmpty(0f).First();
            }
            Check(dmg[1] / Math.Max(1f, dmg[0]) > 1.25f, "添薪增加每跳灼烧");
        }
        // 周瑜 k3 连营：两处火场之间的火带可烧到未被任一火圈覆盖的敌，带牌与否对照。
        foreach (bool band in new[] { false, true })
        {
            int[] levels = new int[9]; levels[3] = band ? 1 : 0;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            var route = new RouteDefinition { Id = "h02_band", Points = new List<Point2> { new Point2(600, 500), new Point2(900, 500) } };
            var foe = SpawnFixed(s, db, route, 100000f, 150f);
            s.SetEndlessFocus(new Point2(600f, 500f), 0); Check(CastFixed(s, 2), "连营一火 " + band);
            s.SetEndlessFocus(new Point2(900f, 500f), 0); Check(CastFixed(s, 2), "连营二火 " + band);
            FreezeCasts(s);
            TickFor(s, .3f);
            var tick = TickFor(s, .2f);
            Check(tick.Any(x => x.Kind == "hit" && x.TargetEnemyId == foe.Id) == band, "连营火带才烧到带外敌 " + band);
        }
        // 周瑜 k4 封江：灼烧给普通敌减速，首领抗性独立。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 2), "封江夹具");
            FreezeCasts(s);
            TickFor(s, .3f); TickFor(s, .2f);
            Check(foe.SlowUntil > s.Time && foe.SlowFactor < 1f, "封江灼烧挂减速");
        }
        // 周瑜 k5 炉心：固定时长内统计灼烧跳数，不只看冷却。
        {
            int[] count = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[5] = lv == 0 ? 0 : 3;
                var s = FixedBattle(js, db, template, 2, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 2), "炉心夹具 " + lv);
                FreezeCasts(s);
                var events = TickFor(s, 2f);
                count[lv] = events.Count(x => x.Kind == "hit" && x.TargetEnemyId == foe.Id);
            }
            Check(count[1] > count[0], "炉心提高固定时长跳数");
        }
        // 周瑜 k7 燎原：自然熄灭一次；第七处火场仍只保留六处。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 2), "燎原夹具");
            FreezeCasts(s);
            var events = TickFor(s, 3.9f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "燎原") == 1, "自然熄灭触发一次燎原");
            for (int i = 0; i < 6; i++) Check(CastFixed(s, 2), "第七处火场 " + i);
            var fires = GetPrivate(s, "endlessFires") as IList;
            Check(fires.Count == 6, "第七处火场淘汰旧场并封顶六处");
        }
        // 周瑜 k8 引炬：落火登记第二个持续火场。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 2), "引炬夹具");
            FreezeCasts(s);
            TickFor(s, .3f);
            var fires = GetPrivate(s, "endlessFires") as IList;
            Check(fires.Count == 2, "引炬登记第二个持续火场");
        }
        // 周瑜乙：单层 1.25、真实双火覆盖 2.0；火带不冒充第二火场。
        {
            var s = FixedBattle(js, db, template, 2, 2, new int[9]);
            var route = new RouteDefinition { Id = "h02_overlap", Points = new List<Point2> { new Point2(600, 500), new Point2(900, 500) } };
            var doubleFoe = SpawnFixed(s, db, route, 100000f, 0f);
            var singleFoe = SpawnFixed(s, db, route, 100000f, 220f);
            s.SetEndlessFocus(new Point2(600f, 500f), 0); Check(CastFixed(s, 2), "鏖兵一火");
            s.SetEndlessFocus(new Point2(700f, 500f), 0); Check(CastFixed(s, 2), "鏖兵二火");
            FreezeCasts(s);
            TickFor(s, .3f);
            var tick = TickFor(s, .2f);
            float two = tick.Where(x => x.Kind == "hit" && x.TargetEnemyId == doubleFoe.Id).Select(x => x.Amount).DefaultIfEmpty(0f).First();
            float one = tick.Where(x => x.Kind == "hit" && x.TargetEnemyId == singleFoe.Id).Select(x => x.Amount).DefaultIfEmpty(0f).First();
            Check(one > 0f && two > one * 1.3f, "赤壁鏖兵只有真实双火才进重叠档");
        }
    }

    private static void H03CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 张飞 k0 壮胆：只提高同样人数下的聚怒速度。
        {
            float[] rage = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv == 0 ? 0 : 3;
                var s = FixedBattle(js, db, template, 3, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                FreezeCasts(s);
                SetPrivate(s, "zhangFeiRage", 0f);
                TickFor(s, 1f);
                rage[lv] = (float)GetPrivate(s, "zhangFeiRage");
            }
            Check(rage[1] > rage[0] + .5f, "壮胆提高聚怒不拉兵");
        }
        // 张飞 k1 洪钟：同时扩大聚怒范围与吼圈。
        {
            float[] rage = new float[2];
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 3, 0, levels);
                var route = new RouteDefinition { Id = "h03_far", Points = new List<Point2> { new Point2(1000, 500), new Point2(1300, 500) } };
                SpawnFixed(s, db, route, 100000f, 200f);
                s.SetEndlessFocus(new Point2(1000f, 500f), 0);
                FreezeCasts(s);
                SetPrivate(s, "zhangFeiRage", 0f);
                TickFor(s, 2f);
                rage[lv] = (float)GetPrivate(s, "zhangFeiRage");
                SetPrivate(s, "zhangFeiRage", 6f);
                SetPrivate(s, "zhangFeiHoldAt", 0.01f);
                Check(CastFixed(s, 3), "洪钟吼圈夹具 " + lv);
                var roar = EndlessActionByLabel(s, "震吼");
                radius[lv] = (float)roar.GetType().GetField("Radius").GetValue(roar);
            }
            Check(rage[0] == 0f && rage[1] > 0f, "洪钟扩大聚怒范围");
            Check(radius[1] > radius[0] + 25f, "洪钟扩大吼圈");
        }
        // 张飞 k2 虎啸：吼伤逐级提高。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 3, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                SetPrivate(s, "zhangFeiRage", 6f);
                Check(CastFixed(s, 3), "虎啸夹具 " + lv);
                var roar = EndlessActionByLabel(s, "震吼");
                power[lv] = ModifyEndlessPower(s, roar, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "虎啸提高吼伤");
        }
        // 张飞 k4 碰撞：需要擒阵/甲提供真实相邻对，单人不得无条件加伤。
        {
            int[] levels = new int[9]; levels[3] = 1; levels[4] = 1;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            var route = HeroRoute(s, 1000f, 600f);
            SpawnFixed(s, db, route, 100000f, 900f);
            SpawnFixed(s, db, route, 100000f, 910f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "碰撞夹具");
            var events = TickFor(s, .8f);
            Check(events.Any(x => x.Kind == "endless_collide" && x.Text == "碰撞"), "真实聚兵对才碰撞");
        }
        // 张飞 k5/k6：震脚为副段一次，回音延迟一次。
        {
            int[] levels = new int[9]; levels[5] = 1; levels[6] = 1;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "震脚回音夹具");
            var events = TickFor(s, 1.1f);
            Check(events.Any(x => x.Kind == "endless_roar" && x.Text == "震脚"), "震脚生成副段");
            Check(events.Any(x => x.Kind == "endless_echo" && x.Text == "回音"), "回音延迟一次");
        }
        // 张飞 k7 裂地：两次原地圈改为有方向的震带。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "裂地夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_rift" && x.Text == "裂地") == 2, "裂地生成两条方向震带");
        }
        // 张飞 k8 催阵：命中精锐即返怒，一次动作只返一次。
        {
            float[] rage = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[8] = lv;
                var s = FixedBattle(js, db, template, 3, 0, levels);
                SpawnFixedDef(s, db, "elite", TestRoute(), 100000f, 500f);
                SetPrivate(s, "zhangFeiRage", 6f);
                Check(CastFixed(s, 3), "催阵夹具 " + lv);
                TickFor(s, .4f);
                rage[lv] = (float)GetPrivate(s, "zhangFeiRage");
            }
            Check(rage[1] > rage[0] + 1f, "催阵命中精锐返怒");
        }
    }

    private static void H04CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 马超 k0 飞蹄：同一冲程缩短动作时间，不改周期。
        {
            float[] duration = new float[2];
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 4, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 4), "飞蹄夹具 " + lv);
                var charge = EndlessActionByLabel(s, "逆冲");
                duration[lv] = (float)charge.GetType().GetField("End").GetValue(charge) -
                    (float)charge.GetType().GetField("Start").GetValue(charge);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[4];
            }
            Check(duration[1] < duration[0] - .01f, "飞蹄缩短同程冲撞时间");
            Check(Math.Abs(ready[1] - ready[0]) < .02f, "飞蹄不改五秒周期");
        }
        // 马超 k1 长驱：延长冲程。
        {
            float[] length = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 4, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 4), "长驱夹具 " + lv);
                var charge = EndlessActionByLabel(s, "逆冲");
                var t = charge.GetType();
                length[lv] = Point2.Distance((Point2)t.GetField("From").GetValue(charge), (Point2)t.GetField("To").GetValue(charge));
            }
            Check(length[1] > length[0] + 50f, "长驱延长冲程");
        }
        // 马超 k2 压阵：冲撞伤害逐级提高。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 4, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 4), "压阵夹具 " + lv);
                var charge = EndlessActionByLabel(s, "逆冲");
                power[lv] = ModifyEndlessPower(s, charge, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "压阵提高冲撞伤害");
        }
        // 马超 k3 并辔：两侧骑有独立身份，不再当主骑。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 4), "并辔夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_charge" && x.Text == "并辔") == 2, "并辔生成独立两侧骑");
        }
        // 马超 k4 踏浪：沿冲程分段震地，不是单点一响。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 4), "踏浪夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_tremor" && x.Text == "踏浪") == 3, "踏浪沿路三段");
        }
        // 马超 k5 援军：延迟跟骑，不再召援。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 4), "援军夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Any(x => x.Kind == "endless_charge" && x.Text == "援军"), "援军延迟跟骑");
        }
        // 马超 k6 回辔：仅主程触发一次半返。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 4), "回辔夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_charge" && x.Text == "回辔") == 1, "回辔只主程半返一次");
        }
        // 马超 k7 折戟：只破终点范围，不沿整条冲线撒甲。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 4, 0, levels);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 500f);
            var armored = SpawnFixedDef(s, db, "elite", route, 100000f, 380f);
            var far = SpawnFixedDef(s, db, "elite", route, 100000f, 100f);
            Check(CastFixed(s, 4), "折戟夹具");
            TickFor(s, .7f);
            Check(armored.ArmorBreakUntil > s.Time, "折戟破终点重甲");
            Check(far.ArmorBreakUntil <= s.Time, "折戟不破远处重甲");
        }
    }

    private static void H05CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 黄忠 k0 开弓：拉弦缩短下一发间隔。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv == 0 ? 0 : 3;
                var s = FixedBattle(js, db, template, 5, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 5), "开弓夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[5];
            }
            Check(ready[1] < ready[0] - .2f, "开弓缩短拉弦间隔");
        }
        // 黄忠 k1 铁镞：逐级增加箭伤，按通用阶位归一。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 5, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 5), "铁镞夹具 " + lv);
                var arrow = EndlessActionByLabel(s, "重箭");
                power[lv] = ModifyEndlessPower(s, arrow, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "铁镞提高箭伤");
        }
        // 黄忠 k2 望楼：延长射线端。
        {
            float[] length = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 5, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 5), "望楼夹具 " + lv);
                var arrow = EndlessActionByLabel(s, "重箭");
                var t = arrow.GetType();
                length[lv] = Point2.Distance((Point2)t.GetField("From").GetValue(arrow), (Point2)t.GetField("To").GetValue(arrow));
            }
            Check(length[1] > length[0] + 50f, "望楼延长射线");
        }
        // 黄忠 k4 逐日：远距箭伤提高，近距不提高。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            var route = RayRoute(s, 1000f);
            var far = SpawnFixed(s, db, route, 100000f, 500f);
            var near = SpawnFixed(s, db, route, 100000f, 100f);
            Check(CastFixed(s, 5), "逐日夹具");
            var arrow = EndlessActionByLabel(s, "重箭");
            Check(ModifyEndlessPower(s, arrow, far, 100f) > ModifyEndlessPower(s, arrow, near, 100f) + 30f, "逐日只提高远距箭伤");
        }
        // 黄忠 k5 蓄弦：只有满弓才追加专属蓄爆。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 5), "蓄弦一箭"); Check(CastFixed(s, 5), "蓄弦二箭"); Check(CastFixed(s, 5), "蓄弦三箭");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "蓄弦") == 1, "只有满弓追加一次蓄弦爆");
        }
        // 黄忠 k6 连珠：普通重箭也派生一支连珠，不重复派生。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 5), "连珠夹具");
            var events = TickFor(s, 1.0f);
            Check(events.Count(x => x.Kind == "endless_arrow" && x.Text == "连珠") == 1, "重箭派生一支连珠");
        }
        // 黄忠 k7 分翎：左右各一箭，归群时两支折向同一焦点。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 5), "分翎夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Count(x => x.Kind == "endless_arrow" && x.Text == "分翎") == 2, "分翎左右各一箭");
        }
        {
            int[] levels = new int[9]; levels[7] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 5), "分翎归群夹具");
            TickFor(s, .4f);
            var wings = EndlessActionsByLabel(s, "分翎");
            Check(wings.Count == 2, "分翎归群仍两支");
            var a = (Point2)wings[0].GetType().GetField("To").GetValue(wings[0]);
            var b = (Point2)wings[1].GetType().GetField("To").GetValue(wings[1]);
            Check(Point2.Distance(a, b) < 2f, "归群让两支分翎折向同一焦点");
        }
        // 黄忠 k8 归群：连珠改选普通目标，不再取绝对低血。
        foreach (bool group in new[] { false, true })
        {
            int[] levels = new int[9]; levels[6] = 1; if (group) levels[8] = 1;
            var s = FixedBattle(js, db, template, 5, 0, levels);
            var route = TestRoute();
            var front = SpawnFixed(s, db, route, 100000f, 500f);
            var low = SpawnFixed(s, db, route, 100000f, 400f);
            low.Health = 10000f;
            Check(CastFixed(s, 5), "连珠归群夹具 " + group);
            TickFor(s, .4f);
            var lian = EndlessActionByLabel(s, "连珠");
            var lfrom = (Point2)lian.GetType().GetField("From").GetValue(lian);
            var lto = (Point2)lian.GetType().GetField("To").GetValue(lian);
            float ldist = Point2.Distance(lfrom, lto);
            float frontDist = Point2.Distance(lfrom, front.Position);
            float lowDist = Point2.Distance(lfrom, low.Position);
            Check(group ? Math.Abs(ldist - 1.15f * frontDist) < 8f : Math.Abs(ldist - 1.15f * lowDist) < 8f,
                "归群改变连珠目标 " + group);
        }
    }

    private static void H06CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 张辽 k0 斥候：扩大目标搜索半径，不只是加扇圈。
        {
            bool[] canCast = new bool[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 6, 0, levels);
                SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 420f);
                canCast[lv] = CastFixed(s, 6);
            }
            Check(!canCast[0] && canCast[1], "斥候扩大搜索半径");
        }
        // 张辽 k1 夺先：缩短正常挂旗周期。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 6, 0, levels);
                SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
                Check(CastFixed(s, 6), "夺先夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[6];
            }
            Check(ready[1] < ready[0] - .15f, "夺先缩短周期");
        }
        // 张辽 k2 断后：只强化扇斩。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 6, 0, levels);
                var foe = SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
                Check(CastFixed(s, 6), "断后夹具 " + lv);
                var fan = EndlessActionByLabel(s, "扇斩");
                power[lv] = ModifyEndlessPower(s, fan, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "断后提高扇斩");
        }
        // 张辽 k3 袭营：独立伏击一次。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 6, 0, levels);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            Check(CastFixed(s, 6), "袭营夹具");
            var events = TickFor(s, 1.2f);
            Check(events.Any(x => x.Kind == "endless_blast" && x.Text == "袭营"), "袭营独立伏击");
        }
        // 张辽 k4 破鼓：蓄力者 1.9，非蓄力精锐 1.45，分开计。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 6, 0, levels);
            var route = RayRoute(s, 600f);
            var charged = SpawnFixedDef(s, db, "elite", route, 100000f, 380f);
            var calm = SpawnFixedDef(s, db, "elite", route, 100000f, 390f);
            charged.WarningUntil = s.Time + 5f;
            Check(CastFixed(s, 6), "破鼓夹具");
            var fan = EndlessActionByLabel(s, "扇斩");
            Check(ModifyEndlessPower(s, fan, charged, 100f) > ModifyEndlessPower(s, fan, calm, 100f) + 20f, "破鼓分开蓄力与精锐倍率");
        }
        // 张辽 k5 威名：击破即缩下一轮，有限根链。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[5] = lv;
                var s = FixedBattle(js, db, template, 6, 0, levels);
                SpawnFixed(s, db, RayRoute(s, 600f), 20f, 380f);
                Check(CastFixed(s, 6), "威名夹具 " + lv);
                TickFor(s, .9f);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[6];
            }
            Check(ready[1] < ready[0] - .5f, "击破缩短下一轮");
        }
        // 张辽 k7 分兵：左右各一扇，不冒充主扇。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 6, 0, levels);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            Check(CastFixed(s, 6), "分兵夹具");
            var events = TickFor(s, 1.4f);
            Check(events.Count(x => x.Kind == "endless_fan" && x.Text == "分兵") == 2, "分兵左右各一扇");
        }
        // 张辽 k8 乱阵：末击扫队首。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 6, 0, levels);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            Check(CastFixed(s, 6), "乱阵夹具");
            var events = TickFor(s, 1.4f);
            Check(events.Any(x => x.Kind == "endless_slash" && x.Text == "乱阵"), "乱阵末击扫队首");
        }
    }

    private static void H07CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 典韦 k0 虎卫：近战判定与蓄层圈一起扩大。
        {
            int[] stack = new int[2];
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 7, 0, levels);
                SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 200f);
                FreezeCasts(s);
                SetPrivate(s, "dianStacks", 0);
                TickFor(s, .2f);
                stack[lv] = (int)GetPrivate(s, "dianStacks");
                SetPrivate(s, "dianStacks", 6);
                Check(CastFixed(s, 7), "虎卫夹具 " + lv);
                var spin = EndlessActionByLabel(s, "双戟");
                radius[lv] = (float)spin.GetType().GetField("Radius").GetValue(spin);
            }
            Check(stack[0] == 0 && stack[1] > 0, "虎卫扩大蓄层圈");
            Check(radius[1] > radius[0] + 20f, "虎卫扩大近战圈");
        }
        // 典韦 k2 铁腕：只提高戟伤，不冒充咬定。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 7, 0, levels);
                var foe = SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 200f);
                Check(CastFixed(s, 7), "铁腕夹具 " + lv);
                var spin = EndlessActionByLabel(s, "近战");
                power[lv] = ModifyEndlessPower(s, spin, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "铁腕提高戟伤");
        }
        // 典韦 k4 恶风：外圈戟风。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 7, 0, levels);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 200f);
            Check(CastFixed(s, 7), "恶风夹具");
            var events = TickFor(s, .6f);
            Check(events.Any(x => x.Kind == "endless_spin" && x.Text == "恶风"), "恶风外圈生成");
        }
        // 典韦 k5 磨盘：第三主手才转，不再第 0 次即转。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 7, 0, levels);
            SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 200f);
            s.EndlessCasts[7] = 2;
            Check(CastFixed(s, 7), "磨盘夹具");
            var events = TickFor(s, .6f);
            Check(events.Any(x => x.Kind == "endless_spin" && x.Text == "磨盘"), "第三主手施放磨盘");
            s.EndlessCasts[7] = 1;
            Check(CastFixed(s, 7), "磨盘提前夹具");
            var early = TickFor(s, .6f);
            Check(!early.Any(x => x.Kind == "endless_spin" && x.Text == "磨盘"), "非第三主手不磨盘");
        }
        // 典韦 k6 死守：少敌保层，不再少敌增伤。
        {
            int[] stack = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[6] = lv;
                var s = FixedBattle(js, db, template, 7, 0, levels);
                FreezeCasts(s);
                var route = HeroRoute(s, 1000f, 600f);
                SpawnFixed(s, db, route, 100000f, 850f);
                SpawnFixed(s, db, route, 100000f, 875f);
                SetPrivate(s, "dianStacks", 6);
                TickFor(s, 2f);
                stack[lv] = (int)GetPrivate(s, "dianStacks");
            }
            Check(stack[0] < 5 && stack[1] == 6, "死守少敌保层");
        }
    }

    private static void H08CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        var release = typeof(BattleSession).GetMethod("ReleaseXiahou", BindingFlags.Instance | BindingFlags.NonPublic);
        // 夏侯惇 k0 前哨：警戒线提前，越线才计。
        {
            int[] charges = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 8, 0, levels);
                FreezeCasts(s);
                SpawnFixed(s, db, TestRoute(), 100000f, 360f);
                TickFor(s, .1f);
                charges[lv] = (int)GetPrivate(s, "xiahouCharges");
            }
            Check(charges[0] == 0 && charges[1] > 0, "前哨提前警戒线");
        }
        // 夏侯惇 k1 余怒：释放后保留 1/2/3 格。
        for (int lv = 1; lv <= 3; lv++)
        {
            int[] levels = new int[9]; levels[1] = lv;
            var s = FixedBattle(js, db, template, 8, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 6 });
            Check((int)GetPrivate(s, "xiahouCharges") == lv, "余怒保留格数 " + lv);
        }
        // 夏侯惇 k2 铁肩：提高震伤。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 8, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                release.Invoke(s, new object[] { 6 });
                var wave = EndlessActionByLabel(s, "回潮反击");
                power[lv] = ModifyEndlessPower(s, wave, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "铁肩提高震伤");
        }
        // 夏侯惇 k3 逆浪：主波后补一次逆浪，不重复副击。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 8, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 6 });
            var events = TickFor(s, 1.1f);
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "逆浪"), "逆浪副波生成");
        }
        // 夏侯惇 k4 列阵：主波只留盾，不等同于立刻补伤害圈。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 8, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 6 });
            TickFor(s, .3f);
            Check((float)GetPrivate(s, "xiahouShieldUntil") > s.Time, "列阵留下盾");
        }
        // 夏侯惇 k5 反潮：盾内新批越线才回震一次，并补反向波。
        {
            int[] levels = new int[9]; levels[4] = 1; levels[5] = 1;
            var s = FixedBattle(js, db, template, 8, 0, levels);
            FreezeCasts(s);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 6 });
            TickFor(s, .3f);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            var events = TickFor(s, .4f);
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "反潮"), "盾内新批补反潮");
        }
        // 夏侯惇 k6 藏锋：满蓄释放 1.35 倍。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[6] = lv;
                var s = FixedBattle(js, db, template, 8, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                release.Invoke(s, new object[] { 6 });
                power[lv] = (float)EndlessActionByLabel(s, "回潮反击").GetType().GetField("Power").GetValue(EndlessActionByLabel(s, "回潮反击"));
            }
            Check(power[1] > power[0] * 1.25f, "藏锋满蓄释放加倍");
        }
        // 夏侯惇 k7 怒目：先择精锐强敌，并记名。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 8, 0, levels);
            var route = RayRoute(s, 700f);
            var elite = SpawnFixedDef(s, db, "elite", route, 100000f, 380f);
            SpawnFixed(s, db, route, 100000f, 600f);
            release.Invoke(s, new object[] { 6 });
            Check((int)GetPrivate(s, "xiahouMarkId") == elite.Id, "怒目先择精锐");
        }
        // 夏侯惇 k8 索敌：追砸锁定目标，乙另加余震。
        foreach (int awk in new[] { 0, 2 })
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 8, awk, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 9 });
            var events = TickFor(s, 1.1f);
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "索敌"), "索敌追砸 " + awk);
            if (awk == 2) Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "余震"), "独眼乙追砸余震");
        }
    }

    private static void H09CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 司马懿 k0 鹰视：选区边缘可提前锁定，无候选时才全图回退。
        {
            int[] target = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 9, 0, levels);
                var route = TestRoute();
                var far = SpawnFixed(s, db, route, 100000f, 100f);
                var near = SpawnFixed(s, db, route, 100000f, 370f);
                Check(CastFixed(s, 9), "鹰视夹具 " + lv);
                var events = s.DrainEvents();
                var mark = events.FirstOrDefault(x => x.Kind == "endless_shadow");
                target[lv] = mark == null ? 0 : mark.TargetEnemyId;
                if (lv == 0) Check(target[0] == far.Id, "无候选时全图回退");
                if (lv == 1) Check(target[1] == near.Id, "鹰视在选区边缘接管目标");
            }
            Check(target[1] > 0 && target[1] != target[0], "鹰视改变选区目标");
        }
        // 司马懿 k1 早谋：缩短挂印周期。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 9, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 9), "早谋夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[9];
            }
            Check(ready[1] < ready[0] - .2f, "早谋缩短周期");
        }
        // 司马懿 k2 深算：提高影印基础暗击，记录比例不变。
        {
            float[] mark = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 9, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 9), "深算夹具 " + lv);
                var list = GetPrivate(s, "endlessShadows") as IList;
                mark[lv] = (float)list[0].GetType().GetField("Base").GetValue(list[0]);
            }
            Check(mark[1] > mark[0] * 1.2f, "深算提高基础暗击");
        }
        // 司马懿 k5 收网：结算圈扩大。
        {
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[5] = lv;
                var s = FixedBattle(js, db, template, 9, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 9), "收网夹具 " + lv);
                FreezeCasts(s);
                var events = TickFor(s, 3.2f);
                var burst = events.FirstOrDefault(x => x.Kind == "endless_shadowburst" && x.Text == "影印结算");
                radius[lv] = burst == null ? 0f : burst.SkillRange;
            }
            Check(radius[1] > radius[0] + 30f, "收网扩大结算圈");
        }
        // 司马懿 k6 伏笔：额外登记一枚副印，副印不寄生主印次数。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 9, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SpawnFixed(s, db, TestRoute(), 100000f, 520f);
            Check(CastFixed(s, 9), "伏笔夹具");
            var list = GetPrivate(s, "endlessShadows") as IList;
            Check(list.Count == 2, "伏笔登记副印");
        }
        // 司马懿 k8 连坐：副印结算再溅射一次，不再新增记账。
        {
            int[] levels = new int[9]; levels[6] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 9, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SpawnFixed(s, db, TestRoute(), 100000f, 520f);
            Check(CastFixed(s, 9), "连坐夹具");
            FreezeCasts(s);
            var events = TickFor(s, 3.2f);
            Check(events.Any(x => x.Kind == "endless_shadowburst" && x.Text == "连坐"), "副印连坐溅射");
        }
        // 司马懿乙：只由主印结算产生两处副印。
        {
            var s = FixedBattle(js, db, template, 9, 2, new int[9]);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 500f + i * 20f);
            Check(CastFixed(s, 9), "十面埋伏夹具");
            FreezeCasts(s);
            var events = TickFor(s, 3.2f);
            Check(events.Count(x => x.Kind == "endless_shadowburst" && x.Text == "埋伏") == 2, "主印只生两处副印");
        }
    }

    private static void H10CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 郭嘉 k0 寒潮：扩大寒风圈。
        {
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 10, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 10), "寒潮夹具 " + lv);
                var wave = EndlessActionByLabel(s, "寒风");
                radius[lv] = (float)wave.GetType().GetField("Radius").GetValue(wave);
            }
            Check(radius[1] > radius[0] + 20f, "寒潮扩大寒风圈");
        }
        // 郭嘉 k1 凝露：延长霜痕存活，不改冻结时长。
        foreach (bool dew in new[] { false, true })
        {
            int[] levels = new int[9]; levels[1] = dew ? 1 : 0;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            FreezeCasts(s);
            InvokeAddFrost(s, foe, false);
            TickFor(s, 3.2f);
            var frost = GetPrivate(s, "endlessFrost") as IDictionary;
            Check(frost.Contains(foe.Id) == dew, "凝露延长霜痕 " + dew);
        }
        // 郭嘉 k2 寒针：只提高碎冰伤害，不影响冻结。
        {
            float[] dmg = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 10, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                FreezeCasts(s);
                InvokeAddFrost(s, foe, true); InvokeAddFrost(s, foe, true);
                var events = TickFor(s, 1.2f);
                dmg[lv] = events.Where(x => x.Kind == "hit" && x.HeroId == "guo_jia").Select(x => x.Amount).DefaultIfEmpty(0f).First();
            }
            Check(dmg[1] / Math.Max(1f, dmg[0]) > 1.25f, "寒针提高碎冰伤害");
        }
        // 郭嘉 k3 冬营：落霜后留下驻留霜地，后入者继续受霜。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 10), "冬营夹具");
            FreezeCasts(s);
            var fields = GetPrivate(s, "endlessFrostFields") as IList;
            Check(fields.Count == 1, "冬营登记驻留霜地");
            var late = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            TickFor(s, .8f);
            var frost = GetPrivate(s, "endlessFrost") as IDictionary;
            Check(frost.Contains(late.Id), "冬营后入者受霜");
        }
        // 郭嘉 k4 白雾：寒风圈内普通敌挂减速。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 10), "白雾夹具");
            Check(foe.SlowUntil > s.Time && foe.SlowFactor < 1f, "白雾减速");
        }
        // 郭嘉 k5 封路：碎冰给邻敌补一层霜，不无限连锁冻结。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var route = TestRoute();
            var host = SpawnFixed(s, db, route, 100000f, 500f);
            var neighbor = SpawnFixed(s, db, route, 100000f, 520f);
            FreezeCasts(s);
            InvokeAddFrost(s, host, true); InvokeAddFrost(s, host, true);
            TickFor(s, 1.2f);
            var frost = GetPrivate(s, "endlessFrost") as IDictionary;
            Check(frost.Contains(neighbor.Id), "封路碎冰给邻敌补霜");
        }
        // 郭嘉 k6 裂玉：冻结时带纹，碎冰消费裂纹。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            FreezeCasts(s);
            InvokeAddFrost(s, foe, false); InvokeAddFrost(s, foe, false);
            var frost = GetPrivate(s, "endlessFrost") as IDictionary;
            var f = frost[foe.Id];
            Check((bool)f.GetType().GetField("Cracked").GetValue(f), "裂玉冻结附纹");
        }
        // 郭嘉 k7 雪崩：碎冰圈扩大。
        {
            float[] radius = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[7] = lv;
                var s = FixedBattle(js, db, template, 10, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                FreezeCasts(s);
                InvokeAddFrost(s, foe, true); InvokeAddFrost(s, foe, true);
                var events = TickFor(s, 1.2f);
                var burst = events.FirstOrDefault(x => x.Kind == "endless_shatter");
                radius[lv] = burst == null ? 0f : burst.SkillRange;
            }
            Check(radius[1] > radius[0] + 30f, "雪崩扩大碎冰圈");
        }
        // 郭嘉 k8 霜刃：寒风后追加后排穿刺。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 10, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 10), "霜刃夹具");
            var events = TickFor(s, .6f);
            Check(events.Any(x => x.Kind == "endless_frost" && x.Text == "霜刃"), "霜刃后排穿刺");
        }
    }

    private static void H11CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 孙策 k0/k1：扬帆延长冲程，虎步加宽路径。
        foreach (int card in new[] { 0, 1 })
        {
            float[] length = new float[2];
            float[] width = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[card] = lv;
                var s = FixedBattle(js, db, template, 11, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 11), "扬帆虎步夹具 " + card + " " + lv);
                var rush = EndlessActionByLabel(s, "冲阵");
                var t = rush.GetType();
                length[lv] = Point2.Distance((Point2)t.GetField("From").GetValue(rush), (Point2)t.GetField("To").GetValue(rush));
                width[lv] = (float)t.GetField("Width").GetValue(rush);
            }
            if (card == 0) Check(length[1] > length[0] + 40f, "扬帆延长冲程");
            else Check(width[1] > width[0] + 15f, "虎步加宽冲线");
        }
        // 孙策 k2 铁舷：只强化落地段，不强化冲线。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv; levels[5] = 1;
                var s = FixedBattle(js, db, template, 11, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 11), "铁舷夹具 " + lv);
                var land = EndlessActionByLabel(s, "急停");
                power[lv] = ModifyEndlessPower(s, land, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "铁舷提高落地段");
        }
        // 孙策 k3 裹阵：携带容量由 1 扩到 4。
        {
            int[] moved = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[3] = lv;
                var s = FixedBattle(js, db, template, 11, 0, levels);
                Point2 hp = s.Heroes[0].Position;
                var route = RayRoute(s, 1200f);
                s.SetEndlessFocus(new Point2(hp.X + 700f, hp.Y), 0);
                SpawnFixed(s, db, route, 100000f, 700f);
                var candidates = new List<EnemyUnit>();
                for (int i = 0; i < 4; i++) candidates.Add(SpawnFixed(s, db, route, 100000f, 200f + i * 100f));
                for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 990f + i * 15f);
                var before = candidates.ConvertAll(x => x.Travelled);
                Check(CastFixed(s, 11), "裹阵夹具 " + lv);
                for (int i = 0; i < candidates.Count; i++)
                    if (Math.Abs(candidates[i].Travelled - before[i]) > 1f) moved[lv]++;
            }
            Check(moved[0] == 1 && moved[1] == 4, "裹阵把携兵容量扩到四人");
        }
        // 孙策 k4 迎头：真实迎头配对才产生爆炸。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 11, 0, levels);
            Point2 hp = s.Heroes[0].Position;
            var route = RayRoute(s, 1200f);
            s.SetEndlessFocus(new Point2(hp.X + 700f, hp.Y), 0);
            SpawnFixed(s, db, route, 100000f, 700f);
            SpawnFixed(s, db, route, 100000f, 450f);
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 990f + i * 15f);
            Check(CastFixed(s, 11), "迎头夹具");
            var events = TickFor(s, .8f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "迎头") == 1, "真实配对才迎头爆");
        }
        // 孙策 k5/k6/k8：急停终点圈、霸王枪最强目标、定鼎破甲。
        {
            int[] levels = new int[9]; levels[5] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 11, 0, levels);
            Point2 hp = s.Heroes[0].Position;
            var route = RayRoute(s, 1200f);
            s.SetEndlessFocus(new Point2(hp.X + 700f, hp.Y), 0);
            SpawnFixed(s, db, route, 100000f, 700f);
            var endFoe = SpawnFixed(s, db, route, 100000f, 1020f);
            Check(CastFixed(s, 11), "急停定鼎夹具");
            var events = TickFor(s, .8f);
            Check(events.Any(x => x.Kind == "endless_land" && x.Text == "急停"), "急停终点圈");
            Check(events.Any(x => x.Kind == "endless_land" && x.Text == "定鼎"), "定鼎重落圈");
            Check(endFoe.ArmorBreakUntil > s.Time, "定鼎终点破甲");
        }
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 11, 0, levels);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 520f);
            Check(CastFixed(s, 11), "霸王枪夹具");
            var events = TickFor(s, .8f);
            Check(events.Any(x => x.Kind == "endless_rush" && x.Text == "霸王枪"), "普通霸王枪只刺最强敌");
        }
    }

    private static void H12CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 陆逊 k0 火引：传火跳距逐级扩大，边缘敌人从跳不到到跳到。
        foreach (bool reach in new[] { false, true })
        {
            int[] levels = new int[9]; levels[0] = reach ? 1 : 0;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            FreezeCasts(s);
            var route = RayRoute(s, 700f);
            var host = SpawnFixed(s, db, route, 100000f, 300f);
            host.Health = 10f;
            var next = SpawnFixed(s, db, route, 100000f, 500f);
            Check(CastFixed(s, 12), "火引夹具 " + reach);
            FreezeCasts(s);
            InvokeEndlessHit(s, 12, host, 1000000f, false, "test");
            TickFor(s, .5f);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            Check(seeds.Contains(next.Id) == reach, "火引扩大跳距 " + reach);
        }
        // 陆逊 k1 飞星：缩短实际传火跳的等待。
        {
            float[] delay = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 12, 0, levels);
                FreezeCasts(s);
                var route = RayRoute(s, 700f);
                var host = SpawnFixed(s, db, route, 100000f, 300f);
                host.Health = 10f;
                SpawnFixed(s, db, route, 100000f, 400f);
                Check(CastFixed(s, 12), "飞星夹具 " + lv);
                FreezeCasts(s);
                InvokeEndlessHit(s, 12, host, 1000000f, false, "test");
                var jumps = GetPrivate(s, "endlessSeedJumps") as IList;
                delay[lv] = jumps.Count == 0 ? 0f : (float)jumps[0].GetType().GetField("When").GetValue(jumps[0]) - s.Time;
            }
            Check(delay[1] > 0f && delay[1] < delay[0] - .02f, "飞星缩短实际传火延迟");
        }
        // 陆逊 k2 续薪：延长火种到期时间。
        {
            float[] end = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 12, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                float t = s.Time;
                Check(CastFixed(s, 12), "续薪夹具 " + lv);
                var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
                foreach (DictionaryEntry se in seeds) { end[lv] = (float)se.Value.GetType().GetField("End").GetValue(se.Value) - t; break; }
            }
            Check(end[1] > end[0] + .5f, "续薪延长火种");
        }
        // 陆逊 k3 接炬：跳数上限由四扩到五。
        foreach (bool relay in new[] { false, true })
        {
            int[] levels = new int[9]; levels[3] = relay ? 1 : 0;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            FreezeCasts(s);
            var route = RayRoute(s, 700f);
            var host = SpawnFixed(s, db, route, 100000f, 300f);
            host.Health = 10f;
            var next = SpawnFixed(s, db, route, 100000f, 400f);
            Check(CastFixed(s, 12), "接炬夹具 " + relay);
            FreezeCasts(s);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            seeds[host.Id].GetType().GetField("Jumps").SetValue(seeds[host.Id], 4);
            InvokeEndlessHit(s, 12, host, 1000000f, false, "test");
            TickFor(s, .5f);
            Check(seeds.Contains(next.Id) == relay, "接炬扩展跳数 " + relay);
        }
        // 陆逊 k4 择木：范围内优先残血，不再只跳最近。
        foreach (bool pick in new[] { false, true })
        {
            int[] levels = new int[9]; levels[4] = pick ? 1 : 0;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            FreezeCasts(s);
            var route = RayRoute(s, 700f);
            var host = SpawnFixed(s, db, route, 100000f, 300f);
            host.Health = 10f;
            var near = SpawnFixed(s, db, route, 100000f, 400f);
            var low = SpawnFixed(s, db, route, 100000f, 450f);
            low.Health = 10000f;
            Check(CastFixed(s, 12), "择木夹具 " + pick);
            FreezeCasts(s);
            InvokeEndlessHit(s, 12, host, 1000000f, false, "test");
            TickFor(s, .6f);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            Check(pick ? seeds.Contains(low.Id) : seeds.Contains(near.Id), "择木选残血 " + pick);
        }
        // 陆逊 k5 分灯：施放时额外登记一枚副火种。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SpawnFixed(s, db, TestRoute(), 100000f, 520f);
            Check(CastFixed(s, 12), "分灯夹具");
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            Check(seeds.Count == 2, "分灯登记副火种");
        }
        // 陆逊 k7 候风：到期后延迟一秒进增伤窗口并扩大圈。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 12, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 12), "候风夹具");
            FreezeCasts(s);
            var seeds = GetPrivate(s, "endlessSeeds") as IDictionary;
            seeds[foe.Id].GetType().GetField("End").SetValue(seeds[foe.Id], s.Time + .01f);
            var first = TickFor(s, .5f);
            Check(!first.Any(x => x.Kind == "endless_blast" && x.Text == "候风"), "候风不立即爆");
            var later = TickFor(s, .8f);
            Check(later.Any(x => x.Kind == "endless_blast" && x.Text == "候风"), "候风延迟进增伤窗口");
        }
    }

    private static void H13CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 甘宁 k0 夜航：扩大逐站跳距，边缘敌人从跳不到到跳到。
        {
            int[] leap = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 13, 0, levels);
                Point2 focus = new Point2(1000f, 500f);
                s.SetEndlessFocus(focus, 0);
                var route = new RouteDefinition { Id = "h13_range", Points = new List<Point2> { focus, new Point2(1600f, 500f) } };
                SpawnFixed(s, db, route, 100000f, 560f);
                Check(CastFixed(s, 13), "夜航夹具 " + lv);
                leap[lv] = EndlessActionsByLabel(s, "跳袭").Count;
            }
            Check(leap[0] == 0 && leap[1] > 0, "夜航扩大跳距");
        }
        // 甘宁 k1 短兵：袭营伤害逐级提高。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 13, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 13), "短兵夹具 " + lv);
                var hit = EndlessActionByLabel(s, "跳袭");
                power[lv] = ModifyEndlessPower(s, hit, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "短兵提高跳袭伤害");
        }
        // 甘宁 k2 游侠：缩短逐轮周期。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[2] = lv == 0 ? 0 : 3;
                var s = FixedBattle(js, db, template, 13, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 13), "游侠夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[13];
            }
            Check(ready[1] < ready[0] - .5f, "游侠缩短周期");
        }
        // 甘宁 k3 探营：范围内优先残兵。
        foreach (bool scout in new[] { false, true })
        {
            int[] levels = new int[9]; levels[3] = scout ? 1 : 0;
            var s = FixedBattle(js, db, template, 13, 0, levels);
            Point2 focus = new Point2(1000f, 500f);
            s.SetEndlessFocus(focus, 0);
            var route = new RouteDefinition { Id = "h13_scout", Points = new List<Point2> { focus, new Point2(1700f, 500f) } };
            var near = SpawnFixed(s, db, route, 100000f, 490f);
            var low = SpawnFixed(s, db, route, 100000f, 510f);
            low.Health = 10000f;
            Check(CastFixed(s, 13), "探营夹具 " + scout);
            var leaps = EndlessActionsByLabel(s, "跳袭");
            int targetId = leaps.Count == 0 ? 0 : (int)leaps[0].GetType().GetField("TargetEnemyId").GetValue(leaps[0]);
            Check(scout ? targetId == low.Id : targetId == near.Id, "探营优先残兵 " + scout);
        }
        // 甘宁 k4 百骑：逐站蓄势提高站伤，固定第四张不白送站。
        {
            float[][] pow = new float[2][];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[4] = lv;
                var s = FixedBattle(js, db, template, 13, 0, levels);
                var route = TestRoute();
                for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f);
                Check(CastFixed(s, 13), "百骑夹具 " + lv);
                var leaps = EndlessActionsByLabel(s, "跳袭");
                pow[lv] = new float[leaps.Count];
                for (int i = 0; i < leaps.Count; i++) pow[lv][i] = (float)leaps[i].GetType().GetField("Power").GetValue(leaps[i]);
            }
            Check(pow[0].Length == 3 && pow[1].Length == 3, "百骑不虚增站点");
            Check(pow[1][1] > pow[1][0] && pow[1][2] > pow[1][1], "百骑逐站蓄势");
        }
        // 甘宁 k5 夜渡：额外远跳一次，突破常规跳距。
        {
            int[] count = new int[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[5] = lv;
                var s = FixedBattle(js, db, template, 13, 0, levels);
                Point2 focus = new Point2(1000f, 500f);
                s.SetEndlessFocus(focus, 0);
                var route = new RouteDefinition { Id = "h13_far", Points = new List<Point2> { focus, new Point2(1900f, 500f) } };
                for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 200f + i * 100f);
                SpawnFixed(s, db, route, 100000f, 800f);
                Check(CastFixed(s, 13), "夜渡夹具 " + lv);
                count[lv] = EndlessActionsByLabel(s, "跳袭").Count;
            }
            Check(count[0] == 3 && count[1] == 4, "夜渡额外建立远跳");
        }
        // 甘宁 k7 回营：沿站点逆序折返；k8 截江：终点横斩。
        {
            int[] levels = new int[9]; levels[7] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 13, 0, levels);
            var route = TestRoute();
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, route, 100000f, 420f + i * 20f);
            Check(CastFixed(s, 13), "回营截江夹具");
            var events = TickFor(s, 1.6f);
            Check(events.Count(x => x.Kind == "endless_land" && x.Text == "回程") == 3, "回营逆序回程");
            Check(events.Any(x => x.Kind == "endless_cut" && x.Text == "截江"), "回营后截江横斩");
        }
    }

    private static void H14CardChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 孙尚香 k0 试射：缩短装填。
        {
            float[] ready = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[0] = lv;
                var s = FixedBattle(js, db, template, 14, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 14), "试射夹具 " + lv);
                ready[lv] = ((float[])GetPrivate(s, "readyEndless"))[14];
            }
            Check(ready[1] < ready[0] - .1f, "试射缩短装填");
        }
        // 孙尚香 k1 火药：提高爆炸伤害。
        {
            float[] power = new float[2];
            for (int lv = 0; lv < 2; lv++)
            {
                int[] levels = new int[9]; levels[1] = lv;
                var s = FixedBattle(js, db, template, 14, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                Check(CastFixed(s, 14), "火药夹具 " + lv);
                var bomb = EndlessActionByLabel(s, "爆弹");
                power[lv] = ModifyEndlessPower(s, bomb, foe, 100f);
            }
            Check(power[1] > power[0] + 20f, "火药提高爆炸伤害");
        }
        // 孙尚香 k2 窥隙：0～3 级阈值两侧均测，血量恰好等于阈值时不算大爆（严格小于）。
        for (int lv = 0; lv < 4; lv++)
        {
            float threshold = .3f + .05f * lv;
            for (int side = 0; side < 2; side++)
            {
                bool expectBig = side == 0;
                int[] levels = new int[9]; levels[2] = lv;
                var s = FixedBattle(js, db, template, 14, 0, levels);
                var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                foe.Health = expectBig ? 100000f * threshold - 1f : 100000f * threshold;
                Check(CastFixed(s, 14), "窥隙夹具 " + lv + " " + side);
                FreezeCasts(s);
                var events = TickFor(s, .6f);
                bool big = events.Any(x => x.Kind == "endless_bomb" && x.Text == "大爆");
                Check(big == expectBig, "窥隙严格小于阈值 L" + lv + " big=" + expectBig);
            }
        }
        // 孙尚香 k3 弹跳：命中后弹向最近活敌一次，弹跳不继续追射。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            var route = TestRoute();
            SpawnFixed(s, db, route, 100000f, 500f);
            SpawnFixed(s, db, route, 100000f, 520f);
            Check(CastFixed(s, 14), "弹跳夹具");
            FreezeCasts(s);
            var events = TickFor(s, .8f);
            Check(events.Any(x => x.Kind == "endless_bomb" && x.Text == "弹跳"), "弹跳一次");
        }
        // 孙尚香 k4 子母：分裂出两枚不继续裂变的小弹。
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 14), "子母夹具");
            FreezeCasts(s);
            var events = TickFor(s, .7f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "子母") == 2, "子母两枚小弹");
        }
        // 孙尚香 k5 逐兔：不是切换绝对血量，而是飞行后追射当前最低生命比例残敌。
        foreach (bool chase in new[] { false, true })
        {
            int[] levels = new int[9]; levels[5] = chase ? 1 : 0;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            var route = TestRoute();
            var first = SpawnFixed(s, db, route, 100000f, 500f);
            first.Health = 50000f;
            var runner = SpawnFixed(s, db, route, 100000f, 520f);
            runner.Health = 80000f;
            Check(CastFixed(s, 14), "逐兔夹具 " + chase);
            FreezeCasts(s);
            TickFor(s, .1f);
            runner.Health = 10000f;
            var events = TickFor(s, .6f);
            var bomb = events.FirstOrDefault(x => x.Kind == "endless_bomb" && (x.Text == "大爆" || x.Text == "小爆"));
            Check(bomb != null && (chase ? Point2.Distance(bomb.Target, runner.Position) < 3f
                : Point2.Distance(bomb.Target, first.Position) < 3f), "逐兔飞行后追残敌 " + chase);
        }
        // 孙尚香爆弹：预告与实爆共用事件，按阶段区分，最终中心与伤害半径一致。
        {
            var s = FixedBattle(js, db, template, 14, 0, new int[9]);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 14), "爆弹阶段夹具");
            FreezeCasts(s);
            var events = TickFor(s, .7f);
            var bombs = events.Where(x => x.Kind == "endless_bomb").ToList();
            Check(bombs.Count >= 2 && bombs[0].Text == "爆弹", "爆弹先发预告");
            var impact = bombs.LastOrDefault();
            Check(impact != null && (impact.Text == "大爆" || impact.Text == "小爆"), "实爆阶段独立");
            Check(impact != null && Point2.Distance(impact.Target, foe.Position) < 2f && impact.SkillRange > 0f, "实爆中心与最终半径一致");
        }
        // 孙尚香 k8 重彩：两枚真实伤害圆相交（含相切）才补一次，命中点落在交叠区。
        foreach (float gap in new[] { 0f, 120f, 172f, 300f })
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            s.SetEndlessFocus(new Point2(700f, 500f), 0);
            Check(CastFixed(s, 14), "重彩一弹 " + gap);
            FreezeCasts(s);
            TickFor(s, .5f);
            s.SetEndlessFocus(new Point2(700f + gap, 500f), 0);
            Check(CastFixed(s, 14), "重彩二弹 " + gap);
            FreezeCasts(s);
            var events = TickFor(s, 1.0f);
            bool overlap = gap <= 172.01f;
            int heavyCount = events.Count(x => x.Kind == "endless_blast" && x.Text == "重彩");
            Check(heavyCount == (overlap ? 1 : 0), "重彩只真实重叠补一次 " + gap + " got=" + heavyCount);
            Console.WriteLine("P2-01 重彩 gap=" + gap + " count=" + heavyCount);
            if (overlap)
            {
                var heavy = events.FirstOrDefault(x => x.Kind == "endless_blast" && x.Text == "重彩");
                Check(heavy != null && Point2.Distance(heavy.Position, new Point2(700f, 500f)) <= 86.01f &&
                    Point2.Distance(heavy.Position, new Point2(700f + gap, 500f)) <= 86.01f, "重彩命中点在交叠区 " + gap);
            }
        }
    }

    private static void ComboChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // E1 第一组：张飞+孙策+夏侯惇，拉回、推近、再次越线只计一次，首领不被位移，盾反可用。
        {
            var s = FixedRoster(js, db, template, new[] { 3, 11, 8 });
            FreezeCasts(s);
            var route = TestRoute();
            var enemy = SpawnFixed(s, db, route, 100000f, 400f);
            var boss = SpawnFixedDef(s, db, "boss_lv_bu", route, 100000f, 400f);
            float bossStart = boss.Travelled;
            TickFor(s, .1f);
            int charges = (int)GetPrivate(s, "xiahouCharges");
            var shift = typeof(BattleSession).GetMethod("ShiftEnemy", BindingFlags.Instance | BindingFlags.NonPublic);
            var pull = typeof(BattleSession).GetMethod("PullToward", BindingFlags.Instance | BindingFlags.NonPublic);
            shift.Invoke(s, new object[] { enemy, -150f });
            TickFor(s, .1f);
            pull.Invoke(s, new object[] { enemy, new Point2(1000f, 640f), 200f });
            TickFor(s, .1f);
            Check((int)GetPrivate(s, "xiahouCharges") == charges, "同一敌反复越线只计一次");
            shift.Invoke(s, new object[] { boss, -150f });
            pull.Invoke(s, new object[] { boss, new Point2(1000f, 640f), 200f });
            Check(Math.Abs(boss.Travelled - bossStart) < .01f, "首领不被拉推位移");
            SetPrivate(s, "xiahouShieldUntil", s.Time + 2f);
            SetPrivate(s, "xiahouShieldUsed", false);
            SpawnFixed(s, db, route, 100000f, 400f);
            var events = TickFor(s, .2f);
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "回潮"), "盾内新批越线触发回潮");
            Check(s.CastleHealth == 30, "拉推往返不凭空漏怪");
        }
        // E1 第四组：冻结后先杀跳袭/三刺预定目标，临时指挥第五席不改变其余四将选敌，无尸体受击。
        {
            var s = FixedRoster(js, db, template, new[] { 7, 10, 13, 5, 11 });
            s.Endless.Levels[11 * 9 + 7] = 1;
            FreezeCasts(s);
            var route = TestRoute();
            var target = SpawnFixed(s, db, route, 100000f, 500f);
            SpawnFixed(s, db, route, 100000f, 520f);
            SetPrivate(s, "dianStacks", 6);
            s.SetEndlessFocus(target.Position, 2);
            Check(CastFixed(s, 13), "第四组跳袭");
            s.SetEndlessFocus(target.Position, 4);
            Check(CastFixed(s, 11), "第四组三刺");
            Check(CastFixed(s, 7), "第四组典韦");
            Check(CastFixed(s, 5), "第四组黄忠");
            InvokeAddFrost(s, target, false); InvokeAddFrost(s, target, false);
            FreezeCasts(s);
            InvokeEndlessHit(s, 10, target, 1000000f, false, "test");
            s.DrainEvents();
            var events = TickFor(s, 2.5f);
            Check(!events.Any(x => x.Kind == "hit" && x.TargetEnemyId == target.Id), "预定目标死亡后无尸体受击");
            Check(s.DefeatedCount == 1 && s.EndlessKills.Sum() == 1, "第四组只记一份击破");
            Check(s.CastleHealth == 30, "第四组不漏怪");
        }
        // E1 第二组：周瑜+陆逊+司马懿，直伤与持续伤害分账，最后一击只记一份军功。
        {
            var s = FixedRoster(js, db, template, new[] { 2, 12, 9 });
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 2), "火影直伤换火"); Check(CastFixed(s, 12), "火影直伤换种");
            FreezeCasts(s);
            TickFor(s, .4f);
            Check(CastFixed(s, 9), "火影直伤挂印");
            FreezeCasts(s);
            TickFor(s, .7f);
            Check(Math.Abs(ShadowRecorded(s, foe.Id)) < .01, "火场与火种不记影印");
            InvokeEndlessHit(s, 9, foe, 100f, true, "cut");
            Check(Math.Abs(ShadowRecorded(s, foe.Id) - 100f) < .01, "直击只按有效直伤记账");
        }
        {
            var s = FixedRoster(js, db, template, new[] { 2, 12, 9 });
            SpawnFixed(s, db, TestRoute(), 20f, 500f);
            Check(CastFixed(s, 2), "火影单杀火"); Check(CastFixed(s, 12), "火影单杀种"); Check(CastFixed(s, 9), "火影单杀印");
            FreezeCasts(s);
            TickFor(s, 1.2f);
            Check(s.DefeatedCount == 1 && s.EndlessKills.Sum() == 1, "最后一击只记一份军功");
            Check(s.CastleHealth == 30, "火影单杀不漏怪");
        }
        // E1 第三组：关羽+赵云+马超+张辽+孙尚香同帧打空敌群，派生有上限且停根后队列清空。
        {
            var s = FixedRoster(js, db, template, new[] { 0, 1, 4, 6, 14 });
            s.Endless.Awaken[0] = 1; s.Endless.Awaken[1] = 2; s.Endless.Awaken[4] = 2; s.Endless.Awaken[6] = 1; s.Endless.Awaken[14] = 2;
            var route = TestRoute();
            for (int i = 0; i < 8; i++) SpawnFixed(s, db, route, 40f, 420f + i * 15f);
            s.SetEndlessFocus(s.Enemies[0].Position, 3);
            for (int i = 0; i < s.Endless.Roster.Count; i++) Check(CastFixed(s, s.Endless.Roster[i]), "五将同帧出手 " + s.Endless.Roster[i]);
            TickFor(s, 6f);
            Check(((IList)GetPrivate(s, "endlessActions")).Count == 0, "五将派生队列清空");
            Check(s.DefeatedCount == s.EndlessKills.Sum(), "五将同帧击破归属一份");
            Check(s.CastleHealth == 30, "五将清场不凭空漏怪");
        }
    }

    private static void LegacySampleChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        var raw = System.IO.File.ReadAllText("docs/engineering/endless-v1-legacy-rc1-checkpoint.json");
        var cp = js.Deserialize<EndlessCheckpoint>(raw);
        Check(cp != null && cp.Version == 1 && cp.Seed == 10 && cp.PoolSize == 15, "真实 RC1 旧命令样本可读");
        Check(cp.Roster != null && cp.Roster.Length == 2 && cp.Roster[0] == 0 && cp.Roster[1] == 1, "旧样本含第二席");
        Check(cp.Commands.Any(x => x.Type == 3) && cp.Commands.Any(x => x.Type == 5) &&
            cp.Commands.Any(x => x.Type == 6) && cp.Commands.Any(x => x.Type == 7), "旧样本含购牌、觉醒、集火与释放");
        var resumed = BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), cp);
        Check(resumed != null, "真实 RC1 旧断点必须按旧规则回放");
        Check(resumed.Endless.Roster.SequenceEqual(cp.Roster) && resumed.Endless.Funds == cp.Funds &&
            resumed.DefeatedCount == cp.Kills && resumed.CurrentWave == cp.Wave && resumed.CastleHealth == cp.Castle,
            "旧断点回放后席位、军功、击破、波次、城防一致");
        Check(resumed.Endless.Offers.SequenceEqual(cp.Offers), "旧断点回放后候选一致");
        Check(resumed.Endless.CardLevel(0, 0) == 1 && resumed.Endless.CardLevel(0, 2) == 2 &&
            resumed.Endless.CardLevel(0, 3) == 1 && resumed.Endless.CardLevel(0, 4) == 1 &&
            resumed.Endless.CardLevel(0, 5) == 1 && resumed.Endless.CardLevel(0, 8) == 1 &&
            resumed.Endless.Awaken[0] == 1, "旧断点购牌与觉醒回放一致");
        Console.WriteLine("legacy RC1 sample replay passed: time=" + cp.Time.ToString("F2") + " commands=" + cp.Commands.Length);
    }

    private static void H08AwakeningChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        foreach (int aw in new[] { 0, 1 })
        {
            int[] levels = new int[9]; levels[0] = 3; levels[1] = 3;
            var s = FixedBattle(js, db, template, 8, aw, levels);
            var route = TestRoute();
            for (int i = 0; i < 6; i++) SpawnFixed(s, db, route, 100000f, 400f);
            var events = new List<BattleEvent>();
            for (int i = 0; i < 60; i++)
            {
                s.Tick(1f / 30f); events.AddRange(s.DrainEvents());
                if (i == 18) SpawnFixed(s, db, route, 100000f, 400f);
            }
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "回潮反击"), "夏侯惇六格释放 " + aw);
            Check(events.Any(x => x.Kind == "endless_counter" && x.Text == "回潮") == (aw == 1),
                "刚烈回潮同批越线也能触发 " + aw);
        }
        Console.WriteLine("H08 awakening checks passed=" + passed);
    }

    private static void Rc1ReplayChecks(JavaScriptSerializer js,GameDatabase db,string template)
    {
        var s=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),OpeningSeed(0),15, 4);
        Check(s.HireEndlessOpening(0),"回放关羽开局");
        s.Start();
        Check(s.SetEndlessFocus(new Point2(1020,520),0) && s.EndlessFocusSeat==0,"按住主将集火");
        for(int i=0;i<120;i++){s.Tick(1f/30);s.DrainEvents();}
        s.ClearEndlessFocus(true);
        Check(!s.EndlessFocus.HasValue && s.EndlessFocusSeat==-1,"松开清除焦点");
        Check(s.HireEndlessNext(),"军功招援将记录");
        NextCheckpoint(s,0);
        var original=s.LastCheckpoint;
        var continued=BattleSession.ContinueEndless(db,js.Deserialize<LevelDefinition>(template),
            js.Deserialize<EndlessCheckpoint>(js.Serialize(original)));
        Check(continued!=null && continued.Endless.Offers.SequenceEqual(s.Endless.Offers) &&
            continued.EndlessDamage.SequenceEqual(s.EndlessDamage),"焦点、出阵与累计伤害冷启原样恢复");
        Check(continued.Endless.Levels.SequenceEqual(s.Endless.Levels) && continued.Endless.Awaken.SequenceEqual(s.Endless.Awaken),
            "冷启恢复每将阶数与觉醒");
        Check(continued.DefeatedCount==s.DefeatedCount && continued.EndlessKills.SequenceEqual(s.EndlessKills) &&
            continued.CurrentWave==s.CurrentWave && continued.CastleHealth==s.CastleHealth && continued.Endless.Funds==s.Endless.Funds,
            "冷启恢复击破、波次、军功与城防");
        for(int loop=0;loop<2;loop++)
        {
            for(int i=0;i<18000 && s.CheckpointSerial==original.Serial && s.State==BattleState.Running;i++)
            {s.Tick(1f/30);continued.Tick(1f/30);s.DrainEvents();continued.DrainEvents();}
            Check(continued.CheckpointSerial==s.CheckpointSerial && continued.CheckpointSerial>original.Serial &&
                continued.CastleHealth==s.CastleHealth && continued.Endless.Funds==s.Endless.Funds &&
                continued.EndlessDamage.SequenceEqual(s.EndlessDamage) && continued.DefeatedCount==s.DefeatedCount &&
                continued.EndlessKills.SequenceEqual(s.EndlessKills) && continued.Endless.Levels.SequenceEqual(s.Endless.Levels) &&
                continued.Endless.Awaken.SequenceEqual(s.Endless.Awaken),"连续运行与冷启后两波全量一致");
            original=s.LastCheckpoint;
        }
        var second=BattleSession.ContinueEndless(db,js.Deserialize<LevelDefinition>(template),continued.LastCheckpoint);
        Check(second!=null && second.CheckpointSerial==continued.CheckpointSerial &&
            second.EndlessDamage.SequenceEqual(continued.EndlessDamage),"续守后的新槽仍能再次冷启");
        Check(continued.LastCheckpoint.Commands.Length>=4 &&
            continued.LastCheckpoint.Commands.Any(x=>x.Type==6) && continued.LastCheckpoint.Commands.Any(x=>x.Type==7),
            "续守断点不能丢失已回放的手动指令");
        var legacy=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),OpeningSeed(0),15, 4);
        Check(legacy.HireEndlessOpening(0),"旧断点初阵");
        legacy.Start();
        NextCheckpoint(legacy,0);
        legacy.LastCheckpoint.Commands=legacy.LastCheckpoint.Commands.Where(x=>x.Type!=9).ToArray();
        Check(BattleSession.ContinueEndless(db,js.Deserialize<LevelDefinition>(template),legacy.LastCheckpoint)!=null,
            "未带 RC1 参数的旧演武断点仍须可读");
        // 旧抽将规则会话保留 DraftRules=1；缺失字段的断点按旧规则回放，不串新均匀招募。
        var oldRules=BattleSession.CreateEndless(db,js.Deserialize<LevelDefinition>(template),OpeningSeed(0),15,1);
        Check(oldRules.HireEndlessOpening(0),"旧规则会话开局");
        oldRules.Start();
        NextCheckpoint(oldRules,0);
        var oldCp=oldRules.LastCheckpoint;
        Check(oldCp!=null && oldCp.DraftRules==1,"旧规则断点带版本");
        oldCp.DraftRules=0;
        var oldResume=BattleSession.ContinueEndless(db,js.Deserialize<LevelDefinition>(template),oldCp);
        Check(oldResume!=null && oldResume.Endless.Offers.SequenceEqual(oldRules.Endless.Offers) &&
            oldResume.Endless.Roster.SequenceEqual(oldRules.Endless.Roster) &&
            oldResume.Endless.Levels.SequenceEqual(oldRules.Endless.Levels) &&
            oldResume.EndlessDamage.SequenceEqual(oldRules.EndlessDamage),"缺失规则版本的旧断点仍按旧顺序回放");
        Console.WriteLine("RC1 replay passed: focus + recruitment, two waves, second cold resume, legacy");
    }

    private static void FollowupChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // P1-01 孙尚香 k6 预热：乙觉醒下仅买牌后每轮首签扩大，后两签不变，下一轮重新生效。
        foreach (bool warm in new[] { false, true })
        {
            int[] levels = new int[9]; levels[1] = 3; levels[2] = 3;
            if (warm) levels[6] = 1; else levels[0] = 1;
            var s = FixedBattle(js, db, template, 14, 2, levels);
            FreezeCasts(s);
            var route = new RouteDefinition { Id = "h14_followup_route", Points = new List<Point2> { new Point2(1700f, 500f), new Point2(200f, 500f) } };
            SpawnFixed(s, db, route, 100000f, 1000f); // x=700
            SpawnFixed(s, db, route, 100000f, 700f);  // x=1000
            SpawnFixed(s, db, route, 100000f, 400f);  // x=1300
            var edge = SpawnFixed(s, db, route, 100000f, 880f); // x=820，距首签中心 120
            Point2[] centers = { new Point2(700f, 500f), new Point2(1000f, 500f), new Point2(1300f, 500f) };
            for (int round = 0; round < 2; round++)
            {
                var captured = new List<object>();
                var roundEvents = new List<BattleEvent>();
                for (int i = 0; i < 3; i++)
                {
                    s.SetEndlessFocus(centers[i], 0);
                    Check(CastFixed(s, 14), "预热签夹具 " + warm + " " + round + " " + i);
                    roundEvents.AddRange(TickForCollect(s, .8f, "一炮定音", captured));
                }
                var bursts = roundEvents.Where(x => x.Kind == "endless_blast" && x.Text == "一炮定音").ToList();
                Check(bursts.Count == 3, "三签合爆三次 " + warm + " " + round + " got=" + bursts.Count);
                Check(Math.Abs(bursts[0].SkillRange - (warm ? 134f : 110f)) < .1f, "首签半径 " + warm + " " + round + " got=" + bursts[0].SkillRange);
                Check(Math.Abs(bursts[1].SkillRange - 110f) < .1f && Math.Abs(bursts[2].SkillRange - 110f) < .1f, "后两签半径不变 " + warm + " " + round);
                Check(captured.Count == 3, "捕获三签动作 " + warm + " " + round);
                if (captured.Count == 3)
                {
                    Check(ActionHit(captured[0]).Contains(edge.Id) == warm, "首签边缘命中 " + warm + " " + round);
                    Check(!ActionHit(captured[1]).Contains(edge.Id) && !ActionHit(captured[2]).Contains(edge.Id), "后两签不扩边 " + warm + " " + round);
                    Console.WriteLine("P1-01 warm=" + warm + " round=" + round + " radii=" + bursts[0].SkillRange + "/" + bursts[1].SkillRange + "/" + bursts[2].SkillRange +
                        " edgeHit=" + ActionHit(captured[0]).Contains(edge.Id));
                }
            }
        }

        // P1-02 甘宁 k7 回营、k8 截江：同阶四组，只强化各自段落，逆序返程不多走一遍。
        float[] ganCampPower = new float[4], ganCutPower = new float[4], ganStartDrop = new float[4], ganLineDrop = new float[4];
        int[] ganCutCount = new int[4], ganReturnCount = new int[4], ganJumpCount = new int[4];
        for (int g = 0; g < 4; g++)
        {
            int[] levels = new int[9]; levels[0] = 3; levels[1] = 3; levels[2] = 2;
            if (g == 1) { levels[2] = 1; levels[7] = 1; }
            else if (g == 2) { levels[2] = 1; levels[8] = 1; }
            else if (g == 3) { levels[2] = 0; levels[7] = 1; levels[8] = 1; }
            var s = FixedBattle(js, db, template, 13, 2, levels);
            FreezeCasts(s);
            var route = TestRoute();
            var first = SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 650f);
            SpawnFixed(s, db, route, 100000f, 880f);
            s.SetEndlessFocus(first.Position, 0);
            Check(CastFixed(s, 13), "甘宁回营截江夹具 " + g);
            ganCampPower[g] = ActionFloat(EndlessActionByLabel(s, "回营"), "Power");
            var cuts = EndlessActionsByLabel(s, "截江");
            ganCutCount[g] = cuts.Count;
            ganCutPower[g] = cuts.Count > 0 ? ActionFloat(cuts[0], "Power") : 0f;
            for (int c = 1; c < cuts.Count; c++) Check(Math.Abs(ActionFloat(cuts[c], "Power") - ganCutPower[g]) < .01f, "截江各段同阶 " + g);
            ganReturnCount[g] = EndlessActionsByLabel(s, "回程").Count;
            ganJumpCount[g] = EndlessActionsByLabel(s, "跳袭").Count;
            // 推进到 0.933 秒：跳袭与前一段回程已结算，截江尚未结算。
            for (int step = 0; step < 28; step++) { s.Tick(1f / 30f); s.DrainEvents(); }
            var heroPos = s.Heroes[0].Position;
            var startPos = new Point2(heroPos.X, heroPos.Y + 80f);
            var startRoute = new RouteDefinition { Id = "h13_start_route", Points = new List<Point2> { startPos, new Point2(startPos.X + 100f, startPos.Y) } };
            var startFoe = SpawnFixed(s, db, startRoute, 100000f, 0f);
            var lineFoe = SpawnFixed(s, db, route, 100000f, 800f); // x=900，仅落在 880→650 这一段截击线
            float startBefore = startFoe.Health, lineBefore = lineFoe.Health;
            TickFor(s, 2.5f);
            ganStartDrop[g] = startBefore - startFoe.Health;
            ganLineDrop[g] = lineBefore - lineFoe.Health;
        }
        for (int g = 0; g < 4; g++)
        {
            Check(ganReturnCount[g] == 3 && ganJumpCount[g] == 3 && ganCutCount[g] == 3, "甘宁返程与截击次数 " + g);
            Check(ganStartDrop[g] > 0f && ganLineDrop[g] > 0f, "甘宁起点与线内实扣 " + g);
        }
        Check(Math.Abs(ganCampPower[0] - ganCampPower[2]) < .01f, "仅截江不强化回营");
        Check(ganCampPower[1] > ganCampPower[0] * 1.15f && ganCampPower[3] > ganCampPower[0] * 1.15f,
            "回营牌强化起点末击 got=" + ganCampPower[1] + "/" + ganCampPower[3] + " base=" + ganCampPower[0]);
        Check(Math.Abs(ganCutPower[0] - ganCutPower[1]) < .01f, "仅回营不强化截江");
        Check(ganCutPower[2] > ganCutPower[0] * 1.15f && ganCutPower[3] > ganCutPower[0] * 1.15f,
            "截江牌强化截击线 got=" + ganCutPower[2] + "/" + ganCutPower[3] + " base=" + ganCutPower[0]);
        Check(Math.Abs(ganStartDrop[0] - ganStartDrop[2]) < ganStartDrop[0] * .02f, "截江不改起点末击实扣");
        Check(ganStartDrop[1] > ganStartDrop[0] * 1.1f && ganStartDrop[3] > ganStartDrop[0] * 1.1f,
            "回营提高起点末击实扣 got=" + ganStartDrop[1] + "/" + ganStartDrop[3] + " base=" + ganStartDrop[0]);
        Check(Math.Abs(ganLineDrop[0] - ganLineDrop[1]) < ganLineDrop[0] * .02f, "回营不改截江实扣");
        Check(ganLineDrop[2] > ganLineDrop[0] * 1.1f && ganLineDrop[3] > ganLineDrop[0] * 1.1f,
            "截江提高线内实扣 got=" + ganLineDrop[2] + "/" + ganLineDrop[3] + " base=" + ganLineDrop[0]);
        Console.WriteLine("P1-02 camp=" + ganCampPower[0] + "/" + ganCampPower[1] + "/" + ganCampPower[2] + "/" + ganCampPower[3] +
            " cut=" + ganCutPower[0] + "/" + ganCutPower[1] + "/" + ganCutPower[2] + "/" + ganCutPower[3] +
            " startDrop=" + ganStartDrop[0] + "/" + ganStartDrop[1] + "/" + ganStartDrop[2] + "/" + ganStartDrop[3] +
            " lineDrop=" + ganLineDrop[0] + "/" + ganLineDrop[1] + "/" + ganLineDrop[2] + "/" + ganLineDrop[3]);

        // P1-03 张辽 k8 乱阵：乙有牌对照，末击扫尾覆盖扩大且每次根施法只扫尾一次。
        foreach (bool card in new[] { false, true })
        {
            int[] levels = new int[9]; if (card) levels[8] = 1;
            var s = FixedBattle(js, db, template, 6, 2, levels);
            var lead = SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            var hp = s.Heroes[0].Position;
            var innerRoute = new RouteDefinition { Id = "h06_inner_route", Points = new List<Point2> { new Point2(hp.X, hp.Y + 58f), new Point2(hp.X + 600f, hp.Y + 58f) } };
            var outerRoute = new RouteDefinition { Id = "h06_outer_route", Points = new List<Point2> { new Point2(hp.X, hp.Y + 80f), new Point2(hp.X + 600f, hp.Y + 80f) } };
            var inner = SpawnFixed(s, db, innerRoute, 100000f, 380f);
            var outer = SpawnFixed(s, db, outerRoute, 100000f, 380f);
            var captured = new List<object>();
            Check(CastFixed(s, 6), "乱阵乙对照 " + card);
            TickForCollect(s, 2.0f, "乱阵", captured);
            Check(captured.Count == 1, "每次根施法只扫尾一次 " + card + " got=" + captured.Count);
            if (captured.Count == 1)
            {
                Check(Math.Abs(ActionFloat(captured[0], "Width") - (card ? 128f : 96f)) < .01f,
                    "乱阵扫尾宽度 " + card + " got=" + ActionFloat(captured[0], "Width"));
                var hit = ActionHit(captured[0]);
                Check(hit.Contains(lead.Id), "乱阵中心敌命中 " + card);
                Check(hit.Contains(inner.Id) == card, "乱阵新增范围仅购牌命中 " + card);
                Check(!hit.Contains(outer.Id), "乱阵范围外敌不命中 " + card);
                Console.WriteLine("P1-03 card=" + card + " width=" + ActionFloat(captured[0], "Width") +
                    " hits=" + (hit.Contains(lead.Id) ? "1" : "0") + (hit.Contains(inner.Id) ? "1" : "0") + (hit.Contains(outer.Id) ? "1" : "0"));
            }
        }
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 6, 0, levels);
            var lead = SpawnFixed(s, db, RayRoute(s, 600f), 100000f, 380f);
            var captured = new List<object>();
            Check(CastFixed(s, 6), "无乙乱阵夹具");
            TickForCollect(s, 2.0f, "乱阵", captured);
            Check(captured.Count == 1 && ActionHit(captured[0]).Contains(lead.Id), "保留无乙购牌乱阵效果");
        }

        // P2 张辽 k8 扫尾之外，核对其他被觉醒分支跳过的重叠追加收益。
        // 夏侯惇 k4 列阵：刚烈回潮已含盾影，买牌后延长盾影。
        float[] xiahouShield = new float[2];
        var release = typeof(BattleSession).GetMethod("ReleaseXiahou", BindingFlags.Instance | BindingFlags.NonPublic);
        for (int i = 0; i < 2; i++)
        {
            int[] levels = new int[9]; levels[4] = i;
            var s = FixedBattle(js, db, template, 8, 1, levels);
            FreezeCasts(s);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            release.Invoke(s, new object[] { 6 });
            TickFor(s, .3f);
            xiahouShield[i] = (float)GetPrivate(s, "xiahouShieldUntil") - s.Time;
        }
        Check(xiahouShield[1] > xiahouShield[0] + .5f, "列阵延长刚烈回潮盾影 got=" + xiahouShield[1] + "/" + xiahouShield[0]);
        Console.WriteLine("P2-01 列阵盾影=" + xiahouShield[0] + "/" + xiahouShield[1]);

        // 司马懿 k6 伏笔：十面埋伏已含副印，买牌后扩大副印爆炸半径。
        float[] shadowRadius = new float[2];
        for (int i = 0; i < 2; i++)
        {
            int[] levels = new int[9]; levels[6] = i;
            var s = FixedBattle(js, db, template, 9, 2, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SpawnFixed(s, db, TestRoute(), 100000f, 520f);
            SpawnFixed(s, db, TestRoute(), 100000f, 540f);
            Check(CastFixed(s, 9), "伏笔副印半径夹具 " + i);
            FreezeCasts(s);
            var events = TickFor(s, 3.2f);
            var bursts = events.Where(x => x.Kind == "endless_shadowburst" && x.Text == "埋伏").ToList();
            Check(bursts.Count > 0, "十面埋伏副印出现 " + i);
            shadowRadius[i] = bursts.Count == 0 ? 0f : bursts.Min(x => x.SkillRange);
        }
        Check(shadowRadius[1] > shadowRadius[0] + 10f, "伏笔扩大副印爆炸半径 got=" + shadowRadius[1] + "/" + shadowRadius[0]);
        Console.WriteLine("P2-01 伏笔副印半径=" + shadowRadius[0] + "/" + shadowRadius[1]);

        // 甘宁 k6 挂铃：锦帆夜袭已含留铃，买牌后延长截击线，尾端敌只被延长线命中。
        float[] ganTailDrop = new float[2];
        for (int i = 0; i < 2; i++)
        {
            int[] levels = new int[9]; levels[6] = i;
            var s = FixedBattle(js, db, template, 13, 2, levels);
            FreezeCasts(s);
            var route = TestRoute();
            var first = SpawnFixed(s, db, route, 100000f, 420f);
            SpawnFixed(s, db, route, 100000f, 650f);
            SpawnFixed(s, db, route, 100000f, 880f);
            s.SetEndlessFocus(first.Position, 0);
            Check(CastFixed(s, 13), "挂铃延长截击线夹具 " + i);
            var tail = SpawnFixed(s, db, route, 100000f, 1000f); // 最后站点后方 120
            float before = tail.Health;
            TickFor(s, 2.5f);
            ganTailDrop[i] = before - tail.Health;
        }
        Check(ganTailDrop[0] == 0f, "未买挂铃不命中尾端 got=" + ganTailDrop[0]);
        Check(ganTailDrop[1] > 0f, "买挂铃延长截击线命中尾端 got=" + ganTailDrop[1]);
        Console.WriteLine("P2-01 挂铃尾端实扣=" + ganTailDrop[0] + "/" + ganTailDrop[1]);

        // P2-01 重彩：不等半径、旧标记到期、多处重叠均按实际伤害圆结算。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            var low = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            low.Health = 20000f;
            s.SetEndlessFocus(new Point2(700f, 500f), 0);
            Check(CastFixed(s, 14), "重彩不等半径一弹");
            FreezeCasts(s);
            TickFor(s, .5f);
            var fullRoute = new RouteDefinition { Id = "h14_full_route", Points = new List<Point2> { new Point2(900f, 500f), new Point2(1000f, 500f) } };
            SpawnFixed(s, db, fullRoute, 100000f, 0f);
            s.SetEndlessFocus(new Point2(900f, 500f), 0);
            Check(CastFixed(s, 14), "重彩不等半径二弹");
            FreezeCasts(s);
            var events = TickFor(s, 1.0f);
            var heavy = events.FirstOrDefault(x => x.Kind == "endless_blast" && x.Text == "重彩");
            Check(heavy != null, "不等半径真实相交补重彩");
            if (heavy != null)
                Check(Point2.Distance(heavy.Position, new Point2(700f, 500f)) <= 150.01f && Point2.Distance(heavy.Position, new Point2(900f, 500f)) <= 86.01f,
                    "不等半径命中点落在交叠区");
        }
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            s.SetEndlessFocus(new Point2(700f, 500f), 0);
            Check(CastFixed(s, 14), "重彩旧标记一弹");
            FreezeCasts(s);
            TickFor(s, .5f);
            TickFor(s, 3.1f);
            s.SetEndlessFocus(new Point2(700f, 500f), 0);
            Check(CastFixed(s, 14), "重彩旧标记二弹");
            FreezeCasts(s);
            var events = TickFor(s, 1.0f);
            Check(!events.Any(x => x.Kind == "endless_blast" && x.Text == "重彩"), "旧标记到期不再补重彩");
        }
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            FreezeCasts(s);
            s.SetEndlessFocus(new Point2(700f, 500f), 0); Check(CastFixed(s, 14), "重彩多处一弹"); TickFor(s, .5f);
            s.SetEndlessFocus(new Point2(900f, 500f), 0); Check(CastFixed(s, 14), "重彩多处二弹"); TickFor(s, .5f);
            s.SetEndlessFocus(new Point2(800f, 500f), 0); Check(CastFixed(s, 14), "重彩多处三弹");
            var events = TickFor(s, 1.0f);
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "重彩") == 1, "每次新爆炸最多补一次重彩");
            var heavy = events.FirstOrDefault(x => x.Kind == "endless_blast" && x.Text == "重彩");
            if (heavy != null)
                Check(Point2.Distance(heavy.Position, new Point2(800f, 500f)) <= 86.01f && Point2.Distance(heavy.Position, new Point2(900f, 500f)) <= 86.01f,
                    "多处重叠命中点落在最近交叠区");
        }

        // P2-01 乙火签震荡：用实际伤害圆判交，相切计入，不相交不震。
        foreach (float gap in new[] { 190f, 220f, 221f })
        {
            var s = FixedBattle(js, db, template, 14, 2, new int[9]);
            FreezeCasts(s);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            var events = new List<BattleEvent>();
            Point2[] centers = { new Point2(700f, 500f), new Point2(700f + gap, 500f), new Point2(1400f, 500f) };
            for (int i = 0; i < 3; i++)
            {
                s.SetEndlessFocus(centers[i], 0);
                Check(CastFixed(s, 14), "火签震荡夹具 " + gap + " " + i);
                events.AddRange(TickFor(s, .8f));
            }
            Check(events.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音") == 3, "三签各爆一次 " + gap);
            int shockCount = events.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音·震荡");
            Check(shockCount == (gap <= 220.01f ? 1 : 0), "火签震荡按实际伤害圆判交 " + gap + " got=" + shockCount);
            Console.WriteLine("P2-01 火签震荡 gap=" + gap + " count=" + shockCount);
        }

        // P1 联查 H14 k7 齐发：乙已含合爆，买牌后加强合爆段；固定签数与威力，单独核对合爆段。
        foreach (int enemies in new[] { 1, 2 })
        {
            float[] burstPower = new float[2];
            for (int v = 0; v < 2; v++)
            {
                int[] levels = new int[9];
                if (v == 1) levels[7] = 1; else levels[0] = 1;
                var s = FixedBattle(js, db, template, 14, 2, levels);
                var route = new RouteDefinition { Id = "h14_burst_route", Points = new List<Point2> { new Point2(1700f, 500f), new Point2(200f, 500f) } };
                AddFixedBombSign(s, new Point2(700f, 500f), 86f, 100f, 10f);
                AddFixedBombSign(s, new Point2(1000f, 500f), 86f, 100f, 10f);
                SpawnFixed(s, db, route, 100000f, 1000f);
                if (enemies == 2) SpawnFixed(s, db, route, 100000f, 700f);
                s.SetEndlessFocus(new Point2(700f, 500f), 0);
                Check(CastFixed(s, 14), "齐发合爆夹具 " + enemies + " " + v);
                FreezeCasts(s);
                var captured = new List<object>();
                var events = TickForCollect(s, .55f, "一炮定音", captured);
                Check(captured.Count == 3, "固定三签合爆 " + enemies + " " + v + " got=" + captured.Count);
                burstPower[v] = events.Where(x => x.Kind == "endless_blast" && x.Text == "一炮定音").Sum(x => x.Amount);
            }
            Check(burstPower[1] > burstPower[0] * 1.1f, "齐发加强合爆段 " + enemies + " got=" + burstPower[1] + "/" + burstPower[0]);
            Console.WriteLine("P1-齐发 enemies=" + enemies + " burst=" + burstPower[0] + "/" + burstPower[1]);
        }

        // P2 重叠牌两种合法购入顺序：先觉醒后买牌与先买牌后觉醒，最终牌阶与觉醒一致。
        int[][] orderCases = {
            new[]{0,4,1,-1}, new[]{1,3,1,-1}, new[]{3,3,1,-1}, new[]{3,6,1,-1}, new[]{3,6,2,-1},
            new[]{4,6,2,-1}, new[]{4,8,2,-1}, new[]{5,3,1,-1}, new[]{5,8,2,6}, new[]{6,3,1,-1},
            new[]{6,7,2,-1}, new[]{6,8,2,-1}, new[]{7,5,1,-1}, new[]{7,7,2,-1}, new[]{8,4,1,-1},
            new[]{8,7,2,-1}, new[]{8,8,2,-1}, new[]{9,6,2,-1}, new[]{10,6,2,-1}, new[]{11,4,1,-1},
            new[]{11,7,2,-1}, new[]{11,8,2,-1}, new[]{12,6,2,-1}, new[]{13,4,1,-1}, new[]{13,6,2,-1},
            new[]{13,7,2,-1}, new[]{13,8,2,7}, new[]{14,6,2,-1}, new[]{14,7,2,6}, new[]{14,8,2,-1}
        };
        foreach (int[] c in orderCases)
        {
            int h = c[0], k = c[1], aw = c[2], pre = c[3] >= 0 ? h * 9 + c[3] : -1;
            int target = h * 9 + k;
            int[] fill = pre >= 0 ? new[] { 3, 2 } : new[] { 3, 2, 1 };
            var later = FindOpening(h, 15); later.HireOpening(h); later.Earn(100000);
            if (pre >= 0) ForceBuyLevels(later, pre, 1);
            for (int f = 0; f < fill.Length; f++) ForceBuyLevels(later, h * 9 + f, fill[f]);
            Check(later.Pending >= 0, "先觉醒前置满六阶 " + h + ":" + k);
            Check(later.ChooseAwaken(aw), "先觉醒选择 " + h + ":" + k);
            ForceBuyLevels(later, target, 1);
            var earlier = FindOpening(h, 15); earlier.HireOpening(h); earlier.Earn(100000);
            if (pre >= 0) ForceBuyLevels(earlier, pre, 1);
            ForceBuyLevels(earlier, target, 1);
            for (int f = 0; f < fill.Length; f++) ForceBuyLevels(earlier, h * 9 + f, fill[f] - (f == fill.Length - 1 ? 1 : 0));
            Check(earlier.Pending >= 0, "先买牌前置满六阶 " + h + ":" + k);
            Check(earlier.ChooseAwaken(aw), "先买牌后觉醒选择 " + h + ":" + k);
            ForceBuyLevels(earlier, h * 9 + fill.Length - 1, 1);
            Check(later.Pending < 0 && earlier.Pending < 0, "购入顺序手牌已结算 " + h + ":" + k);
            Check(later.Awaken[h] == aw && earlier.Awaken[h] == aw, "购入顺序觉醒一致 " + h + ":" + k);
            Check(later.Levels.SequenceEqual(earlier.Levels), "购入顺序最终牌阶一致 " + h + ":" + k);
            Check(later.HeroTotal(h) == 7 && earlier.HeroTotal(h) == 7, "购入顺序最终总阶一致 " + h + ":" + k);
            Check(EndlessRoster.OverlapWithAwaken(later, h, k) && EndlessRoster.OverlapWithAwaken(earlier, h, k), "购入顺序重叠标记一致 " + h + ":" + k);
        }

        Console.WriteLine("follow-up checks passed=" + passed);
    }

    private static int BombSignCount(BattleSession s)
    {
        var list = GetPrivate(s, "endlessBombSigns") as IList;
        return list == null ? 0 : list.Count;
    }
    private static List<BattleEvent> HitsOfAction(List<BattleEvent> events, BattleEvent action)
    {
        return events.Where(x => x.Kind == "hit" && action != null && x.AttackSequenceId == action.AttackSequenceId).ToList();
    }
    private static void CloseoutSkillChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 张飞 k6 未觉醒：保留原延迟，有牌一次、无牌不补，震脚不派生回声。
        {
            int[] levels = new int[9]; levels[5] = 1; levels[6] = 1;
            var s = FixedBattle(js, db, template, 3, 0, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "未觉醒回音夹具");
            FreezeCasts(s);
            var events = TickFor(s, 3f);
            var echoes = events.Where(x => x.Kind == "endless_echo" && x.Text == "回音").ToList();
            Check(echoes.Count == 1, "未觉醒有 k6 回音一次 got=" + echoes.Count);
            var echoHits = HitsOfAction(events, echoes[0]);
            Check(echoHits.Count >= 1 && echoHits.Any(x => x.TargetEnemyId == foe.Id), "未觉醒回音真实命中");
            Check(events.Any(x => x.Kind == "endless_roar" && x.Text == "震脚"), "震脚副段存在");
            levels[6] = 0;
            var s2 = FixedBattle(js, db, template, 3, 0, levels);
            SpawnFixed(s2, db, TestRoute(), 100000f, 500f);
            SetPrivate(s2, "zhangFeiRage", 6f);
            Check(CastFixed(s2, 3), "无 k6 夹具");
            FreezeCasts(s2);
            var noEcho = TickFor(s2, 1.2f);
            Check(!noEcho.Any(x => x.Kind == "endless_echo" && x.Text == "回音"), "无 k6 不补回音");
        }
        // 张飞甲：第二次收拢结算后再补弱震；无新增敌正常结束，有新增敌等收拢爆结清。
        foreach (bool newcomer in new[] { false, true })
        {
            int[] levels = new int[9]; levels[5] = 1; levels[6] = 1;
            var s = FixedBattle(js, db, template, 3, 1, levels);
            var foe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "当阳回音夹具 " + newcomer);
            FreezeCasts(s);
            var events = new List<BattleEvent>();
            events.AddRange(TickFor(s, .3f));
            if (newcomer) SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            events.AddRange(TickFor(s, 1.8f));
            var converge = events.FirstOrDefault(x => x.Kind == "endless_echo" && x.Phase == "converge");
            var weak = events.FirstOrDefault(x => x.Kind == "endless_echo" && x.Phase == "weak" && x.Text == "回音");
            Check(converge != null && weak != null, "当阳末段与弱震均存在 " + newcomer);
            Check(weak.RootSequence == converge.RootSequence && weak.Segment == 4, "当阳弱震关联根施法");
            Check(events.Count(x => x.Kind == "endless_echo" && x.Text == "回音") == 1, "当阳弱震只补一次");
            Check(weak.OccurredAt >= converge.OccurredAt + .16f - .001f, "弱震在第二次收拢结算后");
            var weakHits = HitsOfAction(events, weak);
            Check(weakHits.Count >= 1 && weakHits.All(x => x.AttackSequenceId == weak.AttackSequenceId), "弱震单列命中");
            Check(events.Any(x => x.Kind == "endless_roar" && x.Text == "震脚"), "当阳震脚副段不重复派生");
            var burst = events.FirstOrDefault(x => x.Kind == "endless_blast" && x.Text == "当阳收拢");
            Check((burst != null) == newcomer, "当阳收拢爆只按新增敌触发 " + newcomer);
            if (burst != null)
            {
                Check(weak.OccurredAt >= burst.OccurredAt + .14f - .001f, "弱震等收拢爆结清");
                Check(HitsOfAction(events, weak).Min(x => x.OccurredAt) >= HitsOfAction(events, burst).Max(x => x.OccurredAt) - .001f, "弱震实扣晚于收拢爆");
            }
            Console.WriteLine("A1 当阳 newcomer=" + newcomer + " convergeStep=" + (int)Math.Round(converge.OccurredAt * 30f) +
                " weakStep=" + (int)Math.Round(weak.OccurredAt * 30f) + " weakHits=" + weakHits.Count +
                " hitIds=" + string.Join(",", weakHits.Select(x => x.TargetEnemyId.ToString()).ToArray()) +
                " actual=" + string.Join(",", weakHits.Select(x => x.ActualDamage.ToString("F2")).ToArray()) +
                " burst=" + (burst != null ? burst.OccurredAt.ToString("F3") : "-"));
        }
        // 张飞甲无 k6：不补弱震；空场只剩表现，不产生凭空命中。
        {
            int[] levels = new int[9]; levels[5] = 1;
            var s = FixedBattle(js, db, template, 3, 1, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "当阳无 k6 夹具");
            FreezeCasts(s);
            var events = TickFor(s, 2f);
            Check(!events.Any(x => x.Kind == "endless_echo" && x.Phase == "weak"), "无 k6 不补弱震");
            var empty = FixedBattle(js, db, template, 3, 2, new int[9] { 0, 0, 0, 0, 0, 0, 1, 0, 0 });
            var dying = SpawnFixed(empty, db, TestRoute(), 1f, 500f);
            SetPrivate(empty, "zhangFeiRage", 6f);
            Check(CastFixed(empty, 3), "空场回音夹具");
            FreezeCasts(empty);
            var emptyEvents = TickFor(empty, 2.5f);
            Check(emptyEvents.Any(x => x.Kind == "kill" && x.TargetEnemyId == dying.Id), "空场前真实击破");
            Check(!emptyEvents.Any(x => x.Kind == "hit" && x.OccurredAt > emptyEvents.Where(y => y.Kind == "kill" && y.TargetEnemyId == dying.Id).Max(y => y.OccurredAt) + .001f), "空场回音不产生无目标实扣");
            Check(((IList)GetPrivate(empty, "endlessActions")).Count == 0, "空场回音队列可收束");
        }
        // 张飞乙：第三声结算后至少隔一步补弱震，弱震不重开传声、不重置上限、不刷怒。
        float[] rageByK6 = new float[2];
        foreach (bool withK6 in new[] { false, true })
        {
            int[] levels = new int[9]; levels[5] = 1; if (withK6) levels[6] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 3, 2, levels);
            var elite = SpawnFixedDef(s, db, "elite", TestRoute(), 1000000f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "声震回音夹具 " + withK6);
            FreezeCasts(s);
            var events = TickFor(s, 1.8f);
            var echoes = events.Where(x => x.Kind == "endless_echo" && x.Phase == "echo").ToList();
            Check(echoes.Count == 2 && echoes.All(x => x.RootSequence == echoes[0].RootSequence), "声震两传声同根 " + withK6);
            Check(echoes.Any(x => x.Segment == 2) && echoes.Any(x => x.Segment == 3), "声震传声段序号 " + withK6);
            var third = echoes.FirstOrDefault(x => x.Segment == 3);
            var weak = events.FirstOrDefault(x => x.Kind == "endless_echo" && x.Phase == "weak" && x.Text == "回音");
            Check((weak != null) == withK6, "声震弱震只在有 k6 时补 " + withK6);
            float rage = (float)GetPrivate(s, "zhangFeiRage");
            if (withK6)
            {
                Check(third != null && weak != null && weak.RootSequence == third.RootSequence, "声震弱震关联第三声根");
                Check(weak.OccurredAt >= third.OccurredAt + .15f + .03f - .001f, "弱震至少在第三声后一步");
                var weakHits = HitsOfAction(events, weak);
                Check(weakHits.Count >= 1 && weakHits.Any(x => x.TargetEnemyId == elite.Id), "弱震独立命中越过共享上限");
                Check(!events.Any(x => x.Kind == "endless_echo" && x.Phase == "echo" && x.Segment == 4), "弱震不重开传声");
                Check(events.Count(x => x.Kind == "endless_echo" && x.Text == "回音") == 1, "声震弱震只补一次");
                Check(events.Any(x => x.Kind == "endless_roar" && x.Text == "震脚"), "声震震脚同开");
                Console.WriteLine("A1 声震 thirdStep=" + (int)Math.Round(third.OccurredAt * 30f) + " weakStep=" + (int)Math.Round(weak.OccurredAt * 30f) +
                    " weakHits=" + weakHits.Count + " hitIds=" + string.Join(",", weakHits.Select(x => x.TargetEnemyId.ToString()).ToArray()) +
                    " actual=" + string.Join(",", weakHits.Select(x => x.ActualDamage.ToString("F2")).ToArray()) +
                    " deriveEcho=" + events.Count(x => x.Kind == "endless_echo" && x.Phase == "echo") + " rage=" + rage);
            }
            else
            {
                Check(!events.Any(x => x.Kind == "endless_echo" && x.Phase == "weak"), "无 k6 声震不补弱震");
                Console.WriteLine("A1 声震无 k6 rage=" + rage);
            }
            rageByK6[withK6 ? 1 : 0] = rage;
        }
        Check(rageByK6[1] <= rageByK6[0] + .01f, "弱震命中精锐不刷催阵怒 withK6=" + rageByK6[1] + " base=" + rageByK6[0]);
        // 张飞乙跨波新敌：旧敌死亡不重复实扣，弱震只命中新波活敌。
        {
            int[] levels = new int[9]; levels[6] = 1;
            var s = FixedBattle(js, db, template, 3, 2, levels);
            var oldFoe = SpawnFixed(s, db, TestRoute(), 1f, 500f);
            SetPrivate(s, "zhangFeiRage", 6f);
            Check(CastFixed(s, 3), "跨波弱震夹具");
            FreezeCasts(s);
            var events = new List<BattleEvent>();
            events.AddRange(TickFor(s, .3f));
            Check(oldFoe.Health <= 0, "旧波目标已被根吼击破");
            var newFoe = SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            events.AddRange(TickFor(s, 1.8f));
            var deadHits = events.Where(x => x.Kind == "hit" && x.TargetEnemyId == oldFoe.Id && x.OccurredAt > 0.3f + .001f).ToList();
            Check(deadHits.Count == 0, "死目标无后续实扣");
            Check(events.Any(x => x.Kind == "hit" && x.TargetEnemyId == newFoe.Id && x.Segment == 4), "跨波弱震命中新活敌一次");
            Check(((IList)GetPrivate(s, "endlessActions")).Count == 0, "跨波动作队列收束");
        }
        // 孙尚香真实前置：无预热且未觉醒不可购买齐发，买预热后放行。
        {
            var d = FindOpening(14, 15);
            Check(d.HireOpening(14), "齐发真实前置开局");
            d.Earn(1000);
            Check(!d.IsLegal(14 * 9 + 7), "无预热无乙齐发不可购买");
            ForceBuy(d, 14 * 9 + 6);
            Check(d.IsLegal(14 * 9 + 7), "预热后齐发可购买");
        }
        // 孙尚香无乙、无预热注入齐发：不触发一炮定音。
        {
            int[] levels = new int[9]; levels[7] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            SpawnFixed(s, db, TestRoute(), 100000f, 520f);
            Check(CastFixed(s, 14), "无乙无预热齐发夹具");
            FreezeCasts(s);
            var events = TickFor(s, 1.2f);
            Check(!events.Any(x => x.Kind == "endless_blast" && x.Text == "一炮定音"), "无乙不触发一炮定音");
            Check(BombSignCount(s) == 0, "无预热不挂火签");
        }
        // 孙尚香无乙、有预热和齐发：双敌追加第二弹，单敌不虚构；分别挂签到期；不因屯签合爆。
        {
            foreach (bool two in new[] { false, true })
            {
                int[] levels = new int[9]; levels[6] = 1; levels[7] = 1;
                var s = FixedBattle(js, db, template, 14, 0, levels);
                SpawnFixed(s, db, TestRoute(), 100000f, 500f);
                if (two) SpawnFixed(s, db, TestRoute(), 100000f, 520f);
                Check(CastFixed(s, 14), "预热齐发夹具 " + two);
                FreezeCasts(s);
                var events = TickFor(s, .8f);
                Check(events.Count(x => x.Kind == "endless_bomb" && x.Phase == "launch") == (two ? 2 : 1), "齐发只对另一活敌追加 " + two);
                Check(BombSignCount(s) == (two ? 2 : 1), "主副弹各挂一签 " + two);
                var signs = GetPrivate(s, "endlessBombSigns") as IList;
                if (signs != null)
                {
                    for (int i = 0; i < signs.Count; i++)
                        Check((float)signs[i].GetType().GetField("End").GetValue(signs[i]) > s.Time, "火签未到期先保留 " + two);
                }
                var later = TickFor(s, 4.3f);
                Check(BombSignCount(s) == 0, "火签到期清除 " + two);
                Check(!later.Any(x => x.Kind == "endless_blast" && x.Text == "一炮定音"), "无乙不因屯签合爆 " + two);
            }
        }
        // 孙尚香乙、无齐发：单敌双敌各只发主弹，一签；三签按原规则合爆并从零签逐次 1/2/0。
        {
            foreach (bool two in new[] { false, true })
            {
                var s = FixedBattle(js, db, template, 14, 2, new int[9]);
                SpawnFixed(s, db, TestRoute(), 1000000f, 500f);
                if (two) SpawnFixed(s, db, TestRoute(), 1000000f, 520f);
                Check(CastFixed(s, 14), "乙基础火签夹具 " + two);
                FreezeCasts(s);
                var events = TickFor(s, .8f);
                Check(events.Count(x => x.Kind == "endless_bomb" && x.Phase == "launch") == 1, "乙无齐发只发主弹 " + two);
                Check(BombSignCount(s) == 1, "乙基础挂一签 " + two);
            }
            var single = FixedBattle(js, db, template, 14, 2, new int[9]);
            SpawnFixed(single, db, TestRoute(), 1000000f, 500f);
            var all = new List<BattleEvent>();
            int[] expectedSigns = { 1, 2, 0 };
            for (int cast = 0; cast < 3; cast++)
            {
                Check(CastFixed(single, 14), "乙三签逐次 " + cast);
                FreezeCasts(single);
                all.AddRange(TickFor(single, .8f));
                Check(BombSignCount(single) == expectedSigns[cast], "有效签数 " + cast + " got=" + BombSignCount(single));
                Check(all.Count(x => x.Kind == "endless_blast" && x.Text == "一炮定音") == (cast == 2 ? 3 : 0), "三签在第三次合爆 " + cast);
            }
            Console.WriteLine("A2 乙三签 逐次签数 1/2/0，第三次合爆次数=3");
        }
        // 孙尚香乙、有齐发：不额外发齐发弹、不多挂签；只保留合爆 1.2 倍。
        {
            foreach (bool two in new[] { false, true })
            {
                float[] burst = new float[2];
                for (int v = 0; v < 2; v++)
                {
                    int[] levels = new int[9];
                    if (v == 1) levels[7] = 1; else levels[0] = 1;
                    var s = FixedBattle(js, db, template, 14, 2, levels);
                    AddFixedBombSign(s, new Point2(700f, 500f), 86f, 100f, 10f);
                    AddFixedBombSign(s, new Point2(1000f, 500f), 86f, 100f, 10f);
                    SpawnFixed(s, db, TestRoute(), 1000000f, 1000f);
                    if (two) SpawnFixed(s, db, TestRoute(), 1000000f, 700f);
                    s.SetEndlessFocus(new Point2(700f, 500f), 0);
                    Check(CastFixed(s, 14), "乙齐发对照 " + two + " " + v);
                    FreezeCasts(s);
                    var events = TickFor(s, .8f);
                    Check(events.Count(x => x.Kind == "endless_bomb" && x.Phase == "launch") == 1, "乙有齐发不追加齐发弹 " + two + " " + v);
                    Check(BombSignCount(s) == 0, "乙齐发不额外多挂签 " + two + " " + v);
                    burst[v] = events.Where(x => x.Kind == "endless_blast" && x.Text == "一炮定音").Sum(x => x.Amount);
                }
                Check(burst[1] > burst[0] * 1.1f, "乙齐发仅加强合爆 " + two + " got=" + burst[0] + "/" + burst[1]);
            }
        }
        // 弹跳不递归；逐兔带手动固定爆心时不被飞行改心。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 14, 0, levels);
            SpawnFixed(s, db, TestRoute(), 1000000f, 500f);
            SpawnFixed(s, db, TestRoute(), 1000000f, 520f);
            Check(CastFixed(s, 14), "弹跳不递归夹具");
            FreezeCasts(s);
            var events = TickFor(s, 1.6f);
            Check(events.Count(x => x.Kind == "endless_bomb" && x.Text == "弹跳" && x.Phase == "launch") == 1, "弹跳只一次");
            int[] chase = new int[9]; chase[5] = 1;
            var t = FixedBattle(js, db, template, 14, 0, chase);
            SpawnFixed(t, db, TestRoute(), 1000000f, 500f);
            SpawnFixed(t, db, TestRoute(), 5000f, 520f);
            t.SetEndlessFocus(new Point2(700f, 500f), 0);
            Check(CastFixed(t, 14), "固定爆心夹具");
            FreezeCasts(t);
            var fixedEvents = TickFor(t, .8f);
            var confirm = fixedEvents.FirstOrDefault(x => x.Kind == "endless_bomb" && x.Phase == "confirm");
            Check(confirm != null && Point2.Distance(confirm.Target, new Point2(700f, 500f)) < 1f, "手动固定爆心不追残敌");
        }
        Console.WriteLine("closeout skill checks passed=" + passed);
    }
    private static BattleEvent FbHit(int target, string hero, float at, float actual)
    {
        return new BattleEvent { Kind = "hit", HeroId = hero, TargetEnemyId = target, OccurredAt = at, ActualDamage = actual, Amount = actual, Phase = "impact" };
    }
    private static BattleEvent FbKill(int target, string hero, float at)
    {
        return new BattleEvent { Kind = "kill", HeroId = hero, TargetEnemyId = target, OccurredAt = at, Amount = 2, Phase = "kill" };
    }
    private static string FbSummary(IList<EndlessFeedbackRequest> requests)
    {
        var parts = new List<string>();
        foreach (var r in requests)
            parts.Add(r.Type + ":" + r.HeroIndex + ":" + r.EnemyId + ":" + r.AttackSequenceId + ":" + r.At.ToString("F3") + ":" +
                (r.PlayCue ? "1" : "0") + ":" + (r.Decoration ? "1" : "0") + ":" + r.ComboCount + ":" + r.ComboTier + ":" +
                r.Position.X.ToString("F1") + "," + r.Position.Y.ToString("F1") + ":" + r.Target.X.ToString("F1") + "," + r.Target.Y.ToString("F1"));
        return string.Join("|", parts.ToArray());
    }
    private static void FeedbackFixtureChecks()
    {
        // 空挥零受击；单击未杀一次受击零击破；无来源真实死亡一次中性击破且不归关羽。
        {
            var state = new EndlessFeedbackState();
            var swing = state.Consume(new[] { new BattleEvent { Kind = "endless_cut", HeroId = "guan_yu", AttackSequenceId = 1, RootSequence = 1, Phase = "cast", OccurredAt = .1f } }, .1f);
            Check(swing.Count(x => x.Type == "hit") == 0, "空挥零受击");
            var hitOnly = state.Consume(new[] { FbHit(7, "guan_yu", .2f, 12f) }, .2f);
            Check(hitOnly.Count(x => x.Type == "hit") == 1 && hitOnly.Count(x => x.Type == "kill") == 0, "单击未杀一次受击零击破");
            var neutral = state.Consume(new[] { FbKill(8, null, .3f) }, .3f);
            var kill = neutral.FirstOrDefault(x => x.Type == "kill");
            Check(kill != null && kill.Neutral && kill.HeroIndex == -1, "无来源真实死亡中性击破");
        }
        // 同一步两将命中同敌，第二将致死，重复投递死亡：两次命中保留，唯一击破归第二将。
        {
            var state = new EndlessFeedbackState();
            var events = new[] { FbHit(42, "guan_yu", 1f, 20f), FbHit(42, "zhao_yun", 1f, 80f), FbKill(42, "zhao_yun", 1f), FbKill(42, "zhao_yun", 1f) };
            var requests = state.Consume(events, 1f);
            Check(requests.Count(x => x.Type == "hit") == 2, "同位重复命中两次规则命中保留");
            var kills = requests.Where(x => x.Type == "kill").ToList();
            Check(kills.Count == 1 && kills[0].HeroId == "zhao_yun" && kills[0].HeroIndex == 1, "唯一击破归真实致死者");
            Check(state.Streak == 1, "重复死亡 ID 不计连杀");
            Console.WriteLine("B3 同敌双将 hits=" + requests.Count(x => x.Type == "hit") + " kills=" + kills.Count + " owner=" + kills[0].HeroId + " streak=" + state.Streak);
        }
        // 两路同帧命中，另有一人漏城：两路各有受击反馈，漏城只发城防提示，不冒击杀。
        {
            var state = new EndlessFeedbackState();
            var requests = state.Consume(new[] {
                FbHit(51, "guan_yu", 2f, 10f), FbHit(52, "zhao_yun", 2f, 10f),
                new BattleEvent { Kind = "leak", OccurredAt = 2f, Amount = 1, Position = new Point2(100, 500) }
            }, 2f);
            Check(requests.Count(x => x.Type == "hit") == 2 && requests.Where(x => x.Type == "hit").All(x => x.Decoration), "两路同帧各有受击反馈");
            Check(requests.Count(x => x.Type == "leak") == 1 && requests.Count(x => x.Type == "kill") == 0, "漏城只发城防提示不冒击杀");
            Console.WriteLine("B3 双路命中+漏城 hits=" + requests.Count(x => x.Type == "hit") + " leaks=" + requests.Count(x => x.Type == "leak") + " kills=" + requests.Count(x => x.Type == "kill"));
        }
        // 空点爆弹与同帧两枚独立爆弹：每枚一组主爆，空点零受击，预告不抢播主爆音。
        {
            var state = new EndlessFeedbackState();
            var events = new[] {
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 10, RootSequence = 10, Phase = "launch", OccurredAt = .1f, Target = new Point2(700, 500), SkillRange = 86 },
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 20, RootSequence = 20, Phase = "launch", OccurredAt = .1f, Target = new Point2(1000, 500), SkillRange = 86 },
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 10, RootSequence = 10, Phase = "confirm", OccurredAt = .5f, Target = new Point2(700, 500), SkillRange = 86 },
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 20, RootSequence = 20, Phase = "confirm", OccurredAt = .5f, Target = new Point2(1000, 500), SkillRange = 86 },
                new BattleEvent { Kind = "endless_blast", HeroId = "sun_shangxiang", AttackSequenceId = 11, RootSequence = 10, Phase = "blast", OccurredAt = .5f, SkillRange = 86 },
                new BattleEvent { Kind = "endless_blast", HeroId = "sun_shangxiang", AttackSequenceId = 21, RootSequence = 20, Phase = "blast", OccurredAt = .5f, SkillRange = 86 }
            };
            var requests = state.Consume(events, .5f);
            Check(requests.Count(x => x.Type == "bomb_preview" && !x.PlayCue) == 2, "两枚预告各一次且不抢主爆音");
            Check(requests.Count(x => x.Type == "bomb_blast" && x.PlayCue) == 2, "两枚独立主爆各一次");
            Console.WriteLine("B3 空点双爆 preview=" + requests.Count(x => x.Type == "bomb_preview") + " main=" + requests.Count(x => x.Type == "bomb_blast" && x.PlayCue) + " hits=" + requests.Count(x => x.Type == "hit"));
            Check(requests.Count(x => x.Type == "hit") == 0, "空点爆弹零受击");
            Check(requests.Count(x => x.Type == "blast") == 0, "爆弹伤害圈不重复主爆");
            var again = state.Consume(new[] {
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 10, RootSequence = 10, Phase = "confirm", OccurredAt = .7f, Target = new Point2(700, 500), SkillRange = 86 }
            }, .7f);
            Check(again.Count(x => x.Type == "bomb_blast") == 0, "同一枚弹不重复主爆");
        }
        // 连破边界：0.52 秒延续，0.52 秒加一个模拟步重计；30 Hz 15/16 步同判。
        {
            var state = new EndlessFeedbackState();
            state.Consume(new[] { FbKill(1, "guan_yu", 0f) }, 0f);
            state.Consume(new[] { FbKill(2, "guan_yu", .52f) }, .52f);
            Check(state.Streak == 2 && state.Tier == 0, "间隔 0.52 秒延续");
            state.Consume(new[] { FbKill(3, "guan_yu", .52f + 1f / 30f) }, .52f + 1f / 30f);
            Check(state.Streak == 3, "0.52 秒后一步内仍延续");
            var over = new EndlessFeedbackState();
            over.Consume(new[] { FbKill(1, "guan_yu", 0f) }, 0f);
            over.Consume(new[] { FbKill(2, "guan_yu", .52f + 1f / 30f) }, .52f + 1f / 30f);
            Check(over.Streak == 1, "0.52 秒加一步重计");
            var s15 = new EndlessFeedbackState();
            s15.Consume(new[] { FbKill(1, "guan_yu", 0f) }, 0f);
            s15.Consume(new[] { FbKill(2, "guan_yu", 15f / 30f) }, 15f / 30f);
            Check(s15.Streak == 2, "30Hz 相隔 15 步延续");
            var s16 = new EndlessFeedbackState();
            s16.Consume(new[] { FbKill(1, "guan_yu", 0f) }, 0f);
            s16.Consume(new[] { FbKill(2, "guan_yu", 16f / 30f) }, 16f / 30f);
            Check(s16.Streak == 1, "30Hz 相隔 16 步重计");
        }
        // 同帧 10→42 只播最高新档一次，计数显示 42；音频冷却内更新计数不补播；警报压过连破播报。
        {
            var state = new EndlessFeedbackState();
            var first = new List<BattleEvent>();
            for (int i = 0; i < 10; i++) first.Add(FbKill(100 + i, "guan_yu", 0f));
            state.Consume(first, 0f);
            var jump = new List<BattleEvent>();
            for (int i = 0; i < 32; i++) jump.Add(FbKill(200 + i, "guan_yu", .1f));
            var requests = state.Consume(jump, .1f);
            var combos = requests.Where(x => x.Type == "combo").ToList();
            Check(combos.Count == 1 && combos[0].ComboCount == 42 && combos[0].ComboTier == 3 && combos[0].CrossedTier && combos[0].PlayCue, "同帧 10→42 只播最高新档一次");
            Check(requests.Count(x => x.Type == "combo" && x.PlayCue) == 1, "同帧最高新档主音一次");
            var cooled = new List<BattleEvent>();
            for (int i = 0; i < 3; i++) cooled.Add(FbKill(300 + i, "guan_yu", .2f));
            var coolReq = state.Consume(cooled, .2f);
            Check(state.Streak == 45 && coolReq.Any(x => x.Type == "combo" && !x.PlayCue && x.ComboCount == 45), "冷却内更新计数不补播");
            var alertReq = state.Consume(new[] { FbKill(310, "guan_yu", .3f), new BattleEvent { Kind = "leak", OccurredAt = .3f, Amount = 1 } }, 1.2f);
            var alertCombo = alertReq.FirstOrDefault(x => x.Type == "combo");
            Check(alertCombo != null && !alertCombo.PlayCue && !alertCombo.Announce, "漏怪压过连破播报");
            state.Consume(new[] { new BattleEvent { Kind = "wave", OccurredAt = .4f, Amount = 2 } }, .4f);
            var afterWave = state.Consume(new[] { FbKill(320, "guan_yu", .5f) }, .5f);
            Check(state.Streak == 1 && afterWave.Any(x => x.Type == "combo" && x.ComboCount == 1), "跨波重置连破");
        }
        // 同一事件流重复运行得到同一组请求。
        {
            var events = new List<BattleEvent> {
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 30, RootSequence = 30, Phase = "launch", OccurredAt = 0f },
                new BattleEvent { Kind = "endless_bomb", HeroId = "sun_shangxiang", AttackSequenceId = 30, RootSequence = 30, Phase = "confirm", OccurredAt = .3f, Target = new Point2(700, 500), SkillRange = 86 },
                FbHit(60, "guan_yu", .31f, 20f), FbKill(60, "guan_yu", .31f),
                new BattleEvent { Kind = "wave", OccurredAt = .4f, Amount = 1 }, FbKill(61, "zhao_yun", .5f)
            };
            var a = new EndlessFeedbackState(); var b = new EndlessFeedbackState();
            string sa = FbSummary(a.Consume(events, .31f)); string sb = FbSummary(b.Consume(events, .31f));
            Check(sa == sb, "同一事件流重放请求一致");
        }
        // 同敌 60ms 内亮边取强者；不同目标互不压制。
        {
            var state = new EndlessFeedbackState();
            var r = state.Consume(new[] { FbHit(70, "guan_yu", 1f, 100f), FbHit(70, "zhao_yun", 1.03f, 40f), FbHit(71, "zhao_yun", 1.03f, 30f) }, 1.03f);
            var h = r.Where(x => x.Type == "hit").ToList();
            Check(h.Count == 3 && h[0].Decoration && !h[1].Decoration && h[2].Decoration, "同敌 60ms 内亮边取强者且两路独立");
        }
        // 三将同一动作多目标只让首个命中进入主音候选；持续火跳不抢主音，空挥没有命中候选。
        {
            var state = new EndlessFeedbackState();
            var swing = state.Consume(new[] {
                new BattleEvent { Kind = "endless_cut", HeroId = "guan_yu", AttackSequenceId = 77, RootSequence = 77, ActionKey = "guan.cut", Phase = "cast", OccurredAt = .1f }
            }, .1f);
            Check(swing.Count(x => x.Type == "hit" && x.PlayCue) == 0, "空挥无命中主音候选");
            var events = new[] {
                new BattleEvent { Kind = "endless_cut", HeroId = "guan_yu", AttackSequenceId = 78, RootSequence = 78, ActionKey = "guan.cut", Phase = "cast", OccurredAt = .1f },
                new BattleEvent { Kind = "hit", HeroId = "guan_yu", TargetEnemyId = 1, AttackSequenceId = 78, ActionKey = "guan.cut", DamageTag = "cut", ActualDamage = 20f, OccurredAt = .2f },
                new BattleEvent { Kind = "hit", HeroId = "guan_yu", TargetEnemyId = 2, AttackSequenceId = 78, ActionKey = "guan.cut", DamageTag = "cut", ActualDamage = 20f, OccurredAt = .2f },
                new BattleEvent { Kind = "hit", HeroId = "zhou_yu", TargetEnemyId = 3, AttackSequenceId = 0, ActionKey = "zhou.fire.tick", DamageTag = "fire", ActualDamage = 9f, OccurredAt = .2f }
            };
            var hits = state.Consume(events, .2f).Where(x => x.Type == "hit").ToList();
            Check(hits.Count == 3 && hits.Count(x => x.PlayCue) == 1 && hits[0].PlayCue && !hits[1].PlayCue && !hits[2].PlayCue, "同动作多目标只送一次主音，火跳不抢占");
        }
        Console.WriteLine("feedback fixture checks passed=" + passed);
    }
    private static BattleEvent FindAction(IEnumerable<BattleEvent> events, string key)
    {
        foreach (BattleEvent e in events) if (e.Kind.StartsWith("endless_", StringComparison.Ordinal) && e.ActionKey == key) return e;
        return null;
    }

    // F1：三将稳定动作证据与真实时序；只读事件，不额外改规则。
    private static void F1EventChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // G1 基础横斩：动作键、预计到达与逐敌命中；刀外旁敌不掉血。
        {
            var s = FixedBattle(js, db, template, 0, 0, new int[9]);
            var near = SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            var off = new RouteDefinition { Id = "f1_off", Points = new List<Point2> { new Point2(1700, 1000), new Point2(200, 1000) } };
            var far = SpawnFixed(s, db, off, 100000f, 420f);
            Check(CastFixed(s, 0), "F1 G1 出手");
            var events = TickFor(s, .7f);
            var cut = FindAction(events, "guan.cut");
            Check(cut != null && cut.ImpactAt > cut.OccurredAt, "F1 G1 稳定动作键与预计到达");
            Check(cut != null && Math.Abs((cut.ImpactAt - cut.OccurredAt) - .22f) < .04f, "F1 G1 到达时刻等于剩余命中段");
            var hits = events.Where(x => x.Kind == "hit" && x.HeroId == "guan_yu").ToList();
            Check(hits.Count > 0 && hits.All(x => x.ActionKey == "guan.cut" && x.DamageTag == "cut" && x.ActualDamage > 0f && x.ImpactAt > 0f), "F1 G1 命中带动作键、实扣与到达时刻");
            Check(near.Health < 100000f && far.Health >= 100000f, "F1 G1 只伤刀路内敌");
        }
        // G2 倒卷：从正斩终点反向；每段独立动作键与命中。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 0, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "F1 G2 出手");
            var events = TickFor(s, 1.4f);
            var back = FindAction(events, "guan.back");
            Check(back != null && back.ImpactAt > back.OccurredAt, "F1 G2 倒卷反向动作");
            Check(events.Any(x => x.Kind == "hit" && x.ActionKey == "guan.back" && x.DamageTag == "back"), "F1 G2 倒卷命中来源");
        }
        // G3 青龙过关：续刀与龙震分开标记，3+3 / 4+2 有龙震，3+2 无。
        foreach (int[] split in new[] { new[] { 3, 3 }, new[] { 4, 2 }, new[] { 3, 2 } })
        {
            int[] levels = new int[9]; levels[4] = 1;
            var s = FixedBattle(js, db, template, 0, 1, levels);
            for (int i = 0; i < split[0]; i++) SpawnFixed(s, db, TestRoute(), 40f, 390f - i * 20f);
            Check(CastFixed(s, 0), "F1 G3 出手 " + split[0] + "+" + split[1]);
            TickFor(s, .45f);
            for (int i = 0; i < split[1]; i++) SpawnFixed(s, db, TestRoute(), 40f, 300f - i * 20f);
            var events = TickFor(s, 1.0f);
            var chain = FindAction(events, "guan.chain");
            var shock = FindAction(events, "guan.dragon_shock");
            Check(chain == null || chain.ImpactAt > chain.OccurredAt, "F1 G3 续刀时序");
            Check((shock != null) == (split[0] + split[1] >= 6), "F1 G3 龙震门槛 " + split[0] + "+" + split[1]);
            if (shock != null) Check(shock.ActionKey == "guan.dragon_shock" && shock.ActionRoot != 0, "F1 G3 龙震独立终段标记");
        }
        // G4 单刀赴会：横向重斩、交错单刀与外放刀气各自稳定。
        {
            var s = FixedBattle(js, db, template, 0, 2, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "F1 G4 出手");
            var events = TickFor(s, 2.0f);
            Check(FindAction(events, "guan.cut") != null && FindAction(events, "guan.duel") != null && FindAction(events, "guan.qi") != null, "F1 G4 三动作键");
            var qi = FindAction(events, "guan.qi");
            Check(qi != null && qi.ImpactAt > qi.OccurredAt, "F1 G4 刀气到达时刻");
        }
        // Z1 穿阵枪 / Z2 回马枪：单段原线与反线独立，回刺不改变根动作。
        {
            var s = FixedBattle(js, db, template, 1, 0, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 1), "F1 Z1 出手");
            var events = TickFor(s, .7f);
            var pierce = FindAction(events, "zhao.pierce");
            Check(pierce != null, "F1 Z1 穿阵枪动作键");
            Check(pierce != null && Math.Abs((pierce.ImpactAt - pierce.OccurredAt) - .2f) < .04f, "F1 Z1 到达时刻等于剩余命中段");
            Check(events.Any(x => x.Kind == "hit" && x.ActionKey == "zhao.pierce" && x.ActualDamage > 0f), "F1 Z1 命中带枪段落");
        }
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 1, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 1), "F1 Z2 出手");
            var events = TickFor(s, 1.3f);
            var ret = FindAction(events, "zhao.return");
            Check(ret != null && ret.ActionRoot != 0 && ret.ImpactAt > ret.OccurredAt, "F1 Z2 返刺同根与到达时刻");
        }
        // Z3 长坂回龙：回马枪命中带印者才出现枪印溅射；Z4 七进七出真实跑完七段。
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 1, 1, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            SpawnFixed(s, db, TestRoute(), 100000f, 430f);
            Check(CastFixed(s, 1), "F1 Z3 出手");
            var events = TickFor(s, 1.2f);
            Check(FindAction(events, "zhao.mark_splash") != null && FindAction(events, "zhao.return") != null, "F1 Z3 带印返刺溅射");
        }
        {
            var s = FixedBattle(js, db, template, 1, 2, new int[9]);
            for (int i = 0; i < 40; i++) SpawnFixed(s, db, TestRoute(), 100000f, 420f - i * 8f);
            Check(CastFixed(s, 1), "F1 Z4 出手");
            FreezeCasts(s);
            var events = TickFor(s, 2.4f);
            int dashes = events.Count(x => x.Kind == "endless_dash" && x.ActionKey == "zhao.dash");
            int finals = events.Count(x => x.Kind == "endless_blast" && x.ActionKey == "zhao.final");
            Check(dashes >= 6, "F1 Z4 七段连突 dash=" + dashes);
            Check(finals == 1, "F1 Z4 第七段一次收束 final=" + finals);
        }
        // Y1/Y2 落火、引炬：真实火区 ID 与落地开始时刻，第二火不凭空补爆。
        {
            var s = FixedBattle(js, db, template, 2, 0, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 2), "F1 Y1 出手");
            var zones = new List<BattleSession.EndlessZoneInfo>(); s.GetEndlessZones(zones);
            Check(zones.Count == 1 && zones[0].Id > 0 && zones[0].Start > zones[0].End - 5f, "F1 Y1 火区稳定 ID 与开始时刻");
            var events = TickFor(s, .9f);
            var fireAct = FindAction(events, "zhou.fire");
            Check(fireAct != null, "F1 Y1 落火动作键");
            Check(fireAct != null && Math.Abs((fireAct.ImpactAt - fireAct.OccurredAt) - .16f) < .04f, "F1 Y1 到达时刻等于剩余命中段");
            Check(events.Any(x => x.Kind == "hit" && x.ActionKey == "zhou.fire.tick" && x.DamageTag == "fire"), "F1 Y1 持续火跳来源");
        }
        {
            int[] levels = new int[9]; levels[8] = 1;
            var s = FixedBattle(js, db, template, 2, 0, levels);
            SpawnFixed(s, db, TestRoute(), 100000f, 500f);
            Check(CastFixed(s, 2), "F1 Y2 出手");
            FreezeCasts(s);
            var events = TickFor(s, .5f);
            var zones = new List<BattleSession.EndlessZoneInfo>(); s.GetEndlessZones(zones);
            Check(zones.Count == 2 && zones[0].Id != zones[1].Id, "F1 Y2 第二火区独立 ID");
            Check(FindAction(events, "zhou.fire.second") != null, "F1 Y2 引炬第二火证据");
        }
        // Y3/Y4：真实 surge 与灼杀爆燃各自动作键；只有真实火伤致死才出爆燃。
        {
            int[] levels = new int[9]; levels[3] = 1;
            var s = FixedBattle(js, db, template, 2, 1, levels);
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, TestRoute(), 100000f, 420f - i * 20f);
            Check(CastFixed(s, 2), "F1 Y3 出手");
            var events = TickFor(s, 5.0f);
            Check(FindAction(events, "zhou.surge") != null, "F1 Y3 烈火封江火浪动作键");
        }
        {
            int[] levels = new int[9]; levels[6] = 1; levels[8] = 1;
            var s = FixedBattle(js, db, template, 2, 2, levels);
            for (int i = 0; i < 4; i++) SpawnFixed(s, db, TestRoute(), 500f, 420f - i * 10f);
            Check(CastFixed(s, 2), "F1 Y4 出手");
            var events = TickFor(s, 3.0f);
            var burn = FindAction(events, "zhou.burnout");
            Check(burn != null && burn.DamageTag == "blast", "F1 Y4 灼杀爆燃来源");
        }
    }

    // F1 五项补修的领域用例：枪印通知只在真实挂印/消耗处产生，方向元数据贯通，命中请求保留方向。
    private static void FollowupFixChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // P2-03 甲觉醒长坂回龙：挂印/碎印通知带目标 ID、根号、动作键，且与真实溅射同源。
        {
            int[] lv = new int[9]; lv[8] = 1;
            var s = FixedBattle(js, db, template, 1, 1, lv);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            SpawnFixed(s, db, TestRoute(), 100000f, 410f);
            Check(CastFixed(s, 1), "补修 Z3 出手");
            var events = TickFor(s, 1.4f);
            var marks = events.Where(x => x.Kind == "endless_zhao_mark").ToList();
            var breaks = events.Where(x => x.Kind == "endless_zhao_mark_break").ToList();
            Check(marks.Count > 0 && marks.All(x => x.TargetEnemyId > 0 && x.RootSequence > 0 && x.ActionRoot > 0 && x.ActionKey == "zhao.mark"), "补修 Z3 挂印通知带目标与根号");
            Check(breaks.Count > 0 && breaks.All(x => x.TargetEnemyId > 0 && x.RootSequence > 0 && x.ActionKey == "zhao.mark_break"), "补修 Z3 碎印通知带目标与根号");
            Check(breaks.All(b => marks.Any(m => m.TargetEnemyId == b.TargetEnemyId && m.RootSequence == b.RootSequence)), "补修 Z3 碎印与真实挂印同敌同根");
            Check(events.Any(x => x.Kind == "endless_blast" && x.ActionKey == "zhao.mark_splash"), "补修 Z3 真实溅射仍由原事件驱动");
        }
        // 未觉醒路线：去程可挂印，但不产生碎印或虚构溅射。
        {
            int[] lv = new int[9]; lv[8] = 1;
            var s = FixedBattle(js, db, template, 1, 0, lv);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 1), "补修 Z3 未觉醒出手");
            var events = TickFor(s, 1.4f);
            Check(!events.Any(x => x.Kind == "endless_zhao_mark_break"), "补修 Z3 未觉醒无假碎印");
            Check(!events.Any(x => x.Kind == "endless_blast" && x.ActionKey == "zhao.mark_splash"), "补修 Z3 未觉醒无虚构溅射");
        }
        // P2-04：真实直线命中带方向；持续火跳方向为零。
        {
            var s = FixedBattle(js, db, template, 0, 0, new int[9]);
            SpawnFixed(s, db, TestRoute(), 100000f, 420f);
            Check(CastFixed(s, 0), "补修 G1 出手");
            var events = TickFor(s, .7f);
            var hits = events.Where(x => x.Kind == "hit" && x.ActionKey == "guan.cut" && x.ActualDamage > 0f).ToList();
            Check(hits.Count > 0 && hits.All(x => x.ImpactDirX * x.ImpactDirX + x.ImpactDirY * x.ImpactDirY > .9f), "补修 G1 真实直线命中带单位方向");
        }
        {
            int[] lv = new int[9]; lv[3] = 1;
            var s = FixedBattle(js, db, template, 2, 1, lv);
            for (int i = 0; i < 3; i++) SpawnFixed(s, db, TestRoute(), 100000f, 420f - i * 20f);
            Check(CastFixed(s, 2), "补修 Y3 出手");
            var events = TickFor(s, 3.0f);
            var ticks = events.Where(x => x.Kind == "hit" && x.ActionKey == "zhou.fire.tick").ToList();
            Check(ticks.Count > 0 && ticks.All(x => x.ImpactDirX == 0f && x.ImpactDirY == 0f), "补修 持续火伤不推人");
        }
        // 反馈请求：枪印通知为静默 mark 类型；命中请求保留方向与装饰限频分离。
        {
            var state = new EndlessFeedbackState();
            var e = new BattleEvent { Kind = "endless_zhao_mark", HeroId = "zhao_yun", TargetEnemyId = 77, ActionRoot = 91, RootSequence = 91, AttackSequenceId = 91, ActionKey = "zhao.mark", OccurredAt = 1f };
            var req = state.Consume(new[] { e }, 1f);
            Check(req.Count == 1 && req[0].Type == "mark" && !req[0].PlayCue && !req[0].Announce && req[0].EnemyId == 77, "补修 枪印通知为静默独立请求");
            var h = new BattleEvent { Kind = "hit", HeroId = "zhang_liao", TargetEnemyId = 77, ActualDamage = 20f, Amount = 20f, AttackSequenceId = 92, ActionRoot = 92, RootSequence = 92, ActionKey = "fan", ImpactDirX = 1f, ImpactDirY = 0f, OccurredAt = 1.1f };
            var hitReq = state.Consume(new[] { h }, 1.1f).First(x => x.Type == "hit");
            Check(hitReq.ImpactDirX == 1f && hitReq.ImpactDirY == 0f && hitReq.Decoration, "补修 命中请求保留真实方向且装饰限频独立");
        }
        Console.WriteLine("followup fix checks passed=" + passed);
    }

    private static void CloseoutChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        CloseoutSkillChecks(js, db, template);
        FeedbackFixtureChecks();
        F1EventChecks(js, db, template);
        FollowupFixChecks(js, db, template);
        Console.WriteLine("closeout checks passed=" + passed);
    }

    // 本轮六项补修的领域断言：临阵调度、枪印回收、典韦受控对照。
    private static BattleSession PlayfixSession(JavaScriptSerializer js, GameDatabase db, string template, int seed, int[] roster, bool dispatch = true, bool natural = false)
    {
        var s = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), seed, 15, 4);
        Check(s.HireEndlessOpening(roster[0]), "补修夹具开局 " + roster[0]);
        var d = s.Endless;
        d.Roster.Clear(); foreach (int h in roster) d.Roster.Add(h);
        for (int h = 0; h < 15; h++)
        {
            for (int k = 0; k < 9; k++) d.Levels[h * 9 + k] = k < 3 ? 3 : 1;
            d.Awaken[h] = 1;
        }
        d.Offers.Clear();
        Check(s.RestoreEndlessDraft(d), "补修夹具五席满阶");
        typeof(BattleSession).GetField("dispatchEnabled", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(s, dispatch);
        s.Start(); if (!natural) StopWaves(s); s.DrainEvents();
        return s;
    }
    // 自然推进到首个六波敌将战清波断点，确保窗口、命令时间与续守重放完全一致。
    private static void AdvanceToDispatch(BattleSession s)
    {
        for (int i = 0; i < 30000 && !s.DispatchOpen && s.State == BattleState.Running; i++) { s.Tick(1f / 30f); s.DrainEvents(); }
        Check(s.DispatchOpen && s.State == BattleState.Running, "补修 01 自然清波开放调度窗口");
    }
    private static void OpenDispatchWindow(BattleSession s, int wave)
    {
        SetPrivate(s, "<CurrentWave>k__BackingField", wave);
        typeof(BattleSession).GetMethod("AdvanceDispatchWindow", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, null);
    }
    private static EnemyUnit PlayfixTarget(BattleSession s, int h)
    {
        return (EnemyUnit)typeof(BattleSession).GetMethod("EndlessTarget", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, new object[] { h });
    }
    private static void PlayfixDispatchChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        int[] roster = { 1, 0, 2, 7, 10 };
        int seed = OpeningSeed(1);
        // 开放条件：全员满阶 + 六波敌将战结束 + 本局仍在进行；关闭对照与非六波均不开放。
        {
            var s = PlayfixSession(js, db, template, seed, roster);
            OpenDispatchWindow(s, 41);
            Check(!s.DispatchOpen, "补修 01 非敌将战波次不开放调度");
            OpenDispatchWindow(s, 42);
            Check(s.DispatchOpen && s.DispatchWindow == 42, "补修 01 第 42 波敌将战结束开放一次");
            var off = PlayfixSession(js, db, template, seed, roster, false);
            OpenDispatchWindow(off, 42);
            Check(!off.DispatchOpen, "补修 01 关闭调度对照不开放");
            var young = PlayfixSession(js, db, template, seed, roster);
            young.Endless.Levels[10 * 9 + 3] = 0;
            OpenDispatchWindow(young, 42);
            Check(!young.DispatchOpen, "补修 01 未满阶不开放");
            uint recruit = s.Endless.RecruitRng.State, card = s.Endless.CardRng.State;
            int funds = s.Endless.Funds, serial = s.Endless.OfferSerial;
            Check(!s.ApplyEndlessDispatch(-1, 1) && !s.ApplyEndlessDispatch(5, 1) && !s.ApplyEndlessDispatch(0, 0) && !s.ApplyEndlessDispatch(0, 4),
                "补修 01 非法席位与非法偏好均被拒绝");
            Check(s.Endless.Funds == funds && s.Endless.RecruitRng.State == recruit && s.Endless.CardRng.State == card && s.Endless.OfferSerial == serial,
                "补修 01 非法提交不扣款、不换牌、不推进随机序列");
            s.SetPaused(true);
            s.Endless.Earn(BattleSession.DispatchCost - s.Endless.Funds - 1);
            Check(!s.ApplyEndlessDispatch(0, 1) && s.DispatchOpen, "补修 01 299 军功不足不扣款且窗口保留");
            s.Endless.Earn(1);
            Check(s.ApplyEndlessDispatch(0, 1), "补修 01 300 军功确认");
            Check(s.Endless.Funds == 0 && s.DispatchSeat == 0 && s.DispatchPref == BattleSession.DispatchPrefBoss && s.DispatchUntilWave == 48,
                "补修 01 只扣一次、席位偏好与有效期正确");
            Check(!s.ApplyEndlessDispatch(0, 2) && !s.SkipEndlessDispatch(), "补修 01 重复提交与重复跳过均无效");
            Check(s.Endless.Funds == 0 && s.Endless.CardRng.State == card, "补修 01 重复操作不多扣不换牌");
        }
        // 断点与指令重放：自然跑过六波敌将战，确认后不重复付款、不丢有效选择、连续续守一致。
        {
            var s = PlayfixSession(js, db, template, seed, roster, true, true);
            AdvanceToDispatch(s);
            int funds = s.Endless.Funds;
            Check(funds >= BattleSession.DispatchCost, "补修 01 自然军功足够调度 funds=" + funds);
            Check(s.ApplyEndlessDispatch(0, 1), "补修 01 自然局确认调度");
            Check(s.Endless.Funds == funds - BattleSession.DispatchCost, "补修 01 自然局只扣一次");
            var cp = js.Deserialize<EndlessCheckpoint>(js.Serialize(s.LastCheckpoint));
            Check(cp != null && cp.DispatchSeat == 1 && cp.DispatchPref == 1 && cp.Commands.Any(x => x.Type == 10),
                "补修 01 调度选择进入断点与命令日志");
            // 夹具的五席由 RestoreEndlessDraft 固定，不产生招募命令，故不能用冷启重放还原阵容；
            // 指令重放与连续续守由同源 Unity 长局（真实招募/研习命令）在验收脚本中覆盖。
            // 这里核对断点字段、命令日志与序列化往返，保证存档契约不被静默破坏。
            var round = js.Deserialize<EndlessCheckpoint>(js.Serialize(cp));
            Check(round.DispatchSeat == cp.DispatchSeat && round.DispatchPref == cp.DispatchPref && round.DispatchUntilWave == cp.DispatchUntilWave &&
                round.DispatchSkipped == cp.DispatchSkipped && round.Commands.Length == cp.Commands.Length,
                "补修 01 调度断点序列化往返一致");
            var legacyCp = new EndlessCheckpoint { Version = 1, Seed = seed, PoolSize = 15, Roster = new[] { 1 } };
            Check(legacyCp.DispatchWindow == 0 && legacyCp.DispatchSeat == 0 && legacyCp.DispatchUntilWave == 0,
                "补修 01 旧档缺省为无调度");
        }
        // 跳过、失效与取消：跳过组等同关闭对照，机会不重开。
        {
            var s = PlayfixSession(js, db, template, seed, roster, true, true);
            AdvanceToDispatch(s);
            int window = s.DispatchWindow;
            uint card = s.Endless.CardRng.State; int funds = s.Endless.Funds;
            Check(s.SkipEndlessDispatch() && !s.DispatchOpen && s.DispatchSkipped == window, "补修 01 跳过本次");
            Check(s.Endless.Funds == funds && s.Endless.CardRng.State == card && !s.SkipEndlessDispatch(), "补修 01 跳过不扣款不换牌不重复");
            var cp = js.Deserialize<EndlessCheckpoint>(js.Serialize(s.LastCheckpoint));
            Check(cp != null && cp.DispatchSkipped == window && cp.Commands.Any(x => x.Type == 11),
                "补修 01 跳过进入断点与命令日志，机会不会重开");
        }
        // 三种偏好在可区分的目标布局中确实改靶，且只作用于被调度的武将；手动集火优先。
        {
            var layout = new Func<BattleSession, int[]>(sess =>
            {
                var route = TestRoute();
                var crowd = SpawnFixed(sess, db, route, 100000f, 500f);
                crowd.Position = new Point2(900, 640);
                for (int i = 0; i < 3; i++) { var near = SpawnFixed(sess, db, route, 100000f, 500f); near.Position = new Point2(900 - 30 * (i + 1), 640); }
                var boss = SpawnFixedDef(sess, db, "boss_zhang_jiao", route, 100000f, 400f); boss.Position = new Point2(400, 640);
                var head = SpawnFixed(sess, db, route, 100000f, 900f); head.Position = new Point2(1500, 640);
                return new[] { crowd.Id, boss.Id, head.Id };
            });
            foreach (int pref in new[] { 1, 2, 3 })
            {
                var s = PlayfixSession(js, db, template, seed, roster);
                int[] ids = layout(s);
                OpenDispatchWindow(s, 42);
                s.Endless.Earn(BattleSession.DispatchCost);
                EnemyUnit before = PlayfixTarget(s, 1);
                Check(s.ApplyEndlessDispatch(0, pref), "补修 01 确认偏好 " + pref);
                EnemyUnit after = PlayfixTarget(s, 1), other = PlayfixTarget(s, 2);
                Check(after != null, "补修 01 偏好 " + pref + " 有合法目标");
                int want = pref == 1 ? ids[1] : pref == 2 ? ids[2] : ids[0];
                Check(after.Id == want, "补修 01 偏好 " + pref + " 选中对应目标 got=" + after.Id + " want=" + want);
                Check(before != null && before.Id == ids[2], "补修 01 无偏好时默认队首");
                Check(other != null && other.Id == ids[2], "补修 01 其他武将选敌不受影响 " + pref);
                if (pref == 2) Check(s.DispatchRetargets == 0, "补修 01 拦截队首与原队首一致不计改靶");
                else Check(s.DispatchRetargets > 0, "补修 01 记录有效改靶次数 " + pref);
                Check(s.SetEndlessFocus(new Point2(400, 640), 0), "补修 01 手动集火");
                EnemyUnit held = PlayfixTarget(s, 1);
                Check(held != null && held.Id == ids[1], "补修 01 手动集火优先于偏好 " + pref);
                s.ClearEndlessFocus(true);
                Check(PlayfixTarget(s, 1).Id == want, "补修 01 松开恢复尚有效的偏好 " + pref);
                FreezeCasts(s);
                foreach (var unit in s.Enemies) unit.StunUntil = 2f;
                var intended = s.Enemies.Find(e => e.Id == want);
                float hp = intended.Health;
                Check(CastFixed(s, 1), "调度后出枪");
                FreezeCasts(s);
                var strikes = TickFor(s, .36f);
                Console.WriteLine("dispatch pref={0} before={1} after={2} hit={3} funds={4}", pref, before.Id, want, hp - intended.Health, s.Endless.Funds);
                Check(strikes.Any(e => e.Kind == "hit" && e.TargetEnemyId == want && e.HeroId == "zhao_yun"), "调度实际命中 " + pref);
                OpenDispatchWindow(s, 48);
                Check(s.DispatchPref == 0 && s.DispatchSeat == -1, "补修 01 下次敌将战结束失效 " + pref);
            }
        }
        var ignored = PlayfixSession(js, db, template, seed, roster);
        OpenDispatchWindow(ignored, 42);
        OpenDispatchWindow(ignored, 48);
        Check(ignored.DispatchWindow == 48, "未处理窗口到期换新");
        Console.WriteLine("playfix dispatch checks passed=" + passed);
    }
    private static void PlayfixMarkChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        int[] lv = new int[9]; lv[8] = 1;
        var s = FixedBattle(js, db, template, 1, 1, lv);
        SpawnFixed(s, db, TestRoute(), 100000f, 420f);
        SpawnFixed(s, db, TestRoute(), 100000f, 410f);
        Check(CastFixed(s, 1), "补修 02 去程出手");
        var events = TickFor(s, 1.4f);
        Check(events.Any(x => x.Kind == "endless_zhao_mark") && events.Any(x => x.Kind == "endless_zhao_mark_break"),
            "补修 02 挂印与真实碎印均在");
        Check(events.Any(x => x.Kind == "endless_blast" && x.ActionKey == "zhao.mark_splash"), "补修 02 真实溅射不受清理影响");
        var marks = GetPrivate(s, "zhaoMarks") as IDictionary;
        Check(marks != null && marks.Count == 0, "补修 02 相关动作完成后领域侧无残留");
        Check(!events.Any(x => x.Kind == "endless_zhao_mark_expire" && x.Phase != "expire"), "补修 02 过期通知不冒充碎印");
        // 两次出枪相隔 0.4 秒，第一根碎印时第二根尚待返刺。
        var pair = FixedBattle(js, db, template, 1, 1, lv);
        var unit = SpawnFixed(pair, db, TestRoute(), 100000f, 420f);
        CastFixed(pair, 1); FreezeCasts(pair); TickFor(pair, .4f);
        CastFixed(pair, 1); FreezeCasts(pair); TickFor(pair, .35f);
        var roots = (Dictionary<int, HashSet<int>>)GetPrivate(pair, "zhaoMarks");
        Check(roots[unit.Id].Count == 2, "两根枪印并存");
        var first = TickFor(pair, .2f);
        Check(roots[unit.Id].Count == 1 && first.Count(e => e.Kind == "endless_zhao_mark_break") == 1, "先返刺只消耗第一根");
        pair.SetPaused(true); pair.Tick(2f);
        Check(roots[unit.Id].Count == 1, "暂停保留另一根");
        pair.SetPaused(false);
        ((IList)GetPrivate(pair, "endlessActions")).Clear();
        var expired = TickFor(pair, .1f);
        Check(roots.Count == 0 && expired.Count(e => e.Kind == "endless_zhao_mark_expire") == 1 &&
            !expired.Any(e => e.Kind == "endless_zhao_mark_break" || e.Kind == "hit"), "取消最后返刺静默回收");
        Console.WriteLine("playfix mark checks passed=" + passed);
    }
    private static void PlayfixChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 咬定必须来自实中，空挥不能隔空挂伤。边界内外相差一像素。
        foreach (int distance in new[] { 100, 175, 176, 500 })
        {
            int[] cards = new int[9]; cards[7] = 1;
            var dw = FixedBattle(js, db, template, 7, 0, cards);
            var foe = SpawnFixedDef(dw, db, distance == 100 ? "boss_zhang_jiao" : "infantry",
                HeroRoute(dw, 1000, 600), 100000, 1000 - distance);
            CastFixed(dw, 7); FreezeCasts(dw);
            var hits = TickFor(dw, 1.4f);
            bool inside = distance <= 175;
            Console.WriteLine("DianWei distance={0} damage={1} hits={2}", distance, dw.EndlessDamage[7], hits.Count(x => x.Kind == "hit"));
            Check((foe.Health < foe.MaxHealth) == inside && (dw.EndlessDamage[7] > 0) == inside, "典韦圈外空挥不得隔空挂伤 " + distance);
            Check(Math.Abs(foe.MaxHealth - foe.Health - dw.EndlessDamage[7]) < .01 && dw.EndlessDamage.Sum() == dw.EndlessDamage[7], "典韦实伤独立归属");
        }
        {
            var dw = FixedBattle(js, db, template, 7, 1, new int[9]);
            SpawnFixed(dw, db, HeroRoute(dw, 1000, 600), 1, 900);
            SetPrivate(dw, "dianStacks", 6); CastFixed(dw, 7); FreezeCasts(dw); TickFor(dw, 1f);
            Check(dw.EndlessDamage[7] == 1 && dw.EndlessKills[7] == 1 && dw.DefeatedCount == 1, "典韦双戟残血只计一次");
        }
        PlayfixDispatchChecks(js, db, template);
        PlayfixMarkChecks(js, db, template);
    }

    private static void MarketChecks()
    {
        var table = new List<string>{"id,card,route,seal,benefit,detail"};
        int subsets=0, singles=0;
        for(int h=0;h<15;h++)
        for(int r=0;r<=2;r++)
        {
            var d=new EndlessDraft(332);
            d.Roster.Add(h); d.Awaken[h]=r;
            for(int k=0;k<9;k++)
            {
                int id=9*h+k;
                string seal=EndlessCardPreview.Seal(d,id), effect=EndlessCardPreview.Benefit(d,id), desc=EndlessCardPreview.Describe(d,id);
                Check(seal.Length==2 && effect.Length>0 && desc.Length>0,"双字与收益 "+id);
                table.Add(string.Join(",",id,EndlessRoster.CardName(id),r,seal,effect,desc));
            }
            for(int mask=0;mask<512;mask++)
            {
                for(int k=0;k<9;k++)d.Levels[9*h+k]=(mask>>k)&1;
                int level=d.HeroTotal(h);
                if((level<4)!=(r==0) || level>8)continue;
                if(Enumerable.Range(0,9).Any(k=>d.CardLevel(h,k)>0 && !EndlessRoster.MeetsPrerequisite(d,h,k)))continue;
                var choices=d.Candidates();
                Check((level==8)==(choices.Count==0) && choices.All(id=>d.Level(id)==0),"九选八 "+h+"/"+mask);
                subsets++;
                if(level==7 && choices.Count==1)singles++;
            }
        }
        string path=Environment.GetEnvironmentVariable("V12_CARDS");
        if(!string.IsNullOrEmpty(path))System.IO.File.WriteAllLines(path,table.ToArray(),System.Text.Encoding.UTF8);
        for(int route=1;route<=2;route++)
        for(int hero=0;hero<15;hero++)
        {
            int seed=0;
            while(!new EndlessDraft(seed).Opening.Contains(hero))seed++;
            var d=new EndlessDraft(seed);
            Check(d.HireOpening(hero),"主将");
            int[] prices={100,150,220,300,380};
            for(int n=0;n<40;n++)
            {
                int bill=prices[n/8];
                if(n>0 && n%8==0)
                {
                    Check(!d.CanRefresh && d.Offers.Count==0,"满阶退池");
                    d.Earn(d.Price);
                    Check(d.HireChoice(d.Opening[0],d.Roster.Count),"新招武将进池");
                }
                d.Earn(bill+19-d.Funds);
                Check(d.StudyPrice==bill && !d.CanRefresh && !d.Refresh(),"重抽差一");
                d.Earn(1);
                var old=d.Offers.ToArray();
                if(d.Candidates().Count>3)
                    Check(d.Refresh() && d.Offers.Any(id=>!old.Contains(id)) && d.Funds==bill,"重抽新牌");
                else Check(!d.Refresh(),"无新牌不能重抽");
                int id0=d.Offers.First(),serial=d.OfferSerial,cash=d.Funds;
                Check(d.Buy(id0,serial) && !d.Buy(id0,serial) && cash-d.Funds==bill,"跨档只付一次");
                Check((d.Pending>=0)==(n%8==3),"四阶免费");
                if(d.Pending>=0)Check(d.ChooseAwaken(route),"觉醒");
                var restored=EndlessDraft.Restore(d.Capture());
                Check(restored!=null && restored.StudyPrice==d.StudyPrice && restored.Offers.SequenceEqual(d.Offers),"恢复报价");
            }
            Check(d.Roster.All(h=>d.HeroTotal(h)==8 && d.Awaken[h]==route) && d.Offers.Count==0,"全队满阶");
        }
        foreach(int h in new[]{0,1,2,3,11})
        {
            var audio=new EndlessFeedbackState();
            var hits=Enumerable.Range(1,16).Select(i=>new BattleEvent{Kind="hit",HeroId=EndlessRoster.Get(h).Id,
                AttackSequenceId=24,TargetEnemyId=i,ActualDamage=2}).ToList();
            Check(audio.Consume(hits,0).Count(x=>x.PlayCue)==1 && audio.Consume(hits,.3f).All(x=>!x.PlayCue),"群攻单重音 "+h);
        }
        Console.WriteLine("V12 cards=405 routes=30 subsets="+subsets+" single="+singles);
    }
    private static void V12Checks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        foreach (int action in new[]{-1,0,1,2})
        {
            var b = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), action < 0 ? 2999 : 332,15,action < 0 ? 6 : 5);
            if (action >= 0) typeof(BattleSession).GetField("dispatchEnabled", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(b,true);
            int[] heroes={11,0,1,3,9}, routes={2,1,2,1,2};
            var draft=b.Endless;
            Check(b.HireEndlessOpening(11),"孙策开局");
            b.Start();
            int full=0;
            for(int i=0;i<90000 && b.State==BattleState.Running;i++)
            {
                int n=draft.Roster.Count;
                if(draft.Pending>=0) Check(b.EndlessAwaken(routes[Array.IndexOf(heroes,draft.Pending)]),"觉醒");
                else if(n<5 && draft.Funds>=draft.Price) Check(b.HireEndlessChoice(heroes[n],n),"招募");
                else if(n==5 && draft.Offers.Count>0 && draft.Funds>=draft.StudyPrice) Check(b.EndlessBuy(draft.Offers[0]),"成交");
                else if(n==5 && draft.Offers.Count==0)
                {
                    if(full==0)full=b.CurrentWave;
                    if(action<0){
                        Check(!b.DispatchOpen && b.DispatchSeat<0 && !b.ApplyEndlessDispatch(0,1) && !b.SkipEndlessDispatch(),"新局禁止调度");
                        if(b.CurrentWave>full+1)break;
                    }else if(b.DispatchOpen && draft.Funds>=300)break;
                }
                b.Tick(1f/30); b.DrainEvents();
            }
            Check(full>0 && b.State==BattleState.Running,"满阶且存活");
            if(action==1)Check(b.ApplyEndlessDispatch(0,1),"历史付款");
            if(action==2)Check(b.SkipEndlessDispatch(),"历史跳过");
            var cp=b.LastCheckpoint;
            Check(cp!=null && (action>=0 || (cp.DispatchWindow==0 && !cp.Commands.Any(c=>c.Type==10||c.Type==11))),"新局清波无调度");
            for(int cold=0;cold<2;cold++)
            {
                b=BattleSession.ContinueEndless(db,js.Deserialize<LevelDefinition>(template),js.Deserialize<EndlessCheckpoint>(js.Serialize(cp)));
                Check(b!=null && b.Endless.Funds==cp.Funds && b.DefeatedCount==cp.Kills && b.DispatchSeat==cp.DispatchSeat-1 &&
                    b.DispatchPref==cp.DispatchPref && !b.DispatchOpen && !b.ApplyEndlessDispatch(0,1) && !b.SkipEndlessDispatch(),"冷启 "+action+" "+cold);
                cp=b.LastCheckpoint;
            }
            Console.WriteLine("V12 cold x2 action={0} full={1} wave={2} funds={3} pref={4}",action,full,b.CurrentWave,cp.Funds,b.DispatchPref);
            if(action<0)
            {
                // 独立耐久夹具只提高城防，避免把实际城破波次误作退场测试的前置条件。
                int limit=(b.CurrentWave+5)/6*6+6, cash=b.Endless.Funds;
                for(int i=0;i<90000 && b.State==BattleState.Running && b.CurrentWave<=limit;i++)
                {
                    typeof(BattleSession).GetProperty("CastleHealth").SetValue(b,999,null);
                    b.Tick(1f/30); b.DrainEvents();
                    Check(b.Endless.Funds>=cash && b.DispatchRetargets==0 && !b.DispatchOpen,"满阶持续自动");
                    cash=b.Endless.Funds;
                }
                Check(b.CurrentWave>limit && b.LastCheckpoint.DispatchWindow==0 && !b.LastCheckpoint.Commands.Any(c=>c.Type==10||c.Type==11),"跨两次敌将战");
                Console.WriteLine("V12 auto guard through "+limit);
            }
            if(action==1){
                while(b.CurrentWave<=cp.DispatchUntilWave && b.State==BattleState.Running){b.Tick(1f/30);b.DrainEvents();}
                Check(b.CurrentWave>cp.DispatchUntilWave && b.DispatchSeat<0 && b.DispatchPref==0,"旧指令自然到期");
            }
        }
    }
    private static void V11Checks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        var old = js.Deserialize<EndlessCheckpoint>(System.IO.File.ReadAllText("docs/engineering/endless-v1-rules4-checkpoint.json"));
        var prior = BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), old);
        Check(prior != null && prior.Endless.RulesVersion == 4 && prior.DispatchPref == 1, "规则4实局回放");
        old.DraftRules = 7;
        Check(BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), old) == null, "禁止未来规则");
        var preview = new EndlessDraft(83);
        uint cardSeed = preview.CardRng.State, hireSeed = preview.RecruitRng.State;
        for (int id = 0; id < EndlessRoster.StandardCount; id++)
        {
            for (int route = 0; route <= 2; route++)
            {
                preview.Awaken[id / 9] = route;
                for (int level = 0; level < (id % 9 < 3 ? 3 : 1); level++)
                {
                    preview.Levels[id] = level;
                    string detail = EndlessCardPreview.Describe(preview, id);
                    Check(!string.IsNullOrEmpty(detail) && (id % 9 >= 3 || detail.Contains("→")), "卡面预览 " + id);
                }
            }
        }
        Check(cardSeed == preview.CardRng.State && hireSeed == preview.RecruitRng.State, "预览不改变抽取");
        preview.Levels[11] = 1;
        Check(EndlessCardPreview.Describe(preview, 11).Contains("1.09 秒 → 0.96 秒"), "疾风实际间隔");
        int[] seen = new int[15];
        for (int seed=0;seed<2000;seed++)
        {
            var d = new EndlessDraft(seed,15,5);
            Check(d.RulesVersion == 5 && d.Opening.Any(EndlessRoster.CanLead), "新局清兵");
            d.Earn(600);
            Check(d.HireOpening(d.Opening[0]), "首选");
            while (d.Roster.Count < 5)
            {
                int batch = d.Roster.Count;
                var picks = d.Opening.ToArray();
                Check(picks.Distinct().Count()==3 && picks.All(h=>!d.Roster.Contains(h)), "不重复");
                Check(picks.Select(EndlessRoster.RoleGroup).Distinct().Count()>=2, "定位");
                foreach (int h in picks) seen[h]++;
                var rng=d.CardRng.State; var cards=d.Offers.ToArray();
                Check(d.HireNext()<0 && !d.HireChoice(-1,batch) && d.HireChoice(picks[1],batch) && !d.HireChoice(picks[0],batch), "越界和重复");
                Check(rng==d.CardRng.State && cards.SequenceEqual(d.Offers), "选将不动牌");
            }
            Check(d.Funds==0 && d.Opening.Count==0, "满席");
        }
        Console.WriteLine("V11 2000 seeds " + string.Join(",",seen));
        Check(seen.Min()>0,"覆盖");
        var small = new EndlessDraft(1,3);
        small.HireOpening(small.Opening[0]);
        Check(small.Opening.Count==2 && small.HireChoice(small.Opening[0],1) && small.Opening.Count==1 && !small.HireChoice(small.Opening[0],2),"小池与余额");
        small.Earn(150);
        Check(small.HireChoice(small.Opening[0],2) && small.Opening.Count==0,"空池");
    }
    // 来自两个 Windows 候选版的合成对局，旧文件均未写战斗版本。
    // 原版 Windows RC2 / RC3 在相同买牌脚本下的结果。固定快照来自两版发行程序，不能用待测实现更新。
    private static string RevisionSnapshot(BattleSession s)
    {
        var d = s.Endless;
        var fmt = System.Globalization.CultureInfo.InvariantCulture;
        return string.Join("|", s.State, s.CurrentWave, s.Time.ToString("R", fmt), s.CastleHealth, s.DefeatedCount,
            s.LeakedCount, d.Funds, string.Join("/", d.Roster), string.Join("/", d.Offers), string.Join("/", s.EndlessCasts),
            string.Join("/", s.EndlessDamage.Select(z => z.ToString("R", fmt))), string.Join("/", s.EndlessKills),
            d.CardRng.State, d.RecruitRng.State);
    }
    private static void RevisionMatrix(JavaScriptSerializer js, GameDatabase db, string template)
    {
        var rows = js.Deserialize<Dictionary<string,string>[]>(System.IO.File.ReadAllText(
            "UnityGame/Tests/Fixtures/endless-rule6-pairs.json"));
        var pairs = rows.ToDictionary(r => r["name"]);
        Check(pairs.Count == 60, "缺少原版断点");
        Func<LevelDefinition> copy = () => js.Deserialize<LevelDefinition>(template);
        int ambiguous = 0, different = 0, total = 0;
        foreach (var row in rows)
        foreach (int source in new[] { 2, 3 })
        foreach (bool marked in new[] { false, true })
        {
            var cp = js.Deserialize<EndlessCheckpoint>(row["input" + source]);
            if (marked) cp.CombatRevision = source;
            var prev = cp.Wave == 18 ? js.Deserialize<EndlessCheckpoint>(pairs[cp.Seed + "-17"]["input" + source]) : null;
            string before = js.Serialize(cp), label = row["name"] + " RC" + source + (marked ? " 指定" : " 自动");
            bool both = !marked && row["input2"] == row["input3"];
            int expected = both ? 3 : source;
            var b = BattleSession.ContinueEndlessWithFactory(db, copy, cp, prev);
            Check(b != null && b.Endless.CombatRevision == expected && b.EndlessCombatRevisionAmbiguous == both &&
                RevisionSnapshot(b) == row["start" + expected] && js.Serialize(cp) == before, "恢复 " + label);
            for (int i = 0; i < 30000 && b.State == BattleState.Running && b.LastCheckpoint.Wave < cp.Wave + 2; i++)
            {
                var d = b.Endless;
                if (d.Pending >= 0) Check(b.EndlessAwaken(1), label);
                else if (d.Offers.Count > 0 && d.Funds >= d.StudyPrice) Check(b.EndlessBuy(d.Offers[0]), label);
                b.Tick(1f / 30); b.DrainEvents();
            }
            string end = RevisionSnapshot(b);
            Check(b.LastCheckpoint.Wave == cp.Wave + 2 && b.LastCheckpoint.CombatRevision == expected &&
                end == row["end" + expected], "续守两波 " + label);
            var cold = BattleSession.ContinueEndless(db, copy(), js.Deserialize<EndlessCheckpoint>(js.Serialize(b.LastCheckpoint)));
            Check(cold != null && cold.Endless.CombatRevision == expected && RevisionSnapshot(cold) == end, "再次冷启 " + label);
            if (both) ambiguous++;
            if (end != row["end" + source] || row["start" + source] != row["start" + expected]) different++;
            total++;
        }
        Check(total == 240 && ambiguous == 74 && different == 9, "同号旧档差异清单发生变化");
        Console.WriteLine("Compatibility OK auto=120 marked=120 cold=240 ambiguousPairs=37 sourceDifferences=9");
    }

    private static void RevisionReplayChecks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        Func<string, EndlessCheckpoint> load = name => js.Deserialize<EndlessCheckpoint>(
            System.IO.File.ReadAllText("UnityGame/Tests/Fixtures/endless-" + name + ".json"));
        Func<EndlessCheckpoint, BattleSession> replay = cp =>
            BattleSession.ContinueEndless(db, js.Deserialize<LevelDefinition>(template), cp);
        foreach (int revision in new[] { 2, 3 })
        {
            var cp = load("rc" + revision + "-10-18");
            string before = js.Serialize(cp);
            var b = replay(cp);
            Check(b != null && b.CurrentWave == 18 && b.DefeatedCount == 1250, "同号旧档恢复 RC" + revision);
            Check(b.Endless.CombatRevision == revision && !b.EndlessCombatRevisionAmbiguous &&
                b.LastCheckpoint.CombatRevision == 0, "唯一匹配，读取不迁移");
            Check(EndlessDraft.Restore(b.Endless.Capture()).CombatRevision == revision, "牌池快照保留版本");
            Check(EndlessCardPreview.Describe(b.Endless, 36).Contains("4.46") == (revision == 3) &&
                EndlessCardPreview.Benefit(b.Endless, 132).Contains("+18%") == (revision == 3), "卡面不串版");
            Check(js.Serialize(cp) == before, "续守不能改写旧档");
            // 按原程序相同的购买顺序继续两波，不能在退出重放后切回新战斗逻辑。
            for (int step = 0; step < 18000 && b.State == BattleState.Running && b.LastCheckpoint.Wave < 20; step++)
            {
                var d = b.Endless;
                if (d.Pending >= 0) Check(b.EndlessAwaken(1), "续守觉醒");
                else if (d.Offers.Count > 0 && d.Funds >= d.StudyPrice) Check(b.EndlessBuy(d.Offers[0]), "续守购买");
                b.Tick(1f / 30); b.DrainEvents();
            }
            Check(b.LastCheckpoint.Wave == 20 && b.DefeatedCount == 1446 && b.CastleHealth == 30 &&
                b.Endless.Funds == 200 && b.Endless.Offers.SequenceEqual(new[] { 66, 38, 30 }) &&
                b.EndlessCasts[7] == (revision == 2 ? 127 : 0) &&
                Math.Abs(b.Time - (revision == 2 ? 160.36667f : 156.6f)) < .001f, "原版两波战果 RC" + revision);
            var cold = replay(js.Deserialize<EndlessCheckpoint>(js.Serialize(b.LastCheckpoint)));
            Check(b.LastCheckpoint.CombatRevision == revision && cold != null &&
                cold.Endless.CombatRevision == revision && !cold.EndlessCombatRevisionAmbiguous, "续打后只重放指定版本");
            Check(cold != null && cold.EndlessDamage.SequenceEqual(b.EndlessDamage) &&
                cold.EndlessCasts.SequenceEqual(b.EndlessCasts), "再冷启保留实际战斗统计");
            cp.CombatRevision = 5 - revision;
            Check(replay(cp) == null, "错误标记不可改用另一版");
        }
        var ambiguous = load("rc2-8-17");
        var fallback = replay(ambiguous);
        Check(fallback != null && fallback.EndlessCombatRevisionAmbiguous && fallback.Endless.CombatRevision == 3, "无证据时默认 RC3");
        ambiguous.CombatRevision = 99;
        Check(replay(ambiguous) == null, "不支持的战斗版本");
        ambiguous.CombatRevision = 2;
        ambiguous.Time += 1f / 30;
        Check(replay(ambiguous) == null, "拒绝清波后伪造时刻");
        for (int rules = 1; rules <= 6; rules++)
        {
            int seed = 1;
            while (seed < 1000 && !new EndlessDraft(seed, 15, rules).Opening.Contains(0)) seed++;
            var run = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), seed, 15, rules);
            Check(run.HireEndlessOpening(0), "旧局招募");
            run.Start();
            NextCheckpoint(run, 0);
            var first = run.LastCheckpoint;
            Check(first.CombatRevision == (rules == 6 ? 3 : 0), "仅规则6写战斗版本");
            var restored = replay(js.Deserialize<EndlessCheckpoint>(js.Serialize(first)));
            Check(restored != null && restored.Endless.RulesVersion == rules && !restored.DispatchOpen, "旧局首次冷启");
            NextCheckpoint(restored, 1);
            NextCheckpoint(restored, 2);
            var third = restored.LastCheckpoint;
            var again = replay(js.Deserialize<EndlessCheckpoint>(js.Serialize(third)));
            Check(again != null && again.CurrentWave == 3 && again.EndlessDamage.SequenceEqual(restored.EndlessDamage) &&
                !again.DispatchOpen, "规则续打两波再冷启 " + rules);
            if (rules < 6)
            {
                third.CombatRevision = 3;
                Check(replay(third) == null, "旧规则不可套用规则6");
                continue;
            }
            third.CombatRevision = 0;
            first.CombatRevision = 2;
            int calls = 0;
            Func<BattleSession> paired = () => BattleSession.ContinueEndlessWithFactory(db,
                () => { calls++; return js.Deserialize<LevelDefinition>(template); }, third, first);
            var chosen = paired();
            Check(calls == 2 && chosen != null && !chosen.EndlessCombatRevisionAmbiguous &&
                chosen.Endless.CombatRevision == 2, "同局有效上一槽可消歧，最多重放两次");
            first.Funds++;
            Check(paired().EndlessCombatRevisionAmbiguous, "上一槽内容失真不可消歧");
            first.Funds--; first.Seed++;
            Check(paired().EndlessCombatRevisionAmbiguous, "其他局不可消歧");
            first.Seed--; first.Commands[1].Arg++;
            Check(paired().EndlessCombatRevisionAmbiguous, "同种子不同指令不可消歧");
        }
        Console.WriteLine("A OK RC2/RC3 +2 waves, rules 1-6 cold x2, ambiguity, invalid revisions");
    }

    public static void Main(string[] args)
    {
        var js=new JavaScriptSerializer { MaxJsonLength=10000000 };
        var db=js.Deserialize<GameDatabase>(System.IO.File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
        string template=js.Serialize(db.FindLevel("huangjin"));
        if (args.Length > 0 && args[0] == "--compat") { RevisionMatrix(js, db, template); return; }
        if(args.Length>0 && args[0]=="--long"){
            LongChecks(js,db,template,args.Length>1?int.Parse(args[1]):4,args.Length>2?float.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture):900f);
            return;
        }
        if(args.Length>0 && args[0]=="--cards"){
            try{CardDiffChecks(js,db,template);}catch(Exception ex){Console.WriteLine("cards err "+ex.Message);Environment.ExitCode=1;}
            return;
        }
        if(args.Length>0){
            int hero=int.Parse(args[0]), aw=args.Length>1?int.Parse(args[1]):0;
            float seconds=args.Length>2?float.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture):40f;
            double[] dmg; string kinds;
            try{RunSolo(js,db,template,hero,aw,seconds,out dmg,out kinds);Console.WriteLine("single ok dmg="+dmg[hero]+" kinds="+kinds);}
            catch(Exception ex){Console.WriteLine("single err "+ex.Message);Environment.ExitCode=1;}
            return;
        }
        RevisionReplayChecks(js,db,template);
        MarketChecks();
        V12Checks(js,db,template);
        V11Checks(js,db,template);
        DraftChecks();
        DraftRepairChecks();
        CombinationChecks();
        MissingCardChecks(js,db,template);
        H00CardChecks(js,db,template);
        H01CardChecks(js,db,template);
        H02CardChecks(js,db,template);
        H03CardChecks(js,db,template);
        H04CardChecks(js,db,template);
        H05CardChecks(js,db,template);
        H06CardChecks(js,db,template);
        H07CardChecks(js,db,template);
        H08CardChecks(js,db,template);
        H09CardChecks(js,db,template);
        H10CardChecks(js,db,template);
        H11CardChecks(js,db,template);
        H12CardChecks(js,db,template);
        H13CardChecks(js,db,template);
        H14CardChecks(js,db,template);
        FollowupChecks(js,db,template);
        CloseoutChecks(js,db,template);
        H08AwakeningChecks(js,db,template);
        ComboChecks(js,db,template);
        BatchBChecks(js,db,template);
        BatchCChecks(js,db,template);
        BatchCDChecks(js,db,template);
        BatchDChecks(js,db,template);
        BattleChecks(js,db,template);
        GuoJiaBreakChecks(js,db,template);
        Rc1ReplayChecks(js,db,template);
        InFlightCheckpointChecks(js,db,template);
        LegacySampleChecks(js,db,template);
        PlayfixChecks(js,db,template);
        Rc3Checks(js,db,template);
        Console.WriteLine("EndlessTests OK passed=" + passed);
    }

    private static void Rc3Checks(JavaScriptSerializer js, GameDatabase db, string template)
    {
        // 1. 马超「飞蹄」规则 6 真实提速（旧规则 4 不改五秒周期已在既有断言验证）
        {
            double[] dmg0, dmg1; int casts0, casts1;
            Action<bool, Action<double, int>> runMa = (withCard, done) =>
            {
                var b = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), 21, 15, 6);
                b.Endless.Opening.Clear(); b.Endless.Opening.Add(4);
                b.HireEndlessOpening(4);
                if (withCard) b.Endless.Levels[36] = 1;
                b.Start();
                for (int i = 0; i < 45 * 30 && b.State == BattleState.Running; i++) { b.Tick(1f / 30f); b.DrainEvents(); }
                done(b.EndlessDamage[4], b.EndlessCasts[4]);
            };
            dmg0 = new double[1]; dmg1 = new double[1]; casts0 = 0; casts1 = 0;
            runMa(false, (d, c) => { dmg0[0] = d; casts0 = c; });
            runMa(true, (d, c) => { dmg1[0] = d; casts1 = c; });
            Check(casts1 > casts0 && dmg1[0] > dmg0[0], "RC3 马超飞蹄规则6应缩短冷却并提升出手与伤害 casts=" + casts0 + "->" + casts1 + " dmg=" + dmg0[0] + "->" + dmg1[0]);
            var p = new EndlessDraft(99, 15, 6);
            Check(EndlessCardPreview.Describe(p, 36).Contains("4.46"), "RC3 规则6飞蹄预览应显示 4.46 秒");
        }
        // 2. 孙尚香「预热」规则 6 非乙觉醒有 +18% 增伤且不触发合爆
        {
            var lv = js.Deserialize<LevelDefinition>(template);
            var b = BattleSession.CreateEndless(db, lv, 17, 15, 6);
            b.Endless.Opening.Clear(); b.Endless.Opening.Add(14);
            b.HireEndlessOpening(14);
            b.Endless.Levels[132] = 1;
            b.Start();
            b.Enemies.Clear();
            var route = lv.Routes[0];
            var dummy = new EnemyUnit
            {
                Id = 9001,
                Definition = new EnemyDefinition { Id = "dummy", Name = "木桩", MaxHealth = 50000f, Speed = 0f, CastleDamage = 0, GoldReward = 0 },
                Route = route,
                Health = 50000f,
                MaxHealth = 50000f,
                MoveSpeed = 0f,
                Travelled = 400f,
                RouteLength = 2000f,
                Position = route.Points[0]
            };
            b.Enemies.Add(dummy);
            var bombDamages = new List<float>();
            bool sawCombo = false;
            for (int i = 0; i < 8 * 30 && b.State == BattleState.Running; i++)
            {
                b.Tick(1f / 30f);
                foreach (var ev in b.DrainEvents())
                {
                    if (ev.Text != null && ev.Text.Contains("一炮定音")) sawCombo = true;
                    if (ev.Kind == "hit" && ev.HeroId == "sun_shangxiang" && ev.TargetEnemyId == 9001)
                        bombDamages.Add(ev.ActualDamage);
                }
            }
            Check(!sawCombo, "RC3 无乙觉醒预热不得触发一炮定音合爆");
            Check(bombDamages.Count >= 2 && bombDamages[1] > bombDamages[0] * 1.17f && bombDamages[1] < bombDamages[0] * 1.19f,
                "RC3 规则6单买预热第二弹命中火签应 +18% count=" + bombDamages.Count +
                (bombDamages.Count >= 2 ? " d0=" + bombDamages[0] + " d1=" + bombDamages[1] : ""));
        }
        // 3. 典韦规则 6 在敌距 > 175px 时不隔空空挥
        {
            var b = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), 23, 15, 6);
            b.Endless.Roster.Clear(); b.Endless.Guests.Clear();
            int[] team = { 0, 1, 2, 3, 7 };
            foreach (int h in team) b.Endless.Roster.Add(h);
            var addHero = typeof(BattleSession).GetMethod("AddEndlessHero", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < team.Length; i++) addHero.Invoke(b, new object[] { team[i] });
            b.Start();
            // 仅推进 2 秒，确保典韦（后排 5 号位）最近敌军远超 175px。
            for (int i = 0; i < 60; i++) { b.Tick(1f / 30f); b.DrainEvents(); }
            Check(b.EndlessCasts[7] == 0, "RC3 规则6典韦敌人超出175px时不得空挥 casts=" + b.EndlessCasts[7]);
        }
        // 4. 孙策乙觉醒规则 6 普通波次回退索敌且重落不砸自己脚下
        {
            var b = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), 29, 15, 6);
            b.Endless.Opening.Clear(); b.Endless.Opening.Add(11);
            b.HireEndlessOpening(11);
            b.Endless.Awaken[11] = 2;
            var sunHero = b.Heroes[0];
            b.Start();
            int lands = 0, selfLands = 0;
            for (int i = 0; i < 45 * 30 && b.State == BattleState.Running; i++)
            {
                b.Tick(1f / 30f);
                foreach (var ev in b.DrainEvents())
                {
                    if (ev.Kind == "endless_overlord_land")
                    {
                        lands++;
                        if (Point2.Distance(ev.Target, sunHero.Position) < 1f) selfLands++;
                    }
                }
            }
            Check(lands > 0 && selfLands == 0, "RC3 规则6孙策乙觉醒普通波重落不得砸自己脚下 lands=" + lands + " self=" + selfLands);
        }
        // 5. 主将 7 阶招 2 号将后 Offers.Count == 3 且 CanRefresh == true
        {
            var d = new EndlessDraft(42, 15, 6);
            d.Earn(5000);
            d.HireChoice(d.Opening[0], 0);
            int lead = d.Roster[0];
            for (int k = 0; k < 7; k++) d.Levels[lead * 9 + k] = 1;
            d.Offers.Clear();
            d.Offers.Add(lead * 9 + 7);
            d.Offers.Add(lead * 9 + 8);
            int second = d.Opening[0];
            Check(d.HireChoice(second, 1), "RC3 招2号将成功");
            Check(d.Offers.Count == 3 && d.CanRefresh, "RC3 主将7阶招2号将后应满3张且可重抽 count=" + d.Offers.Count + " refresh=" + d.CanRefresh);
        }
        // 6. 张飞「催阵」7 点返怒在下一帧不被削回 6 点
        {
            var b = BattleSession.CreateEndless(db, js.Deserialize<LevelDefinition>(template), 31, 15, 6);
            b.Endless.Opening.Clear(); b.Endless.Opening.Add(3);
            b.HireEndlessOpening(3);
            b.Endless.Levels[3 * 9 + 5] = 1;
            b.Start();
            var rageField = typeof(BattleSession).GetField("zhangFeiRage", BindingFlags.Instance | BindingFlags.NonPublic);
            rageField.SetValue(b, 7f);
            // 确保场上有敌军进入聚怒圈
            for (int i = 0; i < 45; i++) { b.Tick(1f / 30f); b.DrainEvents(); if (b.Enemies.Count > 0) break; }
            rageField.SetValue(b, 7f);
            b.Tick(1f / 30f); b.DrainEvents();
            float rageAfter = (float)rageField.GetValue(b);
            Check(rageAfter >= 7f, "RC3 规则6张飞催阵7点返怒不得被吞回6点 rage=" + rageAfter);
        }
        Console.WriteLine("RC3 checks passed");
    }
}
