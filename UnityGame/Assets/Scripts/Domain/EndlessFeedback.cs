using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 纯 C# 的无尽反馈状态：只消费规则事件，生成可核对的展示请求，不扣血、不改目标、不触碰存档。
    public sealed class EndlessFeedbackRequest
    {
        public string Type, Kind, Phase, Label, HeroId, ActionKey, DamageTag;
        public BattleEvent Source;
        public int HeroIndex = -1, EnemyId, AttackSequenceId, RootSequence, Segment;
        public float At, Amount, ActualDamage, SkillRange, Strength, ImpactAt, ImpactDirX, ImpactDirY;
        public int ActionRoot, ZoneId;
        public Point2 Position, Target;
        public int ComboCount, ComboTier;
        public bool CrossedTier, PlayCue, Announce, Decoration, Neutral;
    }

    public sealed class EndlessFeedbackState
    {
        public const float ComboBreak = .52f;
        public const float HitMergeWindow = .06f;
        public const double ComboCueCooldown = .75;
        private const int KillMemory = 4096;

        private readonly HashSet<int> killIds = new HashSet<int>();
        private readonly Queue<int> killOrder = new Queue<int>();
        private readonly Dictionary<int, float> lastHitAt = new Dictionary<int, float>();
        private readonly Dictionary<int, float> lastHitStrength = new Dictionary<int, float>();
        private readonly HashSet<int> bombPlayed = new HashSet<int>();
        private readonly HashSet<int> impactCues = new HashSet<int>();
        private readonly Queue<int> impactOrder = new Queue<int>();
        private float lastKillAt = -999f;
        private float lastKillOccurred = -999f;
        private double lastCueAt = -999;
        private int streak, tier, peak, lastKillHero = -1;

        public int Streak { get { return streak; } }
        public int Tier { get { return tier; } }
        public int Peak { get { return peak; } }
        public float LastKillAt { get { return lastKillAt; } }

        private static int TierOf(int count)
        {
            return count >= 60 ? 4 : count >= 40 ? 3 : count >= 25 ? 2 : count >= 12 ? 1 : 0;
        }

        public void Reset()
        {
            killIds.Clear(); killOrder.Clear(); lastHitAt.Clear(); lastHitStrength.Clear(); bombPlayed.Clear(); impactCues.Clear(); impactOrder.Clear();
            lastKillAt = lastKillOccurred = -999f; lastCueAt = -999; streak = tier = peak = 0; lastKillHero = -1;
        }

        // 播放时间推进：只负责连破断开与过期映射清理，不产生补播。
        public bool Advance(float now)
        {
            bool expired = streak > 0 && now - lastKillAt > ComboBreak;
            if (expired) { streak = 0; tier = 0; }
            if (now - lastKillOccurred > 2f && (lastHitAt.Count > 0 || lastHitStrength.Count > 0))
            {
                lastHitAt.Clear(); lastHitStrength.Clear();
            }
            return expired;
        }

        private EndlessFeedbackRequest Base(BattleEvent e, int heroIndex, string type)
        {
            return new EndlessFeedbackRequest
            {
                Type = type, Kind = e.Kind, Phase = e.Phase, Label = e.Text, HeroId = e.HeroId, HeroIndex = heroIndex,
                At = e.OccurredAt, Amount = e.Amount, Position = e.Position, Target = e.Target,
                AttackSequenceId = e.AttackSequenceId, RootSequence = e.RootSequence, Segment = e.Segment,
                SkillRange = e.SkillRange, ActualDamage = e.ActualDamage, Source = e,
                ActionKey = e.ActionKey, DamageTag = e.DamageTag, ImpactAt = e.ImpactAt, ActionRoot = e.ActionRoot, ZoneId = e.ZoneId,
                ImpactDirX = e.ImpactDirX, ImpactDirY = e.ImpactDirY
            };
        }

        public IList<EndlessFeedbackRequest> Consume(IList<BattleEvent> events, float playbackNow)
        {
            var output = new List<EndlessFeedbackRequest>();
            if (events == null) return output;
            int startTier = tier;
            bool alertInBatch = false, killsInBatch = false;
            for (int index = 0; index < events.Count; index++)
            {
                BattleEvent e = events[index];
                if (e == null || string.IsNullOrEmpty(e.Kind)) continue;
                int hero = string.IsNullOrEmpty(e.HeroId) ? -1 : EndlessRoster.IndexOf(e.HeroId);
                if (e.Kind == "endless_bomb")
                {
                    int id = e.AttackSequenceId > 0 ? e.AttackSequenceId : e.RootSequence;
                    if (e.Phase == "confirm")
                    {
                        if (id <= 0 || bombPlayed.Add(id))
                        {
                            var blast = Base(e, hero, "bomb_blast");
                            blast.PlayCue = true; blast.Announce = false; blast.EnemyId = e.TargetEnemyId;
                            output.Add(blast);
                        }
                    }
                    else
                    {
                        var preview = Base(e, hero, "bomb_preview");
                        preview.PlayCue = false; preview.Announce = false; preview.EnemyId = e.TargetEnemyId;
                        output.Add(preview);
                    }
                }
                else if (e.Kind == "endless_blast" && e.Phase == "blast" && e.RootSequence != 0)
                {
                    // 爆弹确认与伤害圈共用稳定根序号：主爆已在 confirm 阶段请求，伤害圈不再重复主爆。
                }
                else if (e.Kind == "endless_zhao_mark" || e.Kind == "endless_zhao_mark_break" || e.Kind == "endless_zhao_mark_expire")
                {
                    // 长坂回龙枪印：只读通知，走无声无主光的独立请求，绝不产生伤害或提示音。
                    // 自然过期只回收视觉字典，独立类型避免触发碎印表现。
                    var mark = Base(e, hero, e.Kind == "endless_zhao_mark" ? "mark" :
                        e.Kind == "endless_zhao_mark_break" ? "mark_break" : "mark_expire");
                    mark.EnemyId = e.TargetEnemyId; mark.PlayCue = false; mark.Announce = false; mark.Decoration = false;
                    output.Add(mark);
                }
                else if (e.Kind == "endless_synergy")
                {
                    // 联动通知独立成类，不走普通动作主闪与音效。
                    var syn = Base(e, hero, "synergy");
                    syn.EnemyId = e.TargetEnemyId; syn.PlayCue = false; syn.Announce = e.Phase == "first";
                    output.Add(syn);
                }
                else if (e.Kind.StartsWith("endless_", StringComparison.Ordinal))
                {
                    var action = Base(e, hero, e.Kind == "endless_blast" ? "blast" : "action");
                    action.PlayCue = true; action.EnemyId = e.TargetEnemyId;
                    output.Add(action);
                }
                else if (e.Kind == "hit")
                {
                    float strength = e.ActualDamage > 0f ? e.ActualDamage : e.Amount;
                    if (e.TargetEnemyId <= 0 || strength <= 0f) continue;
                    bool decoration = true;
                    float lastAt, lastStrength;
                    if (lastHitAt.TryGetValue(e.TargetEnemyId, out lastAt) &&
                        lastHitStrength.TryGetValue(e.TargetEnemyId, out lastStrength) &&
                        e.OccurredAt - lastAt >= 0f && e.OccurredAt - lastAt < HitMergeWindow && strength <= lastStrength)
                        decoration = false;
                    if (decoration)
                    {
                        lastHitAt[e.TargetEnemyId] = e.OccurredAt;
                        lastHitStrength[e.TargetEnemyId] = strength;
                    }
                    var hit = Base(e, hero, "hit");
                    hit.EnemyId = e.TargetEnemyId; hit.Strength = strength; hit.PlayCue = false;
                    hit.Decoration = decoration; hit.Neutral = hero < 0;
                    // 所有武将同一动作多目标只让首个真实命中送入一次主音；持续火跳不重复起手音。
                    if (hero >= 0 && e.AttackSequenceId > 0 && impactCues.Add(e.AttackSequenceId))
                    {
                        impactOrder.Enqueue(e.AttackSequenceId);
                        while (impactOrder.Count > KillMemory) impactCues.Remove(impactOrder.Dequeue());
                        hit.PlayCue = true;
                    }
                    output.Add(hit);
                }
                else if (e.Kind == "kill")
                {
                    if (e.TargetEnemyId <= 0) continue;
                    if (!killIds.Add(e.TargetEnemyId)) continue;
                    killOrder.Enqueue(e.TargetEnemyId);
                    while (killOrder.Count > KillMemory) killIds.Remove(killOrder.Dequeue());
                    if (streak > 0 && e.OccurredAt - lastKillAt > ComboBreak) { streak = 0; tier = 0; }
                    lastKillAt = e.OccurredAt; lastKillOccurred = e.OccurredAt;
                    streak++; tier = TierOf(streak); killsInBatch = true; lastKillHero = hero;
                    if (streak > peak) peak = streak;
                    lastHitAt.Remove(e.TargetEnemyId); lastHitStrength.Remove(e.TargetEnemyId);
                    var kill = Base(e, hero, "kill");
                    kill.EnemyId = e.TargetEnemyId; kill.Neutral = hero < 0;
                    kill.ComboCount = streak; kill.ComboTier = tier; kill.PlayCue = false;
                    output.Add(kill);
                }
                else if (e.Kind == "leak")
                {
                    alertInBatch = true;
                    lastHitAt.Clear(); lastHitStrength.Clear();
                    var leak = Base(e, hero, "leak");
                    leak.PlayCue = true; leak.Announce = true;
                    output.Add(leak);
                }
                else if (e.Kind == "wave")
                {
                    streak = 0; tier = 0; lastKillAt = lastKillOccurred = -999f;
                    lastHitAt.Clear(); lastHitStrength.Clear(); bombPlayed.Clear(); impactCues.Clear(); impactOrder.Clear();
                    var wave = Base(e, hero, "wave");
                    wave.PlayCue = true;
                    output.Add(wave);
                }
                else if (e.Kind == "boss_warning" || e.Kind == "boss_spawn" || e.Kind == "boss_phase")
                {
                    alertInBatch = true;
                    var boss = Base(e, hero, "boss");
                    boss.EnemyId = e.TargetEnemyId; boss.PlayCue = true; boss.Announce = true;
                    output.Add(boss);
                }
            }
            if (killsInBatch)
            {
                bool crossed = tier > startTier && tier > 0;
                bool play = crossed && !alertInBatch && (lastCueAt < 0 || playbackNow - lastCueAt >= ComboCueCooldown);
                if (play) lastCueAt = playbackNow;
                var combo = new EndlessFeedbackRequest
                {
                    Type = "combo", Kind = "combo", At = lastKillAt, ComboCount = streak, ComboTier = tier,
                    HeroIndex = lastKillHero, CrossedTier = crossed, PlayCue = play, Announce = crossed && !alertInBatch
                };
                output.Add(combo);
            }
            return output;
        }
    }
}
