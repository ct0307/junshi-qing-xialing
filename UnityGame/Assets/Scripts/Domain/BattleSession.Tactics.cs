using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 子项目 A：波间轻肉鸽「军策三选一」状态机、只读快照、按波零漏兵追踪与 6 大战斗事件钩子。
    public sealed partial class BattleSession
    {
        public bool TacticsEnabled
        {
            get
            {
                return level.TacticDraft != null && level.TacticDraft.Enabled &&
                       database.TacticCards != null && database.TacticCards.Count >= 3;
            }
        }
        public CombatModifiers Modifiers { get { return modifiers; } }
        public TacticDraftState PendingTacticDraft { get { return BuildPendingDraftSnapshot(); } }
        public IList<PickedTacticEntry> PickedTactics { get { return BuildPickedTacticsSnapshot(); } }
        public uint TacticSeed { get { return draftEngine == null ? 0u : draftEngine.InitialSeed; } }
        public int FreeRerollsRemaining { get { return freeRerollsRemaining; } }
        public int RewardTakeAllRemaining { get { return rewardTakeAllRemaining; } }
        public int TacticDraftTriggeredCount { get { return triggeredDraftWaves.Count; } }
        public int HighestBurstTier { get; private set; }

        private readonly CombatModifiers modifiers = new CombatModifiers();
        private readonly List<PickedTacticEntry> pickedTactics = new List<PickedTacticEntry>();
        private readonly Dictionary<string, int> pickedTacticStacks = new Dictionary<string, int>();
        private readonly HashSet<int> triggeredDraftWaves = new HashSet<int>();
        private readonly List<string> pendingOptionIds = new List<string>();
        private TacticDraftEngine draftEngine;
        private bool hasPendingDraft;
        private int pendingWaveCompleted;
        private int pendingRoundIndex;
        private int pendingTotalRounds;
        private int pendingRewardRerollsRemaining;
        private int freeRerollsRemaining;
        private int rewardTakeAllRemaining;
        private float extraFallbackDamageAdd;
        private bool inTacticDeathProc;
        private bool inTacticSkillProc;

        // 按波次精准追踪在场残敌与漏兵数，彻底避免 earlyPacing 提前倒计时误算或跨波污染零漏兵奖励。
        private readonly Dictionary<int, int> waveLiveCounts = new Dictionary<int, int>();
        private readonly Dictionary<int, int> waveLeakCounts = new Dictionary<int, int>();
        private readonly HashSet<int> waveCleanRewardResolved = new HashSet<int>();

        // 与表现层 BattleFeedbackState.CreateRelief() 同构的 1.0s 滚动连破窗口（15/30/50 档）。
        private float burstWindowUntil;
        private int burstWindowKills;
        private int burstTierClaimedMask;

        private void InitializeTactics(uint tacticSeed)
        {
            uint resolvedSeed = tacticSeed != 0u ? tacticSeed : TacticDraftEngine.DeriveDeterministicSeed(level.Id, roster);
            draftEngine = new TacticDraftEngine(resolvedSeed);
            modifiers.Reset();
            pickedTactics.Clear();
            pickedTacticStacks.Clear();
            triggeredDraftWaves.Clear();
            pendingOptionIds.Clear();
            hasPendingDraft = false;
            pendingWaveCompleted = 0;
            pendingRoundIndex = 0;
            pendingTotalRounds = 0;
            pendingRewardRerollsRemaining = 0;
            extraFallbackDamageAdd = 0f;
            waveLiveCounts.Clear();
            waveLeakCounts.Clear();
            waveCleanRewardResolved.Clear();
            burstWindowUntil = -1f;
            burstWindowKills = 0;
            burstTierClaimedMask = 0;
            HighestBurstTier = 0;
            if (level.TacticDraft != null)
            {
                int bonusRerolls = activeMetaBonus != null ? Math.Max(0, activeMetaBonus.BonusFreeRerolls) : 0;
                freeRerollsRemaining = Math.Max(0, level.TacticDraft.FreeRerollsPerBattle) + bonusRerolls;
                rewardTakeAllRemaining = Math.Max(0, level.TacticDraft.MaxRewardTakeAllPerBattle);
            }
            RebuildTacticModifiers();
        }

        private TacticDraftState BuildPendingDraftSnapshot()
        {
            if (!hasPendingDraft || State != BattleState.TacticDraft) return null;
            var opts = new List<TacticCardDefinition>(pendingOptionIds.Count);
            for (int i = 0; i < pendingOptionIds.Count; i++)
            {
                TacticCardDefinition card = database.FindTacticCard(pendingOptionIds[i]);
                if (card != null) opts.Add(card);
            }
            return new TacticDraftState
            {
                WaveCompleted = pendingWaveCompleted,
                RoundIndex = pendingRoundIndex,
                TotalRounds = pendingTotalRounds,
                Options = opts,
                FreeRerollsRemaining = freeRerollsRemaining,
                RewardRerollsRemaining = pendingRewardRerollsRemaining,
                RewardTakeAllRemaining = rewardTakeAllRemaining
            };
        }

        private IList<PickedTacticEntry> BuildPickedTacticsSnapshot()
        {
            var copy = new List<PickedTacticEntry>(pickedTactics.Count);
            for (int i = 0; i < pickedTactics.Count; i++)
            {
                PickedTacticEntry src = pickedTactics[i];
                copy.Add(new PickedTacticEntry
                {
                    CardId = src.CardId,
                    Name = src.Name,
                    Rarity = src.Rarity,
                    Archetype = src.Archetype,
                    Summary = src.Summary,
                    Stacks = src.Stacks,
                    MaxStacks = src.MaxStacks
                });
            }
            return copy.AsReadOnly();
        }

        private List<HeroDefinition> BuildValidRosterDefinitions()
        {
            var defs = new List<HeroDefinition>();
            foreach (string id in roster)
            {
                if (excluded.Contains(id)) continue;
                HeroDefinition def = database.FindHero(id);
                if (def != null) defs.Add(def);
            }
            return defs;
        }

        private int GetTier3HeroCountIfNeeded()
        {
            if (modifiers.PerTier3HeroDamageAdd <= 0f) return 0;
            int count = 0;
            for (int i = 0; i < Heroes.Count; i++)
                if (Heroes[i].Level >= MaxHeroLevel) count++;
            return count;
        }

        private void RebuildTacticModifiers()
        {
            modifiers.Rebuild(database.TacticCards, pickedTactics, extraFallbackDamageAdd, activeMetaBonus);
        }

        private void RegisterWaveEnemySpawned(int waveNumber)
        {
            if (waveNumber <= 0) return;
            int count;
            waveLiveCounts.TryGetValue(waveNumber, out count);
            waveLiveCounts[waveNumber] = count + 1;
        }

        private void OnWaveEnemyResolved(int waveNumber, bool leaked)
        {
            if (waveNumber <= 0) return;
            if (leaked)
            {
                int leaks;
                waveLeakCounts.TryGetValue(waveNumber, out leaks);
                waveLeakCounts[waveNumber] = leaks + 1;
            }
            int live;
            waveLiveCounts.TryGetValue(waveNumber, out live);
            live = Math.Max(0, live - 1);
            waveLiveCounts[waveNumber] = live;
            TryResolveCleanWaveReward(waveNumber);
        }

        private void TryResolveCleanWaveReward(int waveNumber)
        {
            if (waveNumber <= 0 || waveCleanRewardResolved.Contains(waveNumber)) return;
            for (int i = 0; i < pending.Count; i++)
                if (pending[i].WaveNumber == waveNumber && pending[i].Remaining > 0) return;
            int live;
            waveLiveCounts.TryGetValue(waveNumber, out live);
            if (live > 0) return;
            waveCleanRewardResolved.Add(waveNumber);
            int leaks;
            waveLeakCounts.TryGetValue(waveNumber, out leaks);
            OnTacticWaveCompleted(leaks == 0);
        }

        private bool CheckTriggerTacticDraft(int completedWave)
        {
            if (!TacticsEnabled || State != BattleState.Running) return false;
            if (completedWave <= 0 || completedWave >= TotalWaves) return false;
            if (triggeredDraftWaves.Contains(completedWave)) return false;

            TacticDraftConfig cfg = level.TacticDraft;
            if (cfg.TriggerWaves == null || !cfg.TriggerWaves.Contains(completedWave)) return false;

            int roundIndex = triggeredDraftWaves.Count + 1;
            List<TacticCardDefinition> options = draftEngine.RollOptions(
                database.TacticCards, BuildValidRosterDefinitions(), pickedTacticStacks, roundIndex, null);
            if (options.Count == 0) return false;

            if (StratagemAiming) CancelStratagemAim();
            triggeredDraftWaves.Add(completedWave);
            pendingOptionIds.Clear();
            for (int i = 0; i < options.Count; i++) pendingOptionIds.Add(options[i].Id);
            hasPendingDraft = true;
            pendingWaveCompleted = completedWave;
            pendingRoundIndex = roundIndex;
            pendingTotalRounds = cfg.TriggerWaves.Count;
            pendingRewardRerollsRemaining = Math.Max(0, cfg.MaxRewardRerollsPerDraft);
            State = BattleState.TacticDraft;
            if (!IsDrill) Emit("tactic_draft_open", null, new Point2(), new Point2(), completedWave, "第" + completedWave + "波告捷 · 军师议策");
            return true;
        }

        public string TryPickTactic(string cardId)
        {
            if (State != BattleState.TacticDraft || !hasPendingDraft) return "当前不在军策选择阶段";
            if (string.IsNullOrEmpty(cardId) || !pendingOptionIds.Contains(cardId)) return "所选军策不在当前候选中";
            TacticCardDefinition chosen = database.FindTacticCard(cardId);
            if (chosen == null) return "军策配置缺失";

            string err = ApplyPickedCard(chosen);
            if (err != null) return err;
            CompleteTacticDraft();
            return null;
        }

        public string TryFreeRerollTactics()
        {
            if (State != BattleState.TacticDraft || !hasPendingDraft) return "当前不在军策选择阶段";
            if (freeRerollsRemaining <= 0) return "本局免费重策已用完";

            freeRerollsRemaining--;
            RerollPendingOptions();
            Emit("tactic_reroll", null, new Point2(), new Point2(), freeRerollsRemaining, "重策换阵");
            return null;
        }

        public string TryRewardRerollTactics()
        {
            if (State != BattleState.TacticDraft || !hasPendingDraft) return "当前不在军策选择阶段";
            if (pendingRewardRerollsRemaining <= 0) return "本轮激励重策已用完";

            pendingRewardRerollsRemaining--;
            RerollPendingOptions();
            Emit("tactic_reroll", null, new Point2(), new Point2(), pendingRewardRerollsRemaining, "激励重策换阵");
            return null;
        }

        public string TryRewardTakeAllTactics()
        {
            if (State != BattleState.TacticDraft || !hasPendingDraft) return "当前不在军策选择阶段";
            if (rewardTakeAllRemaining <= 0) return "本局全策尽收已用完";

            rewardTakeAllRemaining--;
            var snapshotIds = new List<string>(pendingOptionIds);
            int applied = 0;
            for (int i = 0; i < snapshotIds.Count; i++)
            {
                TacticCardDefinition card = database.FindTacticCard(snapshotIds[i]);
                if (card != null && ApplyPickedCard(card) == null) applied++;
            }
            CompleteTacticDraft();
            Emit("tactic_buff", null, new Point2(), new Point2(), applied, "全策尽收");
            return null;
        }

        // 仅用于领域自动化测试与离线验证的显式授予入口。
        public string DebugGrantTactic(string cardId)
        {
            TacticCardDefinition card = database.FindTacticCard(cardId);
            if (card == null) return "军策不存在：" + cardId;
            return ApplyPickedCard(card);
        }

        private void RerollPendingOptions()
        {
            var previousIds = new List<string>(pendingOptionIds);
            List<TacticCardDefinition> rolled = draftEngine.RollOptions(
                database.TacticCards, BuildValidRosterDefinitions(), pickedTacticStacks, pendingRoundIndex, previousIds);
            if (rolled.Count > 0)
            {
                pendingOptionIds.Clear();
                for (int i = 0; i < rolled.Count; i++) pendingOptionIds.Add(rolled[i].Id);
            }
        }

        private void CompleteTacticDraft()
        {
            hasPendingDraft = false;
            pendingOptionIds.Clear();
            pendingRewardRerollsRemaining = 0;
            State = BattleState.Running;
            if (!IsDrill && CurrentWave < TotalWaves)
                nextWaveAt = Math.Max(nextWaveAt, MarchTime + 1.2f);
        }

        private string ApplyPickedCard(TacticCardDefinition card)
        {
            if (card == null || string.IsNullOrEmpty(card.Id)) return "军策为空";
            int current;
            pickedTacticStacks.TryGetValue(card.Id, out current);
            int maxStacks = card.MaxStacks > 0 ? card.MaxStacks : 1;
            if (current >= maxStacks) return "该军策已达最大叠层上限";

            int nextStacks = current + 1;
            pickedTacticStacks[card.Id] = nextStacks;

            PickedTacticEntry entry = pickedTactics.Find(x => x.CardId == card.Id);
            if (entry == null)
            {
                pickedTactics.Add(new PickedTacticEntry
                {
                    CardId = card.Id,
                    Name = card.Name,
                    Rarity = card.Rarity,
                    Archetype = card.Archetype,
                    Summary = card.Summary,
                    Stacks = nextStacks,
                    MaxStacks = maxStacks
                });
            }
            else
            {
                entry.Stacks = nextStacks;
            }

            if (card.InstantGold > 0) Gold += card.InstantGold;
            if (card.InstantCastleHeal > 0 && CastleHealth > 0)
                CastleHealth = Math.Min(EffectiveCastleMaxHealth, CastleHealth + card.InstantCastleHeal);

            if (card.InstantFreeUpgradeCount > 0)
            {
                var candidates = Heroes.FindAll(x => x.Level < MaxHeroLevel);
                candidates.Sort(delegate(HeroUnit a, HeroUnit b) { return a.SlotId.CompareTo(b.SlotId); });
                if (candidates.Count == 0)
                {
                    if (card.FallbackGold > 0) Gold += card.FallbackGold;
                    if (card.FallbackDamageAdd > 0f) extraFallbackDamageAdd += card.FallbackDamageAdd;
                }
                else
                {
                    int upgraded = 0;
                    while (upgraded < card.InstantFreeUpgradeCount && candidates.Count > 0)
                    {
                        int idx = draftEngine.NextInt(candidates.Count);
                        HeroUnit chosenHero = candidates[idx];
                        candidates.RemoveAt(idx);
                        chosenHero.Level++;
                        upgraded++;
                        Emit("upgrade", chosenHero.Definition.Id, chosenHero.Position, chosenHero.Position, chosenHero.Level, chosenHero.Definition.Name + "免费升阶");
                    }
                }
            }

            RebuildTacticModifiers();
            Emit("tactic_picked", card.Id, new Point2(), new Point2(), nextStacks, "采用军策 · " + card.Name);
            return null;
        }

        // 钩子 1：军师下令结算后（③ 令出如山 + ⑤ 天命军令 35% 返还）。
        private void OnTacticStratagemCastAfterSuppress()
        {
            if (modifiers.HasStratagemHaste)
            {
                modifiers.StratagemHasteUntil = Math.Max(modifiers.StratagemHasteUntil, Time + 6.0f);
                Emit("tactic_buff", null, new Point2(), new Point2(), 6.0f, "令出如山 · 全军攻速 +30%");
            }
            if (modifiers.HasStratagemRefundAndExecute && StratagemEnabled)
            {
                float ratio = modifiers.GetStratagemRefundRatio();
                int refund = Math.Max(1, (int)Math.Round(StratagemMaxCharge * ratio));
                bool wasReady = StratagemReady;
                StratagemCharge = Math.Min(StratagemMaxCharge, StratagemCharge + refund);
                if (!wasReady && StratagemReady)
                    Emit("stratagem_ready", level.Stratagem.Id, new Point2(), new Point2(), StratagemCharge, "天命军令返还蓄满");
            }
        }

        // 钩子 2：阵营合击触发后（⑫ 天下归心：刷新全队普攻 + 充能 10 点军令）。
        private void OnTacticFactionComboTriggered()
        {
            if (!modifiers.HasComboResetCharge) return;
            for (int i = 0; i < Heroes.Count; i++)
                Heroes[i].NextBasicAt = Math.Min(Heroes[i].NextBasicAt, Time);
            AddStratagemChargeRaw(10);
            Emit("tactic_buff", null, new Point2(), new Point2(), 10f, "天下归心 · 普攻重置 +10军令");
        }

        // 钩子 3：武将主动技能施放后（㉔ 无双破军：追加 45% 技能威力破甲剑气，禁止递归）。
        private void OnTacticHeroPrimarySkillCast(HeroUnit hero, EnemyUnit primaryTarget, float baseSkillDamage)
        {
            if (!modifiers.HasSkillBonusPierce || inTacticSkillProc || hero == null || primaryTarget == null || baseSkillDamage <= 0f) return;
            EnemyUnit target = primaryTarget.Health > 0f ? primaryTarget : FirstAlive(Targets(hero, GetHeroEffectiveRange(hero)), null);
            if (target == null) return;

            inTacticSkillProc = true;
            try
            {
                float effectiveSkillPower = baseSkillDamage * PrimarySkillDamageMultiplier(hero.Definition.Skill);
                float bonusRaw = effectiveSkillPower * 0.45f;
                float dealt = Damage(hero, target, bonusRaw, false, DiagnosticSource(hero, SkillContext(hero), CombatDamageKind.SkillDirect, 0, CombatTriggerKind.SkillCast), 1.0f);
                if (dealt > 0f)
                    Emit("tactic_pierce", hero.Definition.Id, hero.Position, target.Position, dealt, "无双破军", target.Id);
            }
            finally
            {
                inTacticSkillProc = false;
            }
        }

        // 钩子 4：Boss 掉血步进（㉒ 擒贼擒王：每损失 10% 生命奖 15 军饷）。
        private void OnTacticBossDamaged(EnemyUnit boss)
        {
            if (!modifiers.HasBossStepGold || boss == null || boss.Definition == null || !boss.Definition.IsBoss || boss.MaxHealth <= 0f) return;
            float lostRatio = Math.Max(0f, Math.Min(1f, (boss.MaxHealth - Math.Max(0f, boss.Health)) / boss.MaxHealth));
            int steps = (int)Math.Floor(lostRatio * 10.0 + 0.00001);
            if (steps <= boss.BossTacticGoldStepsAwarded) return;
            int delta = steps - boss.BossTacticGoldStepsAwarded;
            boss.BossTacticGoldStepsAwarded = steps;
            int reward = delta * 15;
            Gold += reward;
            Emit("notice", null, boss.Position, boss.Position, reward, "擒贼擒王 +" + reward + "军饷", boss.Id);
        }

        // 钩子 5：敌军被击退（④ 兵贵神速连破充能 + ⑱ 死战余威 + ⑲ 烈焰连营，严格防递归）。
        private void OnTacticEnemyKilled(HeroUnit killer, EnemyUnit enemy)
        {
            if (enemy == null || enemy.Definition == null) return;

            // ④ 兵贵神速：1.0s 滚动连破窗口，单窗口首次越过 15 / 30 / 50 档各额外 +12 军令。
            if (burstWindowKills == 0 || Time >= burstWindowUntil)
            {
                burstWindowKills = 0;
                burstTierClaimedMask = 0;
            }
            burstWindowKills++;
            if (IsDrill) PeakChain = Math.Max(PeakChain, burstWindowKills);
            burstWindowUntil = Time + 1.0f;
            if (burstWindowKills >= 50 && HighestBurstTier < 50) HighestBurstTier = 50;
            else if (burstWindowKills >= 30 && HighestBurstTier < 30) HighestBurstTier = 30;
            else if (burstWindowKills >= 15 && HighestBurstTier < 15) HighestBurstTier = 15;
            else if (burstWindowKills >= 5 && HighestBurstTier < 5) HighestBurstTier = 5;

            if (modifiers.HasBurstBonusCharge && StratagemEnabled)
            {
                if (burstWindowKills >= 15 && (burstTierClaimedMask & 1) == 0)
                {
                    burstTierClaimedMask |= 1;
                    AddStratagemChargeRaw(12);
                    Emit("tactic_buff", null, enemy.Position, enemy.Position, 12f, "兵贵神速 · 15连破 +12军令");
                }
                if (burstWindowKills >= 30 && (burstTierClaimedMask & 2) == 0)
                {
                    burstTierClaimedMask |= 2;
                    AddStratagemChargeRaw(12);
                    Emit("tactic_buff", null, enemy.Position, enemy.Position, 12f, "兵贵神速 · 30连破 +12军令");
                }
                if (burstWindowKills >= 50 && (burstTierClaimedMask & 4) == 0)
                {
                    burstTierClaimedMask |= 4;
                    AddStratagemChargeRaw(12);
                    Emit("tactic_buff", null, enemy.Position, enemy.Position, 12f, "兵贵神速 · 50连破 +12军令");
                }
            }

            if (inTacticDeathProc) return;

            // ⑱ 死战余威：击退盾兵/重甲精锐时 135 半径爆裂 22% 最大生命。
            if (modifiers.HasEliteDeathSplash && CombatModifiers.IsShieldOrElite(enemy))
            {
                inTacticDeathProc = true;
                try
                {
                    float splashDamage = enemy.MaxHealth * 0.22f;
                    int hitCount = 0;
                    foreach (EnemyUnit other in Enemies.ToArray())
                    {
                        if (other == enemy || other.Health <= 0f) continue;
                        if (Point2.Distance(other.Position, enemy.Position) > 135f) continue;
                        Damage(killer, other, splashDamage, false);
                        hitCount++;
                    }
                    if (hitCount > 0)
                        Emit("tactic_nova", killer == null ? null : killer.Definition.Id, enemy.Position, enemy.Position, 135f, "死战余威");
                }
                finally
                {
                    inTacticDeathProc = false;
                }
            }

            // ⑲ 烈焰连营：击退非 Boss 敌军 25% 概率引爆 145 半径烈焰冲击波并附 3s 灼烧。
            if (modifiers.HasFodderFireNova && !enemy.Definition.IsBoss && draftEngine.NextFloat01() < 0.25f)
            {
                inTacticDeathProc = true;
                try
                {
                    float novaDamage = enemy.MaxHealth * 0.35f;
                    float burnDps = Math.Max(8f, enemy.MaxHealth * 0.08f);
                    float burnSeconds = 3.0f * (1f + modifiers.BurnDurationAdd);
                    foreach (EnemyUnit other in Enemies.ToArray())
                    {
                        if (other == enemy || other.Health <= 0f) continue;
                        if (Point2.Distance(other.Position, enemy.Position) > 145f) continue;
                        Damage(killer, other, novaDamage, false);
                        if (other.Health > 0f)
                        {
                            other.BurnUntil = Math.Max(other.BurnUntil, Time + burnSeconds);
                            other.BurnDamage = Math.Max(other.BurnDamage, burnDps);
                            if (killer != null) other.BurnOwner = killer;
                        }
                    }
                    Emit("tactic_nova", killer == null ? null : killer.Definition.Id, enemy.Position, enemy.Position, 145f, "烈焰连营");
                }
                finally
                {
                    inTacticDeathProc = false;
                }
            }
        }

        // 钩子 6：按波次全部敌军真正清空后再结算（㉖ 固若金汤：本波零漏兵额外回复城防）。
        private void OnTacticWaveCompleted(bool cleanWave)
        {
            if (!cleanWave || modifiers.CleanWaveCastleHeal <= 0 || CastleHealth <= 0) return;
            int before = CastleHealth;
            CastleHealth = Math.Min(EffectiveCastleMaxHealth, CastleHealth + modifiers.CleanWaveCastleHeal);
            int healed = CastleHealth - before;
            if (healed > 0)
                Emit("notice", null, new Point2(), new Point2(), healed, "固若金汤 · 零漏兵回城防 +" + healed);
        }

        // 供军策特例（④ 兵贵神速、⑫ 天下归心）使用的直接充能入口，不受 suppressingStratagemCharge 屏蔽。
        private void AddStratagemChargeRaw(int amount)
        {
            if (amount <= 0 || !StratagemEnabled || StratagemReady) return;
            bool wasReady = StratagemReady;
            StratagemCharge = Math.Min(StratagemMaxCharge, StratagemCharge + amount);
            if (!wasReady && StratagemReady)
                Emit("stratagem_ready", level.Stratagem.Id, new Point2(), new Point2(), StratagemCharge, "军令已满，点击下令");
        }
    }
}
