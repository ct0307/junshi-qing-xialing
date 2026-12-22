using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 无尽演武 V1.3 配置开关：开局绑定，支持逐批独立对照实验与确定性回放。
    public sealed class EndlessV13Config
    {
        public bool EnableHeroFixes = true;       // B2: 典韦/陆逊/黄忠修正
        public bool EnableSeatSwap = true;        // B3: 一次免费物理换位
        public bool EnableRouteBuffs = false;     // C: 15将甲乙路线关键牌强化
        public bool EnableSynergies = false;      // D: 八组双将联动
        public int SynergyGroupsEnabled = 8;      // D: 2 -> 5 -> 8 分步验证
        public bool EnableWaveThemes = false;     // E: 展示波号修正 + 六波主题 + 轮转
        public int ThemeSwapCap = 6;              // E: 替换上限 6（退避时可设为 3）
        public bool EnableKeyBossTiming = false;  // E: 37 波后敌将专属时序
        public float EliteHpMul49 = 1f;           // E: 49 波起精锐生命单独对照系数
        public bool ExactWaveTiming = false;      // R2: 精确强敌与骑兵先行时间戳
        public bool V13Rev2Fixes = false;         // R2: 关羽甲/联动修正/目标限制/3处隐藏bug
        public float[] HeroPowerScale = null;     // R2: 15将基础战力校准倍率
        public float LateHpScale49 = 1f;          // R2: 49 波起全兵种生命缩放
        public float LateBossHpScale49 = 1f;      // R2: 49 波起敌将生命缩放

        public float GetHeroPowerScale(int h)
        {
            if (HeroPowerScale == null || h < 0 || h >= HeroPowerScale.Length) return 1f;
            float v = HeroPowerScale[h];
            return v > 0f ? v : 1f;
        }

        public static float[] DefaultHeroPowerScaleRev2()
        {
            return new float[]
            {
                1.00f, 1.00f, 0.96f, 0.98f, 1.00f,
                1.04f, 1.04f, 1.00f, 1.00f, 1.00f,
                0.96f, 1.00f, 1.00f, 1.00f, 1.04f
            };
        }

        public static EndlessV13Config ForRevision(int combatRevision)
        {
            if (combatRevision == EndlessDraft.V13CombatRevision)
                return new EndlessV13Config
                {
                    EnableHeroFixes = true,
                    EnableSeatSwap = true,
                    EnableRouteBuffs = true,
                    EnableSynergies = true,
                    SynergyGroupsEnabled = 8,
                    EnableWaveThemes = true,
                    ThemeSwapCap = 6,
                    EnableKeyBossTiming = true,
                    EliteHpMul49 = 0.88f,
                    ExactWaveTiming = true,
                    V13Rev2Fixes = true,
                    HeroPowerScale = DefaultHeroPowerScaleRev2(),
                    LateHpScale49 = 1.12f,
                    LateBossHpScale49 = 1.18f
                };
            if (combatRevision == EndlessDraft.V13CombatRevisionRev1)
                return new EndlessV13Config
                {
                    EnableHeroFixes = true,
                    EnableSeatSwap = true,
                    EnableRouteBuffs = true,
                    EnableSynergies = true,
                    SynergyGroupsEnabled = 8,
                    EnableWaveThemes = true,
                    ThemeSwapCap = 6,
                    EnableKeyBossTiming = true,
                    EliteHpMul49 = 1f,
                    ExactWaveTiming = false,
                    V13Rev2Fixes = false,
                    HeroPowerScale = null,
                    LateHpScale49 = 1f,
                    LateBossHpScale49 = 1f
                };
            return new EndlessV13Config
            {
                EnableHeroFixes = false,
                EnableSeatSwap = false
            };
        }

        public EndlessV13Config Clone()
        {
            return new EndlessV13Config
            {
                EnableHeroFixes = EnableHeroFixes,
                EnableSeatSwap = EnableSeatSwap,
                EnableRouteBuffs = EnableRouteBuffs,
                EnableSynergies = EnableSynergies,
                SynergyGroupsEnabled = SynergyGroupsEnabled,
                EnableWaveThemes = EnableWaveThemes,
                ThemeSwapCap = ThemeSwapCap,
                EnableKeyBossTiming = EnableKeyBossTiming,
                EliteHpMul49 = EliteHpMul49,
                ExactWaveTiming = ExactWaveTiming,
                V13Rev2Fixes = V13Rev2Fixes,
                HeroPowerScale = HeroPowerScale != null ? (float[])HeroPowerScale.Clone() : null,
                LateHpScale49 = LateHpScale49,
                LateBossHpScale49 = LateBossHpScale49
            };
        }
    }

    public enum EndlessRangeKind { Circle, Line, WarningLine, Global }

    public sealed class EndlessHeroPreviewInfo
    {
        public int HeroId, PhysicalSeat;
        public Point2 Post;
        public EndlessRangeKind Kind;
        public float StartRadius, EffectRadius, WarningLineTravel;
        public bool HasFixedRange;
        public string RangeLabel, CoverageSummary;
    }

    public sealed partial class BattleSession
    {
        public const int SwapRecruitCommandType = 13;
        public EndlessV13Config V13Config { get; private set; }
        public bool V13Rules { get { return Endless != null && Endless.V13Rules; } }
        private bool V13Rev2 { get { return V13Rules && Endless.CombatRevision >= EndlessDraft.V13CombatRevision; } }
        private bool V13HeroFixes { get { return V13Rules && V13Config != null && V13Config.EnableHeroFixes; } }
        private readonly HashSet<int> luXunHandledDeadSeeds = new HashSet<int>();
        private bool V13RouteActive(int hero, int route)
        {
            return V13Rules && V13Config != null && V13Config.EnableRouteBuffs && EndlessRouteBuffs.IsActive(Endless, hero, route);
        }
        // 阶段 C 跨段追踪状态（仅在 V1.3 规则 7 中使用）
        private int zhaoProbeStrongId, zhangLiaoChaseRoot, sunCeTripleTargetId, sunCeTripleHits, ganNingBellRoot;
        private bool zhangLiaoNoRotateReduced, ganNingBellHit;
        private readonly HashSet<int> maChaoMeetBonusIds = new HashSet<int>();
        private readonly HashSet<int> zhangLiaoChaseStrongIds = new HashSet<int>();
        private readonly HashSet<int> zhouSurgeSlowed = new HashSet<int>();
        private readonly Dictionary<int, float> sunCeLandingVulnUntil = new Dictionary<int, float>();

        public static Point2 EndlessPostPosition(int seat)
        {
            if (seat < 0) seat = 0;
            if (seat >= endlessPosts.Length) seat = endlessPosts.Length - 1;
            return endlessPosts[seat];
        }

        // 测试与诊断用：仅在规则 7 初始化时覆盖试验开关，不影响旧规则或已开局对局。
        public void SetV13ExperimentConfig(EndlessV13Config config)
        {
            if (!V13Rules || config == null) return;
            V13Config = config.Clone();
        }

        public static int EncodeSwapRecruit(int hero, int batch, int swapSeat, int recruitSerial)
        {
            return (hero & 15) | ((batch & 15) << 4) | ((swapSeat & 15) << 8) | ((recruitSerial & 0xFFFF) << 12);
        }

        public static void DecodeSwapRecruit(int arg, out int hero, out int batch, out int swapSeat, out int recruitSerial)
        {
            hero = arg & 15;
            batch = (arg >> 4) & 15;
            swapSeat = (arg >> 8) & 15;
            recruitSerial = (arg >> 12) & 0xFFFF;
        }

        // 原子招募+换位：先校验全部条件再扣费、入阵、交换席位并记命令 13。
        public bool HireEndlessChoiceWithSwap(int h, int batch, int swapSeat, int expectedRecruitSerial = -1)
        {
            if (!V13Rules || V13Config == null || !V13Config.EnableSeatSwap || State == BattleState.Defeat || PendingBlock())
                return false;
            int serial = expectedRecruitSerial >= 0 ? expectedRecruitSerial : Endless.RecruitSerial;
            if (!Endless.HireChoiceWithSwap(h, batch, swapSeat, serial)) return false;
            // 先挂新将，再按物理席位同步双方坐标；冷却、狂意、蓄力、统计均跟人保留。
            AddEndlessHero(h);
            SyncEndlessHeroPositions();
            LogEndlessCommand(SwapRecruitCommandType, EncodeSwapRecruit(h, batch, swapSeat, serial));
            return true;
        }

        // 交换物理席位后刷新在场英雄坐标与槽号；不移动飞行物/火场，不重置蓄力与冷却。
        private void SyncEndlessHeroPositions()
        {
            if (Endless == null) return;
            for (int i = 0; i < Endless.Roster.Count; i++)
            {
                int h = Endless.Roster[i];
                int seat = Endless.PhysicalSeatOf(h);
                HeroUnit unit = EndlessUnit(h);
                if (unit == null || seat < 0 || seat >= endlessPosts.Length) continue;
                unit.Position = endlessPosts[seat];
                unit.SlotId = seat + 1;
            }
        }

        // 典韦起手、蓄怒与主旋击共用同一近战半径来源。
        private float DianWeiRadius()
        {
            return Growth(7, 0);
        }

        // 黄忠普通箭：在原射程内比较队首与邻近两名目标，优先穿过更多敌人的方向；满弓独立。
        private EnemyUnit PickHuangZhongNormalTarget(HeroUnit hero, EnemyUnit frontline, float reach, float width)
        {
            if (hero == null || frontline == null) return frontline;
            Point2 start = hero.Position;
            var inRange = new List<EnemyUnit>();
            foreach (var e in Enemies)
            {
                if (!CanAim(e)) continue;
                if (Point2.Distance(start, e.Position) <= reach) inRange.Add(e);
            }
            if (inRange.Count <= 1) return frontline;
            // 以队首为中心取队首及邻近两名（至多 3 个候选方向）。
            EnemyUnit anchor = inRange.Contains(frontline) ? frontline : null;
            if (anchor == null)
            {
                float bestFront = float.MinValue;
                foreach (var e in inRange)
                {
                    float fs = FrontScore(e);
                    if (fs > bestFront || (fs == bestFront && (anchor == null || e.Id < anchor.Id)))
                    { bestFront = fs; anchor = e; }
                }
            }
            var candidates = new List<EnemyUnit> { anchor };
            var others = new List<EnemyUnit>();
            foreach (var e in inRange) if (e.Id != anchor.Id) others.Add(e);
            others.Sort((a, b) =>
            {
                int c = Math.Abs(a.Travelled - anchor.Travelled).CompareTo(Math.Abs(b.Travelled - anchor.Travelled));
                if (c != 0) return c;
                c = Point2.Distance(a.Position, anchor.Position).CompareTo(Point2.Distance(b.Position, anchor.Position));
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });
            for (int i = 0; i < others.Count && candidates.Count < 3; i++) candidates.Add(others[i]);

            EnemyUnit best = anchor;
            int bestHits = -1;
            float bestScore = float.MinValue;
            float halfW = width * .5f;
            for (int i = 0; i < candidates.Count; i++)
            {
                var cand = candidates[i];
                float dx = cand.Position.X - start.X, dy = cand.Position.Y - start.Y;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                if (len < 1f) continue;
                Point2 rayDir = new Point2(dx / len, dy / len);
                Point2 end = EndlessClamp(new Point2(cand.Position.X + rayDir.X * reach, cand.Position.Y + rayDir.Y * reach));
                int hits = 0;
                foreach (var e in Enemies)
                {
                    if (!CanAim(e)) continue;
                    if (EndlessDistLine(e.Position, start, end) <= halfW) hits++;
                }
                float fScore = FrontScore(cand);
                if (hits > bestHits || (hits == bestHits && (fScore > bestScore || (fScore == bestScore && cand.Id < best.Id))))
                {
                    bestHits = hits;
                    bestScore = fScore;
                    best = cand;
                }
            }
            return best;
        }

        // 陆逊宿主死亡（含同帧/非直杀移除）：仅按剩余跳数从死亡处寻找下一目标一次。
        private bool HandleLuXunSeedDeath(int enemyId, EndlessSeed seed, Point2 deathPos)
        {
            if (seed == null || !luXunHandledDeadSeeds.Add(enemyId)) return false;
            if (seed.Stacks >= 3 && Aw(12) == 2)
            {
                AddCircle(12, "blast", "夷陵伏火", deathPos, 130, seed.Power, .02f, .14f);
                var second = AddCircle(12, "blast", "夷陵伏火", deathPos, 130, seed.Power, .26f, .14f);
                if (V13RouteActive(12, 2)) { second.TargetEnemyId = enemyId; second.Phase = "luxun_second"; }
                return true;
            }
            int maxJumps = 4 + EC(12, 3);
            if (seed.NoSplit) return false;
            if (seed.Jumps < maxJumps)
            {
                endlessSeedJumps.Add(new EndlessSeedJump
                {
                    Seed = seed,
                    At = deathPos,
                    When = Time + Math.Max(.08f, Growth(12, 1))
                });
                return true;
            }
            if (EC(12, 8) > 0)
            {
                AddCircle(12, "blast", "焚阵", deathPos, 118, seed.Power * .7f, .02f, .14f);
                return true;
            }
            return false;
        }

        // 供招募预览 UI 与领域校验共用：非固定射程英雄绝不画假圈。
        public EndlessHeroPreviewInfo GetEndlessHeroPreview(int h, int physicalSeat)
        {
            if (h < 0 || h >= EndlessRoster.MaxPool) return null;
            int seat = Math.Max(0, Math.Min(EndlessRoster.MaxSeats - 1, physicalSeat));
            Point2 post = endlessPosts[seat];
            var info = new EndlessHeroPreviewInfo
            {
                HeroId = h,
                PhysicalSeat = seat,
                Post = post,
                HasFixedRange = false,
                Kind = EndlessRangeKind.Global
            };
            switch (h)
            {
                case 7: // 典韦：固定近战圈
                    info.Kind = EndlessRangeKind.Circle;
                    info.HasFixedRange = true;
                    info.StartRadius = Growth(7, 0);
                    info.EffectRadius = EC(7, 4) > 0 ? info.StartRadius * 1.36f : info.StartRadius * (Aw(7) == 1 ? 1.15f : 1f);
                    info.RangeLabel = "近战圈 " + (int)Math.Round(info.StartRadius);
                    break;
                case 6: // 张辽：固定斥候半径
                    info.Kind = EndlessRangeKind.Circle;
                    info.HasFixedRange = true;
                    info.StartRadius = Growth(6, 0);
                    info.EffectRadius = 140 + 25 * EC(6, 0);
                    info.RangeLabel = "斥候圈 " + (int)Math.Round(info.StartRadius);
                    break;
                case 5: // 黄忠：从将位出发的射程方向（普通箭）+ 全路满弓
                    info.Kind = EndlessRangeKind.Line;
                    info.HasFixedRange = true;
                    info.StartRadius = Growth(5, 2);
                    info.EffectRadius = info.StartRadius + 260;
                    info.RangeLabel = "重箭射程 " + (int)Math.Round(info.StartRadius) + " / 满弓全路";
                    break;
                case 8: // 夏侯惇：道路警戒线
                    info.Kind = EndlessRangeKind.WarningLine;
                    info.HasFixedRange = false;
                    info.WarningLineTravel = 370f - 14f * EC(8, 0);
                    info.RangeLabel = "警戒线里程 " + (int)Math.Round(info.WarningLineTravel);
                    break;
                case 11: // 孙策：从将位冲锋
                    info.Kind = EndlessRangeKind.Line;
                    info.HasFixedRange = false;
                    info.EffectRadius = Growth(11, 0);
                    info.RangeLabel = "沿线冲阵 " + (int)Math.Round(info.EffectRadius);
                    break;
                case 13: // 甘宁：跳袭距离
                    info.Kind = EndlessRangeKind.Global;
                    info.HasFixedRange = false;
                    info.EffectRadius = Growth(13, 0);
                    info.RangeLabel = "全图寻敌 · 跳距 " + (int)Math.Round(info.EffectRadius);
                    break;
                default: // 全图/沿路索敌武将：不画假圈
                    info.Kind = EndlessRangeKind.Global;
                    info.HasFixedRange = false;
                    info.RangeLabel = "全图/沿路索敌（无固定射程圈）";
                    break;
            }
            // 计算该席位实际可覆盖的古道路段比例（供预览文字显示）。
            if (level != null && level.Routes != null && level.Routes.Count > 0)
            {
                var route = level.Routes[0];
                float totalLen = 0f;
                for (int i = 1; i < route.Points.Count; i++)
                    totalLen += Point2.Distance(route.Points[i - 1], route.Points[i]);
                if (info.HasFixedRange && info.Kind == EndlessRangeKind.Circle)
                {
                    int samples = 60, hit = 0;
                    for (int s = 0; s < samples; s++)
                    {
                        Point2 rp = RoutePositionAt(route, totalLen * s / Math.Max(1, samples - 1));
                        if (Point2.Distance(post, rp) <= info.StartRadius) hit++;
                    }
                    int pct = (int)Math.Round(hit * 100.0 / samples);
                    info.CoverageSummary = pct > 0 ? "可覆盖古道约 " + pct + "% 路段" : "该席位距古道较远，建议交换前排席位";
                }
                else if (info.Kind == EndlessRangeKind.WarningLine)
                    info.CoverageSummary = "敌军越过警戒线后触发蓄格反击，与站位无关";
                else if (info.Kind == EndlessRangeKind.Line)
                    info.CoverageSummary = "从该阵位沿瞄准方向贯穿敌群";
                else
                    info.CoverageSummary = "全图索敌落点，不受席位圈限制";
            }
            else info.CoverageSummary = info.RangeLabel;
            return info;
        }

        // 供预览叠加层在真实古道坐标上绘制警戒线与直线射程。
        public Point2 GetEndlessRoutePointAt(float travel)
        {
            if (level == null || level.Routes == null || level.Routes.Count == 0) return new Point2();
            return RoutePositionAt(level.Routes[0], travel);
        }

        public Point2 GetEndlessRouteTangentAt(float travel)
        {
            if (level == null || level.Routes == null || level.Routes.Count == 0) return new Point2(1f, 0f);
            var route = level.Routes[0];
            Point2 a = RoutePositionAt(route, Math.Max(0f, travel - 8f));
            Point2 b = RoutePositionAt(route, travel + 8f);
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return new Point2(1f, 0f);
            return new Point2(dx / len, dy / len);
        }

        public Point2 GetNearestRoadPoint(Point2 post)
        {
            if (level == null || level.Routes == null || level.Routes.Count == 0) return post;
            var pts = level.Routes[0].Points;
            if (pts == null || pts.Count == 0) return post;
            if (pts.Count == 1) return pts[0];
            Point2 best = pts[0];
            float bestDist = float.MaxValue;
            for (int i = 1; i < pts.Count; i++)
            {
                Point2 a = pts[i - 1], b = pts[i];
                float dx = b.X - a.X, dy = b.Y - a.Y;
                float lenSq = dx * dx + dy * dy;
                float t = lenSq > 0.0001f ? ((post.X - a.X) * dx + (post.Y - a.Y) * dy) / lenSq : 0f;
                if (t < 0f) t = 0f;
                else if (t > 1f) t = 1f;
                Point2 proj = new Point2(a.X + dx * t, a.Y + dy * t);
                float d = Point2.Distance(post, proj);
                if (d < bestDist) { bestDist = d; best = proj; }
            }
            return best;
        }
    }
}
