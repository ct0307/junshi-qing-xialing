using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

internal static class EndlessV2Tests
{
    private static int passed;

    private static void Check(bool cond, string msg)
    {
        if (!cond) throw new Exception("FAIL: " + msg);
        passed++;
    }

    private static void TestVersionGate()
    {
        Check(EndlessDraft.V2RulesVersion == 8, "V2RulesVersion must be 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 1), "rev 1 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 2), "rev 2 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 3), "rev 3 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 4), "rev 4 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 5), "rev 5 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 6), "rev 6 valid for rules 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 7), "rev 7 valid for rules 8");
        Check(!EndlessDraft.IsValidCombatRevision(8, 0), "rev 0 invalid for rules 8");
        Check(!EndlessDraft.IsValidCombatRevision(8, 99), "rev 99 invalid for rules 8");
        Check(EndlessDraft.ConfigVersionFor(8, 1) == "v2.0-p1", "config version v2.0-p1");
        Check(EndlessDraft.ConfigVersionFor(8, 2) == "v2.0-p1.5", "config version v2.0-p1.5");
        Check(EndlessDraft.ConfigVersionFor(8, 3) == "v2.0-rc1", "config version v2.0-rc1");
        Check(EndlessDraft.ConfigVersionFor(8, 4) == "v2.0-rc2", "config version v2.0-rc2");
        Check(EndlessDraft.ConfigVersionFor(8, 5) == "v2.0-rc3", "config version v2.0-rc3");
        Check(EndlessDraft.ConfigVersionFor(8, 6) == "v2.0-rc4", "config version v2.0-rc4");
        Check(EndlessDraft.ConfigVersionFor(8, 7) == "v2.0-rc5", "config version v2.0-rc5");
        var d8 = new EndlessDraft(101, 15, 8);
        Check(d8.V2Rules && !d8.V13Rules && d8.RulesVersion == 8, "rules 8 flags isolated from v13");
        Check(d8.CombatRevision == 12 && d8.ConfigVersion == "v2.0-rc10", "新局默认规则 8 rev12 v2.0-rc10");
        Check(EndlessDraft.ConfigVersionFor(8, 10) == "v2.0-rc8", "保留修订 10 的旧档标识");
        Check(EndlessDraft.IsValidCombatRevision(8, 8) && EndlessDraft.IsValidCombatRevision(8, 9) &&
            EndlessDraft.IsValidCombatRevision(8, 10) && EndlessDraft.IsValidCombatRevision(8, 11) &&
            EndlessDraft.IsValidCombatRevision(8, 12) && EndlessDraft.IsValidCombatRevision(8, 13) &&
            !EndlessDraft.IsValidCombatRevision(8, 14), "修订白名单");
        var d7 = new EndlessDraft(101, 15, 7);
        Check(d7.V13Rules && !d7.V2Rules && d7.CombatRevision == 2, "rules 7 untouched");
        var d6 = new EndlessDraft(101, 15, 6);
        Check(!d6.V13Rules && !d6.V2Rules && d6.CombatRevision == 3, "rules 6 untouched");

        var ev = new BattleEvent();
        Check(ev.CritTier == 0 && ev.QualityTier == 0 && ev.CalloutText == null && ev.FromHeroSeat == 0, "BattleEvent defaults");

        var cp = new EndlessCheckpoint();
        Check(cp.V2ShopTier == 0 && cp.V2FreeRefreshes == 0 && cp.V2FocusHero == 0 && cp.V2LockedSlot == 0 && cp.V2PityGold == 0 && cp.V2PityRed == 0 && cp.V2TotalBuys == 0 && cp.V2MythicCycleMask == 0, "EndlessCheckpoint V2 defaults");
    }

    private static void TestV2DefsIntegrity()
    {
        Check(EndlessV2Defs.BasicSkills != null && EndlessV2Defs.BasicSkills.Length == EndlessRoster.MaxPool, "15 heroes basic skills");
        string[] forbidden = { "火签", "薪火", "加权", "藏锋", "倒卷", "不移", "逐兔", "候风" };
        var skillKeys = new HashSet<string>();
        for (int h = 0; h < EndlessRoster.MaxPool; h++)
        {
            var skills = EndlessV2Defs.BasicSkills[h];
            Check(skills != null && skills.Length == EndlessV2Defs.BasicSkillsPerHero, "hero " + h + " has 6 skills");
            Check(EndlessV2Defs.BaseInterval[h] >= 1.40f && EndlessV2Defs.BaseInterval[h] <= 1.90f, "hero " + h + " base interval in [1.40,1.90]");
            for (int k = 0; k < skills.Length; k++)
            {
                var sk = skills[k];
                Check(sk != null && sk.HeroId == h && sk.SkillSlot == k, "skill coords " + h + "," + k);
                Check(!string.IsNullOrEmpty(sk.Key) && skillKeys.Add(sk.Key), "unique skill key " + sk.Key);
                Check(!string.IsNullOrEmpty(sk.Name), "skill name non-empty " + sk.Key);
                Check(!string.IsNullOrEmpty(sk.ActionTag) && sk.ActionTag.Length >= 2 && sk.ActionTag.Length <= 4, "action tag len 2..4 " + sk.Key + "=" + sk.ActionTag);
                Check(!string.IsNullOrEmpty(sk.PlainDesc) && sk.PlainDesc.Length <= 24, "plain desc len <= 24 " + sk.Key + " len=" + sk.PlainDesc.Length);
                foreach (var bad in forbidden)
                {
                    Check(sk.ActionTag.IndexOf(bad, StringComparison.Ordinal) < 0, "no jargon in tag " + sk.Key + ":" + bad);
                    Check(sk.PlainDesc.IndexOf(bad, StringComparison.Ordinal) < 0, "no jargon in desc " + sk.Key + ":" + bad);
                }
            }
        }
        int dashCount = 0;
        for (int h = 0; h < EndlessRoster.MaxPool; h++) if (EndlessV2Defs.IsFrontlineDash[h]) dashCount++;
        Check(dashCount == 9, "9 frontline dash heroes");
        Check(EndlessV2Defs.ShopTierWeights.GetLength(0) == 5 && EndlessV2Defs.ShopTierWeights.GetLength(1) == 4, "5x4 weights");
        for (int t = 0; t < 5; t++)
        {
            int sum = 0;
            for (int q = 0; q < 4; q++) sum += EndlessV2Defs.ShopTierWeights[t, q];
            Check(sum == 100, "tier " + (t + 1) + " weights sum 100");
        }
        Check(EndlessV2Defs.Affixes != null && EndlessV2Defs.Affixes.Length > 0, "affixes non-empty");
        var affixIds = new HashSet<int>();
        int cCommon = 0, cRare = 0, cPreciousGeneric = 0, cPreciousRoute = 0, cMythicGeneric = 0, cMythicRoute = 0;
        foreach (var af in EndlessV2Defs.Affixes)
        {
            Check(af != null && affixIds.Add(af.AffixId), "unique affix id " + (af == null ? -1 : af.AffixId));
            Check(!string.IsNullOrEmpty(af.Name) && !string.IsNullOrEmpty(af.ActionTag) && !string.IsNullOrEmpty(af.PlainDesc), "affix texts non-empty " + af.AffixId);
            foreach (var bad in forbidden)
            {
                Check(af.ActionTag.IndexOf(bad, StringComparison.Ordinal) < 0, "no jargon in affix tag " + af.AffixId);
                Check(af.PlainDesc.IndexOf(bad, StringComparison.Ordinal) < 0, "no jargon in affix desc " + af.AffixId);
            }
            if (af.Quality == EndlessV2Quality.Common) cCommon++;
            else if (af.Quality == EndlessV2Quality.Rare) cRare++;
            else if (af.Quality == EndlessV2Quality.Precious) { if (af.HeroFilter < 0) cPreciousGeneric++; else cPreciousRoute++; }
            else if (af.Quality == EndlessV2Quality.Mythic) { if (af.HeroFilter < 0) cMythicGeneric++; else cMythicRoute++; }
        }
        Check(cCommon == 6, "6 common affixes (incl boss killer)");
        Check(cRare == 6, "6 rare affixes (incl boss killer + armor pen)");
        Check(cPreciousGeneric == 4, "4 generic precious (incl boss slayer)");
        Check(cPreciousRoute == 60, "60 route precious (15x2x2)");
        Check(cMythicGeneric == 5, "5 generic mythic (incl dragon slayer 3% HP)");
        Check(cMythicRoute == 30, "30 route mythic (15x2)");
    }

    private static GameDatabase LoadDb()
    {
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return js.Deserialize<GameDatabase>(File.ReadAllText("UnityGame/Assets/Resources/Game/database-meta.json"));
    }

    private static LevelDefinition CopyMap(GameDatabase db)
    {
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        return js.Deserialize<LevelDefinition>(js.Serialize(db.FindLevel("huangjin")));
    }

    private static void TestV2Economy()
    {
        // 1. Phase 1 / 1.5 trio pool lock (v2.0-p1 / v2.0-p1.5) vs full pool (v2.0-rc1)
        var dp1 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        Check(dp1.Guests.Count == 3 && dp1.Opening.Count == 3 && dp1.Funds == 200, "p1 pool locked to 3 heroes and funds=200");
        foreach (int h in dp1.Guests) Check(EndlessV2Defs.IsPhase1Hero(h), "p1 hero in trio pool: " + h);
        var drc1 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc1);
        Check(drc1.Guests.Count == 15, "rc1 pool has all 15 heroes");

        // 2. Study price ladder and same price across all qualities (rev=1 legacy check)
        var d = new EndlessDraft(101, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        d.Earn(100000);
        Check(d.HireOpening(d.Opening[0]), "hire opening 0");
        Check(d.HireChoice(d.Opening[0], 1), "hire choice 1");
        Check(d.HireChoice(d.Opening[0], 2), "hire choice 2");
        int hA = d.Roster[0], hB = d.Roster[1], hC = d.Roster[2];
        Check(d.V2 != null && d.V2.OfferCount == 3, "initial 3 V2 offers dealt");

        int[] buyCounts = { 0, 5, 6, 13, 14, 23, 24, 35, 36, 60 };
        int[] expectedPrices = { 100, 100, 140, 140, 190, 190, 250, 250, 300, 300 };
        for (int i = 0; i < buyCounts.Length; i++)
        {
            d.V2.TotalBuys = buyCounts[i];
            Check(d.V2.StudyPrice == expectedPrices[i], "price at buys=" + buyCounts[i] + " expected=" + expectedPrices[i] + " got=" + d.V2.StudyPrice);
        }
        d.V2.TotalBuys = 0;

        // 3. ShopTier auto upgrade thresholds
        d.V2.CurrentWave = 1; d.V2.TotalBuys = 0; Check(d.V2.ShopTier == 1, "tier 1");
        d.V2.TotalBuys = 6; Check(d.V2.ShopTier == 2, "tier 2 by buys");
        d.V2.TotalBuys = 0; d.V2.CurrentWave = 7; Check(d.V2.ShopTier == 2, "tier 2 by wave");
        d.V2.TotalBuys = 15; Check(d.V2.ShopTier == 3, "tier 3 by buys");
        d.V2.TotalBuys = 0; d.V2.CurrentWave = 16; Check(d.V2.ShopTier == 3, "tier 3 by wave");
        d.V2.TotalBuys = 26; Check(d.V2.ShopTier == 4, "tier 4 by buys");
        d.V2.TotalBuys = 0; d.V2.CurrentWave = 28; Check(d.V2.ShopTier == 4, "tier 4 by wave");
        d.V2.TotalBuys = 40; Check(d.V2.ShopTier == 5, "tier 5 by buys");
        d.V2.TotalBuys = 0; d.V2.CurrentWave = 42; Check(d.V2.ShopTier == 5, "tier 5 by wave");
        d.V2.CurrentWave = 1;

        // 4. Wave reward + 20% zero leak bonus + free refresh cap
        int beforeFunds = d.Funds;
        int r1Leak = d.V2.GrantWaveReward(d, 1, false);
        Check(r1Leak == 34 && d.Funds == beforeFunds + 34 && d.V2.FreeRefreshes == 1, "wave 1 leak reward");
        beforeFunds = d.Funds;
        int r1Clean = d.V2.GrantWaveReward(d, 1, true);
        Check(r1Clean == 41 && d.Funds == beforeFunds + 41 && d.V2.FreeRefreshes == 2, "wave 1 clean reward");
        d.V2.GrantWaveReward(d, 2, true);
        d.V2.GrantWaveReward(d, 3, true);
        Check(d.V2.FreeRefreshes == 2, "free refresh capped at 2");
        Check(EndlessV2Defs.WaveRewardGold(40, false) == 150 && EndlessV2Defs.WaveRewardGold(40, true) == 180, "wave 40 reward cap");

        // 5. Paid refresh escalation and reset after buy
        beforeFunds = d.Funds;
        Check(d.V2.NextRefreshCost == 0 && d.V2.RefreshOffers(d) && d.Funds == beforeFunds && d.V2.FreeRefreshes == 1, "free refresh 1");
        Check(d.V2.NextRefreshCost == 0 && d.V2.RefreshOffers(d) && d.Funds == beforeFunds && d.V2.FreeRefreshes == 0, "free refresh 2");
        int[] paidSteps = { 20, 40, 60, 80, 80 };
        for (int i = 0; i < paidSteps.Length; i++)
        {
            beforeFunds = d.Funds;
            Check(d.V2.NextRefreshCost == paidSteps[i], "next paid step " + paidSteps[i]);
            Check(d.V2.RefreshOffers(d) && d.Funds == beforeFunds - paidSteps[i], "paid refresh deduct " + paidSteps[i]);
        }
        V2Offer bought;
        beforeFunds = d.Funds;
        int expectedPrice = d.V2.StudyPrice;
        Check(d.V2.BuyOffer(d, 0, out bought) && d.Funds == beforeFunds - expectedPrice, "buy offer deducts study price");
        Check(d.V2.NextRefreshCost == 20, "paid refresh resets to 20 after buy");

        // 6. Single slot free lock
        beforeFunds = d.Funds;
        uint rngBefore = d.CardRng.State;
        Check(d.V2.ToggleLock(1) && d.V2.LockedSlot == 1 && d.V2.Offers[1].Locked, "lock slot 1");
        Check(d.Funds == beforeFunds && d.CardRng.State == rngBefore, "lock free & no RNG consumed");
        V2Offer lockedCopy = d.V2.Offers[1].Clone();
        Check(d.V2.RefreshOffers(d), "refresh with lock");
        Check(d.V2.Offers[1].HeroId == lockedCopy.HeroId && d.V2.Offers[1].Title == lockedCopy.Title && d.V2.Offers[1].Quality == lockedCopy.Quality && d.V2.Offers[1].AffixId == lockedCopy.AffixId && d.V2.Offers[1].SkillSlot == lockedCopy.SkillSlot, "locked slot 1 preserved");
        Check(d.V2.ToggleLock(2) && d.V2.LockedSlot == 2 && !d.V2.Offers[1].Locked && d.V2.Offers[2].Locked, "lock slot 2 releases slot 1");
        Check(d.V2.BuyOffer(d, 2, out bought) && d.V2.LockedSlot == -1, "buying locked slot clears lock");

        // 7. Focus hero pins slot 0 (or shifts to slot 1 if slot 0 locked to another)
        int unrecruited = -1;
        for (int i = 0; i < 15; i++) if (!d.Roster.Contains(i)) { unrecruited = i; break; }
        Check(!d.V2.SetFocusHero(d, unrecruited), "cannot focus unrecruited hero");
        Check(d.V2.SetFocusHero(d, hC) && d.V2.FocusHero == hC, "focus hero hC");
        for (int i = 0; i < 20; i++)
        {
            d.V2.DealOffers(d, false);
            Check(d.V2.Offers[0].HeroId == hC, "focus hC pinned at slot 0 iter=" + i);
        }
        // Lock slot 0 to someone else after cancelling focus
        Check(d.V2.SetFocusHero(d, -1), "clear focus");
        int otherSlot = -1;
        for (int s = 0; s < 3; s++) if (d.V2.Offers[s].HeroId != hC) { otherSlot = s; break; }
        Check(otherSlot >= 0, "found non-hC slot");
        d.V2.ToggleLock(otherSlot);
        if (otherSlot == 0)
        {
            d.V2.SetFocusHero(d, hC);
            d.V2.DealOffers(d, false);
            Check(d.V2.Offers[1].HeroId == hC, "focus shifted to slot 1 when slot 0 locked");
        }
        d.V2.ToggleLock(otherSlot);
        d.V2.SetFocusHero(d, -1);

        // 8. 6-pick-3 basic skills + auto awaken + exit basic pool
        var da = new EndlessDraft(777, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        da.Earn(50000);
        int daHero = da.Opening[0];
        da.HireOpening(daHero);
        var learned = new HashSet<int>();
        for (int pick = 0; pick < 3; pick++)
        {
            da.V2.SetFocusHero(da, daHero);
            da.V2.DealOffers(da, false);
            Check(da.V2.Offers[0].IsBasicSkill && da.V2.Offers[0].HeroId == daHero, "basic offer before awaken pick=" + pick);
            Check(learned.Add(da.V2.Offers[0].SkillSlot), "distinct basic skill slot");
            Check(da.V2.BuyOffer(da, 0, out bought), "buy basic " + pick);
        }
        Check(da.Pending == daHero, "awaken triggered after 3rd basic skill");
        Check(da.ChooseAwaken(1) && da.Awaken[daHero] == 1 && da.Pending == -1, "choose awaken route A");
        da.V2.DealOffers(da, false);
        Check(!da.V2.Offers[0].IsBasicSkill && da.V2.Offers[0].HeroId == daHero, "awakened hero gets quality cards");

        // 9. Explicit dual pity (5 for Precious+, 15 for Mythic)
        var dp = new EndlessDraft(2026, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        dp.Earn(500000);
        dp.HireOpening(dp.Opening[0]);
        for (int i = 0; i < 3; i++) { dp.V2.BuyOffer(dp, 0, out bought); }
        dp.ChooseAwaken(1);
        int missGold = 0, missRed = 0;
        for (int i = 0; i < 120; i++)
        {
            dp.V2.RefreshOffers(dp);
            bool hasGold = false, hasRed = false;
            for (int s = 0; s < 3; s++)
            {
                if (dp.V2.Offers[s].Quality >= EndlessV2Quality.Precious) hasGold = true;
                if (dp.V2.Offers[s].Quality == EndlessV2Quality.Mythic) hasRed = true;
            }
            if (hasGold) { Check(dp.V2.PityGold == 0, "pity gold reset"); missGold = 0; }
            else { missGold++; Check(missGold < EndlessV2Defs.PityGoldThreshold, "pity gold violated at " + missGold); }
            if (hasRed) { Check(dp.V2.PityRed == 0, "pity red reset"); missRed = 0; }
            else { missRed++; Check(missRed < EndlessV2Defs.PityRedThreshold, "pity red violated at " + missRed); }
        }

        // 10. Deterministic replay of commands 14..16 (strictly journaled actions only, on rev=3 after earning funds)
        var db = LoadDb();
        var s1 = BattleSession.CreateEndless(db, CopyMap(db), 314, 15, EndlessDraft.V2RulesVersion);
        s1.Start();
        s1.Tick(0.1f); s1.DrainEvents();
        Check(s1.HireEndlessOpening(s1.Endless.Opening[0]), "replay hire 0");
        int h0 = s1.Endless.Roster[0];
        Check(s1.SetEndlessV2FocusHero(h0), "cmd 14 focus");
        Check(s1.ToggleEndlessV2Lock(1), "cmd 15 lock");
        // Advance naturally until enough funds from wave clears/kills to buy slot 0
        for (int t = 0; t < 4000 && s1.Endless.Funds < s1.Endless.V2.StudyPrice && s1.State == BattleState.Running; t++)
        {
            s1.Tick(1f / 30f);
            s1.DrainEvents();
        }
        Check(s1.Endless.Funds >= s1.Endless.V2.StudyPrice, "earned enough funds for cmd 16 buy 0, funds=" + s1.Endless.Funds);
        Check(s1.BuyEndlessV2Offer(0), "cmd 16 buy 0");
        // Verify refresh command works with starting 40 funds on rc1
        var s1Ref = BattleSession.CreateEndless(db, CopyMap(db), 315, 15, EndlessDraft.V2RulesVersion);
        s1Ref.Start();
        s1Ref.HireEndlessOpening(s1Ref.Endless.Opening[0]);
        Check(s1Ref.ToggleEndlessV2Lock(2), "lock 2 before refresh");
        Check(s1Ref.RefreshEndlessV2Offers(), "cmd 17 refresh with starting funds");
        Check(s1Ref.Endless.Funds == 20 && s1Ref.Endless.V2.LockedSlot == 2, "refresh cost 20 leaves 20 on rc1");
        var cpMethod = typeof(BattleSession).GetMethod("SaveEndlessCheckpoint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        cpMethod.Invoke(s1, null);
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var cp = js.Deserialize<EndlessCheckpoint>(js.Serialize(s1.LastCheckpoint));
        Check(cp.DraftRules == 8 && cp.V2ShopTier == s1.Endless.V2.ShopTier && cp.V2TotalBuys == s1.Endless.V2.TotalBuys, "cp V2 fields populated");

        // Replay commands deterministically into a fresh session (matching state at s1.Time)
        var s2 = BattleSession.CreateEndless(db, CopyMap(db), cp.Seed, cp.PoolSize, EndlessDraft.V2RulesVersion);
        s2.Start();
        var applyMethod = typeof(BattleSession).GetMethod("ApplyEndlessCommand", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (int i = 1; i < cp.Commands.Length; i++)
        {
            var cmd = cp.Commands[i];
            int guard = 0;
            while (s2.Time + 0.0001f < cmd.Time && s2.State == BattleState.Running && guard++ < 20000)
            {
                s2.Tick(1f / 30f);
                s2.DrainEvents();
            }
            Check((bool)applyMethod.Invoke(s2, new object[] { cmd }), "replay cmd type=" + cmd.Type);
        }
        Check(s2.Endless.Funds == s1.Endless.Funds && s2.Endless.CardRng.State == s1.Endless.CardRng.State &&
            s2.Endless.V2.ShopTier == s1.Endless.V2.ShopTier &&
            s2.Endless.V2.FreeRefreshes == s1.Endless.V2.FreeRefreshes &&
            s2.Endless.V2.FocusHero == s1.Endless.V2.FocusHero &&
            s2.Endless.V2.LockedSlot == s1.Endless.V2.LockedSlot &&
            s2.Endless.V2.PityGold == s1.Endless.V2.PityGold &&
            s2.Endless.V2.PityRed == s1.Endless.V2.PityRed &&
            s2.Endless.V2.TotalBuys == s1.Endless.V2.TotalBuys, "V2 replay bit-exact match");
        for (int i = 0; i < 3; i++)
            Check(s2.Endless.V2.Offers[i].HeroId == s1.Endless.V2.Offers[i].HeroId &&
                  s2.Endless.V2.Offers[i].Title == s1.Endless.V2.Offers[i].Title &&
                  s2.Endless.V2.Offers[i].Quality == s1.Endless.V2.Offers[i].Quality, "V2 replay offer " + i);

        // Reject tampered V2 checkpoint
        var bad = js.Deserialize<EndlessCheckpoint>(js.Serialize(cp));
        bad.V2ShopTier = 5;
        Check(BattleSession.ContinueEndless(db, CopyMap(db), bad) == null, "tampered V2ShopTier rejected");
        bad = js.Deserialize<EndlessCheckpoint>(js.Serialize(cp));
        bad.V2TotalBuys = 99;
        Check(BattleSession.ContinueEndless(db, CopyMap(db), bad) == null, "tampered V2TotalBuys rejected");
    }

    private static void TestV2WaveAndGuardrails()
    {
        // 1. A+C wave structure
        WaveDefinition w1 = BattleSession.BuildV2Wave(1);
        int c1 = 0;
        for (int i = 0; i < w1.Groups.Count; i++) c1 += w1.Groups[i].Count;
        Check(c1 >= 16 && c1 <= 20, "wave 1 count 16..20, got " + c1);
        Check(w1.Groups.Count >= 2, "wave 1 has >= 2 groups");
        Check(w1.Groups[1].Delay - w1.Groups[0].Delay >= 1.4f, "wave 1 group gap >= 1.4s");
        Check(Math.Abs(w1.Groups[0].SpeedScale - 1.25f) < 0.001f, "wave 1 speed 1.25");

        WaveDefinition w15 = BattleSession.BuildV2Wave(15);
        int c15 = 0; bool hasElite15 = false;
        foreach (var g in w15.Groups) { c15 += g.Count; if (g.EnemyId == "elite") hasElite15 = true; }
        Check(c15 >= 28 && c15 <= 38 && hasElite15, "wave 15 count 28..38 with elite, got " + c15);

        WaveDefinition w30 = BattleSession.BuildV2Wave(30);
        int c30 = 0; foreach (var g in w30.Groups) c30 += g.Count;
        Check(c30 <= 50, "wave 30 count <= 50, got " + c30);

        WaveDefinition w50 = BattleSession.BuildV2Wave(50);
        int c50 = 0; foreach (var g in w50.Groups) c50 += g.Count;
        Check(c50 <= 50, "wave 50 count <= 50, got " + c50);

        WaveDefinition w60 = BattleSession.BuildV2Wave(60);
        Check(w60.Groups[0].SpeedScale <= 1.25f * 1.35f + 0.001f, "wave 60 speed capped");
        float infHp60 = w60.Groups.Find(g => g.EnemyId == "infantry" || g.EnemyId == "archer").HealthScale;
        float eliteHp60 = w60.Groups.Find(g => g.EnemyId == "elite").HealthScale;
        float bossHp60 = w60.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        float eliteRatio = eliteHp60 / infHp60;
        float bossRatio = bossHp60 / infHp60;
        Check(eliteRatio >= 4.50f - 0.01f && eliteRatio <= 5.50f + 0.01f, "elite HP ratio 4.5..5.5, got " + eliteRatio);
        Check(bossRatio >= 22.0f - 0.01f && bossRatio <= 28.0f + 0.01f, "boss HP ratio 22..28, got " + bossRatio);

        // 2. Four numerical guardrails
        var db = LoadDb();
        var map = CopyMap(db);
        var s = BattleSession.CreateEndless(db, map, 88, 15, EndlessDraft.V2RulesVersion);
        Check(Math.Abs(map.WavePacing.CountdownSeconds - 2.20f) < 0.001f, "wave rest countdown 2.20s");
        s.HireEndlessOpening(s.Endless.Opening[0]);
        int h = s.Endless.Roster[0];
        var hs = s.Endless.V2.Heroes[h];
        hs.SpeedPct = 10.0f;
        Check(Math.Abs(s.ComputeV2AttackInterval(h) - 0.32f) < 0.0001f, "attack interval floor 0.32s");
        hs.CdrPct = 0.95f;
        Check(Math.Abs(s.ComputeV2CooldownMul(h) - 0.40f) < 0.0001f, "cooldown mul floor 0.40");
        hs.AreaPct = 5.0f;
        Check(Math.Abs(s.ComputeV2AreaScale(h) - 2.20f) < 0.0001f, "area scale cap 2.20");
        hs.CritRatePct = 1.15f; // total 1.20 with 0.05 base -> overflow 0.20
        hs.CritDmgPct = 0.40f;
        float effCrit, critMult;
        s.ComputeV2CritStats(h, out effCrit, out critMult);
        Check(Math.Abs(effCrit - 1.0f) < 0.0001f, "effective crit capped at 1.0");
        Check(Math.Abs(critMult - (1.65f + 0.40f + 0.20f * 1.50f)) < 0.0001f, "crit overflow converted 1:1.5");

        // 3. Real wave 1 clear auto reward + cold resume checkpoint check
        var sw = BattleSession.CreateEndless(db, CopyMap(db), 55, 15, EndlessDraft.V2RulesVersion);
        sw.Start();
        sw.HireEndlessOpening(sw.Endless.Opening[0]);
        int startFunds = sw.Endless.Funds;
        bool sawWaveClear = false;
        int clearReward = 0;
        for (int tick = 0; tick < 3000 && sw.LastCheckpoint == null; tick++)
        {
            sw.Tick(1f / 30f);
            // Help clear wave 1 cleanly if needed after spawning starts
            if (tick == 400 || tick == 600)
                foreach (var e in sw.Enemies.ToArray()) e.Health = 0.01f;
            foreach (var ev in sw.DrainEvents())
            {
                if (ev.Kind == "v2_wave_clear")
                {
                    sawWaveClear = true;
                    clearReward = (int)ev.Amount;
                    Check(ev.Phase == (ev.CalloutText.Contains("(无损)") ? "flawless" : "cleared"), "清波声音标记和实际无损结果一致");
                }
            }
        }
        Check(sawWaveClear, "v2_wave_clear emitted");
        Check(sw.Endless.V2.FreeRefreshes == 1, "wave 1 clear granted 1 free refresh");
        Check(clearReward == 37 || clearReward == 31, "wave 1 rc5 reward 37 or 31, got " + clearReward);
        Check(sw.Endless.Funds >= startFunds + clearReward, "funds increased by clear reward");
        Check(sw.LastCheckpoint != null && sw.LastCheckpoint.Wave == 1 && sw.LastCheckpoint.DraftRules == 8, "wave 1 checkpoint created");
    }

    private static BattleSession MakeV2DummySession(int heroId, int seat, int basicSkillSlot, int awakenRoute, bool spawnElite, float enemyHp)
    {
        var db = LoadDb();
        var map = CopyMap(db);
        var s = BattleSession.CreateEndless(db, map, 42, 15, EndlessDraft.V2RulesVersion);
        s.Endless.Roster.Clear();
        s.Endless.Guests.Clear();
        s.Endless.Opening.Clear();
        // Put hero at desired seat using dummy fillers before it if needed (never duplicate heroId)
        int[] fillers = { 0, 1, 2, 3, 4, 5, 6, 7 };
        for (int i = 0; i < fillers.Length && s.Endless.Roster.Count < seat; i++)
            if (fillers[i] != heroId) s.Endless.Roster.Add(fillers[i]);
        s.Endless.Roster.Add(heroId);
        s.RestoreEndlessDraft(s.Endless);
        var pf = typeof(BattleSession).GetField("pending", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        ((System.Collections.IList)pf.GetValue(s)).Clear();
        s.Start();
        var waveField = typeof(BattleSession).GetField("nextWaveAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        waveField.SetValue(s, 99999f);
        s.Enemies.Clear();

        var hs = s.Endless.V2.Heroes[heroId];
        if (basicSkillSlot >= 0)
        {
            hs.BasicLearned[basicSkillSlot] = true;
            hs.BasicCount = 1;
            hs.PendingHighlightSkill = basicSkillSlot;
        }
        if (awakenRoute > 0)
        {
            s.Endless.Awaken[heroId] = awakenRoute;
            hs.BasicCount = 3;
        }

        // Spawn 3 enemies at frontline (route beginning ~ 300px) so seat 4 (bottom-right) must reach frontline!
        var route = map.Routes.Find(r => r.Id == "u_road");
        for (int i = 0; i < 3; i++)
        {
            string eId = (spawnElite && i == 0) ? "elite" : "infantry";
            var def = db.FindEnemy(eId);
            var e = new EnemyUnit
            {
                Id = 900 + i,
                Definition = def,
                Route = route,
                RouteLength = 2000f,
                Travelled = 260f + i * 50f,
                MaxHealth = enemyHp,
                Health = enemyHp,
                MoveSpeed = 20f,
                Position = new Point2(280f + i * 45f, 360f),
                SpawnWave = 1
            };
            s.Enemies.Add(e);
        }
        return s;
    }

    private static void TestV2Phase1TrioSlice()
    {
        int[] trio = { 0, 5, 2 };
        float[] expectedIntervals = { 1.65f, 1.55f, 1.80f };
        string[][] expectedKeys = {
            new[] { "v2.guan.back", "v2.guan.wide", "v2.guan.wave", "v2.guan.quake", "v2.guan.thunder", "v2.guan.exec_chain" },
            new[] { "v2.huang.pierce", "v2.huang.triple", "v2.huang.double", "v2.huang.firebomb", "v2.huang.boomerang", "v2.huang.rain" },
            new[] { "v2.zhou.blast", "v2.zhou.link", "v2.zhou.twin", "v2.zhou.wave", "v2.zhou.burnout", "v2.zhou.phoenix" }
        };

        // 1. Seat 4 reachability + steady attack interval + FromHeroSeat
        for (int t = 0; t < 3; t++)
        {
            int h = trio[t];
            var s = MakeV2DummySession(h, 4, -1, 0, false, 50000f);
            var hitTimes = new List<float>();
            bool sawSeat = false;
            for (int tick = 0; tick < 240; tick++)
            {
                s.Tick(1f / 30f);
                foreach (var ev in s.DrainEvents())
                {
                    if (ev.Kind == "v2_attack" && ev.HeroId == EndlessRoster.Get(h).Id)
                    {
                        hitTimes.Add(ev.OccurredAt);
                        if (ev.FromHeroSeat == 4) sawSeat = true;
                    }
                }
            }
            Check(hitTimes.Count >= 3, "hero " + h + " at seat 4 attacked >= 3 times, got " + hitTimes.Count);
            Check(hitTimes[0] <= 2.0f, "hero " + h + " at seat 4 hit within 2.0s, got " + hitTimes[0]);
            Check(sawSeat, "hero " + h + " events carry FromHeroSeat=4");
            float diff = hitTimes[1] - hitTimes[0];
            Check(Math.Abs(diff - expectedIntervals[t]) < 0.05f, "hero " + h + " interval=" + diff + " expected=" + expectedIntervals[t]);
        }

        // 2. All 18 basic skills explicitly observable + new skill highlight
        for (int t = 0; t < 3; t++)
        {
            int h = trio[t];
            for (int k = 0; k < 6; k++)
            {
                bool needLowHp = (h == 0 && k == 5); // exec_chain triggers on kill
                bool needElite = (h == 0 && k == 4); // thunder triggers on elite/boss
                float hp = needLowHp ? 10f : 50000f;
                var s = MakeV2DummySession(h, 0, k, 0, needElite, hp);
                bool sawSkillKey = false;
                bool sawHighlight = false;
                for (int tick = 0; tick < 320; tick++)
                {
                    s.Tick(1f / 30f);
                    foreach (var ev in s.DrainEvents())
                    {
                        if (ev.ActionKey == expectedKeys[t][k]) sawSkillKey = true;
                        if (ev.Kind == "v2_skill_highlight" && ev.ActionKey == expectedKeys[t][k]) sawHighlight = true;
                    }
                }
                Check(sawSkillKey, "observable skill key " + expectedKeys[t][k]);
                Check(sawHighlight, "skill highlight emitted for " + expectedKeys[t][k]);
                Check(s.Endless.V2.Heroes[h].PendingHighlightSkill == -1, "PendingHighlightSkill cleared for " + expectedKeys[t][k]);
            }
        }

        // 3. Awakening callouts for all 6 routes (3 heroes x 2 routes)
        for (int t = 0; t < 3; t++)
        {
            int h = trio[t];
            for (int r = 1; r <= 2; r++)
            {
                var s = MakeV2DummySession(h, 0, -1, r, false, 50000f);
                bool sawCallout = false;
                for (int tick = 0; tick < 300; tick++)
                {
                    s.Tick(1f / 30f);
                    foreach (var ev in s.DrainEvents())
                        if (!string.IsNullOrEmpty(ev.CalloutText) && ev.HeroId == EndlessRoster.Get(h).Id) sawCallout = true;
                }
                Check(sawCallout, "awakening callout hero=" + h + " route=" + r);
            }
        }

        // 4. Mythic thunder non-recursive + Mythic execute CritTier=2
        {
            var st = MakeV2DummySession(0, 0, -1, 1, false, 50000f);
            var hs = st.Endless.V2.Heroes[0];
            hs.CritRatePct = 1.0f;
            hs.HasMythicThunder = true;
            int thunderEffects = 0;
            for (int tick = 0; tick < 120; tick++)
            {
                st.Tick(1f / 30f);
                foreach (var ev in st.DrainEvents())
                    if (ev.Kind == "v2_effect" && ev.ActionKey == "v2.mythic.thunder") thunderEffects++;
            }
            Check(thunderEffects >= 1 && thunderEffects <= 16, "non-recursive mythic thunder effects=" + thunderEffects);

            var se = MakeV2DummySession(0, 0, -1, 1, false, 100f);
            se.Enemies[0].Health = 20f; // 20% < 25%
            var hse = se.Endless.V2.Heroes[0];
            hse.HasMythicExecute = true;
            bool sawExecute = false;
            for (int tick = 0; tick < 90; tick++)
            {
                se.Tick(1f / 30f);
                foreach (var ev in se.DrainEvents())
                    if (ev.CritTier == 2) sawExecute = true;
            }
            Check(sawExecute, "mythic execute emitted CritTier=2");
        }
    }

    private static void TestV2P15DifficultyAndEconomy()
    {
        Check(EndlessDraft.V2CombatRevisionP15 == 2, "V2CombatRevisionP15 == 2");
        Check(EndlessDraft.V2ConfigVersionP15 == "v2.0-p1.5", "V2ConfigVersionP15 == v2.0-p1.5");
        Check(EndlessDraft.V2CombatRevisionRc1 == 3, "V2CombatRevisionRc1 == 3");

        var dp15 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP15);
        Check(dp15.Funds == 140, "p1.5 starting funds == 140, got " + dp15.Funds);
        Check(dp15.Guests.Count == 3 && dp15.Opening.Count == 3, "p1.5 keeps trio pool locked");
        Check(dp15.HireOpening(dp15.Opening[0]) && dp15.Funds == 40, "after hiring first hero funds == 40");
        Check(!dp15.HireChoice(dp15.Opening[0], 1), "cannot buy 2nd hero at wave 0");
        V2Offer tmp;
        Check(!dp15.V2.BuyOffer(dp15, 0, out tmp), "cannot buy 1st card at wave 0");

        // Study price ladder for rev=2
        int[] buys = { 0, 5, 6, 13, 14, 23, 24, 35, 36, 60 };
        int[] prices = { 100, 100, 150, 150, 220, 220, 300, 300, 380, 380 };
        for (int i = 0; i < buys.Length; i++)
        {
            dp15.V2.TotalBuys = buys[i];
            Check(dp15.V2.StudyPrice == prices[i], "p1.5 price at buys=" + buys[i] + " expected=" + prices[i] + " got=" + dp15.V2.StudyPrice);
        }

        // Kill gold for rev=2 vs rev=1
        var db = LoadDb();
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("infantry"), 2) == 1, "p1.5 inf gold=1");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("shield"), 2) == 2, "p1.5 shield gold=2");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("cavalry"), 2) == 2, "p1.5 cav gold=2");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("elite"), 2) == 6, "p1.5 elite gold=6");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("boss_zhang_jiao"), 2) == 60, "p1.5 boss gold=60");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("infantry"), 1) == 2, "p1 inf gold=2");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("elite"), 1) == 8, "p1 elite gold=8");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("boss_zhang_jiao"), 1) == 100, "p1 boss gold=100");

        // Wave clear reward for rev=2
        Check(EndlessV2Defs.WaveRewardGold(1, false, 2) == 23, "p1.5 w1 leak reward=23");
        Check(EndlessV2Defs.WaveRewardGold(1, true, 2) == 28, "p1.5 w1 clean reward=28");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 2) == 100, "p1.5 w40 leak reward=100");
        Check(EndlessV2Defs.WaveRewardGold(40, true, 2) == 120, "p1.5 w40 clean reward=120");

        // Wave 1 infantry HP >= 120 and 0-tier non-crit < 0.55 * MaxHealth (no 1-shot!)
        WaveDefinition w1 = BattleSession.BuildV2Wave(1, 2);
        WaveDefinition w10 = BattleSession.BuildV2Wave(10, 2);
        WaveDefinition w20 = BattleSession.BuildV2Wave(20, 2);
        float hp1 = w1.Groups[0].HealthScale * 110f;
        float hp10 = w10.Groups[0].HealthScale * 110f;
        float hp20 = w20.Groups[0].HealthScale * 110f;
        Check(hp1 >= 120f, "p1.5 w1 inf HP >= 120, got " + hp1);
        Check(hp10 >= hp1 * 3.0f, "p1.5 w10 HP >= 3x w1, ratio=" + (hp10 / hp1));
        Check(hp20 >= hp1 * 10.0f, "p1.5 w20 HP >= 10x w1, ratio=" + (hp20 / hp1));

        float eliteRatio20 = w20.Groups.Find(g => g.EnemyId == "elite").HealthScale / w20.Groups[0].HealthScale;
        WaveDefinition w18 = BattleSession.BuildV2Wave(18, 2);
        float bossRatio18 = w18.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale / w18.Groups[0].HealthScale;
        Check(eliteRatio20 >= 4.50f - 0.01f && eliteRatio20 <= 5.50f + 0.01f, "p1.5 elite ratio=" + eliteRatio20);
        Check(bossRatio18 >= 22.0f - 0.01f && bossRatio18 <= 28.0f + 0.01f, "p1.5 boss ratio=" + bossRatio18);

        var s = BattleSession.CreateEndless(db, CopyMap(db), 42, 15, EndlessDraft.V2RulesVersion);
        var dP15 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP15);
        dP15.HireOpening(0);
        Check(s.RestoreEndlessDraft(dP15), "restore p1.5 draft");
        s.Start();
        var dummy = new EnemyUnit { Id = 1, Definition = db.FindEnemy("infantry"), MaxHealth = hp1, Health = hp1 };
        int critTier; bool exec;
        // Force non-crit check via raw base math
        float nonCritDmg = s.ComputeV2Damage(0, 1.0f, dummy, out critTier, out exec, false);
        if (critTier == 0)
            Check(nonCritDmg < 0.55f * hp1, "0-tier Guan Yu non-crit < 55% w1 HP, dmg=" + nonCritDmg + " hp=" + hp1);
        else
            Check(nonCritDmg / EndlessV2Defs.BaseCritMultiplier < 0.55f * hp1, "0-tier Guan Yu base < 55% w1 HP");
        var sRev1 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        Check(sRev1.Funds == 200 && sRev1.ConfigVersion == "v2.0-p1", "rev=1 compat intact");
    }

    private static void TestV2Rc1BalanceAndBossKiller()
    {
        // 1. Default rev=3 full 15 hero 5 seat pool; rev=1/2 still locked to 3 heroes
        var drc1 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc1);
        Check(drc1.CombatRevision == EndlessDraft.V2CombatRevisionRc1 && drc1.ConfigVersion == "v2.0-rc1", "explicit rev=3 rc1");
        Check(drc1.PoolSize == 15 && drc1.Guests.Count == 15 && drc1.Funds == 140, "rc1 full 15 pool and 140 funds");
        var dp2 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP15);
        Check(dp2.Guests.Count == 3 && dp2.ConfigVersion == "v2.0-p1.5", "rev=2 keeps 3 hero pool");
        var dp1 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionP1);
        Check(dp1.Guests.Count == 3 && dp1.ConfigVersion == "v2.0-p1", "rev=1 keeps 3 hero pool");

        // 2. Wave sizing 24 -> 65, infantry base 132, boss 10x..15x, elite 3.6x..4.4x
        WaveDefinition w1 = BattleSession.BuildV2Wave(1, 3);
        WaveDefinition w6 = BattleSession.BuildV2Wave(6, 3);
        WaveDefinition w12 = BattleSession.BuildV2Wave(12, 3);
        WaveDefinition w25 = BattleSession.BuildV2Wave(25, 3);
        WaveDefinition w50 = BattleSession.BuildV2Wave(50, 3);
        int c1 = 0, c6 = 0, c25 = 0, c50 = 0;
        foreach (var g in w1.Groups) c1 += g.Count;
        foreach (var g in w6.Groups) c6 += g.Count;
        foreach (var g in w25.Groups) c25 += g.Count;
        foreach (var g in w50.Groups) c50 += g.Count;
        Check(c1 >= 24, "rc1 wave 1 count >= 24, got " + c1);
        Check(c6 >= 36, "rc1 wave 6 count >= 36, got " + c6);
        Check(c25 >= 55 && c25 <= 65, "rc1 wave 25 count 55..65, got " + c25);
        Check(c50 >= 55 && c50 <= 65, "rc1 wave 50 count 55..65, got " + c50);

        float inf6 = w6.Groups[0].HealthScale;
        float boss6 = w6.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        Check(Math.Abs((boss6 / inf6) - 10.0f) < 0.05f, "rc1 wave 6 boss ratio == 10.0, got " + (boss6 / inf6));

        float inf12 = w12.Groups[0].HealthScale;
        float boss12 = w12.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        float elite12 = w12.Groups.Find(g => g.EnemyId == "elite").HealthScale;
        Check(Math.Abs((boss12 / inf12) - 11.5f) < 0.1f, "rc1 wave 12 boss ratio ~11.5, got " + (boss12 / inf12));
        Check((elite12 / inf12) >= 3.60f - 0.01f && (elite12 / inf12) <= 4.40f + 0.01f, "rc1 wave 12 elite ratio 3.6..4.4, got " + (elite12 / inf12));

        float inf50 = w50.Groups[0].HealthScale;
        float elite50 = w50.Groups.Find(g => g.EnemyId == "elite").HealthScale;
        Check((elite50 / inf50) >= 3.60f - 0.01f && (elite50 / inf50) <= 4.40f + 0.01f, "rc1 wave 50 elite ratio 3.6..4.4, got " + (elite50 / inf50));

        WaveDefinition w54 = BattleSession.BuildV2Wave(54, 3);
        float inf54 = w54.Groups[0].HealthScale;
        float boss54 = w54.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        Check(Math.Abs((boss54 / inf54) - 15.0f) < 0.05f, "rc1 wave 54 boss ratio capped at 15.0, got " + (boss54 / inf54));

        // 3. 15 hero specialties
        int[] bossKillers = { 5, 6, 7, 9, 11, 14 };
        int[] waveClearers = { 2, 3, 4, 10, 12 };
        int[] allRounders = { 0, 1, 8, 13 };
        foreach (int h in bossKillers) Check(EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.BossKiller, "hero " + h + " is BossKiller");
        foreach (int h in waveClearers) Check(EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.WaveClear, "hero " + h + " is WaveClear");
        foreach (int h in allRounders) Check(EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.AllRounder, "hero " + h + " is AllRounder");
        Check(EndlessV2Defs.SpecialtyTag(5) == "【破将强】", "huang zhong tag");
        Check(EndlessV2Defs.SpecialtyTag(2) == "【清兵强】", "zhou yu tag");
        Check(EndlessV2Defs.SpecialtyTag(0) == "【全能双修】", "guan yu tag");

        // 4. BossKiller passive (+35% vs Boss/Elite and 15% armor pen) & AllRounder Route B unlock
        var db = LoadDb();
        var s = BattleSession.CreateEndless(db, CopyMap(db), 77, 15, EndlessDraft.V2RulesVersion);
        var dRc1 = new EndlessDraft(77, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc1);
        dRc1.Roster.Add(5);
        Check(s.RestoreEndlessDraft(dRc1), "restore rc1 draft");
        s.Endless.V2.Heroes[5].CritRatePct = -0.05f; // disable crit for deterministic check
        s.Endless.V2.Heroes[2].CritRatePct = -0.05f;
        s.Endless.V2.Heroes[0].CritRatePct = -0.05f;
        var inf = new EnemyUnit { Id = 1, Definition = db.FindEnemy("infantry"), MaxHealth = 10000f, Health = 10000f };
        var boss = new EnemyUnit { Id = 2, Definition = db.FindEnemy("boss_zhang_jiao"), MaxHealth = 10000f, Health = 10000f };
        int ct; bool ex;
        float bkInf = s.ComputeV2Damage(5, 1.0f, inf, out ct, out ex, false);
        float bkBoss = s.ComputeV2Damage(5, 1.0f, boss, out ct, out ex, false);
        float expectedArmorMulBk = 1f - 0.15f * (1f - 0.15f);
        float expectedBkRatio = 1.35f * expectedArmorMulBk;
        Check(Math.Abs((bkBoss / bkInf) - expectedBkRatio) < 0.01f, "BossKiller +35% & 15% armor pen, ratio=" + (bkBoss / bkInf) + " expected=" + expectedBkRatio);

        // WaveClear gets no innate bonus
        float wcInf = s.ComputeV2Damage(2, 1.0f, inf, out ct, out ex, false);
        float wcBoss = s.ComputeV2Damage(2, 1.0f, boss, out ct, out ex, false);
        Check(Math.Abs((wcBoss / wcInf) - 0.85f) < 0.01f, "WaveClear no innate boss bonus, ratio=" + (wcBoss / wcInf));

        // AllRounder gets bonus only after route B awakening
        float arInf0 = s.ComputeV2Damage(0, 1.0f, inf, out ct, out ex, false);
        float arBoss0 = s.ComputeV2Damage(0, 1.0f, boss, out ct, out ex, false);
        Check(Math.Abs((arBoss0 / arInf0) - 0.85f) < 0.01f, "AllRounder unawakened no boss bonus");
        s.Endless.Awaken[0] = 2;
        float arInfB = s.ComputeV2Damage(0, 1.0f, inf, out ct, out ex, false);
        float arBossB = s.ComputeV2Damage(0, 1.0f, boss, out ct, out ex, false);
        Check(Math.Abs((arBossB / arInfB) - expectedBkRatio) < 0.01f, "AllRounder Route B gets BossKiller passive, ratio=" + (arBossB / arInfB));

        // 5. Four quality tiers include boss-killer affixes & Mythic DragonSlayer 3% MaxHP true dmg with 0.8s cooldown
        bool hasC = false, hasR = false, hasP = false, hasM = false;
        foreach (var af in EndlessV2Defs.Affixes)
        {
            if (af.Quality == EndlessV2Quality.Common && af.Kind == EndlessV2StatKind.BossEliteDamagePct) hasC = true;
            if (af.Quality == EndlessV2Quality.Rare && af.Kind == EndlessV2StatKind.ArmorPenAndBossPct) hasR = true;
            if (af.Quality == EndlessV2Quality.Precious && af.Kind == EndlessV2StatKind.ArmorPenAndBossPct) hasP = true;
            if (af.Quality == EndlessV2Quality.Mythic && af.Kind == EndlessV2StatKind.MythicDragonSlayer) hasM = true;
        }
        Check(hasC && hasR && hasP && hasM, "all 4 quality tiers have boss killer affixes");

        var sd = MakeV2DummySession(5, 0, -1, 0, false, 100000f);
        sd.Enemies.Clear();
        var bigBoss = new EnemyUnit
        {
            Id = 999, Definition = db.FindEnemy("boss_zhang_jiao"), Route = CopyMap(db).Routes.Find(r => r.Id == "u_road"),
            RouteLength = 2000f, Travelled = 300f, MaxHealth = 100000f, Health = 100000f, MoveSpeed = 0f,
            Position = new Point2(320f, 360f), SpawnWave = 6
        };
        sd.Enemies.Add(bigBoss);
        sd.Endless.V2.Heroes[5].HasMythicDragonSlayer = true;
        sd.Endless.V2.Heroes[5].SpeedPct = 3.0f; // fast attacks (<0.5s) to verify 0.8s cooldown
        int trueDmgProcs = 0;
        for (int tick = 0; tick < 60; tick++) // 2.0 seconds
        {
            sd.Tick(1f / 30f);
            foreach (var ev in sd.DrainEvents())
                if (ev.ActionKey == "v2.mythic.dragon_slayer")
                {
                    trueDmgProcs++;
                    Check(Math.Abs(ev.ActualDamage - 3000f) < 1f, "dragon slayer 3% true dmg == 3000, got " + ev.ActualDamage);
                }
        }
        Check(trueDmgProcs >= 1 && trueDmgProcs <= 3, "dragon slayer cooldown 0.8s limits procs in 2.0s to 1..3, got " + trueDmgProcs);
    }

    private static void TestV2Rc2QualityBasicAndSteepCurve()
    {
        Check(EndlessDraft.V2CombatRevisionRc2 == 4, "V2CombatRevisionRc2 == 4");
        Check(EndlessDraft.V2ConfigVersionRc2 == "v2.0-rc2", "V2ConfigVersionRc2 == v2.0-rc2");
        Check(EndlessV2Defs.PityGoldThresholdRc2 == 7 && EndlessV2Defs.PityRedThresholdRc2 == 24, "rc2 pity 7/24");

        // 1. 5x4 per-mille weights sum to 1000 & Tier 5 = 420/380/160/40
        Check(EndlessV2Defs.ShopTierWeightsRc2.GetLength(0) == 5 && EndlessV2Defs.ShopTierWeightsRc2.GetLength(1) == 4, "rc2 5x4 weights");
        for (int t = 0; t < 5; t++)
        {
            int sum = 0;
            for (int q = 0; q < 4; q++) sum += EndlessV2Defs.ShopTierWeightsRc2[t, q];
            Check(sum == 1000, "rc2 tier " + (t + 1) + " weights sum 1000, got " + sum);
        }
        Check(EndlessV2Defs.ShopTierWeightsRc2[4, 2] == 160 && EndlessV2Defs.ShopTierWeightsRc2[4, 3] == 40, "rc2 tier 5 = 16% / 4%");

        // 2. Price tiers 100/160/240/330/420 & wave reward cap 75 (90 zero-leak) on explicit rev=4
        var d = new EndlessDraft(2026, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc2);
        Check(d.CombatRevision == 4 && d.ConfigVersion == "v2.0-rc2", "explicit V2 rev=4 rc2");
        Check(d.Guests.Count == 15 && d.Funds == 140, "rc2 full 15 hero pool & 140 starting funds");
        int[] buys = { 0, 5, 6, 13, 14, 23, 24, 35, 36, 60 };
        int[] expected = { 100, 100, 160, 160, 240, 240, 330, 330, 420, 420 };
        for (int i = 0; i < buys.Length; i++)
        {
            d.V2.TotalBuys = buys[i];
            Check(d.V2.StudyPrice == expected[i], "rc2 price at buys=" + buys[i] + " expected=" + expected[i] + " got=" + d.V2.StudyPrice);
        }
        d.V2.TotalBuys = 0;
        Check(EndlessV2Defs.WaveRewardGold(1, false, 4) == 18 && EndlessV2Defs.WaveRewardGold(1, true, 4) == 22, "rc2 w1 reward 18/22");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 4) == 75 && EndlessV2Defs.WaveRewardGold(40, true, 4) == 90, "rc2 w40 reward cap 75/90");

        // 3. Unawakened basic skills roll 4 qualities (Common..Mythic) and grant permanent stats on buy
        d.Earn(1000000);
        d.HireOpening(d.Opening[0]);
        d.HireChoice(d.Opening[0], 1);
        d.HireChoice(d.Opening[0], 2);
        int h0 = d.Roster[0];
        bool sawCommonBasic = false, sawRareBasic = false, sawPreciousBasic = false, sawMythicBasic = false;
        int missGold = 0, missRed = 0;
        for (int i = 0; i < 200; i++)
        {
            d.V2.RefreshOffers(d);
            bool anyGold = false, anyRed = false;
            int cntGold = 0, cntRed = 0;
            for (int s = 0; s < 3; s++)
            {
                var of = d.V2.Offers[s];
                Check(of.IsBasicSkill, "unawakened slot stays basic skill");
                Check(of.Quality >= EndlessV2Quality.Common && of.Quality <= EndlessV2Quality.Mythic, "basic skill rolled into Common..Mythic, got " + of.Quality);
                if (of.Quality == EndlessV2Quality.Common) sawCommonBasic = true;
                if (of.Quality == EndlessV2Quality.Rare) sawRareBasic = true;
                if (of.Quality == EndlessV2Quality.Precious) { sawPreciousBasic = true; anyGold = true; cntGold++; }
                if (of.Quality == EndlessV2Quality.Mythic) { sawMythicBasic = true; anyGold = true; anyRed = true; cntRed++; }
            }
            Check(cntRed <= 1, "at most 1 mythic per round, got " + cntRed);
            Check(cntGold <= 2, "at most 2 precious per round, got " + cntGold);
            if (anyGold) { Check(d.V2.PityGold == 0, "rc2 basic pity gold reset"); missGold = 0; }
            else { missGold++; Check(missGold < 7, "rc2 basic pity gold violated at " + missGold); }
            if (anyRed) { Check(d.V2.PityRed == 0, "rc2 basic pity red reset"); missRed = 0; }
            else { missRed++; Check(missRed < 24, "rc2 basic pity red violated at " + missRed); }
        }
        Check(sawCommonBasic && sawRareBasic && sawPreciousBasic && sawMythicBasic,
            "saw all 4 qualities on unawakened basic offers: C=" + sawCommonBasic + " R=" + sawRareBasic + " P=" + sawPreciousBasic + " M=" + sawMythicBasic);

        // Verify stat grants for Rare / Precious / Mythic basic skill purchase
        V2Offer bought;
        var dbStat = new EndlessDraft(55, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc2);
        dbStat.Earn(100000);
        int bh = dbStat.Opening[0];
        dbStat.HireOpening(bh);
        dbStat.V2.Offers[0].Quality = EndlessV2Quality.Rare;
        float a0 = dbStat.V2.Heroes[bh].AtkPct, s0 = dbStat.V2.Heroes[bh].SpeedPct, c0 = dbStat.V2.Heroes[bh].CritRatePct;
        Check(dbStat.V2.BuyOffer(dbStat, 0, out bought), "buy rare basic");
        Check(Math.Abs((dbStat.V2.Heroes[bh].AtkPct - a0) - 0.12f) < 0.001f && Math.Abs(dbStat.V2.Heroes[bh].SpeedPct - s0) < 0.001f, "rare basic grants +12% atk");

        dbStat.V2.Offers[0].Quality = EndlessV2Quality.Precious;
        a0 = dbStat.V2.Heroes[bh].AtkPct; s0 = dbStat.V2.Heroes[bh].SpeedPct; c0 = dbStat.V2.Heroes[bh].CritRatePct;
        Check(dbStat.V2.BuyOffer(dbStat, 0, out bought), "buy precious basic");
        Check(Math.Abs((dbStat.V2.Heroes[bh].AtkPct - a0) - 0.24f) < 0.001f && Math.Abs((dbStat.V2.Heroes[bh].SpeedPct - s0) - 0.12f) < 0.001f, "precious basic grants +24% atk +12% spd");

        dbStat.V2.Offers[0].Quality = EndlessV2Quality.Mythic;
        a0 = dbStat.V2.Heroes[bh].AtkPct; s0 = dbStat.V2.Heroes[bh].SpeedPct; c0 = dbStat.V2.Heroes[bh].CritRatePct;
        Check(dbStat.V2.BuyOffer(dbStat, 0, out bought), "buy mythic basic");
        Check(Math.Abs((dbStat.V2.Heroes[bh].AtkPct - a0) - 0.38f) < 0.001f &&
            Math.Abs((dbStat.V2.Heroes[bh].SpeedPct - s0) - 0.18f) < 0.001f &&
            Math.Abs((dbStat.V2.Heroes[bh].CritRatePct - c0) - 0.10f) < 0.001f &&
            dbStat.V2.Heroes[bh].MythicCount == 1, "mythic basic grants +38% atk +18% spd +10% crit and MythicCount=1");

        // 4. 10,000 draws at Tier 5: Mythic ~4% (err <= 1.2%), Precious ~16% (err <= 1.5%), zero double-red / triple-gold
        var dt5 = new EndlessDraft(9999, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc2);
        dt5.Earn(10000000);
        dt5.HireOpening(dt5.Opening[0]);
        dt5.HireChoice(dt5.Opening[0], 1);
        dt5.HireChoice(dt5.Opening[0], 2);
        dt5.V2.TotalBuys = 45;
        dt5.V2.CurrentWave = 45;
        Check(dt5.V2.ShopTier == 5, "tier 5 active");
        int totalSlots = 0, cntP = 0, cntM = 0;
        for (int i = 0; i < 10000; i++)
        {
            dt5.V2.DealOffers(dt5, true);
            int rM = 0, rP = 0;
            for (int s = 0; s < 3; s++)
            {
                totalSlots++;
                var q = dt5.V2.Offers[s].Quality;
                if (q == EndlessV2Quality.Precious) { cntP++; rP++; }
                else if (q == EndlessV2Quality.Mythic) { cntM++; rM++; }
            }
            Check(rM <= 1, "no >=2 mythic in round " + i);
            Check(rP <= 2, "no >=3 precious in round " + i);
        }
        float pRate = (float)cntP / totalSlots;
        float mRate = (float)cntM / totalSlots;
        Check(Math.Abs(mRate - 0.04f) <= 0.012f, "tier 5 mythic rate near 4%, got " + (mRate * 100f).ToString("0.00") + "%");
        Check(Math.Abs(pRate - 0.16f) <= 0.020f, "tier 5 precious rate near 16%, got " + (pRate * 100f).ToString("0.00") + "%");

        // 5. Three-stage steep HP curve & speed scale
        float hp6 = BattleSession.BuildV2Wave(6, 4).Groups[0].HealthScale;
        float hp12 = BattleSession.BuildV2Wave(12, 4).Groups[0].HealthScale;
        float hp18 = BattleSession.BuildV2Wave(18, 4).Groups[0].HealthScale;
        float hp24 = BattleSession.BuildV2Wave(24, 4).Groups[0].HealthScale;
        Check(hp12 / hp6 >= 2.85f, "rc2 WaveHp(12)/WaveHp(6) >= 2.85, got " + (hp12 / hp6));
        Check(hp24 / hp18 >= 3.10f, "rc2 WaveHp(24)/WaveHp(18) >= 3.10, got " + (hp24 / hp18));
        float spd1 = BattleSession.BuildV2Wave(1, 4).Groups[0].SpeedScale;
        Check(Math.Abs(spd1 - 1.30f) < 0.001f, "rc2 w1 speedScale == 1.30, got " + spd1);
        float spd60 = BattleSession.BuildV2Wave(60, 4).Groups[0].SpeedScale;
        Check(spd60 <= 1.30f * 1.45f + 0.001f, "rc2 w60 speedScale capped at 1.30*1.45");

        // 6. Verify rev=1/2/3 legacy pity and price untouched
        var d3 = new EndlessDraft(42, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc1);
        Check(d3.V2.GoldPityRemaining == 5 && d3.V2.RedPityRemaining == 15, "rev=3 keeps 5/15 pity");
        Check(d3.V2.StudyPrice == 100, "rev=3 study price tier 0 == 100");
        d3.V2.TotalBuys = 40;
        Check(d3.V2.StudyPrice == 380, "rev=3 study price tier 4 == 380");
    }

    private static void TestV2Rc3SwarmAndBossCurve()
    {
        Check(EndlessDraft.V2CombatRevisionRc3 == 5, "V2CombatRevisionRc3 == 5");
        Check(EndlessDraft.V2ConfigVersionRc3 == "v2.0-rc3", "V2ConfigVersionRc3 == v2.0-rc3");
        Check(EndlessDraft.V2CombatRevisionRc6 == 8, "V2CombatRevisionRc6 == 8");

        var d = new EndlessDraft(2026, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc3);
        Check(d.CombatRevision == 5 && d.ConfigVersion == "v2.0-rc3", "explicit draft is rev=5 rc3");
        Check(d.Guests.Count == 15 && d.Funds == 140, "rc3 full 15 hero pool and 140 funds");

        // 1. Price tiers 100/140/190/240/280
        int[] buys = { 0, 5, 6, 13, 14, 23, 24, 35, 36, 60 };
        int[] prices = { 100, 100, 140, 140, 190, 190, 240, 240, 280, 280 };
        for (int i = 0; i < buys.Length; i++)
        {
            d.V2.TotalBuys = buys[i];
            Check(d.V2.StudyPrice == prices[i], "rc3 price at buys=" + buys[i] + " exp=" + prices[i] + " got=" + d.V2.StudyPrice);
        }
        // Wave reward cap 105 (zero-leak 126)
        Check(EndlessV2Defs.WaveRewardGold(1, false, 5) == 25, "rc3 w1 leak reward == 25");
        Check(EndlessV2Defs.WaveRewardGold(1, true, 5) == 30, "rc3 w1 clean reward == 30");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 5) == 105, "rc3 w40 leak reward cap == 105");
        Check(EndlessV2Defs.WaveRewardGold(40, true, 5) == 126, "rc3 w40 clean reward cap == 126");

        // Kill gold unified 1 for inf/archer/shield/cavalry, 6 elite, 70 boss
        var db = LoadDb();
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("infantry"), 5) == 1, "rc3 inf gold=1");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("archer"), 5) == 1, "rc3 archer gold=1");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("shield"), 5) == 1, "rc3 shield gold=1");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("cavalry"), 5) == 1, "rc3 cavalry gold=1");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("elite"), 5) == 6, "rc3 elite gold=6");
        Check(BattleSession.EndlessV2KillGold(db.FindEnemy("boss_zhang_jiao"), 5) == 70, "rc3 boss gold=70");

        // 2. Swarm counts 36 -> 68 -> 96 -> 116 -> 124 and parallel double-row tight intervals
        int[] checkWaves = { 1, 10, 20, 30, 40 };
        int[] expCounts = { 36, 68, 96, 116, 124 };
        for (int i = 0; i < checkWaves.Length; i++)
        {
            var w = BattleSession.BuildV2Wave(checkWaves[i], 5);
            int sum = 0, parallelFront = 0;
            foreach (var g in w.Groups)
            {
                sum += g.Count;
                if (g.Delay <= 0.15f && g.EnemyId != "elite" && !g.EnemyId.StartsWith("boss_", StringComparison.Ordinal))
                {
                    parallelFront++;
                    Check(g.Interval <= 0.201f, "rc3 w" + checkWaves[i] + " tight interval <= 0.20, got " + g.Interval);
                }
            }
            Check(sum == expCounts[i], "rc3 w" + checkWaves[i] + " count=" + sum + " exp=" + expCounts[i]);
            Check(parallelFront >= 2, "rc3 w" + checkWaves[i] + " parallel front groups >= 2, got " + parallelFront);
        }

        // 3. Four-stage smooth curve & Boss multipliers
        float hp1 = BattleSession.BuildV2Wave(1, 5).Groups[0].HealthScale * 132f;
        Check(Math.Abs(hp1 - 165f) <= 2f, "rc3 w1 inf HP ~165, got " + hp1);
        var w30 = BattleSession.BuildV2Wave(30, 5);
        float scaleInf30 = w30.Groups[0].HealthScale;
        float hp30Inf = scaleInf30 * 132f;
        float scaleBoss30 = w30.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        float hp30Boss = scaleBoss30 * 132f;
        Check(hp30Inf >= 10000f && hp30Inf <= 12000f, "rc3 w30 inf HP 10k..12k, got " + hp30Inf);
        Check(Math.Abs((scaleBoss30 / scaleInf30) - 12.5f) < 0.05f, "rc3 w30 boss mul == 12.5, got " + (scaleBoss30 / scaleInf30));
        Check(hp30Boss >= 125000f && hp30Boss <= 148000f, "rc3 w30 Lv Bu HP 125k..148k, got " + hp30Boss);

        var w36 = BattleSession.BuildV2Wave(36, 5);
        float hp36Boss = w36.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale * 132f;
        Check(hp36Boss >= 340000f, "rc3 w36 boss HP >= 340k, got " + hp36Boss);

        // 4. MythicRouteApex: Route A triggers ult every 2 attacks; Route B forces crit on ult
        var sa = MakeV2DummySession(0, 0, -1, 1, false, 100000f);
        sa.Endless.V2.Heroes[0].HasMythicRouteApex = true;
        sa.Endless.V2.Heroes[0].SpeedPct = 0f;
        int atkCountA = 0, ultCountA = 0;
        for (int tick = 0; tick < 360; tick++) // 12s -> ~7 attacks at 1.65s
        {
            sa.Tick(1f / 30f);
            foreach (var ev in sa.DrainEvents())
            {
                if (ev.Kind == "v2_attack" && ev.HeroId == "guan_yu") atkCountA++;
                if (ev.ActionKey == "v2.guan.ult_a" && ev.Kind == "v2_effect") ultCountA++;
            }
        }
        Check(atkCountA >= 6 && ultCountA >= 4, "MythicRouteApex Route A ult every 2 hits: atk=" + atkCountA + " ult=" + ultCountA);

        var sb = MakeV2DummySession(0, 0, -1, 2, true, 100000f);
        sb.Endless.V2.Heroes[0].HasMythicRouteApex = true;
        sb.Endless.V2.Heroes[0].CritRatePct = -0.05f; // base crit -> 0% so only forced crit can crit
        int ultHitsB = 0, ultCritsB = 0;
        for (int tick = 0; tick < 300; tick++)
        {
            sb.Tick(1f / 30f);
            foreach (var ev in sb.DrainEvents())
            {
                if (ev.Kind == "hit" && ev.ActionKey == "v2.guan.ult_b")
                {
                    ultHitsB++;
                    if (ev.CritTier >= 1) ultCritsB++;
                }
            }
        }
        Check(ultHitsB >= 2 && ultCritsB == ultHitsB, "MythicRouteApex Route B ult always crits: hits=" + ultHitsB + " crits=" + ultCritsB);
    }

    private static void TestV2Rc3CopyAndTextHygiene()
    {
        string[] forbidden = {
            "火签", "薪火", "加权", "藏锋", "倒卷", "不移", "逐兔", "候风",
            "扩频", "三破续刀", "六破龙震", "屯三签", "贴近道路才能", "越线后才会", "相隔太远会断跳"
        };
        Check(EndlessV2Defs.V2AwakenDesc != null && EndlessV2Defs.V2AwakenDesc.GetLength(0) == 15 && EndlessV2Defs.V2AwakenDesc.GetLength(1) == 2, "15x2 V2AwakenDesc");
        Check(EndlessV2Defs.V2AwakenFocus != null && EndlessV2Defs.V2AwakenFocus.GetLength(0) == 15 && EndlessV2Defs.V2AwakenFocus.GetLength(1) == 2, "15x2 V2AwakenFocus");
        Check(EndlessV2Defs.V2RecruitAdvice != null && EndlessV2Defs.V2RecruitAdvice.Length == 15, "15 V2RecruitAdvice");

        for (int h = 0; h < 15; h++)
        {
            string adv = EndlessV2Defs.V2RecruitAdvice[h];
            Check(!string.IsNullOrEmpty(adv) && adv.Length <= 24, "recruit advice len<=24 hero=" + h + " len=" + (adv == null ? 0 : adv.Length));
            foreach (var bad in forbidden) Check(adv.IndexOf(bad, StringComparison.Ordinal) < 0, "no bad word in advice " + h + ":" + bad);
            for (int r = 0; r < 2; r++)
            {
                string aw = EndlessV2Defs.V2AwakenDesc[h, r];
                Check(!string.IsNullOrEmpty(aw) && aw.Length <= 42, "awaken desc len<=42 hero=" + h + " r=" + r + " len=" + (aw == null ? 0 : aw.Length));
                foreach (var bad in forbidden) Check(aw.IndexOf(bad, StringComparison.Ordinal) < 0, "no bad word in awaken " + h + "," + r + ":" + bad);
            }
            foreach (var sk in EndlessV2Defs.BasicSkills[h])
            {
                foreach (var bad in forbidden)
                    Check(sk.PlainDesc.IndexOf(bad, StringComparison.Ordinal) < 0, "no bad word in basic " + sk.Key + ":" + bad);
            }
            string spEx = EndlessV2Defs.SpecialtyExplain(h);
            Check(!string.IsNullOrEmpty(spEx), "specialty explain non-empty hero=" + h);
        }
        foreach (var af in EndlessV2Defs.Affixes)
        {
            foreach (var bad in forbidden)
                Check(af.PlainDesc.IndexOf(bad, StringComparison.Ordinal) < 0, "no bad word in affix " + af.AffixId + ":" + bad);
        }
        int[] dualHeroes = { 0, 1, 8, 13 };
        foreach (int dh in dualHeroes)
        {
            string descB = EndlessV2Defs.V2AwakenDesc[dh, 1];
            Check(descB.Contains("破将") || descB.Contains("敌将"), "dual hero " + dh + " route B mentions boss-killer");
        }
    }

    private static void TestV2Synergies()
    {
        var db = LoadDb();
        for (int g = 0; g < EndlessSynergies.GroupCount; g++)
        {
            var def = EndlessSynergies.Get(g);
            var map = CopyMap(db);
            var s = BattleSession.CreateEndless(db, map, 400 + g, 15, EndlessDraft.V2RulesVersion);
            s.Endless.Roster.Clear();
            s.Endless.Guests.Clear();
            s.Endless.Opening.Clear();
            s.Endless.Roster.Add(def.HeroA);
            s.Endless.Roster.Add(def.HeroB);
            s.Endless.Awaken[def.HeroA] = 1;
            s.RestoreEndlessDraft(s.Endless);
            var pf = typeof(BattleSession).GetField("pending", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            ((System.Collections.IList)pf.GetValue(s)).Clear();
            s.Start();
            var waveField = typeof(BattleSession).GetField("nextWaveAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            waveField.SetValue(s, 99999f);
            s.Enemies.Clear();
            var route = map.Routes.Find(r => r.Id == "u_road");
            for (int i = 0; i < 4; i++)
            {
                s.Enemies.Add(new EnemyUnit
                {
                    Id = 1200 + i, Definition = db.FindEnemy("infantry"), Route = route,
                    RouteLength = 2000f, Travelled = 300f + i * 35f, MaxHealth = 50000f, Health = 50000f,
                    MoveSpeed = 10f, Position = new Point2(320f + i * 35f, 360f), SpawnWave = 1
                });
            }

            int synEvents = 0;
            bool sawCallout = false;
            for (int tick = 0; tick < 540; tick++) // 18s -> plenty of time to trigger >= 2 times with cooldown
            {
                s.Tick(1f / 30f);
                foreach (var ev in s.DrainEvents())
                {
                    if (ev.Kind == "v2_synergy" && ev.ActionKey == def.Id)
                    {
                        synEvents++;
                        if (!string.IsNullOrEmpty(ev.CalloutText) && ev.CalloutText.Contains(def.Name)) sawCallout = true;
                    }
                }
            }
            Check(synEvents >= 2 && synEvents <= 6, "synergy " + def.Id + " triggers with cooldown in 18s: " + synEvents);
            Check(sawCallout, "synergy " + def.Id + " callout text present");
            Check(s.GetV2SynergyTriggerCount(g) == synEvents, "synergy counter matches events for " + def.Id);
        }
    }

    private static void TestV2HeroGroup(string groupName, int[] heroIds, float[] expectedIntervals, string[][] expectedKeys, bool[] needsElite, bool[] needsKill)
    {
        for (int t = 0; t < heroIds.Length; t++)
        {
            int h = heroIds[t];
            var s = MakeV2DummySession(h, 4, -1, 0, false, 50000f);
            var hitTimes = new List<float>();
            bool sawSeat = false;
            for (int tick = 0; tick < 270; tick++)
            {
                s.Tick(1f / 30f);
                foreach (var ev in s.DrainEvents())
                {
                    if (ev.Kind == "v2_attack" && ev.HeroId == EndlessRoster.Get(h).Id)
                    {
                        hitTimes.Add(ev.OccurredAt);
                        if (ev.FromHeroSeat == 4) sawSeat = true;
                    }
                }
            }
            Check(hitTimes.Count >= 3, groupName + " hero " + h + " seat 4 attacked >= 3 times, got " + hitTimes.Count);
            Check(hitTimes[0] <= 2.5f, groupName + " hero " + h + " seat 4 hit within 2.5s, got " + hitTimes[0]);
            Check(sawSeat, groupName + " hero " + h + " carries FromHeroSeat=4");
            float diff = hitTimes[1] - hitTimes[0];
            Check(Math.Abs(diff - expectedIntervals[t]) < 0.06f, groupName + " hero " + h + " interval=" + diff + " expected=" + expectedIntervals[t]);
        }

        for (int t = 0; t < heroIds.Length; t++)
        {
            int h = heroIds[t];
            for (int k = 0; k < 6; k++)
            {
                bool spawnElite = needsElite[t * 6 + k];
                bool spawnLowHp = needsKill[t * 6 + k];
                float hp = spawnLowHp ? 10f : 50000f;
                var s = MakeV2DummySession(h, 0, k, 0, spawnElite, hp);
                if (h == 8 && k == 4) // 夏侯惇越线地刺：放置敌兵在咽喉警戒线前推进
                {
                    s.Enemies[0].Travelled = 480f;
                    s.Enemies[0].Progress = 0.24f;
                    s.Enemies[0].MoveSpeed = 60f;
                }
                bool sawSkillKey = false;
                bool sawHighlight = false;
                for (int tick = 0; tick < 380; tick++)
                {
                    s.Tick(1f / 30f);
                    foreach (var ev in s.DrainEvents())
                    {
                        if (ev.ActionKey == expectedKeys[t][k]) sawSkillKey = true;
                        if (ev.Kind == "v2_skill_highlight" && ev.ActionKey == expectedKeys[t][k]) sawHighlight = true;
                    }
                }
                Check(sawSkillKey, groupName + " observable skill key " + expectedKeys[t][k]);
                Check(sawHighlight, groupName + " highlight emitted for " + expectedKeys[t][k]);
                Check(s.Endless.V2.Heroes[h].PendingHighlightSkill == -1, groupName + " highlight cleared for " + expectedKeys[t][k]);
            }
        }

        for (int t = 0; t < heroIds.Length; t++)
        {
            int h = heroIds[t];
            for (int r = 1; r <= 2; r++)
            {
                var s = MakeV2DummySession(h, 0, -1, r, true, 50000f);
                bool sawCallout = false;
                for (int tick = 0; tick < 340; tick++)
                {
                    s.Tick(1f / 30f);
                    foreach (var ev in s.DrainEvents())
                        if (!string.IsNullOrEmpty(ev.CalloutText) && ev.HeroId == EndlessRoster.Get(h).Id) sawCallout = true;
                }
                Check(sawCallout, groupName + " awakening callout hero=" + h + " route=" + r);
            }
        }
    }

    private static void TestV2MeleeGroupA()
    {
        int[] heroes = { 1, 3, 4, 6 };
        float[] intervals = { 1.45f, 1.70f, 1.60f, 1.55f };
        string[][] keys = {
            new[] { "v2.zhao.return", "v2.zhao.twin", "v2.zhao.turn", "v2.zhao.vortex", "v2.zhao.thunder", "v2.zhao.armor" },
            new[] { "v2.zhang.pull", "v2.zhang.collide", "v2.zhang.stomp", "v2.zhang.echo", "v2.zhang.rift", "v2.zhang.sweep" },
            new[] { "v2.ma.twin", "v2.ma.hoof", "v2.ma.reinforce", "v2.ma.turn", "v2.ma.lance", "v2.ma.pincer" },
            new[] { "v2.liao.flag", "v2.liao.stun", "v2.liao.relay", "v2.liao.wings", "v2.liao.sweep", "v2.liao.darts" }
        };
        bool[] needsElite = {
            false,false,false,false,false,true,
            false,false,false,false,false,false,
            false,false,false,false,true,false,
            true,true,false,false,false,false
        };
        bool[] needsKill = {
            false,false,false,false,false,false,
            false,false,false,false,false,false,
            false,false,false,false,false,false,
            false,false,true,false,false,false
        };
        TestV2HeroGroup("GroupA", heroes, intervals, keys, needsElite, needsKill);

        // 张飞前线蓄怒验证：无觉醒也将在满怒时释放 v2.zhang.roar
        var sz = MakeV2DummySession(3, 4, -1, 0, false, 50000f);
        bool sawRoar = false;
        for (int tick = 0; tick < 420; tick++)
        {
            sz.Tick(1f / 30f);
            foreach (var ev in sz.DrainEvents())
                if (ev.ActionKey == "v2.zhang.roar") sawRoar = true;
        }
        Check(sawRoar, "Zhang Fei frontline rage roar triggered");
    }

    private static void TestV2MeleeGroupB()
    {
        int[] heroes = { 7, 8, 11, 13 };
        float[] intervals = { 1.40f, 1.75f, 1.65f, 1.45f };
        string[][] keys = {
            new[] { "v2.dian.twin", "v2.dian.spin", "v2.dian.throw", "v2.dian.aura", "v2.dian.bleed", "v2.dian.slam" },
            new[] { "v2.xiahou.shield", "v2.xiahou.longwave", "v2.xiahou.echo", "v2.xiahou.hammer", "v2.xiahou.spikes", "v2.xiahou.ram" },
            new[] { "v2.sunce.push", "v2.sunce.crash", "v2.sunce.stop", "v2.sunce.triple", "v2.sunce.wave", "v2.sunce.slam" },
            new[] { "v2.gan.hop", "v2.gan.bell", "v2.gan.return", "v2.gan.arc", "v2.gan.cross", "v2.gan.arrows" }
        };
        bool[] needsElite = {
            false,false,false,false,false,false,
            false,false,false,true,false,false,
            false,false,false,true,false,false,
            false,false,false,false,false,false
        };
        bool[] needsKill = new bool[24];
        TestV2HeroGroup("GroupB", heroes, intervals, keys, needsElite, needsKill);
    }

    private static void TestV2RangedGroup()
    {
        int[] heroes = { 9, 10, 12, 14 };
        float[] intervals = { 1.65f, 1.75f, 1.65f, 1.60f };
        string[][] keys = {
            new[] { "v2.sima.twin", "v2.sima.chain", "v2.sima.expand", "v2.sima.jump", "v2.sima.sword", "v2.sima.stun" },
            new[] { "v2.guo.twin", "v2.guo.fog", "v2.guo.icicle", "v2.guo.avalanche", "v2.guo.blades", "v2.guo.refreeze" },
            new[] { "v2.luxun.hop", "v2.luxun.twin", "v2.luxun.ring", "v2.luxun.line", "v2.luxun.lotus", "v2.luxun.flare" },
            new[] { "v2.sx.bounce", "v2.sx.cluster", "v2.sx.twin", "v2.sx.nuke", "v2.sx.ring", "v2.sx.missiles" }
        };
        bool[] needsElite = new bool[24];
        bool[] needsKill = new bool[24];
        needsKill[3] = true; // 司马懿亡魂迁印: 宿主死亡飞跳
        TestV2HeroGroup("Ranged", heroes, intervals, keys, needsElite, needsKill);
    }

    private sealed class AuditRow
    {
        public int Seed, DeathWave, FirstAwakenWave, TotalBuys, TotalRefreshes, Leaks, Kills;
        public string Strategy, DeathEnemy;
        public bool DeathByStrong;
    }

    private static int Median(List<int> list)
    {
        if (list.Count == 0) return 0;
        var sorted = new List<int>(list);
        sorted.Sort();
        return sorted[sorted.Count / 2];
    }

    private static void RunAuditP15(int fromSeed, int toSeed)
    {
        var db = LoadDb();
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        string mapJson = js.Serialize(db.FindLevel("huangjin"));
        string outDir = Path.GetFullPath(".planning/endless-v2/p15-audit");
        Directory.CreateDirectory(outDir);

        string[] strategies = { "IdleNoBuy", "NoRefresh", "SmartReroll" };
        var allRows = new List<AuditRow>();
        var csv = new System.Text.StringBuilder();
        csv.AppendLine("strategy,seed,deathWave,firstAwakenWave,totalBuys,totalRefreshes,kills,leaks,deathEnemy,deathByStrong");

        foreach (string strat in strategies)
        {
            var waves = new List<int>();
            var wakes = new List<int>();
            int strongDeaths = 0;
            int totalRuns = 0;
            for (int seed = fromSeed; seed <= toSeed; seed++)
            {
                var map = js.Deserialize<LevelDefinition>(mapJson);
                var s = BattleSession.CreateEndless(db, map, seed, 15, EndlessDraft.V2RulesVersion);
                s.Start();
                s.HireEndlessOpening(s.Endless.Opening[0]);
                int firstWake = 0;
                int refreshes = 0;
                int maxTicks = 30 * 60 * 28; // max 28 min 1x sim
                for (int tick = 0; tick < maxTicks && s.State == BattleState.Running; tick++)
                {
                    var d = s.Endless;
                    if (d.Pending >= 0)
                    {
                        s.EndlessAwaken(1 + (seed % 2));
                        if (firstWake == 0) firstWake = Math.Max(1, s.CurrentWave);
                    }
                    else if (strat != "IdleNoBuy")
                    {
                        // Hire up to 3 heroes when affordable
                        if (d.Roster.Count < 3 && d.Opening.Count > 0 && d.Funds >= d.Price && (d.Roster.Count == 1 || d.V2.TotalBuys >= 2))
                        {
                            s.HireEndlessChoice(d.Opening[0], d.Roster.Count);
                        }
                        else if (d.V2.OfferCount > 0 && d.Funds >= d.V2.StudyPrice)
                        {
                            if (strat == "SmartReroll")
                            {
                                // Realistic B+ player: focus unawakened hero early to hit awaken faster, then focus carry (Guan Yu or slot 0)
                                int wantFocus = d.Roster[0];
                                for (int i = 0; i < d.Roster.Count; i++)
                                    if (d.Awaken[d.Roster[i]] == 0) { wantFocus = d.Roster[i]; break; }
                                if (d.V2.FocusHero != wantFocus) s.SetEndlessV2FocusHero(wantFocus);

                                int bestSlot = 0;
                                int bestScore = -1;
                                bool hasAwakenedHero = false;
                                for (int i = 0; i < d.Roster.Count; i++) if (d.Awaken[d.Roster[i]] > 0) hasAwakenedHero = true;
                                for (int sl = 0; sl < 3; sl++)
                                {
                                    var of = d.V2.Offers[sl];
                                    if (of == null) continue;
                                    int sc = of.IsBasicSkill ? 7 : (int)of.Quality * 3;
                                    if (of.Quality == EndlessV2Quality.Mythic) sc = 30;
                                    else if (of.Quality == EndlessV2Quality.Precious) sc = 18;
                                    if (sc > bestScore) { bestScore = sc; bestSlot = sl; }
                                }
                                // Aggressive chase for Precious/Mythic once any hero is awakened
                                bool chaseQuality = hasAwakenedHero && bestScore < 18;
                                bool canFreeReroll = d.V2.FreeRefreshes > 0 && bestScore < 18;
                                bool canPaidReroll = chaseQuality && (
                                    (d.V2.PaidRefreshIndex == 0 && d.Funds >= d.V2.StudyPrice + 20) ||
                                    (d.V2.PaidRefreshIndex == 1 && d.Funds >= d.V2.StudyPrice + 40 && bestScore <= 6));
                                if (canFreeReroll || canPaidReroll)
                                {
                                    if (s.RefreshEndlessV2Offers()) refreshes++;
                                    else s.BuyEndlessV2Offer(bestSlot);
                                }
                                else
                                {
                                    s.BuyEndlessV2Offer(bestSlot);
                                }
                            }
                            else
                            {
                                // NoRefresh: pick first basic skill if any, else slot 0
                                int pick = 0;
                                for (int sl = 0; sl < 3; sl++)
                                    if (d.V2.Offers[sl] != null && d.V2.Offers[sl].IsBasicSkill) { pick = sl; break; }
                                s.BuyEndlessV2Offer(pick);
                            }
                        }
                    }
                    s.Tick(1f / 30f);
                    if (tick % 30 == 0) s.DrainEvents();
                }
                s.DrainEvents();
                string deathEnemy = s.LastBreach != null ? s.LastBreach.EnemyName : "survived";
                bool byStrong = s.LastBreach != null && (s.LastBreach.IsBoss || (deathEnemy != null && deathEnemy.Contains("精锐")));
                if (byStrong) strongDeaths++;
                totalRuns++;
                waves.Add(s.CurrentWave);
                if (firstWake > 0) wakes.Add(firstWake);
                var row = new AuditRow
                {
                    Seed = seed, Strategy = strat, DeathWave = s.CurrentWave, FirstAwakenWave = firstWake,
                    TotalBuys = s.Endless.V2.TotalBuys, TotalRefreshes = refreshes,
                    Kills = s.DefeatedCount, Leaks = s.LeakedCount,
                    DeathEnemy = deathEnemy, DeathByStrong = byStrong
                };
                allRows.Add(row);
                csv.AppendLine(string.Format("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",
                    strat, seed, row.DeathWave, row.FirstAwakenWave, row.TotalBuys, row.TotalRefreshes,
                    row.Kills, row.Leaks, row.DeathEnemy, row.DeathByStrong ? 1 : 0));
            }
            float strongPct = totalRuns > 0 ? (100f * strongDeaths / totalRuns) : 0f;
            Console.WriteLine(string.Format("AUDIT {0}: runs={1} medDeathWave={2} medFirstAwaken={3} strongDeathPct={4:0.0}%",
                strat, totalRuns, Median(waves), Median(wakes), strongPct));
        }
        string csvPath = Path.Combine(outDir, "audit-p15-" + fromSeed + "-" + toSeed + ".csv");
        File.WriteAllText(csvPath, csv.ToString(), System.Text.Encoding.UTF8);
        Console.WriteLine("CSV=" + csvPath);
    }

    private sealed class Rc6Audit
    {
        private readonly Dictionary<int,float> spawned = new Dictionary<int,float>();
        private readonly int[] count = new int[5], buys = new int[5];
        private int lastWave, startBuys, resolved, chiefs;
        private float life;

        public void Tick(BattleSession s)
        {
            if (lastWave==s.CurrentWave) return;
            if (lastWave>0)
            {
                int index=lastWave<=10 ? 0 : lastWave<=20 ? 1 : lastWave<=30 ? 2 : lastWave%3==0 ? 4 : 3;
                count[index]++;
                buys[index]+=s.Endless.V2.TotalBuys-startBuys;
            }
            lastWave=s.CurrentWave;
            startBuys=s.Endless.V2.TotalBuys;
        }

        public void Drain(BattleSession s)
        {
            foreach (BattleEvent ev in s.DrainEvents())
            {
                if (ev.Kind=="boss_spawn") { spawned[ev.TargetEnemyId]=ev.OccurredAt; chiefs++; }
                float start;
                if ((ev.Kind=="kill" || ev.Kind=="leak") && spawned.TryGetValue(ev.TargetEnemyId,out start))
                {
                    life+=ev.OccurredAt-start;
                    resolved++;
                    spawned.Remove(ev.TargetEnemyId);
                }
            }
        }

        public string Columns()
        {
            string cols="";
            for (int i=0;i<5;i++) cols+=","+count[i]+","+buys[i];
            return cols+","+chiefs+","+resolved+","+life.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    private static void RunAuditRc1(int fromSeed, int toSeed, float growthOverride, float g1 = 1.145f, float g2 = 1.195f, float g3 = 1.215f)
    {
        var db = LoadDb();
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        string mapJson = js.Serialize(db.FindLevel("huangjin"));
        string outDir = Path.GetFullPath(Environment.GetEnvironmentVariable("YANYI_RC6_AUDIT") ??
            Path.Combine(".planning/endless-v2/audit","rc6-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")));
        Directory.CreateDirectory(outDir);

        string[] strategies = { "NoRefresh", "SmartReroll", "FocusCarry", "MixRandom" };
        var csv = new System.Text.StringBuilder();
        csv.AppendLine("strategy,seed,deathWave,firstAwakenWave,fullAwakenWave,simMinutes,peak10_30,totalBuys,totalRefreshes,kills,leaks,deathEnemy,deathByStrong,result,buysAt30,cleared30,w1,b1,w11,b11,w21,b21,lateRegular,buyRegular,lateBoss,buyBoss,bossSpawns,bossResolved,bossSeconds");

        int[] synEligible = new int[EndlessSynergies.GroupCount];
        int[] synTriggered = new int[EndlessSynergies.GroupCount];
        var rng = new EndlessRng(98765u);

        string only = Environment.GetEnvironmentVariable("YANYI_RC6_STRATEGY");
        if (!string.IsNullOrEmpty(only) && Array.IndexOf(strategies, only)<0) throw new ArgumentException("未知模拟策略");
        foreach (string strat in strategies)
        {
            if (!string.IsNullOrEmpty(only) && only!=strat) continue;
            var waves = new List<int>();
            var firstWakes = new List<int>();
            var fullWakes = new List<int>();
            var simMins = new List<int>();
            var peaks10_30 = new List<int>();
            var buysAt30 = new List<int>();
            int pass30 = 0;
            int strongDeaths = 0;
            int totalRuns = 0;
            for (int seed = fromSeed; seed <= toSeed; seed++)
            {
                var map = js.Deserialize<LevelDefinition>(mapJson);
                var s = BattleSession.CreateEndless(db, map, seed, 15, EndlessDraft.V2RulesVersion);
                if (growthOverride > 0f) s.SetV2WaveHpGrowth(growthOverride);
                if (s.Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc2)
                    s.SetV2Rc2Curves(g1, g2, g3);
                s.Start();
                // 首将尽量优先挑选能开局的英雄
                s.HireEndlessOpening(s.Endless.Opening[0]);
                int firstWake = 0, fullWake = 0, refreshes = 0, buy30 = -1;
                int[] synUnlockedAt = { -1, -1, -1, -1, -1, -1, -1, -1 };
                var audit = new Rc6Audit();
                int maxTicks = 30 * 60 * 38; // cap at 38 min 1x sim so high-wave SmartReroll completes naturally
                for (int tick = 0; tick < maxTicks && s.State == BattleState.Running; tick++)
                {
                    audit.Tick(s);
                    if (buy30 < 0 && s.CurrentWave >= 30) buy30 = s.Endless.V2.TotalBuys;
                    var d = s.Endless;
                    if (d.Pending >= 0)
                    {
                        int route = (strat == "MixRandom") ? (1 + rng.Next(2)) : (1 + (seed % 2));
                        s.EndlessAwaken(route);
                        if (firstWake == 0) firstWake = Math.Max(1, s.CurrentWave);
                        int awakenedCount = 0;
                        for (int i = 0; i < d.Roster.Count; i++) if (d.Awaken[d.Roster[i]] > 0) awakenedCount++;
                        if (fullWake == 0 && d.Roster.Count == 5 && awakenedCount == 5) fullWake = Math.Max(1, s.CurrentWave);
                    }
                    else
                    {
                        // 招满 5 席
                        if (d.Roster.Count < 5 && d.Opening.Count > 0 && d.Funds >= d.Price && (d.Roster.Count == 1 || d.V2.TotalBuys >= d.Roster.Count))
                        {
                            // 破将搭配偏好：若尚无破将强且候选中存在破将强，SmartReroll 优先补 1 个
                            int pickH = d.Opening[0];
                            if (strat == "SmartReroll")
                            {
                                bool hasBk = false;
                                for (int i = 0; i < d.Roster.Count; i++)
                                    if (EndlessV2Defs.HeroSpecialty[d.Roster[i]] == V2HeroSpecialty.BossKiller) hasBk = true;
                                if (!hasBk)
                                    for (int i = 0; i < d.Opening.Count; i++)
                                        if (EndlessV2Defs.HeroSpecialty[d.Opening[i]] == V2HeroSpecialty.BossKiller) { pickH = d.Opening[i]; break; }
                            }
                            s.HireEndlessChoice(pickH, d.Roster.Count);
                        }
                        else if (d.V2.OfferCount > 0 && d.Funds >= d.V2.StudyPrice)
                        {
                            if (strat == "SmartReroll")
                            {
                                int wantFocus = d.Roster[0];
                                bool foundUnwake = false;
                                for (int i = 0; i < d.Roster.Count; i++)
                                    if (d.Awaken[d.Roster[i]] == 0) { wantFocus = d.Roster[i]; foundUnwake = true; break; }
                                if (!foundUnwake)
                                {
                                    for (int i = 0; i < d.Roster.Count; i++)
                                        if (EndlessV2Defs.HeroSpecialty[d.Roster[i]] == V2HeroSpecialty.BossKiller) { wantFocus = d.Roster[i]; break; }
                                }
                                if (d.V2.FocusHero != wantFocus) s.SetEndlessV2FocusHero(wantFocus);

                                int bestSlot = 0, bestScore = -1;
                                bool anyWake = false;
                                for (int i = 0; i < d.Roster.Count; i++) if (d.Awaken[d.Roster[i]] > 0) anyWake = true;
                                for (int sl = 0; sl < 3; sl++)
                                {
                                    var of = d.V2.Offers[sl];
                                    if (of == null) continue;
                                    int sc = of.IsBasicSkill ? 8 : (int)of.Quality * 3;
                                    if (of.Quality == EndlessV2Quality.Mythic) sc = 36;
                                    else if (of.Quality == EndlessV2Quality.Precious) sc = 22;
                                    if (!of.IsBasicSkill)
                                    {
                                        var af = EndlessV2Defs.FindAffix(of.AffixId);
                                        if (af != null && (af.Kind == EndlessV2StatKind.BossEliteDamagePct || af.Kind == EndlessV2StatKind.ArmorPenAndBossPct || af.Kind == EndlessV2StatKind.MythicDragonSlayer))
                                            sc += 5;
                                    }
                                    if (sc > bestScore) { bestScore = sc; bestSlot = sl; }
                                }
                                bool canFree = d.V2.FreeRefreshes > 0 && bestScore < 20;
                                bool canPaid = anyWake && bestScore < 18 && (
                                    (d.V2.PaidRefreshIndex == 0 && d.Funds >= d.V2.StudyPrice + 20) ||
                                    (d.V2.PaidRefreshIndex == 1 && d.Funds >= d.V2.StudyPrice + 40 && bestScore <= 6));
                                if (canFree || canPaid)
                                {
                                    if (s.RefreshEndlessV2Offers()) refreshes++;
                                    else s.BuyEndlessV2Offer(bestSlot);
                                }
                                else s.BuyEndlessV2Offer(bestSlot);
                            }
                            else if (strat == "FocusCarry")
                            {
                                int carry = d.Roster[0];
                                for (int i = 0; i < d.Roster.Count; i++)
                                    if (EndlessV2Defs.HeroSpecialty[d.Roster[i]] == V2HeroSpecialty.BossKiller) { carry = d.Roster[i]; break; }
                                if (d.V2.FocusHero != carry) s.SetEndlessV2FocusHero(carry);
                                int pick = 0;
                                for (int sl = 0; sl < 3; sl++)
                                    if (d.V2.Offers[sl] != null && d.V2.Offers[sl].HeroId == carry) { pick = sl; break; }
                                s.BuyEndlessV2Offer(pick);
                            }
                            else if (strat == "MixRandom")
                            {
                                int pick = rng.Next(3);
                                if (d.V2.Offers[pick] == null) pick = 0;
                                s.BuyEndlessV2Offer(pick);
                            }
                            else // NoRefresh
                            {
                                int pick = 0;
                                for (int sl = 0; sl < 3; sl++)
                                    if (d.V2.Offers[sl] != null && d.V2.Offers[sl].IsBasicSkill) { pick = sl; break; }
                                s.BuyEndlessV2Offer(pick);
                            }
                        }
                    }
                    s.Tick(1f / 30f);
                    if (tick % 30 == 0)
                    {
                        audit.Drain(s);
                        for (int g = 0; g < EndlessSynergies.GroupCount; g++)
                            if (synUnlockedAt[g] < 0 && EndlessSynergies.IsUnlocked(s.Endless, g))
                                synUnlockedAt[g] = s.CurrentWave;
                    }
                }
                audit.Drain(s);
                for (int g = 0; g < EndlessSynergies.GroupCount; g++)
                {
                    if (synUnlockedAt[g] > 0 && s.CurrentWave >= synUnlockedAt[g] + 6)
                    {
                        synEligible[g]++;
                        if (s.GetV2SynergyTriggerCount(g) > 0) synTriggered[g]++;
                    }
                }
                string deathEnemy = s.LastBreach != null ? s.LastBreach.EnemyName : "survived";
                bool byStrong = s.LastBreach != null && (s.LastBreach.IsBoss || (deathEnemy != null && deathEnemy.Contains("精锐")));
                bool lost = s.State == BattleState.Defeat;
                if (!lost) { deathEnemy=""; byStrong=false; }
                if (byStrong) strongDeaths++;
                bool cleared = s.LastCheckpoint!=null && s.LastCheckpoint.Wave>=30;
                if (cleared) pass30++;
                if (buy30 >= 0) buysAt30.Add(buy30);
                totalRuns++;
                if (lost) waves.Add(s.CurrentWave);
                if (firstWake > 0) firstWakes.Add(firstWake);
                if (fullWake > 0) fullWakes.Add(fullWake);
                simMins.Add((int)Math.Round(s.Time / 60f));
                float peakAvg = s.GetV2EnemyPeakAverageInRange(10, 30);
                if (peakAvg > 0f) peaks10_30.Add((int)Math.Round(peakAvg * 1000f));
                csv.AppendLine(string.Format("{0},{1},{2},{3},{4},{5},{6:0.0}%,{7},{8},{9},{10},{11},{12}",
                    strat, seed, lost ? s.CurrentWave : 0, firstWake, fullWake, (int)Math.Round(s.Time / 60f), peakAvg * 100f,
                    s.Endless.V2.TotalBuys, refreshes, s.DefeatedCount, s.LeakedCount, deathEnemy, byStrong ? 1 : 0)
                    + (lost ? ",defeat," : ",timeout,") + buy30 + "," + (cleared ? 1 : 0) + audit.Columns());
            }
            float strongPct = waves.Count > 0 ? (100f * strongDeaths / waves.Count) : 0f;
            float pass30Pct = totalRuns > 0 ? (100f * pass30 / totalRuns) : 0f;
            float medPeakPct = Median(peaks10_30) / 10f;
            Console.WriteLine(string.Format("RC6_AUDIT {0}: runs={1} medDeathWave={2} pass30={3:0.0}% medBuys30={4} medFirstWake={5} medFullWake={6} medSimMin={7} medPeak10_30={8:0.0}% strongDeathPct={9:0.0}%",
                strat, totalRuns, Median(waves), pass30Pct, Median(buysAt30), Median(firstWakes), Median(fullWakes), Median(simMins), medPeakPct, strongPct));
        }
        for (int g = 0; g < EndlessSynergies.GroupCount; g++)
        {
            var def = EndlessSynergies.Get(g);
            float rate = synEligible[g] > 0 ? (100f * synTriggered[g] / synEligible[g]) : -1f;
            Console.WriteLine(string.Format("SYNERGY {0} ({1}): eligible={2} triggered={3} rate={4:0.0}%",
                def.Id, def.Name, synEligible[g], synTriggered[g], rate));
        }
        string csvPath = Path.Combine(outDir, "audit-rc6-" + fromSeed + "-" + toSeed + ".csv");
        if (File.Exists(csvPath)) throw new IOException("审计文件已存在 " + csvPath);
        File.WriteAllText(csvPath, csv.ToString(), System.Text.Encoding.UTF8);
        Console.WriteLine("CSV=" + csvPath);
    }

    private static void TestV2Rc4FlatProbAndMythicRotation()
    {
        Check(EndlessDraft.V2CombatRevisionRc4 == 6, "V2CombatRevisionRc4 == 6");
        Check(EndlessDraft.V2ConfigVersionRc4 == "v2.0-rc4", "V2ConfigVersionRc4 == v2.0-rc4");
        Check(EndlessDraft.V2CombatRevisionRc6 == 8, "V2CombatRevisionRc6 == 8");
        Check(EndlessV2Defs.PityGoldThresholdRc4 == 6 && EndlessV2Defs.PityRedThresholdRc4 == 18, "rc4 pity thresholds 6/18");

        // ShopTierWeightsRc4: every row sums to 1000, tier1=580/300/100/20, tier5=460/340/160/40
        Check(EndlessV2Defs.ShopTierWeightsRc4.GetLength(0) == 5 && EndlessV2Defs.ShopTierWeightsRc4.GetLength(1) == 4, "rc4 weights 5x4");
        for (int t = 0; t < 5; t++)
        {
            int sum = 0;
            for (int q = 0; q < 4; q++) sum += EndlessV2Defs.ShopTierWeightsRc4[t, q];
            Check(sum == 1000, "rc4 weights tier " + (t + 1) + " sum == 1000");
        }
        Check(EndlessV2Defs.ShopTierWeightsRc4[0, 0] == 580 && EndlessV2Defs.ShopTierWeightsRc4[0, 1] == 300 && EndlessV2Defs.ShopTierWeightsRc4[0, 2] == 100 && EndlessV2Defs.ShopTierWeightsRc4[0, 3] == 20, "rc4 tier 1 exact 58/30/10/2");
        Check(EndlessV2Defs.ShopTierWeightsRc4[4, 0] == 460 && EndlessV2Defs.ShopTierWeightsRc4[4, 1] == 340 && EndlessV2Defs.ShopTierWeightsRc4[4, 2] == 160 && EndlessV2Defs.ShopTierWeightsRc4[4, 3] == 40, "rc4 tier 5 exact 46/34/16/4");
        Check(EndlessV2Defs.GetShopWeightPerMille(0, 3, 6) == 20 && EndlessV2Defs.GetShopWeightPerMille(4, 3, 6) == 40, "GetShopWeightPerMille routes rev=6");
        Check(EndlessV2Defs.GetShopWeightPerMille(0, 3, 5) == 5, "GetShopWeightPerMille keeps rev=5 tier1 mythic 0.5%");

        // Active pity thresholds 6/18 in rev=6
        var d = new EndlessDraft(404, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc4);
        Check(d.CombatRevision == 6 && d.ConfigVersion == "v2.0-rc4", "explicit draft is rev=6");
        Check(d.V2.ActiveGoldPityThreshold == 6 && d.V2.ActiveRedPityThreshold == 18, "rc4 active pity 6/18");

        // Recruit 5 heroes and verify mythic rotation covers all 5 exactly once per cycle of 5 mythics
        d.Earn(100000);
        d.HireOpening(d.Opening[0]);
        while (d.Roster.Count < 5) d.HireChoice(d.Opening[0], d.Roster.Count);
        var seen1 = new HashSet<int>();
        var seen2 = new HashSet<int>();
        int mythicHits = 0;
        for (int iter = 0; iter < 1000 && mythicHits < 10; iter++)
        {
            d.V2.DealOffers(d, true);
            for (int s = 0; s < 3; s++)
            {
                if (d.V2.Offers[s] != null && d.V2.Offers[s].Quality == EndlessV2Quality.Mythic)
                {
                    int mh = d.V2.Offers[s].HeroId;
                    if (mythicHits < 5) Check(seen1.Add(mh), "mythic cycle 1 no duplicate hero " + mh + " hit=" + mythicHits);
                    else Check(seen2.Add(mh), "mythic cycle 2 no duplicate hero " + mh + " hit=" + mythicHits);
                    mythicHits++;
                }
            }
        }
        Check(mythicHits == 10 && seen1.Count == 5 && seen2.Count == 5, "mythic rotation covered all 5 heroes twice exactly");

        // Compatibility with FocusHero: slot 0 ALWAYS remains focus hero, 5 mythics still cover 5 distinct heroes
        var df = new EndlessDraft(909, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc4);
        df.Earn(100000);
        df.HireOpening(df.Opening[0]);
        while (df.Roster.Count < 5) df.HireChoice(df.Opening[0], df.Roster.Count);
        int focusH = df.Roster[0];
        df.V2.SetFocusHero(df, focusH);
        var focusSeen = new HashSet<int>();
        int fMythics = 0;
        for (int iter = 0; iter < 1000 && fMythics < 5; iter++)
        {
            df.V2.DealOffers(df, true);
            Check(df.V2.Offers[0].HeroId == focusH, "focus hero stays in slot 0 during mythic rotation iter=" + iter);
            for (int s = 0; s < 3; s++)
            {
                if (df.V2.Offers[s] != null && df.V2.Offers[s].Quality == EndlessV2Quality.Mythic)
                {
                    Check(focusSeen.Add(df.V2.Offers[s].HeroId), "focus mythic cycle no duplicate " + df.V2.Offers[s].HeroId);
                    fMythics++;
                }
            }
        }
        Check(fMythics == 5 && focusSeen.Count == 5, "focus mythic rotation covered all 5 heroes");

        // Checkpoint validation rejects tampered V2MythicCycleMask
        var db = LoadDb();
        var sCp = BattleSession.CreateEndless(db, CopyMap(db), 515, 15, EndlessDraft.V2RulesVersion);
        sCp.Start();
        sCp.HireEndlessOpening(sCp.Endless.Opening[0]);
        for (int tick = 0; tick < 6000 && sCp.LastCheckpoint == null; tick++)
        {
            sCp.Tick(1f / 30f);
            sCp.DrainEvents();
        }
        Check(sCp.LastCheckpoint != null, "rc4 checkpoint generated");
        var okRestore = BattleSession.ContinueEndless(db, CopyMap(db), sCp.LastCheckpoint);
        Check(okRestore != null && okRestore.Endless.V2.MythicCycleMask == sCp.Endless.V2.MythicCycleMask, "rc4 valid checkpoint restores V2MythicCycleMask");
        var badCp = new JavaScriptSerializer().Deserialize<EndlessCheckpoint>(new JavaScriptSerializer().Serialize(sCp.LastCheckpoint));
        badCp.V2MythicCycleMask ^= 1;
        Check(BattleSession.ContinueEndless(db, CopyMap(db), badCp) == null, "tampered V2MythicCycleMask rejected");
    }

    private static BattleSession MakeDenseClusterSession(int heroId, int enemyCount, float enemyHp)
    {
        var db = LoadDb();
        var map = CopyMap(db);
        var s = BattleSession.CreateEndless(db, map, 42, 15, EndlessDraft.V2RulesVersion);
        s.Endless.Roster.Clear();
        s.Endless.Guests.Clear();
        s.Endless.Opening.Clear();
        s.Endless.Roster.Add(heroId);
        s.RestoreEndlessDraft(s.Endless);
        s.Start();
        s.Enemies.Clear();
        var route = map.Routes[0];
        for (int i = 0; i < enemyCount; i++)
        {
            s.Enemies.Add(new EnemyUnit
            {
                Id = 500 + i,
                Definition = db.FindEnemy("infantry"),
                Route = route,
                Position = new Point2(780f + (i % 3) * 4f, 400f + (i / 3) * 4f),
                Health = enemyHp,
                MaxHealth = enemyHp,
                MoveSpeed = 1f,
                Travelled = 400f,
                RouteLength = 2000f,
                SpawnWave = 1
            });
        }
        return s;
    }

    private static void TestV2Rc4SingleTargetAndSwarmEconomy()
    {
        var db = LoadDb();

        // 1. Six BossKiller heroes strictly converged to single-target / few-target on dense cluster
        int[] singleKillers = { 5, 6, 7, 11, 9, 14 }; // 黄忠, 张辽, 典韦, 孙策, 司马懿, 孙尚香
        int[] maxExpected =   { 2, 2, 2,  2, 1,  3 };
        for (int i = 0; i < singleKillers.Length; i++)
        {
            int hid = singleKillers[i];
            var s = MakeDenseClusterSession(hid, 12, 50000f);
            string hstr = EndlessRoster.Get(hid).Id;
            int hitsOnFirstCast = 0;
            bool sawAttack = false;
            for (int tick = 0; tick < 80 && !sawAttack; tick++)
            {
                s.Tick(1f / 30f);
                foreach (var ev in s.DrainEvents())
                {
                    if (ev.Kind == "v2_attack" && ev.HeroId == hstr) sawAttack = true;
                    if (sawAttack && ev.Kind == "hit" && ev.HeroId == hstr && ev.ActionKey != null && !ev.ActionKey.Contains("flag") && !ev.ActionKey.Contains("rush"))
                        hitsOnFirstCast++;
                }
            }
            Check(sawAttack, "rc4 single-target hero " + hid + " attacked");
            Check(hitsOnFirstCast >= 1 && hitsOnFirstCast <= maxExpected[i], "rc4 BossKiller " + hid + " first cast hits=" + hitsOnFirstCast + " expected <= " + maxExpected[i]);
            if (hid == 9) Check(hitsOnFirstCast == 1, "rc4 Sima Yi basic hit == 1");
        }

        // WaveClear heroes still hit broad cluster (>= 6 enemies)
        int[] waveClearers = { 2, 3, 10, 4 }; // 周瑜, 张飞, 郭嘉, 马超
        for (int i = 0; i < waveClearers.Length; i++)
        {
            int hid = waveClearers[i];
            var s = MakeDenseClusterSession(hid, 12, 50000f);
            string hstr = EndlessRoster.Get(hid).Id;
            int hits = 0;
            bool sawAttack = false;
            for (int tick = 0; tick < 80 && !sawAttack; tick++)
            {
                s.Tick(1f / 30f);
                foreach (var ev in s.DrainEvents())
                {
                    if (ev.Kind == "v2_attack" && ev.HeroId == hstr) sawAttack = true;
                    if (sawAttack && ev.Kind == "hit" && ev.HeroId == hstr) hits++;
                }
            }
            Check(sawAttack && hits >= 6, "rc4 WaveClear " + hid + " still hits broad cluster, got " + hits);
        }

        // 2. Slow softening & Guo Jia 3s freeze immunity
        var sSlow = MakeDenseClusterSession(10, 1, 50000f);
        var slowTarget = sSlow.Enemies[0];
        var mSlow = typeof(BattleSession).GetMethod("EndlessSlow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        mSlow.Invoke(sSlow, new object[] { slowTarget, 2.5f, 0.25f });
        Check(slowTarget.SlowUntil - sSlow.Time <= 1.11f, "rc4 regular slow duration <= 1.1s, got " + (slowTarget.SlowUntil - sSlow.Time));
        Check(slowTarget.SlowFactor >= 0.699f, "rc4 regular slow factor >= 0.70, got " + slowTarget.SlowFactor);

        // Trigger Guo Jia freeze and check 0.85s freeze + 3.0s immunity
        var sGuo = MakeDenseClusterSession(10, 1, 50000f);
        sGuo.Endless.V2.Heroes[10].SpeedPct = 2.0f; // fast casts to stack 3 frost quickly
        int freezeEvents = 0;
        float firstFreezeAt = -1f, secondFreezeAt = -1f;
        var gEnemy = sGuo.Enemies[0];
        float lastSlowFac = 1f;
        for (int tick = 0; tick < 240; tick++)
        {
            sGuo.Tick(1f / 30f);
            sGuo.DrainEvents();
            if (gEnemy.SlowFactor < 0.2f && lastSlowFac >= 0.2f)
            {
                freezeEvents++;
                if (freezeEvents == 1)
                {
                    firstFreezeAt = sGuo.Time;
                    Check(gEnemy.SlowUntil - sGuo.Time <= 0.89f, "rc4 Guo Jia freeze <= 0.85s, got " + (gEnemy.SlowUntil - sGuo.Time));
                }
                else if (freezeEvents == 2)
                {
                    secondFreezeAt = sGuo.Time;
                }
            }
            lastSlowFac = gEnemy.SlowFactor;
        }
        Check(freezeEvents >= 1, "rc4 Guo Jia triggered freeze");
        if (freezeEvents >= 2)
            Check(secondFreezeAt - firstFreezeAt >= 3.70f, "rc4 Guo Jia 3s freeze immunity enforced: dt=" + (secondFreezeAt - firstFreezeAt));

        // 3. Swarm expansion 48->88->124->148->156 + 3-peak double-row + strong mobs + steady Lv Bu (~151k)
        int[] checkWaves = { 1, 10, 20, 30, 40 };
        int[] expCounts = { 48, 88, 124, 148, 156 };
        for (int i = 0; i < checkWaves.Length; i++)
        {
            var w = BattleSession.BuildV2Wave(checkWaves[i], 6);
            int sum = 0, peakGroups = 0;
            foreach (var g in w.Groups)
            {
                sum += g.Count;
                if (g.EnemyId != "elite" && !g.EnemyId.StartsWith("boss_", StringComparison.Ordinal))
                {
                    peakGroups++;
                    Check(g.Interval <= 0.201f, "rc4 w" + checkWaves[i] + " tight interval <= 0.20");
                }
            }
            Check(sum == expCounts[i], "rc4 w" + checkWaves[i] + " count=" + sum + " exp=" + expCounts[i]);
            Check(peakGroups >= 6, "rc4 w" + checkWaves[i] + " 3-round double-row >= 6 groups, got " + peakGroups);
        }
        float hp1 = BattleSession.BuildV2Wave(1, 6).Groups[0].HealthScale * 210f;
        Check(Math.Abs(hp1 - 269f) <= 3f, "rc4 w1 inf HP ~269, got " + hp1);
        var w30 = BattleSession.BuildV2Wave(30, 6);
        float scInf30 = w30.Groups[0].HealthScale;
        float hp30Inf = scInf30 * 210f;
        float scBoss30 = w30.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        float hp30Boss = scBoss30 * 210f;
        Check(hp30Inf >= 21500f && hp30Inf <= 23500f, "rc4 w30 inf HP 21.5k..23.5k, got " + hp30Inf);
        Check(Math.Abs((scBoss30 / scInf30) - 6.7f) < 0.05f, "rc4 w30 boss mul == 6.7, got " + (scBoss30 / scInf30));
        Check(hp30Boss >= 142000f && hp30Boss <= 158000f, "rc4 w30 Lv Bu HP 142k..158k, got " + hp30Boss);

        // 4. Deterministic kill gold counters & Boss bounty 120 + 4*w
        Check(EndlessV2Defs.WaveRewardGold(1, false, 6) == 27, "rc4 w1 leak reward == 27");
        Check(EndlessV2Defs.WaveRewardGold(1, true, 6) == 32, "rc4 w1 clean reward == 32");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 6) == 105, "rc4 w40 reward cap == 105");
        var sGold = BattleSession.CreateEndless(db, CopyMap(db), 707, 15, EndlessDraft.V2RulesVersion);
        var dGold = new EndlessDraft(707, 15, EndlessDraft.V2RulesVersion, EndlessDraft.V2CombatRevisionRc4);
        dGold.HireOpening(dGold.Opening[0]);
        Check(sGold.RestoreEndlessDraft(dGold), "restore rc4 gold draft");
        var mResolveGold = typeof(BattleSession).GetMethod("V2ResolveKillGold", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var fWave = typeof(BattleSession).GetProperty("CurrentWave");
        int weakSum = 0;
        for (int i = 0; i < 6; i++) weakSum += (int)mResolveGold.Invoke(sGold, new object[] { db.FindEnemy("infantry") });
        Check(weakSum == 2, "rc4 6 infantry kills == 2 gold, got " + weakSum);
        int medSum = 0;
        for (int i = 0; i < 4; i++) medSum += (int)mResolveGold.Invoke(sGold, new object[] { db.FindEnemy("shield") });
        Check(medSum == 2, "rc4 4 shield kills == 2 gold, got " + medSum);
        int eliteG = (int)mResolveGold.Invoke(sGold, new object[] { db.FindEnemy("elite") });
        Check(eliteG == 5, "rc4 elite kill == 5 gold, got " + eliteG);
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_zhang_jiao"), 6, 6) == 144, "rc4 w6 boss bounty == 144");
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_yuan_shao"), 18, 6) == 192, "rc4 w18 boss bounty == 192");
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_lv_bu"), 30, 6) == 240, "rc4 w30 boss bounty == 240");
        Check(fWave != null, "CurrentWave property exists");
    }

    private static BattleSession MakeRc5TargetSession(int heroId, int awakenRoute, bool spawnBossAndMobs, int revision = 7)
    {
        var db = LoadDb();
        var map = CopyMap(db);
        var s = BattleSession.CreateEndless(db, map, 42, 15, EndlessDraft.V2RulesVersion);
        var draft = new EndlessDraft(42, 15, 8, revision);
        draft.Roster.Add(heroId);
        Check(s.RestoreEndlessDraft(draft), "装载指定历史修订 " + revision);
        s.Endless.Roster.Clear();
        s.Endless.Guests.Clear();
        s.Endless.Opening.Clear();
        s.Endless.Roster.Add(heroId);
        s.Endless.Awaken[heroId] = awakenRoute;
        s.RestoreEndlessDraft(s.Endless);
        s.Start();
        s.Enemies.Clear();
        var route = map.Routes[0];
        if (spawnBossAndMobs)
        {
            for (int i = 0; i < 3; i++)
            {
                s.Enemies.Add(new EnemyUnit
                {
                    Id = 9001 + i,
                    Definition = db.FindEnemy("infantry"),
                    Route = route,
                    Position = new Point2(920f + i * 16f, 400f),
                    Health = 50000f,
                    MaxHealth = 50000f,
                    MoveSpeed = 1f,
                    Travelled = 550f,
                    RouteLength = 1000f,
                    SpawnWave = 1
                });
            }
            s.Enemies.Add(new EnemyUnit
            {
                Id = 9010,
                Definition = db.FindEnemy("boss_lv_bu"),
                Route = route,
                Position = new Point2(720f, 400f),
                Health = 200000f,
                MaxHealth = 200000f,
                MoveSpeed = 1f,
                Travelled = 350f,
                RouteLength = 1000f,
                SpawnWave = 1
            });
        }
        return s;
    }

    private static void TestV2Rc5LongWavesAndEconomy()
    {
        Check(EndlessDraft.V2CombatRevisionRc5 == 7, "V2CombatRevisionRc5 == 7");
        Check(EndlessDraft.V2ConfigVersionRc5 == "v2.0-rc5", "V2ConfigVersionRc5 == v2.0-rc5");
        Check(EndlessDraft.V2CombatRevisionRc6 == 8, "V2CombatRevisionRc6 == 8");
        Check(EndlessDraft.IsValidCombatRevision(8, 1) && EndlessDraft.IsValidCombatRevision(8, 6) && EndlessDraft.IsValidCombatRevision(8, 7), "rev 1..7 valid");

        int[] checkWaves = { 1, 10, 20, 30, 40 };
        int[] expCounts = { 56, 100, 140, 168, 176 };
        float[] minDurs = { 13.8f, 14.5f, 14.5f, 14.5f, 14.5f };
        for (int i = 0; i < checkWaves.Length; i++)
        {
            var w = BattleSession.BuildV2Wave(checkWaves[i], 7);
            int sum = 0;
            float maxEnd = 0f;
            int peakGroups = 0;
            foreach (var g in w.Groups)
            {
                sum += g.Count;
                float end = g.Delay + Math.Max(0, g.Count - 1) * g.Interval;
                if (end > maxEnd) maxEnd = end;
                if (g.EnemyId != "elite" && !g.EnemyId.StartsWith("boss_", StringComparison.Ordinal))
                {
                    peakGroups++;
                    Check(g.Interval >= 0.199f && g.Interval <= 0.251f, "rc5 w" + checkWaves[i] + " interval 0.20..0.25, got " + g.Interval);
                }
            }
            Check(sum == expCounts[i], "rc5 w" + checkWaves[i] + " count=" + sum + " exp=" + expCounts[i]);
            Check(peakGroups == 10, "rc5 w" + checkWaves[i] + " 5-round double-row == 10 groups, got " + peakGroups);
            Check(maxEnd >= minDurs[i], "rc5 w" + checkWaves[i] + " spawn duration >= " + minDurs[i] + ", got " + maxEnd);
            if (checkWaves[i] == 30)
            {
                var bg = w.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal));
                Check(bg != null && Math.Abs(bg.Delay - 6.0f) < 0.001f, "rc5 w30 boss Delay == 6.0s");
            }
        }
        float hp1 = BattleSession.BuildV2Wave(1, 7).Groups[0].HealthScale * 175f;
        Check(Math.Abs(hp1 - 228f) <= 3f, "rc5 w1 inf HP ~228, got " + hp1);
        var w30 = BattleSession.BuildV2Wave(30, 7);
        float scInf30 = w30.Groups[0].HealthScale;
        float hp30Inf = scInf30 * 175f;
        float scBoss30 = w30.Groups.Find(g => g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)).HealthScale;
        float hp30Boss = scBoss30 * 175f;
        Check(hp30Inf >= 17000f && hp30Inf <= 18500f, "rc5 w30 inf HP 17k..18.5k, got " + hp30Inf);
        Check(Math.Abs((scBoss30 / scInf30) - 8.8f) < 0.05f, "rc5 w30 boss mul == 8.8, got " + (scBoss30 / scInf30));
        Check(hp30Boss >= 148000f && hp30Boss <= 164000f, "rc5 w30 Lv Bu HP 148k..164k, got " + hp30Boss);
        var w50 = BattleSession.BuildV2Wave(50, 7);
        float scElite50 = w50.Groups.Find(g => g.EnemyId == "elite").HealthScale / w50.Groups[0].HealthScale;
        Check(Math.Abs(scElite50 - 3.80f) < 0.05f, "rc5 w50 elite mul cap == 3.80, got " + scElite50);

        Check(EndlessV2Defs.WaveRewardGold(1, false, 7) == 31, "rc5 w1 leak reward == 31");
        Check(EndlessV2Defs.WaveRewardGold(1, true, 7) == 37, "rc5 w1 clean reward == 37");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 7) == 115, "rc5 w40 leak reward cap == 115");
        Check(EndlessV2Defs.WaveRewardGold(40, true, 7) == 138, "rc5 w40 clean reward cap == 138");

        var db = LoadDb();
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_zhang_jiao"), 6, 7) == 170, "rc5 w6 boss bounty == 170");
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_yuan_shao"), 18, 7) == 230, "rc5 w18 boss bounty == 230");
        Check(BattleSession.EndlessV2KillGoldForWave(db.FindEnemy("boss_lv_bu"), 30, 7) == 290, "rc5 w30 boss bounty == 290");
    }

    private static void TestV2Rc5BossKillerFocusAndPower()
    {
        var db = LoadDb();
        var inf = new EnemyUnit { Id = 1, Definition = db.FindEnemy("infantry"), MaxHealth = 50000f, Health = 50000f };
        var boss = new EnemyUnit { Id = 2, Definition = db.FindEnemy("boss_lv_bu"), MaxHealth = 200000f, Health = 200000f };

        var sBk = MakeRc5TargetSession(5, 0, false);
        var sWc = MakeRc5TargetSession(2, 0, false);
        var sAr0 = MakeRc5TargetSession(0, 0, false);
        var sArB = MakeRc5TargetSession(0, 2, false);
        int cTier; bool exec;
        sBk.Endless.V2.Heroes[5].CritRatePct = -1f;
        sWc.Endless.V2.Heroes[2].CritRatePct = -1f;
        sAr0.Endless.V2.Heroes[0].CritRatePct = -1f;
        sArB.Endless.V2.Heroes[0].CritRatePct = -1f;
        float dmgBkInf = sBk.ComputeV2Damage(5, 1.0f, inf, out cTier, out exec, false);
        float dmgWcInf = sWc.ComputeV2Damage(2, 1.0f, inf, out cTier, out exec, false);
        float dmgAr0Inf = sAr0.ComputeV2Damage(0, 1.0f, inf, out cTier, out exec, false);
        float dmgArBInf = sArB.ComputeV2Damage(0, 1.0f, inf, out cTier, out exec, false);
        Check(dmgBkInf / dmgWcInf >= 4.25f, "rc5 BossKiller vs WaveClear single hit >= 4.25x, got " + (dmgBkInf / dmgWcInf));
        Check(Math.Abs((dmgAr0Inf / dmgWcInf) - (1.25f / 0.65f)) < 0.05f, "rc5 AllRounder unawakened 1.25/0.65");
        Check(Math.Abs((dmgArBInf / dmgWcInf) - (1.30f * 2.35f / 0.65f)) < 0.08f, "rc5 AllRounder route B awakened 2.35x");

        float dmgBkBoss = sBk.ComputeV2Damage(5, 1.0f, boss, out cTier, out exec, false);
        float dmgWcBoss = sWc.ComputeV2Damage(2, 1.0f, boss, out cTier, out exec, false);
        float bossArmor = BattleSession.V2EnemyArmor(boss.Definition, 7);
        float expBkBossArmor = 1f - bossArmor * (1f - 0.35f);
        float expWcBossArmor = 1f - bossArmor;
        float expBkVsWcBoss = (2.80f * 1.55f * expBkBossArmor) / (0.65f * expWcBossArmor);
        Check(Math.Abs((dmgBkBoss / dmgWcBoss) - expBkVsWcBoss) < 0.05f, "rc5 BossKiller vs WaveClear on Boss=" + (dmgBkBoss / dmgWcBoss) + " exp=" + expBkVsWcBoss);

        int[] lockHeroes = { 5, 6, 7, 11, 9, 14, 0, 1, 8, 13 };
        for (int i = 0; i < lockHeroes.Length; i++)
        {
            int hid = lockHeroes[i];
            int route = EndlessV2Defs.HeroSpecialty[hid] == V2HeroSpecialty.AllRounder ? 2 : 0;
            var sLock = MakeRc5TargetSession(hid, route, true);
            EnemyUnit bossUnit = sLock.Enemies.Find(e => e.Definition.IsBoss);
            string hstr = EndlessRoster.Get(hid).Id;
            bool hitBoss = false;
            bool sawAttack = false;
            for (int tick = 0; tick < 80 && !sawAttack; tick++)
            {
                sLock.Tick(1f / 30f);
                foreach (var ev in sLock.DrainEvents())
                {
                    if (ev.Kind == "v2_attack" && ev.HeroId == hstr) sawAttack = true;
                    if (ev.Kind == "hit" && ev.HeroId == hstr && ev.TargetEnemyId == bossUnit.Id) hitBoss = true;
                }
            }
            Check(sawAttack && hitBoss, "rc5 hero " + hid + " (route " + route + ") locked onto Boss");
            Check(sLock.EndlessBossDamage[hid] > 0.0, "rc5 EndlessBossDamage tracked for hero " + hid);
        }

        var sWcLock = MakeRc5TargetSession(2, 0, true);
        EnemyUnit wcBoss = sWcLock.Enemies.Find(e => e.Definition.IsBoss);
        int wcBossHits = 0, wcMobHits = 0;
        for (int tick = 0; tick < 60 && wcMobHits == 0; tick++)
        {
            sWcLock.Tick(1f / 30f);
            foreach (var ev in sWcLock.DrainEvents())
            {
                if (ev.Kind == "hit" && ev.HeroId == EndlessRoster.Get(2).Id)
                {
                    if (ev.TargetEnemyId == wcBoss.Id) wcBossHits++;
                    else wcMobHits++;
                }
            }
        }
        Check(wcMobHits > 0 && wcBossHits == 0, "rc5 WaveClear Zhou Yu focuses front mobs, not mid Boss");

        var sShatter = MakeRc5TargetSession(5, 0, true);
        sShatter.Endless.V2.Heroes[5].CritRatePct = 1.0f;
        sShatter.Endless.V2.Heroes[5].SpeedPct = 3.0f;
        int shatterCount = 0;
        for (int tick = 0; tick < 30; tick++)
        {
            sShatter.Tick(1f / 30f);
            foreach (var ev in sShatter.DrainEvents())
                if (ev.Kind == "hit" && ev.ActionKey == "v2.bosskiller.shatter") shatterCount++;
        }
        Check(shatterCount == 1, "rc5 shatter fires once within 1.2s CD, got " + shatterCount);
        Check(sShatter.EndlessV2Crits[5] > 0, "rc5 EndlessV2Crits tracked > 0");
        Check(sShatter.EndlessBossDamage[5] >= 3000.0, "rc5 EndlessBossDamage includes shatter dmg");
    }

    private static void TestRc6ColdResume()
    {
        var db = LoadDb();
        var js = new JavaScriptSerializer();
        var create = typeof(BattleSession).GetMethod("CreateEndlessWithRevision",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        for (int rev=1; rev<=10; rev++)
        {
            var s=(BattleSession)create.Invoke(null,new object[] {db,CopyMap(db),515,15,8,rev});
            s.Start();
            Check(s.HireEndlessOpening(s.Endless.Opening[0]), "旧版首将 rev="+rev);
            for (int tick=0;tick<6000 && s.LastCheckpoint==null && s.State==BattleState.Running;tick++)
            {
                s.Tick(1f/30f);
                s.DrainEvents();
            }
            Check(s.LastCheckpoint!=null, "自然过波 rev="+rev);
            var cp=js.Deserialize<EndlessCheckpoint>(js.Serialize(s.LastCheckpoint));
            var resumed=BattleSession.ContinueEndless(db,CopyMap(db),cp);
            Check(resumed!=null && resumed.Endless.CombatRevision==rev &&
                resumed.Endless.ConfigVersion==EndlessDraft.ConfigVersionFor(8,rev) &&
                resumed.Endless.Funds==s.Endless.Funds, "冷续关保留旧计算规则 rev="+rev);
        }
    }

    private static void TestRc6Economy()
    {
        var d = new EndlessDraft(33, 15, 8, EndlessDraft.V2CombatRevisionRc6);
        int[] buys = { 0, 6, 14, 24, 36, 100 };
        int[] prices = { 100, 140, 180, 210, 230, 230 };
        for (int i=0; i<buys.Length; i++)
        {
            d.V2.TotalBuys = buys[i];
            Check(d.V2.StudyPrice == prices[i], "RC6 研习价格 " + buys[i]);
        }
        Check(EndlessV2Defs.WaveRewardGold(1, false, 8) == 31, "首波军饷不变");
        Check(EndlessV2Defs.WaveRewardGold(40, false, 8) == 180 && EndlessV2Defs.WaveRewardGold(40, true, 8) == 216, "后期军饷");
        var old = new EndlessDraft(33,15,8,7);
        old.V2.TotalBuys = 36;
        Check(old.V2.StudyPrice == 280 && old.ConfigVersion == "v2.0-rc5", "旧档价格不变");
    }

    private static void TestRc6Waves()
    {
        var bosses = new HashSet<string>();
        var units = new HashSet<string>();
        for (int wave=1;wave<=60;wave++)
        {
            var next = BattleSession.BuildV2Wave(wave,8);
            var old = BattleSession.BuildV2Wave(wave,7);
            int total=0, expected=0, count=0;
            var seen = new HashSet<string>();
            foreach (var g in old.Groups) expected+=g.Count;
            foreach (var g in next.Groups)
            {
                Check(g.Count>0 && g.HealthScale>0 && g.SpeedScale>0, "出兵参数");
                total+=g.Count;
                if (g.EnemyId=="siege_mauler") Check(g.Count<=4,"攻城锤兵每波至多四人");
                if(g.EnemyId.StartsWith("boss_",StringComparison.Ordinal))
                {
                    bosses.Add(g.EnemyId);
                    Check(seen.Add(g.EnemyId), "双将不能重复");
                    count+=g.Count;
                }
                else units.Add(g.EnemyId);
            }
            Check(total==expected, "保留总兵力 " + wave);
            if (wave==30)
            {
                Check(Math.Abs(next.Groups[1].HealthScale/old.Groups[1].HealthScale-.52f)<.0001f, "降低后期普通兵血量");
                Check(next.Groups.Find(g=>g.EnemyId=="elite").HealthScale==old.Groups.Find(g=>g.EnemyId=="elite").HealthScale, "精锐单独计血");
            }
            Check(count==(wave%30==0 ? 2 : wave>=6 && wave%3==0 ? 1 : 0), "RC6 首领频率 " + wave);
        }
        Check(bosses.Count==14 && units.Count==14, "14 将和 14 兵");
    }

    private static void TestRc6Power()
    {
        var db = LoadDb();
        var s = MakeRc5TargetSession(5,0,true,8);
        s.Endless.V2.Heroes[5].CritRatePct=-1f;
        var mob=s.Enemies[0];
        int tier; bool exec;
        Check(Math.Abs(s.ComputeV2Damage(5,1f,mob,out tier,out exec)-196f)<.01f, "破将主目标 3.5 倍");
        mob.Definition=db.FindEnemy("shield");
        Check(Math.Abs(s.ComputeV2Damage(5,1f,mob,out tier,out exec)-196f*.857f)<.01f, "对盾兵破甲");
        mob.Travelled=960;
        for(int i=0;i<10;i++) s.Tick(1f/30f);
        Check(mob.Health<50000f && s.Enemies[3].Health==200000f, "临城抢救");
    }

    private static void TestRc6EnemySkills()
    {
        var s = MakeRc5TargetSession(5,0,true,8);
        var mob = s.Enemies[0];
        var boss = s.Enemies[3];
        boss.Definition = EndlessV2Enemies.Get("boss_meng_huo");
        boss.Health = 1;
        for (int i=0;i<10;i++) s.Tick(1f/30f);
        Check(boss.Health>0 && s.Enemies.Contains(boss) && s.DefeatedCount==0, "孟获首次倒下复起，不能提前结算赏金");
        boss.Health = 1;
        for (int i=0;i<55;i++) s.Tick(1f/30f);
        Check(!s.Enemies.Contains(boss) && s.EndlessKills[5]==1, "孟获只复活一次");
        Check(EndlessV2Enemies.Get("boss_hua_xiong").CastleDamage==7 &&
            BattleSession.EndlessV2KillGoldForWave(EndlessV2Enemies.Get("boss_hua_xiong"),9,8)==92,"副将扣城与赏金");
        mob.Definition = EndlessV2Enemies.Get("war_drummer");
        mob.NextAbilityAt=0;
        s.Tick(1f/30f);
        Check(s.Enemies[1].HasteUntil>s.Time, "军鼓提升邻兵速度");
        mob.Definition=EndlessV2Enemies.Get("healer");
        mob.NextAbilityAt=0;
        s.Enemies[1].Health=100;
        s.Tick(1f/30f);
        Check(s.Enemies[1].Health>100, "军医恢复邻兵生命");
        var shield=MakeRc5TargetSession(5,0,true,8);
        var strong=shield.Enemies[3];
        strong.Definition=EndlessV2Enemies.Get("boss_xu_chu");
        strong.NextAbilityAt=0;
        strong.V2Shield=50000;
        float full=strong.Health;
        for(int i=0;i<10;i++) shield.Tick(1f/30f);
        Check(strong.Health==full && strong.V2Shield<50000 && strong.WarningUntil>shield.Time,"护盾先吸收且提前预警");
        strong.V2Shield=0;
        for(int i=0;i<33;i++) shield.Tick(1f/30f);
        Check(strong.V2Shield>0 && strong.WarningUntil==0,"许褚施放铁壁");
        var bk=MakeRc5TargetSession(5,0,true,8);
        for(int i=0;i<10;i++) bk.Tick(1f/30f);
        var shatter=bk.DrainEvents().Find(x=>x.ActionKey=="v2.bosskiller.shatter");
        Check(shatter!=null && Math.Abs(shatter.ActualDamage-2400)<.1f,"破将碎伤 1.2%");
        var wc=MakeRc5TargetSession(2,0,false,8);
        wc.Endless.V2.Heroes[2].CritRatePct=-1;
        int tier; bool executed;
        mob.Definition=EndlessV2Enemies.Get("infantry");
        float basic=wc.ComputeV2Damage(2,1,mob,out tier,out executed);
        Check(Math.Abs(basic-40.32f)<.01f,"群攻 .72 倍");
        mob.Definition=EndlessV2Enemies.Get("rattan_guard");
        Check(wc.ComputeV2Damage(2,1,mob,out tier,out executed)>basic,"藤甲惧火");
    }

    public static void Main(string[] args)
    {
        try
        {
            if (args != null && args.Length >= 1 && args[0] == "--audit")
            {
                int from = args.Length >= 2 ? int.Parse(args[1]) : 1;
                int to = args.Length >= 3 ? int.Parse(args[2]) : 60;
                float g1 = 1.145f, g2 = 1.195f, g3 = 1.215f, g = -1f;
                if (args.Length >= 6)
                {
                    g1 = float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
                    g2 = float.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture);
                    g3 = float.Parse(args[5], System.Globalization.CultureInfo.InvariantCulture);
                }
                else if (args.Length >= 4)
                {
                    g = float.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
                }
                RunAuditRc1(from, to, g, g1, g2, g3);
                return;
            }
            if (args != null && args.Length >= 1 && args[0] == "--audit-p15")
            {
                int from = args.Length >= 2 ? int.Parse(args[1]) : 1;
                int to = args.Length >= 3 ? int.Parse(args[2]) : 60;
                RunAuditP15(from, to);
                return;
            }
            TestVersionGate();
            TestRc6ColdResume();
            TestRc6Economy();
            TestRc6Waves();
            TestRc6Power();
            TestRc6EnemySkills();
            TestV2DefsIntegrity();
            TestV2Economy();
            TestV2WaveAndGuardrails();
            TestV2Phase1TrioSlice();
            TestV2P15DifficultyAndEconomy();
            TestV2Rc1BalanceAndBossKiller();
            TestV2Rc2QualityBasicAndSteepCurve();
            TestV2Rc3SwarmAndBossCurve();
            TestV2Rc3CopyAndTextHygiene();
            TestV2Rc4FlatProbAndMythicRotation();
            TestV2Rc4SingleTargetAndSwarmEconomy();
            TestV2Rc5LongWavesAndEconomy();
            TestV2Rc5BossKillerFocusAndPower();
            TestV2MeleeGroupA();
            TestV2MeleeGroupB();
            TestV2RangedGroup();
            TestV2Synergies();
            Console.WriteLine("EndlessV2Tests OK passed=" + passed);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }
}
