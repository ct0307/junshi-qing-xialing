using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class HeroV2Stats
    {
        public readonly bool[] BasicLearned = new bool[EndlessV2Defs.BasicSkillsPerHero];
        public int BasicCount, QualityBuyCount, MythicCount;
        public int PendingHighlightSkill = -1;
        internal bool OpeningUltimate, BorrowedUltimate;
        public float AtkPct, SpeedPct, CritRatePct, CritDmgPct, AreaPct, CdrPct, BossElitePct, ArmorPenPct;
        public int RouteSpecialACount, RouteSpecialBCount;
        public bool HasMythicThunder, HasMythicEchoUlt, HasMythicExecute, HasMythicRouteApex, HasMythicDragonSlayer;
        public int AttackCounter;
        public int Rc7PaidCards;
        internal int Rc7UniqueAffixes;

        public int VisualTier
        {
            get
            {
                if (QualityBuyCount >= 20 || MythicCount > 0) return 3;
                if (QualityBuyCount >= 12) return 2;
                if (QualityBuyCount >= 5) return 1;
                return 0;
            }
        }

        public float VisualEffectScale
        {
            get
            {
                int tier = VisualTier;
                if (tier == 3) return 1.18f;
                if (tier == 2) return 1.12f;
                if (tier == 1) return 1.06f;
                return 1.00f;
            }
        }
    }

    public sealed class EndlessV2Economy
    {
        public readonly HeroV2Stats[] Heroes = new HeroV2Stats[EndlessRoster.MaxPool];
        public readonly V2Offer[] Offers = new V2Offer[3];
        public int OfferCount, TotalBuys, CurrentWave = 1;
        public int FreeRefreshes, PaidRefreshIndex;
        public int FocusHero = -1, LockedSlot = -1;
        public int PityGold, PityRed;
        public int MythicCycleMask;
        public float TeamAuraAtkPct, TeamAuraCritPct, TeamAuraSpeedPct;
        public int CombatRevision = EndlessDraft.V2CombatRevisionP1;
        public int CaptainHero { get; private set; }
        internal int Rc7AwardedRefreshes, Rc7CaptainBonusDue, Rc7CaptainBonusCounted, Rc7CaptainBuyOrigin;
        internal int Rc11LastStandDiscount;
        internal bool Rc7PendingPurchasedAwakening;
        private bool IsRc7 { get { return CombatRevision >= EndlessDraft.V2CombatRevisionRc7; } }

        public void BindRevision(int revision)
        {
            CombatRevision = revision > 0 ? revision : EndlessDraft.V2CombatRevisionP1;
        }

        public EndlessV2Economy()
        {
            CaptainHero = -1;
            for (int i = 0; i < Heroes.Length; i++) Heroes[i] = new HeroV2Stats();
        }

        internal void SetCaptain(int hero)
        {
            CaptainHero = hero;
            Rc7CaptainBuyOrigin = Heroes[hero].Rc7PaidCards;
        }

        internal int TeachBasic(int hero)
        {
            HeroV2Stats stats = Heroes[hero];
            int slot = Array.IndexOf(stats.BasicLearned, false);
            stats.BasicLearned[slot] = true;
            stats.BasicCount++;
            stats.PendingHighlightSkill = slot;
            for (int i = 0; i < Offers.Length; i++)
            {
                var offer = Offers[i];
                if (offer == null || offer.HeroId != hero || !offer.IsBasicSkill ||
                    (offer.SkillSlot != slot && stats.BasicCount < EndlessV2Defs.BasicPickCap)) continue;
                if (i == LockedSlot) LockedSlot = -1;
                Offers[i] = null;
                OfferCount--;
            }
            return slot;
        }

        public int ShopTier
        {
            get
            {
                if (TotalBuys >= 40 || CurrentWave >= 42) return 5;
                if (TotalBuys >= 26 || CurrentWave >= 28) return 4;
                if (TotalBuys >= 15 || CurrentWave >= 16) return 3;
                if (TotalBuys >= 6 || CurrentWave >= 7) return 2;
                return 1;
            }
        }

        public int StudyPrice
        {
            get
            {
                int[] tiers = CombatRevision >= EndlessDraft.V2CombatRevisionRc6
                    ? EndlessV2Defs.StudyPriceTiersRc6
                    : CombatRevision >= EndlessDraft.V2CombatRevisionRc3
                    ? EndlessV2Defs.StudyPriceTiersRc3
                    : CombatRevision >= EndlessDraft.V2CombatRevisionRc2
                        ? EndlessV2Defs.StudyPriceTiersRc2
                        : CombatRevision >= EndlessDraft.V2CombatRevisionP15
                            ? EndlessV2Defs.StudyPriceTiersP15
                            : EndlessV2Defs.StudyPriceTiers;
                int basePrice;
                if (TotalBuys >= 36) basePrice = tiers[4];
                else if (TotalBuys >= 24) basePrice = tiers[3];
                else if (TotalBuys >= 14) basePrice = tiers[2];
                else if (TotalBuys >= 6) basePrice = tiers[1];
                else basePrice = tiers[0];
                return Rc11LastStandDiscount > 0 ? Math.Max(0, basePrice - Rc11LastStandDiscount) : basePrice;
            }
        }

        public int ActiveGoldPityThreshold
        {
            get
            {
                if (CombatRevision >= EndlessDraft.V2CombatRevisionRc4) return EndlessV2Defs.PityGoldThresholdRc4;
                return CombatRevision >= EndlessDraft.V2CombatRevisionRc2 ? EndlessV2Defs.PityGoldThresholdRc2 : EndlessV2Defs.PityGoldThreshold;
            }
        }

        public int ActiveRedPityThreshold
        {
            get
            {
                if (CombatRevision >= EndlessDraft.V2CombatRevisionRc4) return EndlessV2Defs.PityRedThresholdRc4;
                return CombatRevision >= EndlessDraft.V2CombatRevisionRc2 ? EndlessV2Defs.PityRedThresholdRc2 : EndlessV2Defs.PityRedThreshold;
            }
        }

        public int NextRefreshCost
        {
            get
            {
                return TotalFreeRefreshes > 0 ? 0 : EndlessV2Defs.PaidRefreshSteps[Math.Min(3, PaidRefreshIndex)];
            }
        }
        public int TotalFreeRefreshes { get { return FreeRefreshes + Rc7AwardedRefreshes; } }

        public int GoldPityRemaining
        {
            get { return Math.Max(1, ActiveGoldPityThreshold - PityGold); }
        }

        public int RedPityRemaining
        {
            get { return Math.Max(1, ActiveRedPityThreshold - PityRed); }
        }

        public int GrantWaveReward(EndlessDraft draft, int clearedWave, bool zeroLeak)
        {
            if (draft == null) return 0;
            if (clearedWave + 1 > CurrentWave) CurrentWave = clearedWave + 1;
            FreeRefreshes = Math.Min(EndlessV2Defs.MaxFreeRefreshes, FreeRefreshes + 1);
            int reward = EndlessV2Defs.WaveRewardGold(clearedWave, zeroLeak, draft.CombatRevision);
            draft.Earn(reward);
            return reward;
        }

        public bool SetFocusHero(EndlessDraft draft, int heroId)
        {
            if (draft == null) return false;
            if (heroId == -1) { FocusHero = -1; return true; }
            if (heroId < 0 || heroId >= EndlessRoster.MaxPool || !draft.Roster.Contains(heroId)) return false;
            FocusHero = heroId;
            return true;
        }

        public bool ToggleLock(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= 3 || Offers[slotIndex] == null) return false;
            if (LockedSlot == slotIndex)
            {
                Offers[slotIndex].Locked = false;
                LockedSlot = -1;
                return true;
            }
            if (LockedSlot >= 0 && LockedSlot < 3 && Offers[LockedSlot] != null)
                Offers[LockedSlot].Locked = false;
            LockedSlot = slotIndex;
            Offers[slotIndex].Locked = true;
            return true;
        }

        public void DealOffers(EndlessDraft draft, bool countPity, bool afterPurchase = false)
        {
            if (draft == null || draft.Roster.Count == 0)
            {
                for (int i = 0; i < 3; i++) Offers[i] = null;
                OfferCount = 0;
                LockedSlot = -1;
                return;
            }

            // 保留合法的单槽锁定卡，其余槽清空重发。
            bool[] isLockedSlot = new bool[3];
            int[] assigned = { -1, -1, -1 };
            if (LockedSlot >= 0 && LockedSlot < 3 && Offers[LockedSlot] != null && draft.Roster.Contains(Offers[LockedSlot].HeroId))
            {
                isLockedSlot[LockedSlot] = true;
                assigned[LockedSlot] = Offers[LockedSlot].HeroId;
            }
            else
            {
                LockedSlot = -1;
            }

            for (int s = 0; s < 3; s++)
                if (!isLockedSlot[s]) Offers[s] = null;

            // 聚焦主将保底首个未锁定槽（通常为 0 号槽）。
            int focusPinSlot = -1;
            if (FocusHero >= 0 && draft.Roster.Contains(FocusHero))
            {
                for (int s = 0; s < 3; s++)
                    if (!isLockedSlot[s]) { focusPinSlot = s; break; }
                if (focusPinSlot >= 0) assigned[focusPinSlot] = FocusHero;
            }

            // 每次达标仅在购卡后的新一轮给额外名额。锁位及红卡轮转均可使名额顺延。
            bool bonus = IsRc7 && afterPurchase && focusPinSlot >= 0 && FocusHero == CaptainHero &&
                Rc7CaptainBonusDue > Rc7CaptainBonusCounted;
            if (bonus)
            {
                int captainSlots = LockedSlot < 0 || assigned[LockedSlot] != CaptainHero ? 2 : 1;
                for (int s = 0; s < 3 && captainSlots > 1; s++)
                    if (assigned[s] < 0) { assigned[s] = CaptainHero; captainSlots--; }
                for (int s = 0; s < 3; s++)
                {
                    if (assigned[s] >= 0) continue;
                    var other = draft.Roster.FindAll(h => h != CaptainHero && !IsQualityHero(draft, h));
                    if (other.Count > 0) assigned[s] = other[draft.CardRng.Next(other.Count)];
                    break;
                }
            }

            // 其余未锁定槽优先覆盖不同的在场武将。
            var used = new HashSet<int>();
            for (int s = 0; s < 3; s++) if (assigned[s] >= 0) used.Add(assigned[s]);

            for (int s = 0; s < 3; s++)
            {
                if (assigned[s] >= 0) continue;
                var candidates = new List<int>();
                for (int i = 0; i < draft.Roster.Count; i++)
                {
                    int h = draft.Roster[i];
                    if (!used.Contains(h)) candidates.Add(h);
                }
                if (candidates.Count == 0)
                {
                    used.Clear();
                    for (int i = 0; i < draft.Roster.Count; i++) candidates.Add(draft.Roster[i]);
                }
                int pick = candidates[draft.CardRng.Next(candidates.Count)];
                assigned[s] = pick;
                used.Add(pick);
            }

            bool rc2 = CombatRevision >= EndlessDraft.V2CombatRevisionRc2;
            bool rc4 = CombatRevision >= EndlessDraft.V2CombatRevisionRc4;
            // 统计本轮参与品质与双保底判定的槽位（rev>=4 未觉醒立招全面纳入四档品质与统一 7/24 保底）。
            int qualitySlotsCount = 0;
            int pitySlotIdx = -1;
            int roundPrecious = 0, roundMythic = 0;
            bool lockedHasGold = false, lockedHasRed = false;
            for (int s = 0; s < 3; s++)
            {
                if (isLockedSlot[s] && Offers[s] != null)
                {
                    if (Offers[s].Quality == EndlessV2Quality.Precious) { roundPrecious++; lockedHasGold = true; }
                    else if (Offers[s].Quality == EndlessV2Quality.Mythic) { roundMythic++; lockedHasGold = true; lockedHasRed = true; }
                    continue;
                }
                int h = assigned[s];
                if (rc2 || IsQualityHero(draft, h))
                {
                    qualitySlotsCount++;
                    if (pitySlotIdx < 0) pitySlotIdx = s;
                }
            }

            bool forceRed = countPity && qualitySlotsCount > 0 && !(rc2 && lockedHasRed) && (PityRed + 1 >= ActiveRedPityThreshold);
            bool forceGold = countPity && qualitySlotsCount > 0 && !forceRed && !(rc2 && lockedHasGold) && (PityGold + 1 >= ActiveGoldPityThreshold);

            bool anyGold = false, anyRed = false;
            int tierIdx = Math.Max(0, Math.Min(4, ShopTier - 1));
            var usedSkills = new HashSet<int>();
            var usedAffixes = new HashSet<int>();
            for (int s = 0; s < 3; s++)
            {
                if (!isLockedSlot[s] || Offers[s] == null) continue;
                if (Offers[s].IsBasicSkill) usedSkills.Add(Offers[s].HeroId * 16 + Offers[s].SkillSlot);
                else usedAffixes.Add(Offers[s].HeroId * 1000 + Offers[s].AffixId);
            }

            // 先完成 3 槽品质 Roll、双保底与单轮至多 1 红 / 2 金裁剪，再在 rev>=6 下执行绝世红卡全队武将轮转。
            var rolledQ = new EndlessV2Quality[3];
            var isQualityRoll = new bool[3];
            int mythicSlot = -1;
            for (int s = 0; s < 3; s++)
            {
                if (isLockedSlot[s]) continue;
                int h = assigned[s];
                if (!rc2 && !IsQualityHero(draft, h))
                {
                    rolledQ[s] = EndlessV2Quality.BasicSkill;
                    continue;
                }
                isQualityRoll[s] = true;
                EndlessV2Quality q = RollQuality(draft.CardRng, tierIdx, CombatRevision);
                if (s == pitySlotIdx)
                {
                    if (forceRed) q = EndlessV2Quality.Mythic;
                    else if (forceGold && q < EndlessV2Quality.Precious) q = EndlessV2Quality.Precious;
                }
                if (rc2)
                {
                    // 单轮硬约束：至多 1 张绝世红卡、至多 2 张珍贵金卡。
                    if (q == EndlessV2Quality.Mythic && roundMythic >= EndlessV2Defs.MaxMythicPerRoundRc2)
                        q = EndlessV2Quality.Precious;
                    if (q == EndlessV2Quality.Precious && roundPrecious >= EndlessV2Defs.MaxPreciousPerRoundRc2)
                        q = EndlessV2Quality.Rare;
                    if (q == EndlessV2Quality.Mythic) roundMythic++;
                    else if (q == EndlessV2Quality.Precious) roundPrecious++;
                }
                rolledQ[s] = q;
                if (q == EndlessV2Quality.Mythic && mythicSlot < 0) mythicSlot = s;
            }

            if (rc4 && mythicSlot >= 0)
            {
                var unseen = new List<int>();
                for (int i = 0; i < draft.Roster.Count; i++)
                {
                    int rh = draft.Roster[i];
                    if ((MythicCycleMask & (1 << rh)) == 0 && (!IsRc7 || HasRc7MythicCandidate(draft, rh))) unseen.Add(rh);
                }
                if (unseen.Count == 0)
                {
                    for (int i = 0; i < draft.Roster.Count; i++)
                    {
                        int rh = draft.Roster[i];
                        MythicCycleMask &= ~(1 << rh);
                        if (!IsRc7 || HasRc7MythicCandidate(draft, rh)) unseen.Add(rh);
                    }
                }
                if (unseen.Count == 0)
                {
                    rolledQ[mythicSlot] = EndlessV2Quality.Rare;
                }
                else if (unseen.Contains(assigned[mythicSlot]))
                {
                    MythicCycleMask |= (1 << assigned[mythicSlot]);
                }
                else
                {
                    int swapSlot = -1;
                    for (int s = 0; s < 3; s++)
                    {
                        if (isLockedSlot[s] || s == mythicSlot || !isQualityRoll[s]) continue;
                        if (unseen.Contains(assigned[s])) { swapSlot = s; break; }
                    }
                    if (swapSlot >= 0)
                    {
                        EndlessV2Quality tmp = rolledQ[swapSlot];
                        rolledQ[swapSlot] = rolledQ[mythicSlot];
                        rolledQ[mythicSlot] = tmp;
                        MythicCycleMask |= (1 << assigned[swapSlot]);
                    }
                    else
                    {
                        int targetSlot = -1;
                        for (int s = 0; s < 3; s++)
                        {
                            if (isLockedSlot[s] || s == focusPinSlot || !isQualityRoll[s]) continue;
                            targetSlot = s;
                            break;
                        }
                        if (targetSlot < 0) targetSlot = mythicSlot;
                        int pick = unseen[draft.CardRng.Next(unseen.Count)];
                        assigned[targetSlot] = pick;
                        if (targetSlot != mythicSlot)
                        {
                            EndlessV2Quality tmp = rolledQ[targetSlot];
                            rolledQ[targetSlot] = rolledQ[mythicSlot];
                            rolledQ[mythicSlot] = tmp;
                        }
                        MythicCycleMask |= (1 << pick);
                    }
                }
            }

            int builtCount = 0;
            for (int s = 0; s < 3; s++)
            {
                if (isLockedSlot[s]) { Offers[s].SlotIndex = s; builtCount++; continue; }
                int h = assigned[s];
                if (!isQualityRoll[s])
                {
                    V2Offer basic = BuildBasicOffer(draft, s, h, usedSkills, EndlessV2Quality.BasicSkill);
                    if (basic != null) { Offers[s] = basic; usedSkills.Add(h * 16 + basic.SkillSlot); builtCount++; continue; }
                }

                EndlessV2Quality q = rolledQ[s];
                if (!IsRc7 && q >= EndlessV2Quality.Precious) anyGold = true;
                if (!IsRc7 && q == EndlessV2Quality.Mythic) anyRed = true;

                if (rc2 && !IsQualityHero(draft, h))
                {
                    V2Offer basic = BuildBasicOffer(draft, s, h, usedSkills, q);
                    if (basic != null)
                    {
                        Offers[s] = basic; usedSkills.Add(h * 16 + basic.SkillSlot); builtCount++;
                        if (q >= EndlessV2Quality.Precious) anyGold = true;
                        if (q == EndlessV2Quality.Mythic) anyRed = true;
                        continue;
                    }
                }

                V2Offer qOffer = BuildQualityOffer(draft, s, h, q, usedAffixes);
                if (IsRc7 && qOffer == null)
                {
                    if (q == EndlessV2Quality.Mythic) MythicCycleMask &= ~(1 << h);
                    // 已集齐唯一词条时保持红保底，回退的牌不能突破每轮金牌上限。
                    qOffer = BuildQualityOffer(draft, s, h, EndlessV2Quality.Rare, usedAffixes);
                }
                if (qOffer.Quality >= EndlessV2Quality.Precious) anyGold = true;
                if (qOffer.Quality == EndlessV2Quality.Mythic) anyRed = true;
                Offers[s] = qOffer;
                usedAffixes.Add(h * 1000 + qOffer.AffixId);
                builtCount++;
            }

            if (countPity && qualitySlotsCount > 0)
            {
                if (anyRed) { PityRed = 0; PityGold = 0; }
                else if (anyGold) { PityGold = 0; PityRed++; }
                else { PityGold++; PityRed++; }
                if (IsRc7)
                {
                    PityGold = Math.Min(PityGold, ActiveGoldPityThreshold - 1);
                    PityRed = Math.Min(PityRed, ActiveRedPityThreshold - 1);
                }
            }

            if (bonus && Array.FindAll(Offers, offer => offer != null && offer.HeroId == CaptainHero).Length >= 2)
                Rc7CaptainBonusCounted++;
            OfferCount = builtCount;
            draft.BumpOfferSerial();
        }

        private bool IsQualityHero(EndlessDraft draft, int heroId)
        {
            return draft.Awaken[heroId] > 0 || Heroes[heroId].BasicCount >= EndlessV2Defs.BasicPickCap;
        }

        private static EndlessV2Quality RollQuality(EndlessRng rng, int tierIdx, int combatRevision)
        {
            if (combatRevision >= EndlessDraft.V2CombatRevisionRc2)
            {
                int r = rng.Next(1000);
                int wC = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 0, combatRevision);
                int wR = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 1, combatRevision);
                int wP = EndlessV2Defs.GetShopWeightPerMille(tierIdx, 2, combatRevision);
                if (r < wC) return EndlessV2Quality.Common;
                if (r < wC + wR) return EndlessV2Quality.Rare;
                if (r < wC + wR + wP) return EndlessV2Quality.Precious;
                return EndlessV2Quality.Mythic;
            }
            int rp = rng.Next(100);
            int wCommon = EndlessV2Defs.ShopTierWeights[tierIdx, 0];
            int wRare = EndlessV2Defs.ShopTierWeights[tierIdx, 1];
            int wPrecious = EndlessV2Defs.ShopTierWeights[tierIdx, 2];
            if (rp < wCommon) return EndlessV2Quality.Common;
            if (rp < wCommon + wRare) return EndlessV2Quality.Rare;
            if (rp < wCommon + wRare + wPrecious) return EndlessV2Quality.Precious;
            return EndlessV2Quality.Mythic;
        }

        private V2Offer BuildBasicOffer(EndlessDraft draft, int slotIndex, int heroId, HashSet<int> usedSkills, EndlessV2Quality quality)
        {
            HeroV2Stats hs = Heroes[heroId];
            var pool = new List<int>();
            var fallback = new List<int>();
            for (int k = 0; k < EndlessV2Defs.BasicSkillsPerHero; k++)
            {
                if (hs.BasicLearned[k]) continue;
                fallback.Add(k);
                if (!usedSkills.Contains(heroId * 16 + k)) pool.Add(k);
            }
            if (pool.Count == 0) pool = fallback;
            if (pool.Count == 0) return null;
            int chosen = pool[draft.CardRng.Next(pool.Count)];
            V2BasicSkillDef def = EndlessV2Defs.BasicSkills[heroId][chosen];
            string desc = def.PlainDesc;
            string bonusText = "";
            if (quality != EndlessV2Quality.BasicSkill)
                bonusText = EndlessV2Defs.BasicQualityBonusText(quality);
            return new V2Offer
            {
                SlotIndex = slotIndex,
                HeroId = heroId,
                IsBasicSkill = true,
                SkillSlot = chosen,
                AffixId = 0,
                Quality = quality,
                Title = def.Name,
                ActionTag = def.ActionTag,
                Description = desc,
                BonusText = bonusText,
                Locked = false
            };
        }

        private V2Offer BuildQualityOffer(EndlessDraft draft, int slotIndex, int heroId, EndlessV2Quality q, HashSet<int> usedAffixes)
        {
            int route = draft.Awaken[heroId];
            var pool = new List<V2CardAffixDef>();
            var fallback = new List<V2CardAffixDef>();
            for (int i = 0; i < EndlessV2Defs.Affixes.Length; i++)
            {
                var af = EndlessV2Defs.Affixes[i];
                if (af.Quality != q) continue;
                if (af.HeroFilter >= 0 && (af.HeroFilter != heroId || (af.RouteFilter >= 0 && af.RouteFilter != route))) continue;
                if (IsRc7 && HasRc7UniqueAffix(heroId, af)) continue;
                fallback.Add(af);
                if (!usedAffixes.Contains(heroId * 1000 + af.AffixId)) pool.Add(af);
            }
            if (pool.Count == 0) pool = fallback;
            if (IsRc7 && pool.Count == 0) return null;
            V2CardAffixDef picked = pool[draft.CardRng.Next(pool.Count)];
            return new V2Offer
            {
                SlotIndex = slotIndex,
                HeroId = heroId,
                IsBasicSkill = false,
                SkillSlot = -1,
                AffixId = picked.AffixId,
                Quality = q,
                Title = picked.Name,
                ActionTag = IsRc7 && picked.Kind == EndlessV2StatKind.MythicEchoUltEvery3 ? "三击残影" : picked.ActionTag,
                Description = IsRc7 && picked.Kind == EndlessV2StatKind.MythicEchoUltEvery3 ? "每第3击追加35%伤害残影" : picked.PlainDesc,
                Locked = false
            };
        }

        private bool HasRc7UniqueAffix(int hero, V2CardAffixDef affix)
        {
            return affix != null && affix.Quality == EndlessV2Quality.Mythic &&
                (Heroes[hero].Rc7UniqueAffixes & (1 << (int)affix.Kind)) != 0;
        }

        private bool HasRc7MythicCandidate(EndlessDraft draft, int hero)
        {
            if (!IsQualityHero(draft, hero)) return true;
            int route = draft.Awaken[hero];
            foreach (var affix in EndlessV2Defs.Affixes)
                if (affix.Quality == EndlessV2Quality.Mythic &&
                    (affix.HeroFilter < 0 || (affix.HeroFilter == hero && affix.RouteFilter == route)) &&
                    !HasRc7UniqueAffix(hero, affix)) return true;
            return false;
        }

        public bool RefreshOffers(EndlessDraft draft)
        {
            if (draft == null || draft.Pending >= 0 || draft.Roster.Count == 0) return false;
            if (Rc7AwardedRefreshes > 0) Rc7AwardedRefreshes--;
            else if (FreeRefreshes > 0)
            {
                FreeRefreshes--;
            }
            else
            {
                int cost = NextRefreshCost;
                if (draft.Funds < cost) return false;
                draft.Spend(cost);
                PaidRefreshIndex = Math.Min(3, PaidRefreshIndex + 1);
            }
            DealOffers(draft, true);
            return true;
        }

        public bool BuyOffer(EndlessDraft draft, int slotIndex, out V2Offer bought)
        {
            bought = null;
            if (draft == null || draft.Pending >= 0 || slotIndex < 0 || slotIndex >= 3) return false;
            V2Offer offer = Offers[slotIndex];
            if (offer == null || !draft.Roster.Contains(offer.HeroId)) return false;
            if (IsRc7 && (offer.IsBasicSkill
                ? IsQualityHero(draft, offer.HeroId) || Heroes[offer.HeroId].BasicLearned[offer.SkillSlot]
                : HasRc7UniqueAffix(offer.HeroId, EndlessV2Defs.FindAffix(offer.AffixId)))) return false;
            int price = StudyPrice;
            if (draft.Funds < price) return false;

            draft.Spend(price);
            if (Rc11LastStandDiscount > 0) Rc11LastStandDiscount = 0;
            TotalBuys++;
            PaidRefreshIndex = 0;
            if (LockedSlot == slotIndex) LockedSlot = -1;
            bought = offer.Clone();
            Offers[slotIndex] = null;

            HeroV2Stats hs = Heroes[offer.HeroId];
            if (IsRc7)
            {
                hs.Rc7PaidCards++;
                if (offer.HeroId == CaptainHero) Rc7CaptainBonusDue = (hs.Rc7PaidCards - Rc7CaptainBuyOrigin) / 3;
                if (LockedSlot >= 0 && Offers[LockedSlot].HeroId == offer.HeroId && Offers[LockedSlot].IsBasicSkill &&
                    hs.BasicCount == EndlessV2Defs.BasicPickCap - 1) LockedSlot = -1;
            }
            if (offer.IsBasicSkill)
            {
                if (!hs.BasicLearned[offer.SkillSlot])
                {
                    hs.BasicLearned[offer.SkillSlot] = true;
                    hs.BasicCount++;
                    hs.PendingHighlightSkill = offer.SkillSlot;
                    if (CombatRevision >= EndlessDraft.V2CombatRevisionRc2)
                    {
                        float atkB, spdB, critB;
                        EndlessV2Defs.GetBasicQualityBonus(offer.Quality, out atkB, out spdB, out critB);
                        hs.AtkPct += atkB;
                        hs.SpeedPct += spdB;
                        hs.CritRatePct += critB;
                        if (offer.Quality == EndlessV2Quality.Mythic) hs.MythicCount++;
                    }
                    if (hs.BasicCount >= EndlessV2Defs.BasicPickCap && draft.Awaken[offer.HeroId] == 0)
                    {
                        draft.SetPending(offer.HeroId);
                        if (IsRc7) Rc7PendingPurchasedAwakening = true;
                    }
                }
            }
            else
            {
                V2CardAffixDef af = EndlessV2Defs.FindAffix(offer.AffixId);
                if (af != null) ApplyAffix(hs, af);
                if (IsRc7 && af != null && offer.Quality == EndlessV2Quality.Mythic) hs.Rc7UniqueAffixes |= 1 << (int)af.Kind;
                hs.QualityBuyCount++;
                if (offer.Quality == EndlessV2Quality.Mythic) hs.MythicCount++;
            }

            if (draft.Pending < 0) DealOffers(draft, true, true);
            return true;
        }

        private void ApplyAffix(HeroV2Stats hs, V2CardAffixDef af)
        {
            switch (af.Kind)
            {
                case EndlessV2StatKind.AttackPct: hs.AtkPct += af.ValueA; break;
                case EndlessV2StatKind.AttackSpeedPct: hs.SpeedPct += af.ValueA; break;
                case EndlessV2StatKind.CritRatePct: hs.CritRatePct += af.ValueA; break;
                case EndlessV2StatKind.CritDamagePct: hs.CritDmgPct += af.ValueA; break;
                case EndlessV2StatKind.AreaPct: hs.AreaPct += af.ValueA; break;
                case EndlessV2StatKind.CooldownReducePct: hs.CdrPct += af.ValueA; break;
                case EndlessV2StatKind.BossEliteDamagePct: hs.BossElitePct += af.ValueA; break;
                case EndlessV2StatKind.ArmorPenPct: hs.ArmorPenPct += af.ValueA; break;
                case EndlessV2StatKind.ArmorPenAndBossPct: hs.ArmorPenPct += af.ValueA; hs.BossElitePct += af.ValueB; break;
                case EndlessV2StatKind.CritAndCritDmg: hs.CritRatePct += af.ValueA; hs.CritDmgPct += af.ValueB; break;
                case EndlessV2StatKind.SpeedAndArea: hs.SpeedPct += af.ValueA; hs.AreaPct += af.ValueB; break;
                case EndlessV2StatKind.RouteSpecialA: hs.RouteSpecialACount++; hs.AtkPct += 0.15f; break;
                case EndlessV2StatKind.RouteSpecialB: hs.RouteSpecialBCount++; hs.AtkPct += 0.15f; break;
                case EndlessV2StatKind.MythicThunderOnCrit: hs.HasMythicThunder = true; break;
                case EndlessV2StatKind.MythicEchoUltEvery3: hs.HasMythicEchoUlt = true; break;
                case EndlessV2StatKind.MythicExecuteAndCdr: hs.HasMythicExecute = true; hs.CdrPct += af.ValueA; break;
                case EndlessV2StatKind.MythicDragonSlayer: hs.HasMythicDragonSlayer = true; break;
                case EndlessV2StatKind.MythicTeamAura:
                    TeamAuraAtkPct += af.ValueA;
                    TeamAuraCritPct += af.ValueB;
                    TeamAuraSpeedPct += 0.12f;
                    break;
                case EndlessV2StatKind.MythicRouteApex: hs.HasMythicRouteApex = true; hs.AtkPct += 0.25f; break;
            }
        }
    }
}
