using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 无尽演武 V1.0：十五将、五席、专属招式与成长均在本分部结算；旧三将 Trio 分部保持原样。
    public sealed partial class BattleSession
    {
        public EndlessDraft Endless { get; private set; }
        private static readonly Point2[] endlessPosts = { new Point2(734, 399), new Point2(1240, 405), new Point2(916, 655), new Point2(556, 612), new Point2(1390, 612) };
        private Point2[] sessionPosts = endlessPosts;
        public bool IsDiexia { get; private set; }

        public Point2 PostPosition(int seat)
        {
            return sessionPosts[Math.Max(0, Math.Min(sessionPosts.Length - 1, seat))];
        }

        // 叠峡原画 1870 × 841，横向居中铺至 2400 × 1080，两翼各出血 240。
        private static Point2 Ford(int x, int y)
        {
            return new Point2(x * (2400f / 1870f) - 240f, y * (1080f / 841f));
        }

        // 在关卡副本上建路。正式新局、断点回放和独立演练共用同一条路与五座阵台。
        private static void BuildDiexiaRoad(GameDatabase db, LevelDefinition copy)
        {
            var source = db.FindLevel("huangjin");
            if (copy == null || copy == source || copy.Id != "huangjin" || copy.Routes.Count != 1 ||
                copy.Routes[0].Id != "u_road" || copy.Routes[0] == source.Routes[0])
                throw new ArgumentException("叠峡需要黄巾单路副本");
            copy.Routes[0].Points = new List<Point2>
            {
                Ford(371, 123), Ford(382, 139), Ford(427, 151), Ford(451, 172), Ford(449, 191), Ford(430, 208),
                Ford(397, 228), Ford(382, 254), Ford(405, 274), Ford(430, 286), Ford(505, 303), Ford(571, 321),
                Ford(657, 351), Ford(730, 365), Ford(802, 354), Ford(866, 323), Ford(991, 284), Ford(1065, 278),
                Ford(1153, 277), Ford(1174, 242), Ford(1165, 197), Ford(1177, 163), Ford(1221, 140), Ford(1289, 128),
                Ford(1369, 127), Ford(1430, 135), Ford(1484, 154), Ford(1534, 187), Ford(1552, 230), Ford(1536, 289),
                Ford(1513, 326), Ford(1473, 365), Ford(1418, 393), Ford(1356, 414), Ford(1260, 425), Ford(1187, 420),
                Ford(1135, 411), Ford(1095, 413), Ford(1034, 426), Ford(950, 457), Ford(878, 483), Ford(714, 490),
                Ford(666, 479), Ford(605, 450), Ford(553, 428), Ford(496, 421), Ford(425, 429), Ford(366, 449),
                Ford(333, 484), Ford(332, 512), Ford(353, 547), Ford(388, 573), Ford(461, 586), Ford(547, 591),
                Ford(632, 605), Ford(717, 633), Ford(794, 651), Ford(887, 660), Ford(954, 655), Ford(988, 651),
                Ford(1053, 634), Ford(1148, 607), Ford(1215, 596), Ford(1274, 594), Ford(1326, 601), Ford(1390, 620),
                Ford(1435, 634), Ford(1477, 612)
            };
        }

        public static BattleSession CreateDiexia(GameDatabase db, LevelDefinition copy, int seed)
        {
            return CreateEndlessOnRoad(db, copy, seed, EndlessRoster.MaxPool, EndlessDraft.V2RulesVersion,
                EndlessDraft.V2CombatRevision, true);
        }

        public static BattleSession CreateDiexiaTrial(GameDatabase db, LevelDefinition copy, int seed)
        {
            var session = CreateDiexia(db, copy, seed);
            // 试玩提供五将齐备的开场。招募沿用战斗逻辑，补足每席的费用。
            foreach (int hero in new[] { 0, 1, 2, 3, 5 })
            {
                var draft = session.Endless;
                draft.Opening.Clear();
                draft.Opening.Add(hero);
                draft.Earn(draft.Price - draft.Funds);
                bool hired = draft.Roster.Count == 0 ? session.HireEndlessOpening(hero) : session.HireEndlessChoice(hero, draft.Roster.Count);
                if (!hired)
                    throw new InvalidOperationException("叠峡演练组队失败");
            }
            return session;
        }

        private readonly float[] readyEndless = new float[EndlessRoster.MaxPool];
        private readonly List<EndlessCommand> endlessJournal = new List<EndlessCommand>();
        private bool EndlessReplaying;
        public bool AutoEndless { get { return Endless != null && Endless.RulesVersion >= 5; } }
        private bool LegacyEndlessRules { get { return Endless != null && Endless.RulesVersion < 2; } }
        // 版本 3 起启用本轮技能收尾与命中反馈所需的无尽规则；旧局仍按各自规则版本回放。
        private bool CloseoutRules { get { return Endless != null && Endless.RulesVersion >= 3; } }
        // 仅规则 6 的 RC3（CombatRevision=3）启用本轮战斗修正；RC2（CombatRevision=2）按旧行为回放与续打。
        private bool EndlessRc3Rules { get { return Endless != null && Endless.Rc3Rules; } }
        // 无标记规则 6 断点若 RC2/RC3 均通过且无法由同局上一断点消歧，默认按 RC3 续守并置位供主控记录。
        public bool EndlessCombatRevisionAmbiguous { get; private set; }
        // 命令头区分 RC1 与未带此标记的旧演武回放，不改旧存档字段。
        private const int EndlessRc1Header = 9;
        // 沿用命令头，1 为原路，2 为叠峡。旧客户端无法识别新头，避免误用原路续守。
        private const int OriginalRoad = 1, DiexiaRoad = 2;
        private bool endlessRc1;
        private Point2? endlessFocus;
        private int endlessFocusSeat = -1;
        public Point2? EndlessFocus { get { return endlessFocus; } }
        public int EndlessFocusSeat { get { return endlessFocusSeat; } }

        public bool SetEndlessFocus(Point2 position, int seat)
        {
            if (AutoEndless || Endless == null || State != BattleState.Running || PendingBlock() ||
                seat < -1 || seat >= Endless.Roster.Count ||
                !(position.X >= 0 && position.X <= 1920 && position.Y >= 118 && position.Y <= 900)) return false;
            int x = (int)Math.Round(position.X), y = (int)Math.Round(position.Y);
            if (endlessFocus.HasValue && endlessFocus.Value.X == x && endlessFocus.Value.Y == y && endlessFocusSeat == seat)
                return true;
            endlessFocus = new Point2(x, y); endlessFocusSeat = seat;
            LogEndlessCommand(6, x | (y << 11) | ((seat + 1) << 22));
            return true;
        }

        public void ClearEndlessFocus(bool released)
        {
            if (Endless == null || !endlessFocus.HasValue) return;
            Point2 at = endlessFocus.Value;
            int seat = endlessFocusSeat;
            endlessFocus = null; endlessFocusSeat = -1; zhangFeiHoldAt = 0f;
            LogEndlessCommand(released ? 7 : 8, 0);
            if (!released || !endlessRc1 || State != BattleState.Running || seat < 0 || seat >= Endless.Roster.Count) return;
            int h = Endless.Roster[seat];
            if (h == 10)
            {
                foreach (var host in Enemies.ToArray())
                {
                    EndlessFrost frost;
                    if (host.Health > 0 && Point2.Distance(host.Position, at) <= 135 + 20 * EC(10, 0)
                        && endlessFrost.TryGetValue(host.Id, out frost) && frost.Frozen)
                        ShatterEndlessFrost(host, frost, false);
                }
            }
            if (h == 12 && Aw(12) == 2)
            {
                var detonate = new List<int>();
                foreach (var pair in endlessSeeds)
                {
                    if (pair.Value.Stacks < 3) continue;
                    var host = Enemies.Find(x => x.Id == pair.Key && x.Health > 0);
                    if (host != null && Point2.Distance(host.Position, at) <= 190f) detonate.Add(pair.Key);
                }
                foreach (int id in detonate) DetonateSeed(id, true);
            }
            // 其他选将的按住集火仍调整各自出招，不额外发出全队技能。
        }

        private Point2? EndlessAim(int h)
        {
            if (AutoEndless) return null;
            if (!endlessFocus.HasValue) return FocusPoint;
            return endlessFocusSeat < 0 || Endless.Roster[endlessFocusSeat] == h ? endlessFocus : null;
        }

        public EndlessCheckpoint LastCheckpoint { get; private set; }
        public sealed class EndlessZoneInfo { public int Id; public Point2 At; public float Radius, Start, End; public int Hero; }
        public int CheckpointSerial { get; private set; }
        private void LogEndlessCommand(int type, int arg)
        {
            if (!EndlessReplaying) endlessJournal.Add(new EndlessCommand { Time = Time, Type = type, Arg = arg });
        }
        public bool EndlessBuy(int id) { return EndlessBuy(id, Endless == null ? -1 : Endless.OfferSerial); }
        public bool EndlessBuy(int id, int offerSerial)
        {
            if (Endless == null || PendingBlock()) return false;
            if (!Endless.Buy(id, offerSerial)) return false;
            LogEndlessCommand(3, id); return true;
        }
        public bool EndlessRefresh()
        {
            if (Endless == null || PendingBlock()) return false;
            if (!Endless.Refresh()) return false;
            LogEndlessCommand(4, 0); return true;
        }
        public bool EndlessAwaken(int choice)
        {
            if (Endless == null || Endless.Pending < 0) return false;
            int heroId = Endless.Pending;
            if (!Endless.ChooseAwaken(choice)) return false;
            LogEndlessCommand(5, choice);
            if (V2Rules) OnV2Awakened(heroId, choice);
            if (IsV2Rc7) Rc7OnAwakened();
            return true;
        }
        private bool PendingBlock() { return Endless.Pending >= 0; }
        // ---------- 仅供规则 4、5 的历史断点与命令重放 ----------
        // 只改自动选敌/落点优先顺序：不替换专属武技、不加永久数值、不翻倍血量、不抬高卡价。
        public const int DispatchCost = 300;
        public const int DispatchPrefBoss = 1, DispatchPrefHead = 2, DispatchPrefCrowd = 3;
        private bool resumedHistory;
#if UNITY_5_3_OR_NEWER
        private const bool dispatchEnabled = false;
#else
        // 旧版领域测试用反射构造付款前、跳过及成交后的历史断点。
        private bool dispatchEnabled = false;
#endif
        public bool EndlessDispatchEnabled
        {
            get { return (dispatchEnabled || EndlessReplaying) && HasDispatchHistory; }

        }
        private bool HasDispatchHistory { get { return Endless != null && (Endless.RulesVersion == 4 || Endless.RulesVersion == 5); } }
        private int dispatchWindow, dispatchSeat = -1, dispatchPref, dispatchUntilWave, dispatchSkipped, dispatchOpened, dispatchRetargets;
        public int DispatchWindow { get { return EndlessDispatchEnabled ? dispatchWindow : 0; } }
        public int DispatchSeat { get { return dispatchSeat; } }
        public int DispatchPref { get { return dispatchPref; } }
        public int DispatchUntilWave { get { return dispatchUntilWave; } }
        public int DispatchSkipped { get { return dispatchSkipped; } }
        public int DispatchRetargets { get { return dispatchRetargets; } }
        public bool DispatchOpen { get { return EndlessDispatchEnabled && dispatchWindow > 0; } }
        private bool EndlessAllMax()
        {
            if (Endless == null || Endless.Roster.Count < EndlessRoster.MaxSeats) return false;
            foreach (int h in Endless.Roster) if (Endless.HeroTotal(h) < EndlessRoster.MaxLevel) return false;
            return true;
        }
        // 规则 4、5 仍推演隐藏字段，供下次冷启严格校验。只在重放时接受历史命令。
        private void AdvanceDispatchWindow()
        {
            if (!HasDispatchHistory || State != BattleState.Running) return;
            if (CurrentWave <= 0 || CurrentWave % 6 != 0) return;
            // 未处理的旧机会随有效期一起结束，不能占用下一窗口。
            if (dispatchWindow < CurrentWave) dispatchWindow = 0;
            if (dispatchSeat >= 0 && dispatchUntilWave <= CurrentWave)
            { dispatchSeat = -1; dispatchPref = 0; dispatchUntilWave = 0; }
            if ((EndlessDispatchEnabled || resumedHistory) && dispatchWindow == 0 && dispatchSkipped != CurrentWave && dispatchOpened != CurrentWave && EndlessAllMax())
            { dispatchWindow = CurrentWave; dispatchOpened = CurrentWave; }
        }
        private bool LegacyDispatchBlocked(int seat, int pref)
        {
            if (!AutoEndless) return false;
            int h = Endless.Roster[seat];
            return h == 7 || h == 8 ||
                (pref == DispatchPrefHead && h != 6 && h != 11 && h != 14 && !(h == 0 && Aw(0) == 2)) ||
                (pref == DispatchPrefCrowd && h == 11);
        }
        public bool ApplyEndlessDispatch(int seat, int pref)
        {
            // 调度在弹层内成交，会话处于 Paused；只拒绝城破/胜利，不把暂停误判为非法交易。
            if (Endless == null || !EndlessDispatchEnabled || dispatchWindow <= 0 ||
                (State != BattleState.Running && State != BattleState.Paused)) return false;
            if (seat < 0 || seat >= Endless.Roster.Count || pref < DispatchPrefBoss || pref > DispatchPrefCrowd) return false;
            if (LegacyDispatchBlocked(seat, pref) || Endless.Funds < DispatchCost) return false;
            int window = dispatchWindow;
            Endless.Spend(DispatchCost);
            dispatchSeat = seat; dispatchPref = pref; dispatchUntilWave = window + 6;
            dispatchWindow = 0;
            LogEndlessCommand(10, seat | (pref << 4));
            // 选择立即进入安全断点：续守不会丢有效选择，也不会重复扣款。
            if (!EndlessReplaying) SaveEndlessCheckpoint();
            return true;
        }
        public bool SkipEndlessDispatch() { return SkipEndlessDispatch(dispatchWindow); }
        private bool SkipEndlessDispatch(int window)
        {
            if (!EndlessDispatchEnabled || dispatchWindow <= 0 || window != dispatchWindow ||
                (State != BattleState.Running && State != BattleState.Paused)) return false;
            dispatchSkipped = window; dispatchWindow = 0;
            LogEndlessCommand(11, window);
            if (!EndlessReplaying) SaveEndlessCheckpoint();
            return true;
        }
        // 手动集火优先；松开后只要未到下个敌将战结束，偏好继续有效。
        private int DispatchPrefOf(int h)
        {
            if (dispatchSeat < 0 || dispatchPref <= 0 || Endless == null) return 0;
            if (dispatchSeat >= Endless.Roster.Count || CurrentWave > dispatchUntilWave) return 0;
            return Endless.Roster[dispatchSeat] == h ? dispatchPref : 0;
        }
        private void SaveEndlessCheckpoint()
        {
            CheckpointSerial++;
            LastCheckpoint = new EndlessCheckpoint
            {
                Version = 1, Seed = Endless.Seed, PoolSize = Endless.PoolSize, DraftRules = Endless.RulesVersion, Wave = CurrentWave, Time = Time,
                CombatRevision = Endless.CombatRevision,
                ConfigVersion = Endless.ConfigVersion,
                SeatOrder = Endless.V13Rules ? (int[])Endless.SeatOrder.Clone() : null,
                SeatSwapUsed = Endless.V13Rules && Endless.SeatSwapUsed,
                RecruitSerial = Endless.V13Rules ? Endless.RecruitSerial : 0,
                Castle = CastleHealth, Funds = Endless.Funds, Kills = DefeatedCount, Serial = CheckpointSerial,
                Roster = Endless.Roster.ToArray(), Offers = Endless.Offers.ToArray(),
                Commands = endlessJournal.ToArray(),
                // 席位存 seat+1：0 恰好表示旧档缺省的无调度，与 -1 的内部无席位状态对应。
                DispatchWindow = dispatchWindow, DispatchSeat = dispatchSeat + 1, DispatchPref = dispatchPref,
                DispatchUntilWave = dispatchUntilWave, DispatchSkipped = dispatchSkipped,
                V2ShopTier = Endless.V2Rules && Endless.V2 != null ? Endless.V2.ShopTier : 0,
                V2FreeRefreshes = Endless.V2Rules && Endless.V2 != null ? Endless.V2.FreeRefreshes : 0,
                V2FocusHero = Endless.V2Rules && Endless.V2 != null ? Endless.V2.FocusHero : 0,
                V2LockedSlot = Endless.V2Rules && Endless.V2 != null ? Endless.V2.LockedSlot : 0,
                V2PityGold = Endless.V2Rules && Endless.V2 != null ? Endless.V2.PityGold : 0,
                V2PityRed = Endless.V2Rules && Endless.V2 != null ? Endless.V2.PityRed : 0,
                V2TotalBuys = Endless.V2Rules && Endless.V2 != null ? Endless.V2.TotalBuys : 0,
                V2MythicCycleMask = Endless.V2Rules && Endless.V2 != null ? Endless.V2.MythicCycleMask : 0,
                Rc7State = IsV2Rc7 ? CaptureRc7State() : null,
                OrderState = HasOrderSystem ? CaptureOrderState() : null
            };
        }
        private bool ApplyEndlessCommand(EndlessCommand cmd)
        {
            bool ok;
            if (AutoEndless && (cmd.Type == 2 || (cmd.Type >= 6 && cmd.Type <= 8))) return false;
            switch (cmd.Type)
            {
                case 1: ok = HireEndlessOpening(cmd.Arg); return ok;
                case 2: int h = Endless.HireNext(); if (h < 0 || h != cmd.Arg) return false; AddEndlessHero(h); return true;
                case 3: return EndlessBuy(cmd.Arg);
                case 4: return EndlessRefresh();
                case 5: return EndlessAwaken(cmd.Arg);
                case 6: return SetEndlessFocus(new Point2(cmd.Arg & 2047, (cmd.Arg >> 11) & 2047), (cmd.Arg >> 22) - 1);
                case 7: ClearEndlessFocus(true); return true;
                case 8: ClearEndlessFocus(false); return true;
                case 12: return HireEndlessChoice(cmd.Arg & 15, cmd.Arg >> 4);
                case SwapRecruitCommandType:
                {
                    if (!V13Rules) return false;
                    int sh, sbatch, sswap, sserial;
                    DecodeSwapRecruit(cmd.Arg, out sh, out sbatch, out sswap, out sserial);
                    if (EncodeSwapRecruit(sh, sbatch, sswap, sserial) != cmd.Arg) return false;
                    return HireEndlessChoiceWithSwap(sh, sbatch, sswap, sserial);
                }
                case 10: return ApplyEndlessDispatch(cmd.Arg & 15, cmd.Arg >> 4);
                case 11: return SkipEndlessDispatch(cmd.Arg);
                case 14: return V2Rules && SetEndlessV2FocusHero(cmd.Arg - 1);
                case 15: return V2Rules && ToggleEndlessV2Lock(cmd.Arg);
                case 16: return V2Rules && BuyEndlessV2Offer(cmd.Arg);
                case 17: return V2Rules && RefreshEndlessV2Offers();
                case Rc7CaptainCommand: return SetRc7Captain(cmd.Arg);
                case Rc7TeachingCommand: return ClaimRc7Teaching(cmd.Arg);
                case Rc7UpgradeCommand: return cmd.Arg >= 0 && cmd.Arg <= 1023 &&
                    ChooseRc7Upgrade(cmd.Arg & 3, ((cmd.Arg >> 2) & 15) - 1, ((cmd.Arg >> 6) & 15) - 1);
                case Rc7FocusCommand: return SetRc7FocusEnemy(cmd.Arg);
                case OrderVolleyCommand:
                case OrderReservedCaptureCommand:
                case OrderGuardCommand:
                case ContractSelectCommand:
                case FordEventCommand:
                    return ApplyOrderCommand(cmd);
                case EndlessRc1Header: return cmd.Time == 0 && cmd.Arg == (IsDiexia ? DiexiaRoad : OriginalRoad);
            }
            return false;
        }
        // 同种子连续运行与清波冷启使用同一固定步序列，验证两波候选、伤害、军功与城防一致。
        public static BattleSession ContinueEndless(GameDatabase db, LevelDefinition copy, EndlessCheckpoint cp)
        {
            return ContinueEndless(db, copy, cp, null);
        }
        // 纯领域调用方只需提供一份关卡副本。两次初始化的波表相同，动态状态各自归会话所有。
        public static BattleSession ContinueEndless(GameDatabase db, LevelDefinition copy, EndlessCheckpoint cp, EndlessCheckpoint previous)
        {
            return ContinueEndlessWithFactory(db, delegate { return copy; }, cp, previous);
        }
        // 实机续守按候选分别克隆关卡。同一轮回放顺便比对上一槽，最多重放两次。
        public static BattleSession ContinueEndlessWithFactory(GameDatabase db, Func<LevelDefinition> copyFactory, EndlessCheckpoint cp, EndlessCheckpoint previous)
        {
            bool hasHeader, match3, match2;
            int rules;
            if (db == null || copyFactory == null || !ValidateCheckpointHeader(cp, out hasHeader, out rules)) return null;
            if (rules != 6 || cp.CombatRevision != 0)
                return ReplayEndlessCandidate(db, copyFactory(), cp, hasHeader, rules, cp.CombatRevision, null, out match3);
            if (!IsSameRunEarlierCheckpoint(cp, previous)) previous = null;
            var s3 = ReplayEndlessCandidate(db, copyFactory(), cp, true, rules, EndlessDraft.CurrentCombatRevision, previous, out match3);
            var s2 = ReplayEndlessCandidate(db, copyFactory(), cp, true, rules, EndlessDraft.LegacyCombatRevision, previous, out match2);
            if (s3 == null) return s2;
            if (s2 == null) return s3;
            if (match2 != match3) return match2 ? s2 : s3;
            s3.EndlessCombatRevisionAmbiguous = true;
            return s3;
        }
        private static bool ValidateCheckpointHeader(EndlessCheckpoint cp, out bool hasRc1Header, out int draftRules)
        {
            hasRc1Header = false;
            draftRules = 0;
            if (cp == null || cp.Version != 1 || cp.Ended || cp.Roster == null || cp.Roster.Length == 0 ||
                cp.Roster.Length > EndlessRoster.MaxSeats || cp.PoolSize < 3 || cp.PoolSize > EndlessRoster.MaxPool ||
                float.IsNaN(cp.Time) || float.IsInfinity(cp.Time) || cp.Time < 0) return false;
            var header = cp.Commands != null && cp.Commands.Length > 0 ? cp.Commands[0] : null;
            hasRc1Header = header != null && header.Type == EndlessRc1Header;
            if (hasRc1Header && (header.Time != 0 || (header.Arg != OriginalRoad && header.Arg != DiexiaRoad))) return false;
            if (hasRc1Header && header.Arg == DiexiaRoad && (cp.DraftRules != EndlessDraft.V2RulesVersion ||
                cp.CombatRevision < EndlessDraft.V2CombatRevisionRc10 || cp.PoolSize != EndlessRoster.MaxPool)) return false;
            // 旧 RC1 断点没有抽将规则版本，按原顺序回放；DraftRules 同时标记旧局战斗规则版本，续守沿用原值。
            if (cp.DraftRules > EndlessDraft.V2RulesVersion || cp.DraftRules < 0 || (cp.DraftRules >= 5 && (!hasRc1Header || cp.Offers == null))) return false;
            draftRules = hasRc1Header && cp.DraftRules > 0 ? cp.DraftRules : 1;
            if (draftRules == EndlessDraft.V2RulesVersion)
            {
                if (!EndlessDraft.IsValidCombatRevision(EndlessDraft.V2RulesVersion, cp.CombatRevision)) return false;
                string expectedConfig = EndlessDraft.ConfigVersionFor(EndlessDraft.V2RulesVersion, cp.CombatRevision);
                if (string.IsNullOrEmpty(cp.ConfigVersion) || cp.ConfigVersion != expectedConfig) return false;
                if (cp.V2ShopTier < 1 || cp.V2ShopTier > 5) return false;
                if (cp.V2FreeRefreshes < 0 || cp.V2FreeRefreshes > EndlessV2Defs.MaxFreeRefreshes) return false;
                if (cp.V2FocusHero < -1 || cp.V2FocusHero >= EndlessRoster.MaxPool) return false;
                if (cp.V2LockedSlot < -1 || cp.V2LockedSlot > 2) return false;
                if (cp.V2PityGold < 0 || cp.V2PityRed < 0 || cp.V2TotalBuys < 0) return false;
                if (cp.V2MythicCycleMask < 0 || cp.V2MythicCycleMask >= (1 << EndlessRoster.MaxPool)) return false;
                if (cp.CombatRevision >= EndlessDraft.V2CombatRevisionRc7 && cp.Rc7State == null) return false;
                if (cp.CombatRevision >= EndlessDraft.V2CombatRevisionRc11 && cp.OrderState == null) return false;
            }
            else if (draftRules == EndlessDraft.V13RulesVersion)
            {
                if (!EndlessDraft.IsValidCombatRevision(EndlessDraft.V13RulesVersion, cp.CombatRevision)) return false;
                string expectedConfig = EndlessDraft.ConfigVersionFor(EndlessDraft.V13RulesVersion, cp.CombatRevision);
                if (string.IsNullOrEmpty(cp.ConfigVersion) || cp.ConfigVersion != expectedConfig) return false;
                if (cp.SeatOrder == null || cp.SeatOrder.Length != EndlessRoster.MaxSeats || !EndlessDraft.ValidateSeatOrder(cp.Roster, cp.SeatOrder)) return false;
                if (cp.RecruitSerial <= 0) return false;
            }
            else if (draftRules == 6)
            {
                if (cp.CombatRevision != 0 && !EndlessDraft.IsValidCombatRevision(6, cp.CombatRevision)) return false;
            }
            else if (cp.CombatRevision != 0)
            {
                return false;
            }
            return true;
        }
        private static bool IsSameRunEarlierCheckpoint(EndlessCheckpoint current, EndlessCheckpoint previous)
        {
            bool prevHasRc1;
            int prevRules;
            if (!ValidateCheckpointHeader(previous, out prevHasRc1, out prevRules)) return false;
            if (prevRules != 6 || previous.Seed != current.Seed || previous.PoolSize != current.PoolSize ||
                previous.DraftRules != current.DraftRules) return false;
            if (previous.Wave >= current.Wave || previous.Time >= current.Time) return false;
            if (previous.Serial > 0 && current.Serial > 0 && previous.Serial >= current.Serial) return false;
            if (previous.Roster.Length > current.Roster.Length || previous.Kills > current.Kills) return false;
            for (int i = 0; i < previous.Roster.Length; i++)
                if (previous.Roster[i] != current.Roster[i]) return false;
            int prevCmdCount = previous.Commands != null ? previous.Commands.Length : 0;
            int curCmdCount = current.Commands != null ? current.Commands.Length : 0;
            if (prevCmdCount > curCmdCount) return false;
            for (int i = 0; i < prevCmdCount; i++)
            {
                var a = previous.Commands[i];
                var b = current.Commands[i];
                if (a == null || b == null || a.Type != b.Type || a.Arg != b.Arg || Math.Abs(a.Time - b.Time) > 0.0002f)
                    return false;
            }
            return true;
        }
        // 上一槽必须恰好落在同一串指令的清波点。只观察已发生的清波，不为上一槽额外推进时间。
        private static BattleSession ReplayEndlessCandidate(GameDatabase db, LevelDefinition copy, EndlessCheckpoint cp, bool hasRc1Header,
            int draftRules, int combatRevision, EndlessCheckpoint previous, out bool matchedPrevious)
        {
            matchedPrevious = false;
            if (copy == null) return null;
            bool diexia = hasRc1Header && cp.Commands[0].Arg == DiexiaRoad;
            var s = CreateEndlessOnRoad(db, copy, cp.Seed, cp.PoolSize, draftRules, combatRevision, diexia);
            s.EndlessReplaying = true;
            s.endlessJournal.Clear();
            s.endlessRc1 = hasRc1Header;
            s.Start();
            var commands = cp.Commands ?? new EndlessCommand[0];
            for (int index = 0; index <= commands.Length; index++)
            {
                bool atEnd = index == commands.Length;
                var cmd = atEnd ? null : commands[index];
                if (!atEnd && (cmd == null || (cmd.Type == EndlessRc1Header && index != 0) ||
                    !(cmd.Time >= s.Time - .0002f && cmd.Time <= cp.Time + .0002f))) return null;
                float until = atEnd ? cp.Time : cmd.Time;
                int guard = 0;
                while (s.Time + (atEnd ? .0002f : .0001f) < until && s.State == BattleState.Running && guard++ < 200000)
                {
                    if (s.Rc7BlocksNextStep()) return null;
                    s.Tick(1f / 30f);
                    if (previous != null && index == previous.Commands.Length && s.LastCheckpoint != null &&
                        s.LastCheckpoint.Wave == previous.Wave && s.LastCheckpoint.Time == s.Time &&
                        (previous.CombatRevision == 0 || previous.CombatRevision == combatRevision))
                        matchedPrevious = s.MatchesEndlessCheckpoint(previous);
                }
                if (s.State != BattleState.Running || Math.Abs(s.Time - until) > .02f) return null;
                if (atEnd) break;
                if (!s.ApplyEndlessCommand(cmd)) return null;
                s.DrainEvents();
            }
            if (draftRules >= 6 && (s.LastCheckpoint == null || s.LastCheckpoint.Time != s.Time ||
                s.LastCheckpoint.Wave != cp.Wave || (cp.Serial != 0 && cp.Serial != s.CheckpointSerial))) return null;
            if (!s.MatchesEndlessCheckpoint(cp)) return null;
            s.DrainEvents();
            s.EndlessReplaying = false;
            s.resumedHistory = s.HasDispatchHistory;
            s.endlessJournal.AddRange(cp.Commands ?? new EndlessCommand[0]);
            s.CheckpointSerial = cp.Serial > 0 ? cp.Serial : s.CheckpointSerial;
            // 冷启不继承设备上的按住手势；取消指令仍记录，保证再续守可回放。
            s.ClearEndlessFocus(false);
            s.LastCheckpoint = cp;
            return s;
        }
        private bool MatchesEndlessCheckpoint(EndlessCheckpoint cp)
        {
            if (CastleHealth != cp.Castle || CurrentWave != cp.Wave || Math.Abs(Time - cp.Time) > .02f ||
                DefeatedCount != cp.Kills || Endless.Funds != cp.Funds || Endless.Roster.Count != cp.Roster.Length) return false;
            for (int i = 0; i < cp.Roster.Length; i++) if (Endless.Roster[i] != cp.Roster[i]) return false;
            if (cp.Offers != null)
            {
                if (Endless.Offers.Count != cp.Offers.Length) return false;
                for (int i = 0; i < cp.Offers.Length; i++) if (Endless.Offers[i] != cp.Offers[i]) return false;
            }
            if (Endless.V2Rules && Endless.V2 != null)
            {
                if (cp.CombatRevision != Endless.CombatRevision) return false;
                if (string.IsNullOrEmpty(cp.ConfigVersion) || cp.ConfigVersion != Endless.ConfigVersion) return false;
                if (cp.V2ShopTier != Endless.V2.ShopTier ||
                    cp.V2FreeRefreshes != Endless.V2.FreeRefreshes ||
                    cp.V2FocusHero != Endless.V2.FocusHero ||
                    cp.V2LockedSlot != Endless.V2.LockedSlot ||
                    cp.V2PityGold != Endless.V2.PityGold ||
                    cp.V2PityRed != Endless.V2.PityRed ||
                    cp.V2TotalBuys != Endless.V2.TotalBuys ||
                    cp.V2MythicCycleMask != Endless.V2.MythicCycleMask) return false;
                if (IsV2Rc7)
                {
                    int[] state = CaptureRc7State();
                    if (cp.Rc7State == null || state.Length != cp.Rc7State.Length) return false;
                    for (int i = 0; i < state.Length; i++) if (state[i] != cp.Rc7State[i]) return false;
                }
                if (IsV2Rc11)
                {
                    int[] oState = CaptureOrderState();
                    if (cp.OrderState == null || oState.Length != cp.OrderState.Length) return false;
                    for (int i = 0; i < oState.Length; i++) if (oState[i] != cp.OrderState[i]) return false;
                }
            }
            // 规则 7 额外校验物理席位映射、换位状态与候选批次。
            if (Endless.V13Rules)
            {
                if (cp.CombatRevision != Endless.CombatRevision) return false;
                if (string.IsNullOrEmpty(cp.ConfigVersion) || cp.ConfigVersion != Endless.ConfigVersion) return false;
                if (cp.SeatSwapUsed != Endless.SeatSwapUsed) return false;
                if (cp.RecruitSerial <= 0 || cp.RecruitSerial != Endless.RecruitSerial) return false;
                if (cp.SeatOrder == null || cp.SeatOrder.Length != Endless.SeatOrder.Length) return false;
                for (int i = 0; i < cp.SeatOrder.Length; i++) if (cp.SeatOrder[i] != Endless.SeatOrder[i]) return false;
            }
            // 隐藏的调度状态也必须一致，避免重开已跳过的机会或重复付款。
            return cp.DispatchWindow == dispatchWindow && cp.DispatchSeat == dispatchSeat + 1 && cp.DispatchPref == dispatchPref &&
                cp.DispatchUntilWave == dispatchUntilWave && cp.DispatchSkipped == dispatchSkipped;
        }
        public readonly int[] EndlessKills = new int[EndlessRoster.MaxPool];
        public readonly double[] EndlessDamage = new double[EndlessRoster.MaxPool];
        public readonly int[] EndlessCasts = new int[EndlessRoster.MaxPool];
        private readonly HashSet<int> endlessKilled = new HashSet<int>();
        private readonly HashSet<int> endlessDragonShocks = new HashSet<int>();
        private readonly List<EndlessAction> endlessActions = new List<EndlessAction>();
        private sealed class EndlessAction
        {
            public int Hero, Sequence, Kills, TargetEnemyId, MaxHits, Chain, Extra, RootSequence, RootKills, RootNewHits;
            public string ActionKey;
            public int ActionRoot, ZoneId;
            public int Segment;
            public string Phase;
            public float RootPower, RootRadius;
            public Point2 RootAt;
            public bool Charged, NoWarn, Marked, Proc, MainHand, Chased, FixedCenter, FlagRider, Elite;
            public HashSet<int> Shared, Visited, PrimaryTargets;
            public Dictionary<int, int> SharedCounts;
            public RouteDefinition SweepRoute;
            public float SweepFrom, SweepTo;
            public bool UseSweep;
            public Point2 LastHit;
            public string Kind, Label;
            public Point2 From, To;
            public float Start, End, Width, Radius, Power;
            public bool Announced, Done;
            public HashSet<int> Hit = new HashSet<int>();
        }
        private sealed class EndlessFire
        {
            public int Id;
            public Point2 At; public float Radius, Start, End, Power, NextPulse; public int Hero;
        }
        private sealed class EndlessShadow
        {
            public int Hero, EnemyId; public Point2 At; public float End, Base, Recorded; public bool Sub, Splash, Transferred, Weighted, Coalition, GoldenAllyUsed;
            public HashSet<int> Sources;
        }
        private sealed class EndlessFrost
        {
            public int Stacks; public float LastHit, FreezeEnd; public bool Frozen, Cracked, Natural, NoWind;
        }
        private sealed class EndlessFrostField
        {
            public Point2 At; public float Radius, End, Next;
        }
        private sealed class EndlessSeed
        {
            public int Hero, EnemyId, Jumps, Stacks; public float End, NextTick, Power, DetonateAt; public bool NoSplit; public Point2 At;
            public List<Point2> Trail;
        }
        private sealed class EndlessSeedJump
        {
            public EndlessSeed Seed; public Point2 At; public float When;
        }
        private sealed class EndlessBombSign
        {
            public Point2 At; public float End, Radius, Power;
        }
        private sealed class EndlessBombMark
        {
            public Point2 At; public float End, Radius;
        }
        private readonly List<EndlessFire> endlessFires = new List<EndlessFire>();
        private readonly List<EndlessShadow> endlessShadows = new List<EndlessShadow>();
        private readonly Dictionary<int, EndlessFrost> endlessFrost = new Dictionary<int, EndlessFrost>();
        private readonly List<EndlessFrostField> endlessFrostFields = new List<EndlessFrostField>();
        private readonly Dictionary<int, EndlessSeed> endlessSeeds = new Dictionary<int, EndlessSeed>();
        private readonly List<EndlessSeedJump> endlessSeedJumps = new List<EndlessSeedJump>();
        private readonly List<EndlessBombSign> endlessBombSigns = new List<EndlessBombSign>();
        private readonly List<EndlessBombMark> endlessBombMarks = new List<EndlessBombMark>();
        // 当前无尽动作的命中上下文，仅用于给通用 hit/kill 事件补来源证据，不参与结算。
        private int endlessCtxRoot, endlessCtxSegment, endlessCtxSequence;
        private int endlessCtxActionRoot, endlessCtxZone, endlessZoneSeq;
        private string endlessCtxKey, endlessCtxTag;
        private string endlessCtxPhase;
        private float endlessCtxDirX, endlessCtxDirY;
        private readonly Dictionary<int, HashSet<int>> zhaoMarks = new Dictionary<int, HashSet<int>>();
        private readonly HashSet<int> zhaoFreeTurns = new HashSet<int>();
        private readonly HashSet<int> xiahouSeen = new HashSet<int>();
        private readonly Dictionary<int, float> ganBells = new Dictionary<int, float>();
        private float zhangFeiRage, zhangFeiHoldAt, dianTimer, xiahouShieldUntil, endlessBurnAt;
        private int dianStacks, dianMainHits, dianGateTarget, dianGateHits, xiahouCharges, xiahouMarkId, xiahouSlamMarkId, xiahouSlamHitMask, huangShots, zhangLiaoExtra, zhangLiaoNoWarn, endlessDepth;
        private bool xiLiangFlag, zhangLiaoRotated, ganAwPaid;
        private int ganAwCharge, dragonCharge;
        // 由重放自然还原，避免在断点中重复累计。
        public int GuanChains { get; private set; }
        public int GuanShocks { get; private set; }
        public int SunCarried { get; private set; }
        public int SunImpacts { get; private set; }
        private static readonly string[] SpecialtyTag = { "cut", "return", "fire", "roar", "charge", "volley", "fan", "spin", "counter", "shadowburst", "shatter", "rush", "fire", "leap", "blast" };
        public readonly int[] SpecialtyHits = new int[EndlessRoster.MaxPool];
        public readonly int[] EndlessHits = new int[EndlessRoster.MaxPool];
        private int endlessSeq;
        private bool xiahouShieldUsed;

        // 第四版起仅对实际命中者挂咬定，并启用临阵调度。旧局由断点携带原规则版本。
        public static BattleSession CreateEndless(GameDatabase db, LevelDefinition copy, int seed, int poolSize = EndlessRoster.MaxPool, int draftRules = 6)
        {
            if (draftRules < 0 || draftRules > EndlessDraft.V2RulesVersion) throw new ArgumentOutOfRangeException("draftRules");
            int effectiveRules = draftRules == 0 ? 1 : draftRules;
            int combatRevision = EndlessDraft.DefaultCombatRevision(effectiveRules);
            return CreateEndlessWithRevision(db, copy, seed, poolSize, effectiveRules, combatRevision);
        }
        private static BattleSession CreateEndlessWithRevision(GameDatabase db, LevelDefinition copy, int seed, int poolSize, int draftRules, int combatRevision)
        {
            return CreateEndlessOnRoad(db, copy, seed, poolSize, draftRules, combatRevision, false);
        }

        private static BattleSession CreateEndlessOnRoad(GameDatabase db, LevelDefinition copy, int seed, int poolSize, int draftRules, int combatRevision, bool diexia)
        {
            if (copy == db.FindLevel("huangjin")) throw new ArgumentException("需要关卡副本");
            if (diexia) BuildDiexiaRoad(db, copy);
            BuildDrill(copy); copy.TacticDraft.Enabled = false;
            string[] baseRoster = { "guan_yu", "zhao_yun", "zhou_yu", "zhang_fei", "ma_chao" };
            var s = new BattleSession(db, copy, baseRoster);
            s.Endless = new EndlessDraft(seed, poolSize, draftRules, combatRevision);
            s.Rc7SpecialWavesEnabled = s.IsV2Rc7;
            if (s.IsV2Rc11) s.InitOrderSystem();
            if (draftRules == EndlessDraft.V13RulesVersion) s.V13Config = EndlessV13Config.ForRevision(combatRevision);
            if (draftRules == EndlessDraft.V2RulesVersion) copy.WavePacing.CountdownSeconds = EndlessV2Defs.WaveRestSeconds;
            s.endlessRc1 = true;
            s.IsDiexia = diexia;
            if (diexia) s.sessionPosts = new[] { Ford(729, 226), Ford(540, 244), Ford(1306, 241), Ford(599, 539), Ford(1184, 546) };
            s.LogEndlessCommand(EndlessRc1Header, diexia ? DiexiaRoad : OriginalRoad);
            s.IsDrill = true;
            return s;
        }
        public bool HireEndlessOpening(int h)
        {
            if (Endless == null || State == BattleState.Defeat || !Endless.HireOpening(h)) return false;
            AddEndlessHero(h);
            LogEndlessCommand(1, h);
            return true;
        }
        public bool HireEndlessChoice(int h, int batch)
        {
            if (!AutoEndless || batch < 1 || State == BattleState.Defeat || !Endless.HireChoice(h, batch)) return false;
            AddEndlessHero(h);
            LogEndlessCommand(12, batch * 16 + h);
            return true;
        }
        public bool HireEndlessNext()
        {
            if (Endless == null || State == BattleState.Defeat) return false;
            int h = Endless.HireNext();
            if (h < 0) return false;
            AddEndlessHero(h);
            LogEndlessCommand(2, h);
            return true;
        }
        // 存档读档与确定性测试：重建全场英雄与席位，保留草稿状态。
        public bool RestoreEndlessDraft(EndlessDraft draft)
        {
            if (Endless == null || State != BattleState.Preparation || draft == null || draft.Roster.Count == 0 || draft.Roster.Count > EndlessRoster.MaxSeats) return false;
            Endless = draft; Heroes.Clear();
            for (int i = 0; i < draft.Roster.Count; i++)
            {
                int h = draft.Roster[i];
                if (h < 0 || h >= draft.PoolSize) return false;
                Heroes.Add(new HeroUnit { Definition = database.FindHero(EndlessRoster.Get(h).Id), Position = PostPosition(draft.V13Rules ? draft.PhysicalSeatOf(h) : i), SlotId = (draft.V13Rules ? Math.Max(0, draft.PhysicalSeatOf(h)) : i) + 1 });
                readyEndless[h] = Time + .18f;
            }
            return true;
        }
        private void AddEndlessHero(int h)
        {
            int seat = Endless.V13Rules ? Math.Max(0, Endless.PhysicalSeatOf(h)) : Endless.Roster.Count - 1;
            Heroes.Add(new HeroUnit { Definition = database.FindHero(EndlessRoster.Get(h).Id), Position = PostPosition(seat), SlotId = seat + 1 });
            readyEndless[h] = Time + .18f;
        }
        private HeroUnit EndlessUnit(int h)
        {
            string id = EndlessRoster.Get(h).Id;
            for (int i = 0; i < Heroes.Count; i++) if (Heroes[i].Definition.Id == id) return Heroes[i];
            return null;
        }
        private float Growth(int h, int k)
        {
            return EndlessCardPreview.Value(h * 9 + k, EC(h, k), Aw(h));
        }
        private int EC(int h, int k) { return Endless == null ? 0 : Endless.CardLevel(h, k); }
        private int Aw(int h) { return Endless == null ? 0 : Endless.Awaken[h]; }
        private float EndlessScale(int h) { return 1f + (Endless.ShortTrack ? .245f : .055f) * Endless.HeroTotal(h); }
        private float BasePower(int h)
        {
            float mul = V13Rev2 && V13Config != null ? V13Config.GetHeroPowerScale(h) : 1f;
            return 66f * EndlessScale(h) * (Aw(h) > 0 ? 1.3f : 1f) * mul;
        }
        private void TuneEndlessWave(WaveDefinition wave)
        {
            if (Endless.V13Rules && V13Config != null && V13Config.EnableWaveThemes)
            {
                int displayWave = CurrentWave + 1;
                float growth = .0017f;
                if (displayWave > 18) growth = .0035f;
                foreach (var g in wave.Groups)
                {
                    float hp = .78f + Math.Min(.72f, displayWave * .05f) + growth * displayWave * displayWave;
                    if (displayWave > 18 && g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)) hp *= .78f;
                    if (displayWave > 18 && g.EnemyId == "elite") hp *= .86f;
                    float early = displayWave <= 6 ? .34f + .09f * displayWave : 1f;
                    g.HealthScale *= hp * early;
                    g.SpeedScale *= displayWave <= 6 ? .85f : .94f;
                }
                return;
            }
            float legacyGrowth = .0017f;
            if (CurrentWave > 18) legacyGrowth = .0035f;
            foreach (var g in wave.Groups)
            {
                float hp = .78f + Math.Min(.72f, CurrentWave * .05f) + legacyGrowth * CurrentWave * CurrentWave;
                if (CurrentWave > 18 && g.EnemyId.StartsWith("boss_", StringComparison.Ordinal)) hp *= .78f;
                if (CurrentWave > 18 && g.EnemyId == "elite") hp *= .86f;
                // 开局六波给单人主将留出成长窗口；共享 DrillWave 数值不被改写。
                float early = CurrentWave <= 6 ? .34f + .09f * CurrentWave : 1f;
                g.HealthScale *= hp * early;
                g.SpeedScale *= CurrentWave <= 6 ? .85f : .94f;
            }
        }
        private static Point2 EndlessAlong(Point2 a, Point2 b, float t) { return new Point2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
        private static Point2 EndlessClamp(Point2 p) { return new Point2(Math.Max(10f, Math.Min(1910f, p.X)), Math.Max(110f, Math.Min(910f, p.Y))); }
        private static float EndlessDistLine(Point2 p, Point2 a, Point2 b)
        {
            float x = b.X - a.X, y = b.Y - a.Y;
            float t = ((p.X - a.X) * x + (p.Y - a.Y) * y) / Math.Max(.001f, x * x + y * y);
            return Point2.Distance(p, EndlessAlong(a, b, Math.Min(1f, Math.Max(0f, t))));
        }
        private static float EndlessLineDepth(Point2 p, Point2 a, Point2 b)
        {
            float x = b.X - a.X, y = b.Y - a.Y;
            return ((p.X - a.X) * x + (p.Y - a.Y) * y) / Math.Max(.001f, (float)Math.Sqrt(x * x + y * y));
        }
        private Point2 RoutePoint(EnemyUnit like, float delta)
        {
            var scout = new EnemyUnit { Route = like.Route, RouteLength = like.RouteLength, Travelled = Math.Max(0, Math.Min(like.RouteLength * .97f, like.Travelled + delta)) };
            Place(scout); return scout.Position;
        }
        // 仅供移动表现插值，不向表现层暴露可写路径。
        public static float RouteDistanceOf(EnemyUnit enemy) { return enemy.Travelled; }
        public Point2 SoldierPositionAt(EnemyUnit enemy, float travel) { return RoutePositionAt(enemy.Route, travel); }

        private Point2 RoutePositionAt(RouteDefinition route, float travel)
        {
            if (route == null || route.Points == null || route.Points.Count == 0) return new Point2();
            float total = 0f;
            for (int i = 1; i < route.Points.Count; i++) total += Point2.Distance(route.Points[i - 1], route.Points[i]);
            travel = Math.Max(0f, Math.Min(total, travel));
            float remaining = travel;
            for (int i = 1; i < route.Points.Count; i++)
            {
                float len = Point2.Distance(route.Points[i - 1], route.Points[i]);
                if (remaining <= len && len > 0)
                {
                    float t = remaining / len;
                    return new Point2(route.Points[i - 1].X + (route.Points[i].X - route.Points[i - 1].X) * t,
                        route.Points[i - 1].Y + (route.Points[i].Y - route.Points[i - 1].Y) * t);
                }
                remaining -= len;
            }
            return route.Points[route.Points.Count - 1];
        }
        private float RouteTravelNear(EnemyUnit like, Point2 point)
        {
            if (like == null || like.Route == null || like.Route.Points == null || like.Route.Points.Count < 2) return like == null ? 0f : like.Travelled;
            var pts = like.Route.Points;
            float acc = 0f, bestTravel = 0f, best = float.MaxValue;
            for (int i = 1; i < pts.Count; i++)
            {
                float dx = pts[i].X - pts[i - 1].X, dy = pts[i].Y - pts[i - 1].Y;
                float len2 = dx * dx + dy * dy;
                float len = (float)Math.Sqrt(Math.Max(.001f, len2));
                float t = ((point.X - pts[i - 1].X) * dx + (point.Y - pts[i - 1].Y) * dy) / Math.Max(.001f, len2);
                t = Math.Max(0f, Math.Min(1f, t));
                float x = pts[i - 1].X + dx * t, y = pts[i - 1].Y + dy * t;
                float d = (float)Math.Sqrt((x - point.X) * (x - point.X) + (y - point.Y) * (y - point.Y));
                if (d < best) { best = d; bestTravel = acc + len * t; }
                acc += len;
            }
            return bestTravel;
        }
        private void PullToward(EnemyUnit e, Point2 center, float amount)
        {
            if (e == null || e.Health <= 0) return;
            float target = RouteTravelNear(e, center);
            if (Endless.ShortTrack) amount = Math.Min(amount, Math.Abs(target - e.Travelled));
            if (target > e.Travelled + 1f) ShiftEnemy(e, amount);
            else if (target < e.Travelled - 1f) ShiftEnemy(e, -amount);
        }
        private void ShiftEnemy(EnemyUnit e, float delta)
        {
            if (e == null || e.Health <= 0) return;
            if (e.Definition.IsBoss)
            {
                // 首领免位移，只保留缩短的减速，不把已越过警戒线的进度拉回。
                if (Math.Abs(delta) > .1f) EndlessSlow(e, .35f, .78f);
                return;
            }
            // 位移按道路里程回写：向前最多到 97%，向后才回退；原本已过线的敌人不被 90% 上限拉回。
            if (IsV2Rc6 && Rc6ResistsControl(e)) delta *= .55f;
            float next = e.Travelled + delta;
            if (delta > 0f) next = Math.Min(next, Math.Max(e.Travelled, e.RouteLength * .97f));
            e.Travelled = Math.Max(0f, next);
            Place(e);
        }
        private void EndlessSlow(EnemyUnit e, float dur, float factor)
        {
            if (e == null || e.Health <= 0) return;
            if (V2Rules && Endless != null && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc4)
            {
                dur = Math.Min(1.1f, dur);
                factor = Math.Max(0.70f, factor);
            }
            if (IsV2Rc6 && Rc6ResistsControl(e)) dur *= .6f;
            if (e.Definition.IsBoss) { dur *= .45f; factor = Math.Max(.72f, factor); }
            if (IsV2Rc7) Rc7ObserveControl(e, ref dur);
            if (Time < e.SlowUntil && e.SlowFactor < factor) return;
            e.SlowUntil = Math.Max(e.SlowUntil, Time + dur); e.SlowFactor = factor;
        }
        private void V2ApplyFreeze(EnemyUnit e, float dur, float factor)
        {
            if (e == null || e.Health <= 0) return;
            if (IsV2Rc6 && Rc6ResistsControl(e)) dur *= .6f;
            if (e.Definition.IsBoss) { dur *= 0.55f; factor = Math.Max(0.45f, factor); }
            if (IsV2Rc7) Rc7ObserveControl(e, ref dur);
            e.SlowUntil = Time + dur;
            e.SlowFactor = Math.Min(e.SlowFactor, factor);
        }
        private void EndlessStun(EnemyUnit e, float dur)
        {
            if (e == null || e.Health <= 0) return;
            if (e.Definition.IsBoss) { EndlessSlow(e, dur, .7f); return; }
            if (IsV2Rc6 && Rc6ResistsControl(e)) dur *= .6f;
            if (IsV2Rc7) Rc7ObserveControl(e, ref dur);
            e.StunUntil = Math.Max(e.StunUntil, Time + dur);
        }
        private void RecordShadows(int sourceHero, EnemyUnit e, float actual)
        {
            if (actual <= 0) return;
            for (int i = 0; i < endlessShadows.Count; i++)
            {
                var sh = endlessShadows[i];
                if (sh.EnemyId != e.Id || sh.End <= Time) continue;
                float weight = 1f;
                if (sh.Hero == 9)
                {
                    // 借刀只给首笔友方有效直伤加权，不能每笔都叠；结算不再另乘 1.1。
                    if (EC(9, 3) > 0 && sourceHero != 9 && !sh.Weighted) { weight += .25f; sh.Weighted = true; }
                    // 合谋按不同武将 ID 计；同一武将多段攻击不算合谋。
                    if (EC(9, 4) > 0)
                    {
                        if (sh.Sources == null) sh.Sources = new HashSet<int>();
                        sh.Sources.Add(sourceHero);
                        if (!sh.Coalition && sh.Sources.Count >= 2) { weight += .2f; sh.Coalition = true; }
                    }
                    if (Aw(9) == 1 && Time >= sh.End - 1f)
                    {
                        if (V13Rev2)
                        {
                            weight *= 2f;
                            if (V13RouteActive(9, 1) && sourceHero != 9 && !sh.GoldenAllyUsed)
                            { weight += .2f; sh.GoldenAllyUsed = true; }
                        }
                        else
                        {
                            if (V13RouteActive(9, 1) && sourceHero != 9)
                            {
                                if (!sh.GoldenAllyUsed) { weight += .2f; sh.GoldenAllyUsed = true; }
                            }
                            else weight *= 2f;
                        }
                    }
                }
                sh.Recorded += actual * weight;
            }
        }
        private void AttackEndless(EndlessAction a, int h, EnemyUnit e, float power, bool record, string tag)
        {
            int oldRoot = endlessCtxRoot, oldSegment = endlessCtxSegment, oldSequence = endlessCtxSequence;
            int oldActionRoot = endlessCtxActionRoot, oldZone = endlessCtxZone;
            string oldPhase = endlessCtxPhase, oldKey = endlessCtxKey;
            float oldDirX = endlessCtxDirX, oldDirY = endlessCtxDirY;
            endlessCtxRoot = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
            endlessCtxSegment = a.Segment; endlessCtxPhase = a.Phase ?? "impact"; endlessCtxSequence = a.Sequence;
            endlessCtxKey = string.IsNullOrEmpty(a.ActionKey) ? a.Kind : a.ActionKey;
            endlessCtxActionRoot = a.ActionRoot != 0 ? a.ActionRoot : endlessCtxRoot;
            endlessCtxZone = a.ZoneId;
            EndlessImpactDir(a, e, out endlessCtxDirX, out endlessCtxDirY);
            try { EndlessHit(h, e, power, record, tag); }
            finally
            {
                endlessCtxRoot = oldRoot; endlessCtxSegment = oldSegment; endlessCtxPhase = oldPhase; endlessCtxSequence = oldSequence;
                endlessCtxActionRoot = oldActionRoot; endlessCtxZone = oldZone; endlessCtxKey = oldKey;
                endlessCtxDirX = oldDirX; endlessCtxDirY = oldDirY;
            }
        }
        // F1 补修：受力向量来自真实攻击段。直线取 From→To（回程动作的 From/To 已交换），
        // 爆心取中心→受击者；零长度与持续火伤保持零向量，展示层只转换一次 Y 轴。
        private static void EndlessImpactDir(EndlessAction a, EnemyUnit e, out float dx, out float dy)
        {
            dx = 0f; dy = 0f;
            if (a == null || e == null) return;
            float vx, vy;
            if (a.Radius > 0f) { vx = e.Position.X - a.From.X; vy = e.Position.Y - a.From.Y; }
            else { vx = a.To.X - a.From.X; vy = a.To.Y - a.From.Y; }
            double len = Math.Sqrt((double)vx * vx + (double)vy * vy);
            if (len < 1e-3) return;
            dx = (float)(vx / len); dy = (float)(vy / len);
        }
        private void AddWeakEcho(Point2 at, float radius, float power, float delay, int root, int segment)
        {
            var weak = AddCircle(3, "echo", "回音", at, radius, power, delay, .16f);
            weak.Extra = 4; weak.RootSequence = root; weak.Segment = segment; weak.Phase = "weak";
        }
        private void EndlessHit(int h, EnemyUnit e, float power, bool record, string tag)
        {
            if (e == null || e.Health <= 0 || power <= 0) return;
            if (e.Definition.IsBoss) power *= 2.8f;
            HeroUnit owner = EndlessUnit(h);
            if (owner == null) return;
            float before = e.Health, realPower = power;
            if (tag == "fire" && e.Definition.IsBoss) realPower *= .85f;
            string oldTag = endlessCtxTag; endlessCtxTag = tag;
            try { Damage(owner, e, realPower, false, default(CombatDiagnosticSource), 0, false); }
            finally { endlessCtxTag = oldTag; }
            float actual = before - e.Health;
            if (actual <= 0) return;
            EndlessDamage[h] += actual;
            EndlessHits[h]++;
            if (tag == SpecialtyTag[h]) SpecialtyHits[h]++;
            if (record && tag != "shadow" && tag != "shadowburst" && tag != "bleed" && tag != "bloodsplash") RecordShadows(h, e, actual);
            // 血战：只有真正挂上撕伤后的撕伤跳数才向邻近敌军溅射，不给单人无条件增伤。
            if (h == 7 && tag == "bleed" && EC(7, 8) > 0)
            {
                int splash = 0;
                foreach (EnemyUnit other in Enemies.ToArray())
                {
                    if (splash >= 3 || other == e || other.Health <= 0 || Point2.Distance(other.Position, e.Position) > 105f) continue;
                    splash++;
                    EndlessHit(7, other, actual * .35f, true, "bloodsplash");
                }
            }
            if (e.Health <= 0 && endlessKilled.Add(e.Id))
            {
                EndlessKills[h]++;
                if (V13Rules) V13OnEnemyKilled(e.Definition);
                if (!inSynergyResolve) OnEndlessKill(h, e, tag);
            }
        }
        private void OnEndlessKill(int h, EnemyUnit e, string tag)
        {
            if (endlessDepth > 3) return;
            endlessDepth++;
            try
            {
                if (LegacyEndlessRules && h == 0 && Aw(0) == 2 && tag != "blast" && e != null)
                {
                    AddCircle(0, "blast", "刀气", e.Position, 130, BasePower(0) * .55f, .02f, .14f);
                    readyEndless[0] = Math.Max(Time + .2f, readyEndless[0] - .16f);
                }
                if (h == 6 && EC(6, 5) > 0) readyEndless[6] = Math.Min(readyEndless[6], Time + .35f);
                if (EC(6, 6) > 0 && e != null && e.Id == zhangLiaoExtra)
                {
                    if (!zhangLiaoRotated)
                    {
                        zhangLiaoRotated = true;
                        EnemyUnit next = EndlessTarget(6);
                        if (next != null && next.Id != e.Id)
                        {
                            zhangLiaoExtra = next.Id;
                            var moved = Emit("endless_flag", EndlessRoster.Get(6).Id, EndlessUnit(6).Position, next.Position, .6f, "移旗");
                            moved.TargetEnemyId = next.Id;
                        }
                        else zhangLiaoExtra = 0;
                    }
                    readyEndless[6] = Math.Min(readyEndless[6], Time + .45f);
                }
                else if (V13HeroFixes && EC(6, 6) == 0 && e != null && e.Id == zhangLiaoExtra && !zhangLiaoNoRotateReduced)
                {
                    zhangLiaoNoRotateReduced = true;
                    readyEndless[6] = Math.Max(Time, readyEndless[6] - .4f);
                }
                if (e != null)
                {
                    // 宿主倒下：该敌身上其余根的枪印立即回收，不冒充真实碎印。
                    ExpireZhaoMarkEnemy(e.Id);
                    for (int i = 0; i < endlessShadows.Count; i++)
                    {
                        var sh = endlessShadows[i];
                        if (sh.EnemyId != e.Id || sh.End <= Time) continue;
                        // 宿主死亡先记录死亡位置，未迁印时结算落在死亡处，不回到最初挂印坐标。
                        sh.At = e.Position;
                        if (EC(9, 7) > 0 && !sh.Transferred)
                        {
                            EnemyUnit next = NearestEnemy(e.Position, 240, e.Id);
                            if (next != null) { sh.EnemyId = next.Id; sh.At = next.Position; sh.End = Time + 1.6f; sh.Transferred = true; }
                        }
                    }
                }
                if (e != null)
                {
                    // 陆逊火种：宿主倒下拉起下一跳。
                    EndlessSeed seed;
                    if (endlessSeeds.TryGetValue(e.Id, out seed))
                    {
                        endlessSeeds.Remove(e.Id);
                        if (V13HeroFixes) HandleLuXunSeedDeath(e.Id, seed, e.Position);
                        else if (seed.Stacks >= 3 && Aw(12) == 2)
                        {
                            // 满薪宿主死亡时不再把层数带进下一跳，直接在死亡位置双爆。
                            AddCircle(12, "blast", "夷陵伏火", e.Position, 130, seed.Power, .02f, .14f);
                            AddCircle(12, "blast", "夷陵伏火", e.Position, 130, seed.Power, .26f, .14f);
                        }
                        else if (!seed.NoSplit)
                            endlessSeedJumps.Add(new EndlessSeedJump { Seed = seed, At = e.Position, When = Time + Math.Max(.08f, Growth(12, 1)) });
                    }
                }
            }
            finally { endlessDepth--; }
        }
        // 长坂回龙枪印的无尽专用只读通知：只在真实挂印/碎印成功处发出，
        // 带敌人 ID 与所属根施法，不参与排序、选敌、伤害、音效或存档。
        private void EmitZhaoMark(bool broken, int enemyId, int root)
        {
            EnemyUnit unit = Enemies.Find(x => x.Id == enemyId);
            Point2 at = unit != null ? unit.Position : new Point2(0, 0);
            BattleEvent ev = Emit(broken ? "endless_zhao_mark_break" : "endless_zhao_mark",
                EndlessRoster.Get(1).Id, at, at, 0f, broken ? "碎印" : "挂印", enemyId);
            ev.RootSequence = root; ev.ActionRoot = root; ev.AttackSequenceId = root;
            ev.ActionKey = broken ? "zhao.mark_break" : "zhao.mark";
            ev.Phase = broken ? "break" : "mark"; ev.ImpactAt = Time;
        }
        private void AddZhaoMark(int enemyId, int root)
        {
            HashSet<int> roots;
            if (!zhaoMarks.TryGetValue(enemyId, out roots)) { roots = new HashSet<int>(); zhaoMarks[enemyId] = roots; }
            if (roots.Add(root)) EmitZhaoMark(false, enemyId, root);
        }
        // 失效印记回收：目标死亡、漏城、取消、根动作结束与返刺落空都只回收相应根，
        // 发出静默的过期通知供表现层同步字典；不经过 ConsumeZhaoMark，绝不补发碎印伤害、溅射或音效。
        private void EmitZhaoMarkExpire(int enemyId, int root)
        {
            EnemyUnit unit = Enemies.Find(x => x.Id == enemyId);
            Point2 at = unit != null ? unit.Position : new Point2(0, 0);
            BattleEvent ev = Emit("endless_zhao_mark_expire", EndlessRoster.Get(1).Id, at, at, 0f, "印散", enemyId);
            ev.RootSequence = root; ev.ActionRoot = root; ev.AttackSequenceId = root;
            ev.ActionKey = "zhao.mark_expire"; ev.Phase = "expire"; ev.ImpactAt = Time;
        }
        private void ExpireZhaoMarkEnemy(int enemyId)
        {
            HashSet<int> roots;
            if (!zhaoMarks.TryGetValue(enemyId, out roots)) return;
            zhaoMarks.Remove(enemyId);
            foreach (int root in roots) EmitZhaoMarkExpire(enemyId, root);
        }
        private void ExpireZhaoMarkRoot(int root)
        {
            var ids = new List<int>();
            foreach (var pair in zhaoMarks) if (pair.Value.Contains(root)) ids.Add(pair.Key);
            foreach (int id in ids)
            {
                HashSet<int> roots;
                if (!zhaoMarks.TryGetValue(id, out roots) || !roots.Remove(root)) continue;
                if (roots.Count == 0) zhaoMarks.Remove(id);
                EmitZhaoMarkExpire(id, root);
            }
        }
        // 探路能衍生第二次同根返刺。等所有可返刺的动作结算或取消后再回收。
        private readonly HashSet<int> pendingMarkRoots = new HashSet<int>();
        private readonly HashSet<int> expiredMarkRoots = new HashSet<int>();
        private void RetireZhaoMarks(bool finished)
        {
            if (zhaoMarks.Count == 0) return;
            pendingMarkRoots.Clear();
            expiredMarkRoots.Clear();
            if (!finished)
                foreach (var a in endlessActions)
                    if (!a.Done && a.Hero == 1 && (a.Kind == "return" || a.Kind == "pierce"))
                        pendingMarkRoots.Add(a.RootSequence == 0 ? a.Sequence : a.RootSequence);
            foreach (var roots in zhaoMarks.Values)
                foreach (int root in roots)
                    if (!pendingMarkRoots.Contains(root)) expiredMarkRoots.Add(root);
            foreach (int root in expiredMarkRoots) ExpireZhaoMarkRoot(root);
        }
        private void PruneZhaoMarks()
        {
            if (zhaoMarks.Count == 0) return;
            var stale = new List<int>();
            foreach (int id in zhaoMarks.Keys)
            {
                EnemyUnit e = Enemies.Find(x => x.Id == id);
                if (e == null || e.Health <= 0 || e.Progress >= 1) stale.Add(id);
            }
            foreach (int id in stale) ExpireZhaoMarkEnemy(id);
        }
        private bool ConsumeZhaoMark(int enemyId, int root)
        {
            HashSet<int> roots;
            if (!zhaoMarks.TryGetValue(enemyId, out roots) || !roots.Remove(root)) return false;
            if (roots.Count == 0) zhaoMarks.Remove(enemyId);
            EmitZhaoMark(true, enemyId, root);
            return true;
        }
        private EnemyUnit EndlessStrongestTarget(int excludeId)
        {
            EnemyUnit best = null; int bestRank = -1; float bestHealth = -1f;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || e.Id == excludeId) continue;
                int rank = e.Definition.IsBoss ? 4 : e.Definition.Id == "elite" ? 3 : e.WarningUntil > Time ? 2 : 0;
                if (rank > bestRank || (rank == bestRank && e.Health > bestHealth)) { best = e; bestRank = rank; bestHealth = e.Health; }
            }
            return best;
        }
        private EnemyUnit EndlessOverlordTarget(Point2 at, int excludeId)
        {
            EnemyUnit best = null; float distance = float.MaxValue;
            foreach (EnemyUnit candidate in Enemies)
            {
                if (candidate.Id == excludeId || candidate.Health <= 0 ||
                    (!candidate.Definition.IsBoss && candidate.Definition.Id != "elite")) continue;
                float d = Point2.Distance(candidate.Position, at);
                if (d < distance || (d == distance && best != null && candidate.Id < best.Id))
                { best = candidate; distance = d; }
            }
            if (best == null && EndlessRc3Rules)
            {
                distance = float.MaxValue;
                foreach (EnemyUnit candidate in Enemies)
                {
                    if (candidate.Id == excludeId || candidate.Health <= 0) continue;
                    float d = Point2.Distance(candidate.Position, at);
                    if (d < distance || (d == distance && best != null && candidate.Id < best.Id))
                    { best = candidate; distance = d; }
                }
            }
            return best;
        }
        private EnemyUnit NearestEnemy(Point2 p, float maxRange, int excludeId)
        {
            EnemyUnit best = null; float d = maxRange;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || e.Id == excludeId) continue;
                float cur = Point2.Distance(p, e.Position);
                if (cur <= d) { d = cur; best = e; }
            }
            return best;
        }

        // ---------- 招式几何与事件 ----------
        private EndlessAction AddLine(int h, string kind, string label, Point2 from, Point2 to, float width, float power, float delay, float life)
        {
            var a = new EndlessAction { Hero = h, Kind = kind, Label = label, From = from, To = to, Width = width, Power = power, Start = Time + delay, End = Time + delay + life, Sequence = ++endlessSeq };
            endlessActions.Add(a); return a;
        }
        private EndlessAction AddCircle(int h, string kind, string label, Point2 at, float radius, float power, float delay, float life)
        {
            var a = new EndlessAction { Hero = h, Kind = kind, Label = label, From = at, To = at, Radius = radius, Power = power, Start = Time + delay, End = Time + delay + life, Sequence = ++endlessSeq };
            endlessActions.Add(a); return a;
        }
        private void AdvanceEndless()
        {
            if (V2Rules) { AdvanceEndlessV2(); return; }
            if (V13Rules) V13AdvanceStep();
            // 每个模拟步先回收已失效目标的印记；暂停不进 Tick，有效印不受影响。
            PruneZhaoMarks();
            AdvanceEndlessStates();
            if (V13Rules) V13TryTriggerTigerAssist();
            for (int i = 0; i < Endless.Roster.Count; i++)
            {
                int h = Endless.Roster[i];
                if (Time < readyEndless[h]) continue;
                // 周瑜按住空路可预铺火场；其余武将仍需场上目标。
                if (Enemies.Count == 0 && !(h == 2 && endlessFocus.HasValue)) continue;
                if (CastEndless(h)) EndlessCasts[h]++;
            }
            if (LegacyEndlessRules) { AdvanceEndlessActionsLegacy(); AdvanceEndlessEffects(); RetireZhaoMarks(false); return; }
            // 同一模拟步内按根施法、段次与创建序号稳定处理；不能倒序让后加的派生先跑。
            var due = new List<EndlessAction>();
            for (int i = 0; i < endlessActions.Count; i++)
            {
                var candidate = endlessActions[i];
                if (Time >= candidate.Start) due.Add(candidate);
            }
            due.Sort((x, y) =>
            {
                int rx = x.RootSequence == 0 ? x.Sequence : x.RootSequence;
                int ry = y.RootSequence == 0 ? y.Sequence : y.RootSequence;
                if (rx != ry) return rx.CompareTo(ry);
                if (x.Chain != y.Chain) return x.Chain.CompareTo(y.Chain);
                return x.Sequence.CompareTo(y.Sequence);
            });
            foreach (var a in due)
            {
                if (!endlessActions.Contains(a)) continue;
                if (a.Hero == 13 && a.Kind == "leap" && a.TargetEnemyId > 0 && a.Extra == a.TargetEnemyId &&
                    !Enemies.Exists(x => x.Id == a.TargetEnemyId && x.Health > 0))
                {
                    if (V13HeroFixes && a.Visited != null)
                    {
                        EnemyUnit retry = NextGanStation(a.From, a.Visited, EC(13, 3) > 0, Growth(13, 0));
                        if (retry != null)
                        {
                            a.Visited.Add(retry.Id);
                            a.TargetEnemyId = retry.Id; a.Extra = retry.Id;
                            a.From = retry.Position; a.To = retry.Position;
                            a.Elite = retry.Definition.IsBoss || retry.Definition.Id == "elite";
                            continue;
                        }
                    }
                    endlessActions.Remove(a);
                    continue;
                }
                if (!a.Announced)
                {
                    a.Announced = true;
                    if (a.Kind == "overlord_thrust" || a.Kind == "overlord_land")
                    {
                        EnemyUnit mark = Enemies.Find(e => e.Id == a.TargetEnemyId && e.Health > 0);
                        if (mark == null) mark = EndlessOverlordTarget(a.To, a.TargetEnemyId);
                        Point2 place = mark != null ? mark.Position : (EndlessRc3Rules ? a.To : EndlessUnit(11).Position);
                        a.TargetEnemyId = mark != null ? mark.Id : 0;
                        a.To = place;
                        if (a.Kind == "overlord_land") a.From = place;
                    }
                    var ev = Emit("endless_" + a.Kind, EndlessRoster.Get(a.Hero).Id, a.From, a.To, a.Power, a.Label);
                    ev.SkillRange = a.Radius > 0 ? a.Radius : a.Width * .5f;
                    ev.AttackSequenceId = a.Sequence; ev.TargetEnemyId = a.TargetEnemyId;
                    ev.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence; ev.Segment = a.Segment;
                    ev.Phase = a.Phase ?? (a.Kind == "bomb" ? "launch" : "cast");
                    ev.ImpactAt = a.End; ev.ActionKey = string.IsNullOrEmpty(a.ActionKey) ? a.Kind : a.ActionKey;
                    ev.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : ev.RootSequence; ev.DamageTag = a.Kind; ev.ZoneId = a.ZoneId;
                }
                if (Time < a.End || a.Done) continue;
                a.Done = true;
                if (a.Kind == "bomb") ResolveBomb(a);
                else if (a.Kind == "overlord_thrust")
                {
                    EnemyUnit mark = Enemies.Find(e => e.Id == a.TargetEnemyId && e.Health > 0)
                        ?? EndlessOverlordTarget(a.To, a.TargetEnemyId);
                    if (mark != null)
                    {
                        if (a.Extra == 3 && EC(11, 7) > 0)
                            AddCircle(11, "land", "三叠", mark.Position, 88, a.Power * .5f, .03f, .11f);
                        if (V13RouteActive(11, 2) && a.Extra >= 1 && a.Extra <= 3)
                        {
                            if (a.Extra == 1) { sunCeTripleTargetId = mark.Id; sunCeTripleHits = 1; }
                            else if (mark.Id == sunCeTripleTargetId && (mark.Definition.IsBoss || mark.Definition.Id == "elite")) sunCeTripleHits++;
                            else { sunCeTripleTargetId = 0; sunCeTripleHits = 0; }
                        }
                        AttackEndless(a, 11, mark, a.Power, true, "overlord_thrust");
                    }
                }
                else ResolveEndlessAction(a);
                endlessActions.Remove(a);
            }
            AdvanceEndlessEffects();
            RetireZhaoMarks(false);
        }
        // 旧 RC1 断点按原始逆序结算保留，避免新排序改变旧命令模拟结果。
        private void AdvanceEndlessActionsLegacy()
        {
            for (int i = endlessActions.Count - 1; i >= 0; i--)
            {
                var a = endlessActions[i];
                if (Time < a.Start) continue;
                if (!a.Announced)
                {
                    a.Announced = true;
                    if (a.Kind == "overlord_thrust" || a.Kind == "overlord_land")
                    {
                        EnemyUnit mark = Enemies.Find(e => e.Id == a.TargetEnemyId && e.Health > 0);
                        if (mark == null) mark = EndlessOverlordTarget(a.To, a.TargetEnemyId);
                        Point2 place = mark != null ? mark.Position : (EndlessRc3Rules ? a.To : EndlessUnit(11).Position);
                        a.TargetEnemyId = mark != null ? mark.Id : 0;
                        a.To = place;
                        if (a.Kind == "overlord_land") a.From = place;
                    }
                    var ev = Emit("endless_" + a.Kind, EndlessRoster.Get(a.Hero).Id, a.From, a.To, a.Power, a.Label);
                    ev.SkillRange = a.Radius > 0 ? a.Radius : a.Width * .5f;
                    ev.AttackSequenceId = a.Sequence; ev.TargetEnemyId = a.TargetEnemyId;
                    ev.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence; ev.Segment = a.Segment;
                    ev.Phase = a.Phase ?? (a.Kind == "bomb" ? "launch" : "cast");
                    ev.ImpactAt = a.End; ev.ActionKey = string.IsNullOrEmpty(a.ActionKey) ? a.Kind : a.ActionKey;
                    ev.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : ev.RootSequence; ev.DamageTag = a.Kind; ev.ZoneId = a.ZoneId;
                }
                if (Time < a.End || a.Done) continue;
                a.Done = true;
                if (a.Kind == "bomb") ResolveBomb(a);
                else if (a.Kind == "overlord_thrust")
                {
                    EnemyUnit mark = Enemies.Find(e => e.Id == a.TargetEnemyId && e.Health > 0)
                        ?? EndlessOverlordTarget(a.To, a.TargetEnemyId);
                    if (mark != null)
                    {
                        if (a.Extra == 3 && EC(11, 7) > 0)
                            AddCircle(11, "land", "三叠", mark.Position, 88, a.Power * .5f, .03f, .11f);
                        if (V13RouteActive(11, 2) && a.Extra >= 1 && a.Extra <= 3)
                        {
                            if (a.Extra == 1) { sunCeTripleTargetId = mark.Id; sunCeTripleHits = 1; }
                            else if (mark.Id == sunCeTripleTargetId && (mark.Definition.IsBoss || mark.Definition.Id == "elite")) sunCeTripleHits++;
                            else { sunCeTripleTargetId = 0; sunCeTripleHits = 0; }
                        }
                        AttackEndless(a, 11, mark, a.Power, true, "overlord_thrust");
                    }
                }
                else ResolveEndlessAction(a);
                endlessActions.RemoveAt(i);
            }
        }
        private void LegacyH00After(EndlessAction a)
        {
            if (a.Kind != "cut" && a.Kind != "dragon") return;
            int chain = (Aw(0) == 1 || EC(0, 4) > 0) ? 3 : 1;
            if (a.Kills >= 3 && a.Chain < chain - 1)
            {
                float dx = a.To.X - a.From.X, dy = a.To.Y - a.From.Y, len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                Point2 b = EndlessClamp(new Point2(a.To.X - dx / len * 300f, a.To.Y - dy / len * 300f));
                var next = AddLine(0, "dragon", "续刀", a.To, b, a.Width, a.Power * .86f, .02f, .16f);
                next.Chain = a.Chain + 1; next.MaxHits = 4;
                if (Aw(0) == 1 && a.Chain >= 1 && a.Kills >= 6)
                    AddCircle(0, "blast", "龙震", a.To, 185, a.Power * 1.0f, .06f, .16f);
            }
            if (EC(0, 6) > 0) AddCircle(0, "blast", "余威", a.To, 150, a.Power * .55f, .04f, .14f);
            if (EC(0, 3) > 0)
            {
                float dx = a.To.X - a.From.X, dy = a.To.Y - a.From.Y, len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                AddLine(0, "back", "倒卷", a.To, EndlessClamp(new Point2(a.To.X - dx / len * 260f, a.To.Y - dy / len * 260f)), a.Width * .86f, a.Power * .7f, .46f, .18f);
            }
            if (Aw(0) == 2 && a.Kills > 0)
            {
                AddCircle(0, "blast", "刀气", a.To, 140, a.Power * .55f, .05f, .14f);
                readyEndless[0] = Math.Max(Time + .22f, readyEndless[0] - Math.Min(.45f, .15f * a.Kills));
            }
        }
        private void ResolveEndlessAction(EndlessAction a)
        {
            int h = a.Hero;
            var targets = Enemies.ToArray();
            if (V13RouteActive(13, 2) && h == 13 && a.Kind == "cut" && a.Label == "截江" && ganNingBellHit)
            {
                a.Width *= 1.20f;
                ganNingBellHit = false;
            }
            if (V13Rev2 && V13RouteActive(6, 2) && h == 6 && a.Kind == "slash" && a.Phase == "zhangliao_sweep")
            {
                int rr = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                if (rr == zhangLiaoChaseRoot && zhangLiaoChaseStrongIds.Count >= 2) a.Width *= 1.20f;
            }
            int seen = 0;
            if (a.MaxHits > 0)
            {
                if (a.Radius > 0)
                    Array.Sort(targets, (x, y) =>
                    {
                        int c = Point2.Distance(x.Position, a.From).CompareTo(Point2.Distance(y.Position, a.From));
                        return c != 0 ? c : x.Id.CompareTo(y.Id);
                    });
                else
                    Array.Sort(targets, (x, y) =>
                    {
                        int c = EndlessLineDepth(x.Position, a.From, a.To).CompareTo(EndlessLineDepth(y.Position, a.From, a.To));
                        return c != 0 ? c : x.Id.CompareTo(y.Id);
                    });
            }
            int limit = a.MaxHits > 0 ? a.MaxHits : int.MaxValue;
            for (int i = 0; i < targets.Length; i++)
            {
                var e = targets[i];
                if (e.Health <= 0) continue;
                bool inRange;
                if (a.UseSweep && a.SweepRoute != null)
                {
                    bool sameRoute = e.Route != null && (e.Route == a.SweepRoute || (e.Route.Id != null && e.Route.Id == a.SweepRoute.Id));
                    float lo = Math.Min(a.SweepFrom, a.SweepTo), hi = Math.Max(a.SweepFrom, a.SweepTo);
                    inRange = sameRoute && e.Travelled >= lo - 1.5f && e.Travelled <= hi + 1.5f;
                }
                else inRange = a.Radius > 0 ? Point2.Distance(e.Position, a.From) <= a.Radius : EndlessDistLine(e.Position, a.From, a.To) <= a.Width * .5f;
                if (!inRange) continue;
                if (a.Hit.Contains(e.Id)) continue;
                if (seen >= limit) break;
                if (a.SharedCounts != null)
                {
                    int already;
                    if (a.SharedCounts.TryGetValue(e.Id, out already) && already >= 2) continue;
                }
                a.Hit.Add(e.Id); seen++;
                if (a.SharedCounts != null)
                {
                    int already;
                    a.SharedCounts.TryGetValue(e.Id, out already);
                    a.SharedCounts[e.Id] = already + 1;
                }
                if (a.Shared != null && a.Shared.Add(e.Id)) a.RootNewHits++;
                float power = a.Power;
                power = ModifyEndlessPower(a, e, power);
                if (h == 10 && a.Kind == "frost")
                {
                    if (a.Extra == 9) AddFrost(e, false, true);
                    else if (a.Extra == 0) AddFrost(e, true);
                }
                if (h == 11 && a.Kind == "overlord_land" && EC(11, 8) > 0)
                { e.ArmorBreakUntil = Time + 2.5f; e.ArmorBreakRatio = .32f; }
                if (h == 2 && a.Kind == "surge") dousedUntilEndless[e.Id] = Time + 2.8f;
                a.LastHit = e.Position;
                AttackEndless(a, h, e, power, a.Kind != "shadow" && a.Kind != "shadowburst" && a.Kind != "shatter" && a.Kind != "shatter_ring" && a.Kind != "thunder" && a.Kind != "bleed" && a.Kind != "bloodsplash", a.Kind);
                if (V13Rules && !inSynergyResolve)
                {
                    int rSeq = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                    if (h == 0 && (a.ActionKey == "guan.cut" || a.Kind == "cut" || (a.Kind == "dragon" && a.Chain == 0))) V13OnGuanYuMainHit(rSeq, e);
                    else if (h == 1 && a.Kind == "pierce" && a.Extra == 0) V13OnZhaoYunMainHit(rSeq, e);
                    else if (h == 5 && (a.Kind == "arrow" || a.Kind == "volley") && a.Extra == 0) V13OnHuangZhongMainArrow(rSeq, e);
                    else if (h == 13 && a.Kind == "leap" && a.TargetEnemyId > 0 && a.Extra == a.TargetEnemyId) V13OnGanNingLeapHit(rSeq, e);
                    else if (h == 6 && a.Kind == "fan" && a.Extra == 1 && V13RouteActive(6, 2) && (e.Definition.IsBoss || e.Definition.Id == "elite"))
                    {
                        int rr = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                        if (rr != zhangLiaoChaseRoot) { zhangLiaoChaseRoot = rr; zhangLiaoChaseStrongIds.Clear(); }
                        zhangLiaoChaseStrongIds.Add(e.Id);
                    }
                    else if (h == 4 && a.Kind == "charge" && a.Label == "回环" && e.Definition.Armor > 0 && V13RouteActive(4, 2))
                        maChaoMeetBonusIds.Add(e.Id);
                    else if (h == 13 && a.Kind == "land" && a.Label == "回程" && V13RouteActive(13, 2))
                    {
                        float bell;
                        if (ganBells.TryGetValue(e.Id, out bell) && bell > Time)
                        {
                            int rr = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                            if (rr != ganNingBellRoot) { ganNingBellRoot = rr; ganNingBellHit = true; }
                        }
                    }
                    else if (h == 8 && V13Rev2 && V13RouteActive(8, 2) && a.TargetEnemyId > 0 && e.Id == a.TargetEnemyId && e.Id == xiahouSlamMarkId)
                    {
                        if (a.Phase == "slam1") xiahouSlamHitMask |= 1;
                        else if (a.Phase == "slam2") xiahouSlamHitMask |= 2;
                    }
                }
                if (h == 3 && a.Extra != 4 && !a.Proc && EC(3, 8) > 0 && (e.Definition.IsBoss || e.Definition.Id == "elite"))
                {
                    a.Proc = true;
                    zhangFeiRage = Math.Min(7f, zhangFeiRage + 1.5f);
                }
                if (h == 3 && a.Kind == "echo" && a.Extra == 2)
                {
                    PullToward(e, a.From, 52f + 8f * EC(3, 3));
                    if (V13RouteActive(3, 1) && !e.Definition.IsBoss)
                    {
                        // 二次收拢对最靠近城门的普通兵额外拉近 25 像素（不越过中心）。
                        bool isClosest = true;
                        foreach (var o in Enemies)
                            if (o.Health > 0 && !o.Definition.IsBoss && a.Hit.Contains(o.Id) && FrontScore(o) > FrontScore(e)) { isClosest = false; break; }
                        if (isClosest) PullToward(e, a.From, 25f);
                    }
                }
                if (h == 7 && Aw(7) == 2 && a.MainHand && dianGateTarget == e.Id)
                {
                    dianGateHits++;
                    if (dianGateHits >= 6)
                    {
                        dianGateHits = 0;
                        float gatePower = a.Power * .28f * (EC(7, 7) > 0 ? 1.3f : 1f);
                        AddCircle(7, "bleed", "辕门撕伤", e.Position, 30, gatePower, .02f, .12f);
                        var g2 = AddCircle(7, "bleed", "辕门挂伤", e.Position, 30, gatePower * .8f * (V13RouteActive(7, 2) && !V13Rev2 ? 1.25f : 1f), .24f, .12f);
                        if (V13RouteActive(7, 2)) { g2.TargetEnemyId = e.Id; if (V13Rev2) g2.Phase = "dian_gate2"; }
                    }
                }
                // 长坂回龙：返刺命中带印活敌就在该敌位置溅射，不依赖击杀；回马枪同时保留额外返刺威力。
                if (h == 1 && a.Kind == "return" && a.Marked && a.Extra < 3)
                {
                    a.Extra++;
                    float spR = (V13RouteActive(1, 1) && a.Extra == 1) ? 108f * 1.20f : 108f;
                    var splash = AddCircle(1, "blast", "枪印溅射", e.Position, spR, power * .45f, .02f, .14f);
                    splash.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                    splash.ActionKey = "zhao.mark_splash"; splash.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : splash.RootSequence;
                }
                a.Marked = false;
                if (e.Health <= 0)
                {
                    a.Kills++;
                    if (LegacyEndlessRules && h == 0 && Aw(0) == 2) readyEndless[0] = Math.Max(Time + .2f, readyEndless[0] - .15f);
                }
                else
                {
                    if (a.Kind == "pierce" || a.Kind == "dash")
                        AddZhaoMark(e.Id, a.RootSequence == 0 ? a.Sequence : a.RootSequence);
                }
            }
            AfterEndlessAction(a);
        }
        private float ModifyEndlessPower(EndlessAction a, EnemyUnit e, float power)
        {
            int h = a.Hero;
            if (h == 0)
            {
                if (!LegacyEndlessRules && EC(0, 2) > 0 && (a.Kind == "cut" || a.Kind == "dragon")) power *= Growth(0, 2);
                if (EC(0, 5) > 0 && (e.Definition.Armor > 0 || e.Definition.IsBoss)) power *= 1.55f;
                if (EC(0, 7) > 0 && e.Health < .3f * e.MaxHealth) power *= 2f;
                if (a.Hit.Count == 1 && EC(0, 8) > 0) power *= 1.8f;
                if (Aw(0) == 1 && e.Definition.IsBoss) power *= 1.6f;
                if (V13RouteActive(0, 2) && a.Kind == "duel" && (e.Definition.IsBoss || e.Definition.Id == "elite"))
                {
                    if (!V13Rev2 || (a.PrimaryTargets != null && a.PrimaryTargets.Contains(e.Id))) power *= 1.20f;
                }
            }
            else if (h == 1)
            {
                int root = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                if (a.Kind == "return" && ConsumeZhaoMark(e.Id, root))
                {
                    a.Marked = true;
                    power *= EC(1, 8) > 0 ? 1.9f : 1.45f;
                }
                if (Aw(1) == 1 && a.Kind == "return" && e.Definition.IsBoss) power *= 1.5f;
                if (V13RouteActive(1, 2) && a.ActionKey == "zhao.final" && e.Id == zhaoProbeStrongId) power *= 1.15f;
            }
            else if (h == 2)
            {
                if (a.Kind == "surge") power *= 1.5f;
                if (EC(2, 4) > 0 && !e.Definition.IsBoss && a.Kind == "fire") EndlessSlow(e, .5f, .62f);
                if (V13RouteActive(2, 2) && a.ActionKey == "zhou.wildfire")
                {
                    var overlapSet = V13Rev2 ? a.PrimaryTargets : a.Shared;
                    if (overlapSet != null && overlapSet.Contains(e.Id)) power *= 1.20f;
                }
            }
            else if (h == 3)
            {
                if (EC(3, 2) > 0) power *= Growth(3, 2);
                if (V13RouteActive(3, 2) && a.Kind == "echo" && a.Extra == 1 && a.Segment == 3 && a.SharedCounts != null)
                {
                    int cnt;
                    if (a.SharedCounts.TryGetValue(e.Id, out cnt) && cnt == 1) power *= 1.20f;
                }
            }
            else if (h == 4)
            {
                if (EC(4, 7) > 0 && e.Definition.Armor > 0) power *= 1.35f;
                if (EC(4, 2) > 0) power *= Growth(4, 2);
                if (V13RouteActive(4, 2) && a.Kind == "tremor" && a.Label == "铁骑相遇" && maChaoMeetBonusIds.Remove(e.Id)) power *= 1.25f;
            }
            else if (h == 5)
            {
                if (EC(5, 1) > 0 && (a.Kind == "arrow" || a.Kind == "volley")) power *= Growth(5, 1);
                if (EC(5, 4) > 0 && Point2.Distance(e.Position, EndlessUnit(5) == null ? e.Position : EndlessUnit(5).Position) > 420) power *= 1.5f;
            }
            else if (h == 6)
            {
                if (EC(6, 4) > 0)
                {
                    if (e.WarningUntil > Time) power *= 1.9f;
                    else if (e.Definition.Id == "elite" || e.Definition.IsBoss) power *= 1.45f;
                }
                if (EC(6, 2) > 0 && a.Kind == "fan") power *= Growth(6, 2);
                if (V13RouteActive(6, 1) && a.Phase == "ambush" && e.Definition.IsBoss && e.WarningUntil > Time) power *= 1.25f;
            }
            else if (h == 7)
            {
                if (EC(7, 2) > 0) power *= Growth(7, 2);
                if (V13Rev2 && V13RouteActive(7, 2) && a.Phase == "dian_gate2" && e.Id == a.TargetEnemyId) power *= 1.25f;
            }
            else if (h == 8)
            {
                if (EC(8, 7) > 0 && (e.Definition.IsBoss || e.Definition.Id == "elite" || e.Id == xiahouMarkId)) power *= 1.5f;
                if (EC(8, 2) > 0) power *= Growth(8, 2);
                if (V13RouteActive(8, 2) && a.Phase == "slam3" && e.Id == a.TargetEnemyId)
                {
                    if (!V13Rev2 || (e.Id == xiahouSlamMarkId && (xiahouSlamHitMask & 3) == 3)) power *= 1.25f;
                }
            }
            else if (h == 9)
            {

            }
            else if (h == 10)
            {
                if (EC(10, 2) > 0 && a.Kind == "shatter") power *= Growth(10, 2);
                if (V13RouteActive(10, 2) && a.Phase == "first_icicle" && (e.Definition.Id == "elite" || e.Definition.IsBoss)) power *= 1.15f;
            }
            else if (h == 11)
            {
                if (EC(11, 2) > 0 && (a.Kind == "land" || a.Kind == "overlord_land")) power *= Growth(11, 2);
                if (EC(11, 8) > 0 && (a.Kind == "land" || a.Kind == "overlord_land") && e.Definition.Armor > 0) power *= 1.4f;
                if (V13RouteActive(11, 1) && (a.Kind == "land" || a.Kind == "overlord_land" || (V13Rev2 && a.Kind == "blast" && (a.Label == "横江破阵" || a.Label == "迎头"))))
                {
                    float until;
                    if (sunCeLandingVulnUntil.TryGetValue(e.Id, out until) && until > Time) power *= 1.20f;
                }
                if (V13RouteActive(11, 2) && a.Kind == "overlord_land" && sunCeTripleHits >= 3 && e.Id == sunCeTripleTargetId) power *= 1.25f;
            }
            else if (h == 12)
            {
                if (EC(12, 4) > 0 && e.Health < .5f * e.MaxHealth) power *= 1.25f;
                if (EC(12, 8) > 0) power *= 1.35f;
                if (V13RouteActive(12, 2) && a.Phase == "luxun_second" && e.Id == a.TargetEnemyId) power *= 1.25f;
            }
            else if (h == 13)
            {
                if (EC(13, 1) > 0) power *= Growth(13, 1);
                float bell;
                if (EC(13, 6) > 0 && ganBells.TryGetValue(e.Id, out bell) && bell > Time) power *= 1.2f;
                if (V13RouteActive(13, 1) && a.Phase == "gan_finisher" && (e.Definition.IsBoss || e.Definition.Id == "elite")) power *= 1.25f;
            }
            else if (h == 14)
            {
                if (EC(14, 1) > 0) power *= Growth(14, 1);
                if (V13RouteActive(14, 1) && a.Phase == "sx_chase1" && e.Health < .5f * e.MaxHealth) power *= 1.20f;
            }
            return power;
        }
        private void AfterEndlessAction(EndlessAction a)
        {
            int h = a.Hero;
            if (h == 0)
            {
                if (LegacyEndlessRules) LegacyH00After(a);
                else
                {
                if (a.Kind == "duel" && Aw(0) == 2)
                {
                    // 单刀赴会：锁敌双斩收势后统一放一次刀气并缩短下一刀，不要求击杀。
                    var qi = AddCircle(0, "blast", "刀气", a.To, 140, a.Power * .55f, .05f, .14f);
                    qi.ActionKey = "guan.qi"; qi.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : a.Sequence;
                    readyEndless[0] = Math.Max(Time + .2f, readyEndless[0] - .45f);
                }
                if (a.Kind == "cut" || a.Kind == "dragon")
                {
                    int root = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                    int total = a.RootKills + a.Kills;
                    // 过关：三破只提速下一刀；续刀与龙震由青龙过关提供，跨段累计击破。
                    if (EC(0, 4) > 0 && a.Kills >= 3)
                        readyEndless[0] = Math.Max(Time + .15f, readyEndless[0] - .42f);
                    if (Aw(0) == 1)
                    {
                        bool guarantee = false;
                        if (Endless.ShortTrack && a.ActionKey == "guan.cut")
                        {
                            if (a.Kills >= 3) dragonCharge = 0;
                            else if (a.Hit.Count >= 3)
                            {
                                dragonCharge += (V13RouteActive(0, 1) && a.Hit.Count >= 5) ? 2 : 1;
                                if (dragonCharge >= 3)
                                {
                                    dragonCharge = 0;
                                    guarantee = true;
                                }
                            }
                        }
                        if ((guarantee || total >= 3) && a.Chain < 2)
                        {
                            float dx = a.To.X - a.From.X, dy = a.To.Y - a.From.Y, len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                            Point2 b = EndlessClamp(new Point2(a.To.X - dx / len * 340, a.To.Y - dy / len * 340));
                            float nextPower = a.Power * .86f * (EC(0, 4) > 0 ? 1.15f : 1f);
                            var next = AddLine(0, "dragon", "续刀", a.To, b, a.Width, nextPower, .02f, .16f);
                            next.Chain = a.Chain + 1; next.MaxHits = 4; next.RootSequence = root; next.RootKills = total;
                            GuanChains++;
                            next.ActionKey = "guan.chain"; next.ActionRoot = root;
                        }
                        if (a.Chain >= 2 && total >= 6 && endlessDragonShocks.Add(root))
                        {
                            var shock = AddCircle(0, "blast", "龙震", a.To, 185, a.Power * 1.0f, .06f, .16f);
                            GuanShocks++;
                            shock.ActionKey = "guan.dragon_shock"; shock.ActionRoot = root;
                        }
                    }
                    if (EC(0, 6) > 0)
                    {
                        var aftershock = AddCircle(0, "blast", "余威", a.To, 150, a.Power * .55f, .04f, .14f);
                        aftershock.ActionKey = "guan.aftershock"; aftershock.ActionRoot = root;
                    }
                    if (EC(0, 3) > 0)
                    {
                        float dx = a.To.X - a.From.X, dy = a.To.Y - a.From.Y, len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                        var back = AddLine(0, "back", "倒卷", a.To, EndlessClamp(new Point2(a.To.X - dx / len * 260, a.To.Y - dy / len * 260)), a.Width * .86f, a.Power * .7f, .46f, .18f);
                        back.ActionKey = "guan.back"; back.ActionRoot = root;
                    }
                }
                }
            }
            else if (h == 1)
            {
                int root = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                if (a.Kind == "pierce")
                {
                    if (EC(1, 3) > 0 || Aw(1) == 1)
                    {
                        float returnMul = Aw(1) == 1 ? (EC(1, 3) > 0 ? 1.55f : 1.35f) : .85f;
                        var ret = AddLine(1, "return", "回马枪", a.To, a.From, a.Width, a.Power * returnMul, .34f, .18f);
                        ret.RootSequence = root; ret.ActionKey = "zhao.return"; ret.ActionRoot = root;
                    }
                    if (EC(1, 4) > 0)
                    {
                        var echo = AddLine(1, "echo", "留影", a.From, a.To, a.Width, a.Power * .55f, .52f, .18f);
                        echo.RootSequence = root; echo.ActionKey = "zhao.echo"; echo.ActionRoot = root;
                    }
                }
                // 游龙只落在真正转向的折点，直刺末端不炸。
                if (EC(1, 6) > 0 && (a.Kind == "dash" || a.Chain > 0 || a.Extra != 0))
                {
                    var swirl = AddCircle(1, "blast", "游龙", a.To, 115, a.Power * .5f, .08f, .14f);
                    swirl.ActionKey = "zhao.turn"; swirl.ActionRoot = root;
                }
                if (Aw(1) == 2 && (a.Kind == "pierce" || a.Kind == "dash"))
                {
                    int earned = a.RootNewHits / 2;
                    bool free = EC(1, 7) > 0 && a.Hit.Count >= 2 && zhaoFreeTurns.Add(root);
                    if (a.Chain < 6 && (a.Chain < earned || free))
                    {
                        EnemyUnit next = PickNextEnemy(a.Shared ?? a.Hit, EC(1, 6) > 0);
                        // 余势可追一名强敌，但命中过的敌人不再增加新敌计数；两名高血敌最多产生一次追击。
                        if (next == null) next = EndlessStrongestTarget(-1);
                        if (next != null)
                        {
                            int seg = a.Chain + 1;
                            float rootPower = a.RootPower > 0f ? a.RootPower : a.Power;
                            var dash = AddLine(1, "dash", (seg + 1) + "段连突", a.To, EndlessClamp(EndlessAlong(a.To, next.Position, 1.2f)), 72 + 16 * EC(1, 1), rootPower * (.82f + .07f * (seg + 1)), .04f, .14f);
                            dash.Chain = seg; dash.RootSequence = root; dash.RootPower = rootPower; dash.Shared = a.Shared; dash.RootNewHits = a.RootNewHits;
                            dash.ActionKey = "zhao.dash"; dash.ActionRoot = root; dash.Segment = seg;
                            if (EC(1, 7) > 0) dash.Extra = 2;
                        }
                    }
                }
                else if (EC(1, 7) > 0 && (a.Kind == "pierce" || a.Kind == "dash") && a.Hit.Count >= 2 && zhaoFreeTurns.Add(root))
                {
                    EnemyUnit next = PickNextEnemy(a.Hit, EC(1, 6) > 0);
                    if (next != null)
                    {
                        float rootPower = a.RootPower > 0f ? a.RootPower : a.Power;
                        var dash = AddLine(1, "dash", "破围", a.To, EndlessClamp(EndlessAlong(a.To, next.Position, 1.2f)), 72 + 16 * EC(1, 1), rootPower * .9f, .04f, .14f);
                        dash.Chain = a.Chain + 1; dash.Extra = 2; dash.RootSequence = root; dash.RootPower = rootPower;
                        dash.Shared = a.Shared; dash.RootNewHits = a.RootNewHits;
                        dash.ActionKey = "zhao.dash"; dash.ActionRoot = root; dash.Segment = dash.Chain;
                    }
                }
                if (Aw(1) == 2 && a.Chain >= 6 && (a.Kind == "pierce" || a.Kind == "dash"))
                {
                    float rootPower = a.RootPower > 0f ? a.RootPower : a.Power;
                    var finalStrike = AddCircle(1, "blast", "七进", a.To, 165, rootPower * 1.1f, .06f, .16f);
                    finalStrike.ActionKey = "zhao.final"; finalStrike.ActionRoot = root;
                }
                if (EC(1, 5) > 0 && a.Kind == "pierce" && a.Extra == 0)
                {
                    // 探路只做一次显式折向，不依赖击杀，也不能再触发自己。
                    EnemyUnit next = V13RouteActive(1, 2) ? (EndlessOverlordTarget(a.From, -1) ?? PickNextEnemy(a.Hit, false)) : PickNextEnemy(a.Hit, false);
                    if (next != null)
                    {
                        if (V13RouteActive(1, 2) && (next.Definition.IsBoss || next.Definition.Id == "elite")) zhaoProbeStrongId = next.Id;
                        var turn = AddLine(1, "pierce", "探路", a.From, EndlessAlong(a.From, next.Position, 1.25f), a.Width, a.Power * .6f, .24f, .16f);
                        turn.MaxHits = 2; turn.Extra = 1;
                        turn.RootSequence = root; turn.ActionKey = "zhao.probe"; turn.ActionRoot = root;
                    }
                }
            }
            else if (h == 2)
            {
                if (a.Kind == "fire" && a.Extra == 0)
                {
                    // 基础落火不额外生成同名爆点；赤壁牌才追加一次可辨认的爆发。
                    if (EC(2, 6) > 0)
                    {
                        var red = AddCircle(2, "blast", "赤壁", a.From, a.Radius * 1.25f, a.Power * 1.2f, .02f, .12f);
                        red.ActionKey = "zhou.chibi"; red.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : a.Sequence;
                    }
                    if (EC(2, 8) > 0)
                    {
                        Point2 second = new Point2(a.From.X + 185, a.From.Y);
                        var secondFire = AddCircle(2, "fire", "引炬", second, a.Radius * .8f, a.Power * .6f, .05f, .14f);
                        secondFire.Extra = 1;
                        secondFire.ActionKey = "zhou.fire.second"; secondFire.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : a.Sequence;
                        secondFire.ZoneId = AddFire(2, second, a.Radius * .8f, a.Power * .6f);
                        SetLastFireStart(secondFire.End);
                    }
                    if (Aw(2) == 1)
                    {
                        int n = endlessFires.Count;
                        for (int k = 0; k < 3 && n - k - 2 >= 0; k++)
                        {
                            var from = endlessFires[n - 1 - k].At; var to = endlessFires[n - 2 - k].At;
                            var surge = AddLine(2, "surge", "火浪", from, to, 105 + 45 * EC(2, 3), a.Power * 1.55f, .06f + k * .22f, .22f);
                            surge.Extra = 1; surge.ActionKey = "zhou.surge"; surge.ActionRoot = a.ActionRoot != 0 ? a.ActionRoot : a.Sequence;
                        }
                    }
                }
                if (a.Kind == "fire" || a.Kind == "surge")
                {
                    if (EC(2, 4) > 0)
                    {
                        foreach (var e in Enemies.ToArray())
                        {
                            if (e.Health <= 0 || EndlessDistLine(e.Position, a.From, a.To) > a.Width * .5f + 20) continue;
                            float dur = .6f;
                            if (V13RouteActive(2, 1) && a.Kind == "surge" && !e.Definition.IsBoss && zhouSurgeSlowed.Add(e.Id))
                                dur += .25f;
                            EndlessSlow(e, dur, .65f);
                        }
                    }
                }
            }
            else if (h == 3)
            {
                if (a.Kind == "roar" && a.Extra == 0)
                {
                    if (Aw(3) == 1)
                    {
                        float secondRadius = a.Radius * (EC(3, 3) > 0 ? 1.3f : 1.1f);
                        var late = AddCircle(3, "echo", "当阳收拢", a.From, secondRadius, a.Power * .8f, .5f, .16f);
                        late.Extra = 2;
                        // 首批名单只记伤害，延时圈只抓半秒后新入圈的人，再收拢并按新增人数爆。
                        late.Hit = new HashSet<int>(a.Hit);
                        late.Shared = new HashSet<int>(a.Hit);
                        late.RootNewHits = 0;
                        late.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                        late.RootPower = a.Power; late.RootRadius = a.Radius; late.RootAt = a.From; late.Segment = 2; late.Phase = "converge";
                    }
                    if (EC(3, 4) > 0 && (EC(3, 3) > 0 || Aw(3) == 1))
                    {
                        bool collide = false;
                        var alive = Enemies.ToArray();
                        foreach (var one in alive)
                        {
                            if (one.Health <= 0 || Point2.Distance(one.Position, a.From) > a.Radius) continue;
                            foreach (var two in alive)
                                if (two.Id > one.Id && two.Health > 0 && Point2.Distance(one.Position, two.Position) <= 82f) { collide = true; break; }
                            if (collide) break;
                        }
                        if (collide) AddCircle(3, "collide", "碰撞", a.From, a.Radius * .82f, a.Power * .5f, .12f, .14f);
                    }
                }
                if (Aw(3) == 2 && a.Kind == "roar" && a.Extra == 0)
                {
                    EnemyUnit lead = EndlessTarget(3);
                    Point2 dir = new Point2(-1, 0);
                    if (lead != null)
                    {
                        Point2 back = RoutePoint(lead, -120);
                        float dx = back.X - lead.Position.X, dy = back.Y - lead.Position.Y;
                        float len = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (len > 1f) dir = new Point2(dx / len, dy / len);
                    }
                    for (int k = 1; k <= 2; k++)
                    {
                        var echo = AddCircle(3, "echo", "传声" + (k + 1), new Point2(a.From.X + dir.X * a.Radius * .6f * k, a.From.Y + dir.Y * a.Radius * .6f * k), a.Radius * .72f, a.Power * (.86f - k * .12f), .18f * k, .15f);
                        echo.Extra = 1; echo.SharedCounts = a.SharedCounts;
                        echo.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                        echo.RootPower = a.Power; echo.RootRadius = a.Radius; echo.RootAt = a.From; echo.Segment = k + 1; echo.Phase = "echo";
                    }
                }
                if (a.Kind == "echo" && a.Extra == 2)
                {
                    bool burst = a.RootNewHits > 0;
                    int count = Math.Min(8, a.RootNewHits);
                    // 版本 3：回音弱震等末段收拢爆结清后再落；无新增敌不等待不存在的爆。
                    if (CloseoutRules && EC(3, 6) > 0 && a.RootPower > 0f)
                        AddWeakEcho(a.RootAt, a.RootRadius * .82f, a.RootPower * .62f, burst ? .22f : .03f, a.RootSequence, 4);
                    if (burst)
                        AddCircle(3, "blast", "当阳收拢", a.From, a.Radius, a.Power * (.35f + .18f * count), .06f, .14f);
                }
                if (a.Kind == "echo" && a.Extra == 1 && a.Segment == 3 && CloseoutRules && EC(3, 6) > 0 && a.RootPower > 0f)
                {
                    // 版本 3：声震第三声结算后至少隔一个模拟步补一次弱震。
                    AddWeakEcho(a.RootAt, a.RootRadius * .82f, a.RootPower * .62f, .03f, a.RootSequence, 4);
                }
            }
            else if (h == 4)
            {
                if (V13Rules && !inSynergyResolve && h == 4 && a.Kind == "charge" && a.Extra == 0)
                    V13OnMaChaoMainHit(a.RootSequence == 0 ? a.Sequence : a.RootSequence, a.Hit, a.To);
                if (a.Kind == "charge")
                {
                    if (Aw(4) == 1 && a.FlagRider && xiLiangFlag)
                    {
                        xiLiangFlag = false;
                        float fdx = a.To.X - a.From.X, fdy = a.To.Y - a.From.Y, flen = Math.Max(1f, (float)Math.Sqrt(fdx * fdx + fdy * fdy));
                        float fx = -fdy / flen, fy = fdx / flen;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var twin = AddLine(4, "charge", "铁骑", new Point2(a.From.X + fx * 42 * side, a.From.Y + fy * 42 * side), new Point2(a.To.X + fx * 42 * side, a.To.Y + fy * 42 * side), a.Width * .95f, a.Power * 1.2f, .02f, .22f);
                            twin.MaxHits = 8; twin.Extra = 1;
                        }
                    }
                    if (EC(4, 6) > 0 && a.Extra == 0 && Aw(4) != 2)
                    {
                        var half = AddLine(4, "charge", "回辔", a.To, EndlessAlong(a.From, a.To, .5f), a.Width, a.Power * .75f, .42f, .18f);
                        half.Extra = 1; half.UseSweep = a.UseSweep; half.SweepRoute = a.SweepRoute;
                        if (a.UseSweep) { half.SweepFrom = a.SweepFrom; half.SweepTo = (a.SweepFrom + a.SweepTo) * .5f; }
                    }
                    if (EC(4, 7) > 0)
                    {
                        // 折戟只破终点范围，不沿整条冲线撒甲。
                        foreach (var e in Enemies.ToArray())
                            if (e.Health > 0 && Point2.Distance(e.Position, a.To) <= 130f) { e.ArmorBreakUntil = Time + 3f; e.ArmorBreakRatio = .32f; }
                    }
                    if (EC(4, 4) > 0)
                    {
                        // 踏浪沿冲路分段留下震地，不再单点震一下。
                        for (int k = 0; k < 3; k++)
                        {
                            float frac = .25f + .25f * k;
                            Point2 at = a.UseSweep && a.SweepRoute != null
                                ? RoutePositionAt(a.SweepRoute, a.SweepFrom + (a.SweepTo - a.SweepFrom) * frac)
                                : EndlessAlong(a.From, a.To, frac);
                            AddCircle(4, "tremor", "踏浪", at, 92, a.Power * .35f, .08f + .12f * k, .14f);
                        }
                    }
                    if (Aw(4) == 2 && a.Extra == 0)
                    {
                        float returnPower = a.Power * .85f * (EC(4, 6) > 0 ? 1.15f : 1f);
                        var back = AddLine(4, "charge", "回环", a.To, a.From, a.Width, returnPower, .5f, .2f);
                        back.Extra = 1; back.UseSweep = a.UseSweep; back.SweepRoute = a.SweepRoute; back.SweepFrom = a.SweepFrom; back.SweepTo = a.SweepTo;
                        var meetRider = AddLine(4, "charge", "接应", a.From, a.To, a.Width * .9f, a.Power * .7f, .5f, .2f);
                        meetRider.Extra = 1; meetRider.UseSweep = a.UseSweep; meetRider.SweepRoute = a.SweepRoute; meetRider.SweepFrom = a.SweepFrom; meetRider.SweepTo = a.SweepTo;
                        AddCircle(4, "tremor", "铁骑相遇", EndlessAlong(a.From, a.To, .5f), 110 + (EC(4, 8) > 0 ? 60 : 0), a.Power * .55f, .6f, .15f);
                    }
                }
                if (a.Kind == "charge" && a.Extra == 0 && EC(4, 8) > 0 && Aw(4) != 2)
                {
                    EnemyUnit lead = EndlessTarget(4);
                    if (lead != null)
                    {
                        var pincer = AddLine(4, "charge", "夹击", RoutePoint(lead, -240), lead.Position, a.Width * .9f, a.Power * .7f, .36f, .16f);
                        pincer.Extra = 1; pincer.RootSequence = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                        pincer.UseSweep = true; pincer.SweepRoute = lead.Route; pincer.SweepFrom = lead.Travelled - 240f; pincer.SweepTo = lead.Travelled;
                    }
                }
            }
            else if (h == 5)
            {
                if ((a.Kind == "arrow" || a.Kind == "volley") && a.Extra == 0)
                {
                    if (EC(5, 6) > 0)
                    {
                        EnemyUnit low = EC(5, 8) > 0 ? EndlessTarget(5) : EndlessLowestHealth(5, false);
                        if (low != null)
                        {
                            var lian = AddLine(5, "arrow", "连珠", a.From, EndlessAlong(a.From, low.Position, 1.15f), a.Width * .8f, a.Power * .6f, .22f, .14f);
                            lian.MaxHits = 2; lian.Extra = 1;
                        }
                    }
                    if (EC(5, 7) > 0)
                    {
                        float dx = a.To.X - a.From.X, dy = a.To.Y - a.From.Y;
                        float len = (float)Math.Sqrt(dx * dx + dy * dy);
                        float px = len > 1f ? -dy / len : 0f, py = len > 1f ? dx / len : 1f;
                        EnemyUnit focusTarget = EC(5, 8) > 0 ? EndlessTarget(5) : null;
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Point2 aim = focusTarget != null ? focusTarget.Position : new Point2(a.To.X + px * s * 105, a.To.Y + py * s * 105);
                            var fen = AddLine(5, "arrow", "分翎", a.From, aim, a.Width * .66f, a.Power * .5f, .16f, .14f);
                            fen.MaxHits = 2; fen.Extra = 1;
                        }
                    }
                    if (a.Kind == "volley" && EC(5, 5) > 0)
                        AddCircle(5, "blast", "蓄弦", a.To, 132, a.Power * .65f, .14f, .14f);
                    if (Aw(5) == 1 && a.Kind == "volley")
                    {
                        // 满弓第五个实际命中处爆开；不足五人时才在终点爆。穿杨只扩爆圈，不虚增命中上限。
                        Point2 burst = a.Hit.Count >= 5 ? a.LastHit : a.To;
                        float br = 155 + 30 * EC(5, 3);
                        if (V13RouteActive(5, 1) && a.Hit.Count >= 5) br *= 1.15f;
                        AddCircle(5, "blast", "百步", burst, br, a.Power * .9f, .1f, .16f);
                    }
                    if (Aw(5) == 2 && a.Kind == "volley")
                    {
                        EnemyUnit lead = EndlessTarget(5);
                        if (lead != null)
                        {
                            int n = EC(5, 7) > 0 ? 8 : 2;
                            var counts = new Dictionary<int, int>();
                            for (int k = 0; k < n; k++)
                            {
                                int hitCount; counts.TryGetValue(lead.Id, out hitCount); counts[lead.Id] = hitCount + 1;
                                float decay = EC(5, 8) > 0 ? Math.Max(.35f, .75f - .07f * hitCount) : Math.Max(.25f, .62f - .08f * hitCount);
                                if (V13RouteActive(5, 2) && k < 2) decay *= 1.20f;
                                AddCircle(5, "arrow", "归心", lead.Position, 42, a.Power * decay, .08f + k * .05f, .12f).Extra = 1;
                            }
                        }
                    }
                }
            }
            else if (h == 6)
            {
                if (a.Kind == "fan" && a.Extra == 0)
                {
                    if (EC(6, 3) > 0)
                    {
                        var amb = AddCircle(6, "blast", "袭营", a.From, a.Radius * .9f, a.Power * .5f, .12f, .14f);
                        if (V13RouteActive(6, 1)) amb.Phase = "ambush";
                    }
                    if (EC(6, 7) > 0)
                    {
                        EnemyUnit flag = Enemies.Find(x => x.Id == a.TargetEnemyId);
                        Point2 d = flag != null ? RouteDir(flag, flag.Position) : new Point2(1, 0);
                        Point2 perp = new Point2(-d.Y, d.X);
                        float scale = Aw(6) == 2 ? 1.22f : 1f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Point2 at = new Point2(a.From.X + perp.X * 95f * side, a.From.Y + perp.Y * 95f * side);
                            AddCircle(6, "fan", "分兵", at, a.Radius * .7f * scale, a.Power * .55f, .1f, .14f).Extra = 1;
                        }
                    }
                    if (EC(6, 8) > 0 && Aw(6) != 2)
                    {
                        EnemyUnit lead = EndlessTarget(6);
                        if (lead != null) AddLine(6, "slash", "乱阵", lead.Position, RoutePoint(lead, -230), 96, a.Power * .65f, .18f, .14f);
                    }
                    if (Aw(6) == 1)
                    {
                        zhangLiaoExtra = 0;
                        bool ambush = a.Charged;
                        if (a.NoWarn)
                        {
                            zhangLiaoNoWarn++;
                            if (zhangLiaoNoWarn >= 2) { ambush = true; zhangLiaoNoWarn = 0; }
                        }
                        else zhangLiaoNoWarn = 0;
                        // 袭营已经留下独立伏击时，不再追加同名伏兵，避免伏兵套伏兵。
                        if (ambush && EC(6, 3) == 0) AddCircle(6, "blast", "逍遥伏兵", a.From, 120, a.Power * .55f, .34f, .14f);
                    }
                    if (Aw(6) == 2 && a.Extra == 0)
                    {
                        var picks = new List<EnemyUnit>();
                        foreach (var e in Enemies.ToArray())
                        {
                            if (e.Health <= 0 || e.Id == a.TargetEnemyId || Point2.Distance(e.Position, a.From) < 40) continue;
                            picks.Add(e);
                        }
                        picks.Sort((x, y) =>
                        {
                            int tx = x.Definition.IsBoss ? 4 : x.WarningUntil > Time ? 3 : x.Definition.Id == "elite" ? 2 : x.Definition.Id == "cavalry" ? 1 : 0;
                            int ty = y.Definition.IsBoss ? 4 : y.WarningUntil > Time ? 3 : y.Definition.Id == "elite" ? 2 : y.Definition.Id == "cavalry" ? 1 : 0;
                            int c = ty.CompareTo(tx);
                            return c != 0 ? c : y.Travelled.CompareTo(x.Travelled);
                        });
                        int rr = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
                        for (int n = 0; n < picks.Count && n < 2; n++)
                        {
                            var extraFan = AddCircle(6, "fan", "破阵", picks[n].Position, 105, a.Power * (.7f - .12f * (n + 1)), .2f + .16f * (n + 1), .14f);
                            extraFan.Extra = 1;
                            if (V13Rev2) extraFan.RootSequence = rr;
                        }
                        EnemyUnit lead = EndlessTarget(6);
                        // 八百破阵已含末击扫尾；买乱阵后扩大扫尾覆盖，每次根施法仍只扫尾一次。
                        if (lead != null)
                        {
                            float sw = 96 + (EC(6, 8) > 0 ? 32 : 0);
                            if (!V13Rev2 && V13RouteActive(6, 2) && rr == zhangLiaoChaseRoot && zhangLiaoChaseStrongIds.Count >= 2) sw *= 1.20f;
                            var sweep = AddLine(6, "slash", "乱阵", lead.Position, RoutePoint(lead, -230), sw, a.Power * .65f, .72f, .14f);
                            if (V13Rev2) { sweep.RootSequence = rr; sweep.Phase = "zhangliao_sweep"; }
                        }
                    }
                }
            }
            else if (h == 7)
            {
                if (a.Kind == "spin" || a.Kind == "whirl" || a.Kind == "double")
                {
                    // 咬定由本牌或乙觉醒提供；铁腕只增幅戟伤，不能再冒充咬定。
                    if (EC(7, 7) > 0 || Aw(7) == 2)
                    {
                        // 旧档保留全图选敌顺序。新局只从本段实际命中且存活的目标中挂伤。
                        EnemyUnit t = Endless.RulesVersion >= 4 ? SelectEndlessTarget(7, a.Hit) : EndlessTarget(7);
                        if (t != null)
                        {
                            int stacks = EC(7, 7) > 0 ? 1 + EC(7, 7) / 3 : 0;
                            AddCircle(7, "bleed", "咬定", t.Position, 26, a.Power * .2f * (1f + .15f * stacks), .28f, .12f);
                            AddCircle(7, "bleed", "咬定", RoutePoint(t, 10), 26, a.Power * .2f * (1f + .15f * stacks), .62f, .12f);
                        }
                    }
                }
            }
            else if (h == 8)
            {
                if (a.Kind == "counter" && a.Extra == 0)
                {
                    if (EC(8, 3) > 0) AddCircle(8, "counter", "逆浪", a.To, 118, a.Power * .45f, .28f, .16f).Extra = 1;
                    // 列阵与刚烈回潮都只留盾，等下一批越线再反震，不在当次直接补伤害圈。
                    // 刚烈回潮已含盾影；买列阵后延长盾影，不额外生成第二面盾。
                    if (EC(8, 4) > 0 || Aw(8) == 1) { xiahouShieldUntil = Time + 2.2f + (Aw(8) == 1 && EC(8, 4) > 0 ? .8f : 0f); xiahouShieldUsed = false; }
                    EnemyUnit listed = xiahouMarkId > 0 ? Enemies.Find(x => x.Id == xiahouMarkId && x.Health > 0) : null;
                    EnemyUnit tracked = listed ?? EndlessTarget(8);
                    if (EC(8, 8) > 0 && tracked != null)
                    {
                        AddCircle(8, "counter", "索敌", tracked.Position, 100, a.Power * .6f, .32f, .14f).Extra = 1;
                        if (Aw(8) == 2) AddCircle(8, "counter", "余震", tracked.Position, 112, a.Power * .38f, .46f, .14f).Extra = 1;
                    }
                    if (Aw(8) == 2 && tracked != null)
                    {
                        if (EC(8, 7) > 0) { tracked.ArmorBreakUntil = Time + 2.5f; tracked.ArmorBreakRatio = .32f; }
                        bool isListed = listed != null;
                        if (V13Rev2 && V13RouteActive(8, 2))
                        {
                            xiahouSlamMarkId = isListed ? listed.Id : 0;
                            xiahouSlamHitMask = 0;
                        }
                        for (int k = 1; k <= 3; k++)
                        {
                            var sl = AddCircle(8, "counter", "独眼", tracked.Position, 90, a.Power * .62f, .14f * k, .13f);
                            sl.Extra = 1;
                            if (V13RouteActive(8, 2))
                            {
                                if (V13Rev2)
                                {
                                    if (isListed) { sl.Phase = "slam" + k; sl.TargetEnemyId = listed.Id; }
                                }
                                else if (k == 3)
                                { sl.Phase = "slam3"; sl.TargetEnemyId = tracked.Id; }
                            }
                        }
                    }
                }
            }
            else if (h == 12)
            {
                if (a.Kind == "seed" && EC(12, 5) > 0)
                {
                    EnemyUnit other = null; float d = 240;
                    foreach (var e in Enemies.ToArray())
                    {
                        if (e.Health <= 0) continue;
                        float cur = Point2.Distance(e.Position, a.From);
                        if (cur > 30 && cur < d) { d = cur; other = e; }
                    }
                    if (other != null) AddSeed(12, other, a.Power * .58f, 1, true);
                }
            }
            else if (h == 13)
            {
                if (a.Kind == "leap" && a.TargetEnemyId > 0 && a.Extra == a.TargetEnemyId)
                {
                    if (EC(13, 6) > 0 || Aw(13) == 2) ganBells[a.TargetEnemyId] = Time + 3.5f;
                    EnemyUnit host = Enemies.Find(x => x.Id == a.TargetEnemyId && x.Health > 0);
                    // 抵达后若目标低于半血，在跳距约束内继续加站；同一敌人不重访，最多五站。
                    if (host != null && a.Visited != null && a.Visited.Count < 5 && host.Health < .5f * host.MaxHealth)
                    {
                        EnemyUnit next = NextGanStation(host.Position, a.Visited, EC(13, 3) > 0, Growth(13, 0));
                        if (next != null)
                        {
                            a.Visited.Add(next.Id);
                            int index = a.Visited.Count - 1;
                            float scale = (EC(13, 4) > 0 ? .06f : 0f);
                            float rootPower = a.RootPower > 0f ? a.RootPower : a.Power;
                            var leap = AddCircle(13, "leap", "续跳", next.Position, 78 + 10 * EC(13, 0), rootPower * (1f + scale * (index + 1)), .08f, .14f);
                            leap.TargetEnemyId = next.Id; leap.Extra = next.Id; leap.Chain = index;
                            leap.RootPower = rootPower; leap.Visited = a.Visited;
                            leap.Elite = next.Definition.IsBoss || next.Definition.Id == "elite";
                        }
                    }
                    if (Aw(13) == 1 && !ganAwPaid)
                    {
                        ganAwCharge = Math.Min(5, ganAwCharge + 1);
                        bool more = false;
                        foreach (var other in endlessActions)
                            if (!ReferenceEquals(other, a) && other.Hero == 13 && other.Kind == "leap" &&
                                other.TargetEnemyId > 0 && other.Extra == other.TargetEnemyId) { more = true; break; }
                        if (a.Elite || !more)
                        {
                            float rootPower = a.RootPower > 0f ? a.RootPower : a.Power;
                            float rate = .16f + (EC(13, 4) > 0 ? .06f : 0f);
                            var fin = AddCircle(13, "blast", "百骑劫营", a.From, 105, rootPower * rate * ganAwCharge, .05f, .15f);
                            if (V13RouteActive(13, 1) && a.Visited != null && a.Visited.Count >= 3) fin.Phase = "gan_finisher";
                            ganAwPaid = true;
                        }
                    }
                }
            }
        }

        // ---------- 各将基础招式 ----------
        // 默认选敌评分：所有射程、路径与专属限制由调用方的前置判断保留。
        private bool CanAim(EnemyUnit e)
        {
            return e.Health > 0 && (!AutoEndless || (e.Progress < 1 && e.Travelled >= 0 &&
                (e.RouteLength <= 0 || e.Travelled < e.RouteLength) &&
                e.Position.X >= 0 && e.Position.X <= 1920 && e.Position.Y >= 0 && e.Position.Y <= 1080));
        }
        private static float FrontScore(EnemyUnit e)
        {
            return e.RouteLength > 0 ? e.Travelled - e.RouteLength : e.Travelled;
        }
        private bool NearExit(EnemyUnit e)
        {
            return AutoEndless && e.RouteLength > 0 && -FrontScore(e) <= Math.Max(32f, e.MoveSpeed * .65f);
        }
        private float EndlessDefaultScore(int h, EnemyUnit e, Point2? focus)
        {
            if (focus.HasValue) return -Point2.Distance(e.Position, focus.Value);
            if (AutoEndless)
            {
                float front = FrontScore(e);
                if (h == 14) return -e.Health / Math.Max(1f, e.MaxHealth);
                if (h == 0 && Aw(0) == 2 && e.Definition.IsBoss) return 100000f + front;
                if (h == 6) return front + 10000f * (e.WarningUntil > Time ? 4 : e.Definition.IsBoss ? 3 :
                    e.Definition.Id == "elite" ? 2 : e.Definition.Id == "cavalry" ? 1 : 0);
                if (h == 11) return EndlessDispatchScore(DispatchPrefCrowd, e);
                return front;
            }
            if (h == 0 && Aw(0) == 2 && e.Definition.IsBoss) return e.Travelled + 5000;
            if (h == 6)
            {
                int rank = e.Definition.IsBoss ? 3 : e.WarningUntil > Time ? 4 : e.Definition.Id == "elite" ? 2 : e.Definition.Id == "cavalry" ? 1 : 0;
                return rank * 1000 + e.Travelled * .02f;
            }
            if (h == 11)
            {
                int cluster = 0;
                foreach (var o in Enemies) if (o.Health > 0 && Point2.Distance(e.Position, o.Position) <= 140f) cluster++;
                return cluster * 1000f + e.Travelled * .02f;
            }
            return e.Travelled + (e.Definition.IsBoss && h != 5 ? 220 : 0);
        }
        // 临阵调度只改优先顺序：沿用全部合法目标集合，不改伤害、冷却、射程与其他武将。
        private float EndlessDispatchScore(int pref, EnemyUnit e)
        {
            if (pref == DispatchPrefBoss)
            {
                int rank = e.Definition.IsBoss ? 3 : e.Definition.Id == "elite" ? 2 : e.WarningUntil > Time ? 1 : 0;
                return rank * 1000f + e.Travelled * .02f;
            }
            if (pref == DispatchPrefHead) return AutoEndless ? FrontScore(e) : e.Travelled;
            int cluster = 0;
            foreach (var o in Enemies) if (o.Health > 0 && Point2.Distance(e.Position, o.Position) <= 140f) cluster++;
            return cluster * 1000f + e.Travelled * .02f;
        }
        private EnemyUnit EndlessTarget(int h)
        {
            return SelectEndlessTarget(h, null);
        }
        private EnemyUnit SelectEndlessTarget(int h, HashSet<int> hit)
        {
            Point2? focus = EndlessAim(h);
            int pref = focus.HasValue || (h == 7 && hit == null) || (h == 3 && zhangFeiRage < 6f) ? 0 : DispatchPrefOf(h);
            EnemyUnit best = null, defaultBest = null;
            float score = float.MinValue, defaultScore = float.MinValue;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || (hit != null && !hit.Contains(e.Id))) continue;
                float needTravel = h == 9 ? Growth(9, 0) : 380f;
                if ((!AutoEndless || h == 9) && hit == null && e.Travelled < needTravel && !focus.HasValue && !e.Definition.IsBoss) continue;
                if (h == 6 && !focus.HasValue)
                {
                    HeroUnit liao = EndlessUnit(6);
                    if (liao != null && Point2.Distance(e.Position, liao.Position) > Growth(6, 0)) continue;
                }
                if (EndlessRc3Rules && h == 7 && !focus.HasValue)
                {
                    HeroUnit wei = EndlessUnit(7);
                    float maxDist = V13HeroFixes ? DianWeiRadius() : 175f;
                    if (wei != null && Point2.Distance(e.Position, wei.Position) > maxDist) continue;
                }
                float dv = EndlessDefaultScore(h, e, focus);
                // 追击没有强敌时保留原先武将的选敌顺序。
                float v = pref > 0 ? EndlessDispatchScore(pref, e) : dv;
                if (pref == DispatchPrefBoss && !UseDispatchAim(h, e)) v = float.MinValue;
                if (v > score || (AutoEndless && v == score && best != null && e.Id < best.Id)) { score = v; best = e; }
                if (dv > defaultScore || (AutoEndless && dv == defaultScore && defaultBest != null && e.Id < defaultBest.Id)) { defaultScore = dv; defaultBest = e; }
            }
            if (best == null) best = defaultBest;
            // 只有真正改了靶才计入有效改靶次数；没有合法目标时沿用原有回退逻辑。
            if (pref > 0 && best != null && defaultBest != null)
            {
                if (h == 2)
                {
                    if (UseDispatchAim(h, best) && Point2.Distance(ZhouAutoCenter(defaultBest), best.Position) > .01f) dispatchRetargets++;
                }
                else if (best.Id != defaultBest.Id) dispatchRetargets++;
            }
            if (best == null)
            {
                // 张辽的斥候搜索是硬半径：圈外没有合法目标就不应回退到全图最近敌。
                if (AutoEndless || h == 6 || hit != null) return null;
                float d = float.MaxValue;
                foreach (var e in Enemies) { if (e.Health <= 0) continue; float cur = Point2.Distance(e.Position, new Point2(1700, 640)); if (cur < d) { d = cur; best = e; } }
            }
            return best;
        }
        private EnemyUnit EndlessTailTarget(int h, int excludeId, RouteDefinition route = null)
        {
            EnemyUnit best = null;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || e.Id == excludeId) continue;
                if (route != null && e.Route != null && e.Route.Id != route.Id) continue;
                if (best == null || e.Travelled < best.Travelled ||
                    (e.Travelled == best.Travelled && e.Id < best.Id)) best = e;
            }
            return AutoEndless ? best : best ?? EndlessTarget(h);
        }
        private EnemyUnit EndlessLowestHealth(int h, bool byRatio)
        {
            Point2? focus = EndlessAim(h);
            EnemyUnit best = null; float score = float.MaxValue;
            foreach (var e in Enemies)
            {
                if (!CanAim(e)) continue;
                float v = byRatio ? e.Health / Math.Max(1f, e.MaxHealth) : e.Health;
                if (focus.HasValue) v += Point2.Distance(e.Position, focus.Value) * (byRatio ? .0008f : .02f);
                if (v < score) { score = v; best = e; }
            }
            return best;
        }
        private EnemyUnit PickNextEnemy(HashSet<int> exclude, bool crowd)
        {
            EnemyUnit best = null; float bestScore = float.MinValue;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || (exclude != null && exclude.Contains(e.Id))) continue;
                int count = 0;
                if (crowd) foreach (var o in Enemies) if (o.Health > 0 && Point2.Distance(o.Position, e.Position) < 110) count++;
                float v = count * 30 + e.Travelled * .18f;
                if (v > bestScore) { bestScore = v; best = e; }
            }
            return best;
        }
        private Point2 RouteDir(EnemyUnit e, Point2 at)
        {
            Point2 back = RoutePoint(e, -70);
            float dx = at.X - back.X, dy = at.Y - back.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1f) return new Point2(1, 0);
            return new Point2(dx / len, dy / len);
        }
        private bool UseDispatchAim(int h, EnemyUnit target)
        {
            int pref = DispatchPrefOf(h);
            return pref > 0 && (pref != DispatchPrefBoss || target.Definition.IsBoss ||
                target.Definition.Id == "elite" || target.WarningUntil > Time);
        }
        private Point2 ZhouAutoCenter(EnemyUnit target)
        {
            Point2 center = target.Position;
            if (target.Definition.IsBoss || target.Progress >= .76f) return center;
            float best = -1;
            foreach (var c in Enemies)
            {
                if (AutoEndless ? !CanAim(c) || Point2.Distance(target.Position, c.Position) > Growth(2, 0) : c.Travelled < 360) continue;
                float score = c.Progress * (AutoEndless ? .5f : 4f);
                foreach (var o in Enemies) if ((!AutoEndless || CanAim(o)) && Point2.Distance(c.Position, o.Position) < (AutoEndless ? Growth(2, 0) : 140)) score++;
                if (score > best) { best = score; center = c.Position; }
            }
            return center;
        }
        private bool CastEndless(int h)
        {
            HeroUnit hero = EndlessUnit(h);
            if (hero == null || hero.Position.X < -400) return false;
            Point2? focus = EndlessAim(h);
            // 夏侯惇只在实际反击时选敌，轮询冷却不计改靶。
            if (h == 8) { readyEndless[h] = Time + .2f; return false; }
            var target = EndlessTarget(h);
            float pow = BasePower(h), scale = EndlessScale(h);
            if (target == null)
            {
                if (h == 2 && focus.HasValue)
                {
                    // 手动指定空路时允许周瑜预铺火场，不必等敌群出现。
                    Point2 center = focus.Value;
                    float radius = Growth(2, 0);
                    var emptyFire = AddCircle(2, "fire", "落火", center, radius, pow, .06f, .16f);
                    emptyFire.ActionKey = "zhou.fire";
                    emptyFire.ZoneId = AddFire(2, center, radius, pow * (EC(2, 6) > 0 ? 1.15f : 1f));
                    SetLastFireStart(emptyFire.End);
                    readyEndless[h] = Time + Math.Max(1.12f, 1.95f - .05f * EC(2, 5));
                    return true;
                }
                if (h == 3)
                {
                    zhangFeiRage = Math.Min(6f, zhangFeiRage + .0f);
                    readyEndless[h] = Time + .25f; return false;
                }
                readyEndless[h] = Time + .3f; return false;
            }
            Point2 p = target.Position;
            Point2 dir = RouteDir(target, p);
            Point2 aim = focus ?? p;
            if (h == 0)
            {
                float reach = Growth(0, 0), width = Growth(0, 1);
                Point2 a = EndlessClamp(new Point2(aim.X + dir.X * 85, aim.Y + dir.Y * 85)), b = EndlessClamp(new Point2(aim.X - dir.X * reach, aim.Y - dir.Y * reach));
                var cut = AddLine(0, Aw(0) == 1 ? "dragon" : "cut", "横斩", a, b, width, pow, .16f, .22f);
                cut.ActionKey = "guan.cut";
                cut.MaxHits = LegacyEndlessRules ? 4 + (EC(0, 4) > 0 ? 2 : 0) : (V13Rev2 && V13RouteActive(0, 1) ? 5 : 4);
                if (Aw(0) == 2)
                {
                    var duel = AddLine(0, "duel", "单刀", new Point2(aim.X - 75, aim.Y + 80), new Point2(aim.X + 75, aim.Y - 80), width * .82f, pow * .9f, .28f, .14f);
                    duel.MaxHits = 2; duel.RootSequence = cut.Sequence; duel.Chain = 1;
                    duel.ActionKey = "guan.duel"; duel.ActionRoot = cut.Sequence;
                    if (V13Rev2) duel.PrimaryTargets = cut.Hit;
                }
                readyEndless[h] = Time + Math.Max(.95f, 1.65f - .05f * hero.Level);
            }
            else if (h == 1)
            {
                float reach = Growth(1, 0), width = Growth(1, 1);
                Point2 a = new Point2(aim.X - dir.X * 80, aim.Y - dir.Y * 80), b = new Point2(aim.X + dir.X * reach, aim.Y + dir.Y * reach);
                var sp = AddLine(1, "pierce", "穿阵枪", a, b, width, pow, .09f, .2f);
                sp.ActionKey = "zhao.pierce";
                sp.MaxHits = 3;
                sp.RootPower = pow;
                if (Aw(1) == 2) sp.Shared = new HashSet<int>();
                readyEndless[h] = Time + Math.Max(.62f, Growth(1, 2));
            }
            else if (h == 2)
            {
                Point2 center = focus.HasValue || UseDispatchAim(h, target) ? aim : ZhouAutoCenter(target);
                float radius = Growth(2, 0);
                var fire = AddCircle(2, "fire", "落火", center, radius, pow, .06f, .16f);
                fire.ActionKey = "zhou.fire";
                fire.ZoneId = AddFire(2, center, radius, pow * (EC(2, 6) > 0 ? 1.15f : 1f));
                SetLastFireStart(fire.End);
                readyEndless[h] = Time + Math.Max(1.12f, 1.95f - .05f * EC(2, 5));
            }
            else if (h == 3)
            {
                if (zhangFeiRage < 6f) return false;
                // 指定按住时最多等一秒再吼；不按住则六怒立即出手。
                if (focus.HasValue)
                {
                    if (zhangFeiHoldAt <= 0f) zhangFeiHoldAt = Time;
                    if (Time - zhangFeiHoldAt < 1f) return false;
                }
                else zhangFeiHoldAt = 0f;
                zhangFeiHoldAt = 0f;
                zhangFeiRage -= 6f;
                float radius = Growth(3, 1);
                Point2 center = aim;
                int most = 0;
                if (!focus.HasValue && !UseDispatchAim(h, target))
                {
                    foreach (var c in Enemies)
                    {
                        if (AutoEndless ? !CanAim(c) || Point2.Distance(c.Position, aim) > radius : Point2.Distance(c.Position, aim) > 260) continue;
                        int n = 0; foreach (var o in Enemies) if (Point2.Distance(c.Position, o.Position) <= radius) n++;
                        if (n > most) { most = n; center = c.Position; }
                    }
                }
                var primary = AddCircle(3, "roar", "震吼", center, radius, pow, .05f, .18f);
                if (Aw(3) == 2) primary.SharedCounts = new Dictionary<int, int>();
                if (EC(3, 3) > 0 || Aw(3) == 1)
                {
                    var pulledIds = V13Rules ? new HashSet<int>() : null;
                    foreach (var e in Enemies.ToArray())
                    {
                        if (e.Health <= 0 || Point2.Distance(e.Position, center) > radius) continue;
                        float beforeT = e.Travelled;
                        PullToward(e, center, 52f + 8f * EC(3, 3));
                        if (pulledIds != null && !e.Definition.IsBoss && Math.Abs(e.Travelled - beforeT) > 0.5f) pulledIds.Add(e.Id);
                    }
                    if (V13Rules && !inSynergyResolve) V13OnZhangFeiPull(primary.Sequence, pulledIds, center);
                }
                if (EC(3, 5) > 0) AddCircle(3, "roar", "震脚", center, radius * .55f + 18, pow * .72f, .2f, .14f).Extra = 3;
                if (EC(3, 6) > 0 && (!CloseoutRules || Aw(3) == 0))
                    AddCircle(3, "echo", "回音", center, radius * .82f, pow * .62f, .58f, .18f);
                if (EC(3, 7) > 0)
                {
                    Point2 d = RouteDir(target, target.Position);
                    float half = radius * 1.25f, px = -d.Y, py = d.X;
                    Point2 a = new Point2(center.X - d.X * half, center.Y - d.Y * half);
                    Point2 b = new Point2(center.X + d.X * half, center.Y + d.Y * half);
                    for (int k = 0; k < 2; k++)
                    {
                        float off = (k == 0 ? 1f : -1f) * radius * .28f;
                        AddLine(3, "rift", "裂地", new Point2(a.X + px * off, a.Y + py * off), new Point2(b.X + px * off, b.Y + py * off), radius * .62f, pow * .24f, .8f + .3f * k, .2f);
                    }
                }
                readyEndless[h] = Time + .35f;
            }
            else if (h == 4)
            {
                float reach = Growth(4, 1), width = 105 + 24 * EC(4, 1);
                float startTravel = focus.HasValue ? RouteTravelNear(target, focus.Value) : target.Travelled + 180f;
                float endTravel = Math.Max(0f, startTravel - reach);
                Point2 front = RoutePositionAt(target.Route, startTravel), back = RoutePositionAt(target.Route, endTravel);
                var charge = AddLine(4, "charge", "逆冲", front, back, width, pow, .12f, Math.Max(.14f, Growth(4, 0)));
                charge.MaxHits = 8; charge.UseSweep = true; charge.SweepRoute = target.Route; charge.SweepFrom = endTravel; charge.SweepTo = startTravel;
                float pdx = back.X - front.X, pdy = back.Y - front.Y, plen = Math.Max(1f, (float)Math.Sqrt(pdx * pdx + pdy * pdy));
                float px = -pdy / plen, py = pdx / plen;
                if (EC(4, 3) > 0)
                {
                    var leftRider = AddLine(4, "charge", "并辔", new Point2(front.X + px * 58, front.Y + py * 58), new Point2(back.X + px * 58, back.Y + py * 58), width * .9f, pow * .7f, .14f, .22f); leftRider.MaxHits = 6; leftRider.Extra = 1;
                    var rightRider = AddLine(4, "charge", "并辔", new Point2(front.X - px * 58, front.Y - py * 58), new Point2(back.X - px * 58, back.Y - py * 58), width * .9f, pow * .7f, .14f, .22f); rightRider.MaxHits = 6; rightRider.Extra = 1;
                }
                if (EC(4, 5) > 0)
                {
                    var aid = AddLine(4, "charge", "援军", front, back, width * .85f, pow * .62f, .58f, .2f);
                    aid.MaxHits = V13RouteActive(4, 1) ? 8 : 6;
                    aid.Extra = 1; aid.FlagRider = true;
                }
                if (Aw(4) == 1)
                {
                    xiLiangFlag = true;
                    // 首骑立旗；无援军时补一支后骑。第一支后骑穿旗后才在回调中唤出并行双骑。
                    if (EC(4, 5) == 0)
                    {
                        var iron = AddLine(4, "charge", "铁骑", front, back, width * .95f, pow * .78f, .3f, .22f);
                        iron.MaxHits = 8; iron.Extra = 1; iron.FlagRider = true;
                    }
                }
                readyEndless[h] = Time + (EndlessRc3Rules && EC(4, 0) > 0 ? 4.46f : 5f);
            }
            else if (h == 5)
            {
                huangShots++;
                bool volley = huangShots % 3 == 0 || Aw(5) > 0;
                float reach = Growth(5, 2) + (volley ? 260 : 0), width = 56f;
                Point2 start = new Point2(hero.Position.X, hero.Position.Y);
                Point2 shotAim = aim;
                if (V13HeroFixes && !volley && !focus.HasValue)
                {
                    EnemyUnit bestAim = PickHuangZhongNormalTarget(hero, target, reach, width);
                    if (bestAim != null) { shotAim = bestAim.Position; dir = RouteDir(bestAim, shotAim); }
                }
                float rx = shotAim.X - start.X, ry = shotAim.Y - start.Y, rlen = (float)Math.Sqrt(rx * rx + ry * ry);
                Point2 rayDir = rlen > 1f ? new Point2(rx / rlen, ry / rlen) : dir;
                // 射线从将位穿过选中点，不因目标贴近而把出箭点挪走。
                Point2 end = EndlessClamp(new Point2(shotAim.X + rayDir.X * reach, shotAim.Y + rayDir.Y * reach));
                var arrow = AddLine(5, volley ? "volley" : "arrow", volley ? "满弓" : "重箭", start, end, width, pow, .12f, .16f);
                arrow.MaxHits = volley ? (Aw(5) == 1 ? 5 : 6 + EC(5, 3)) : 2 + EC(5, 3);
                readyEndless[h] = Time + Math.Max(.9f, Growth(5, 0));
            }
            else if (h == 6)
            {
                float radius = 140 + 25 * EC(6, 0);
                var fan = AddCircle(6, "fan", "扇斩", p, radius, pow, .6f, .2f);
                fan.TargetEnemyId = target.Id;
                fan.Charged = target.WarningUntil > Time;
                bool noWarn = true; foreach (var e in Enemies) if (e.WarningUntil > Time) noWarn = false;
                fan.NoWarn = noWarn;
                zhangLiaoExtra = target.Id;
                zhangLiaoRotated = false;
                Emit("endless_flag", EndlessRoster.Get(6).Id, hero.Position, p, .6f, "挂旗").TargetEnemyId = target.Id;
                if (V13Rules && !inSynergyResolve) V13OnZhangLiaoFlag(fan.Sequence, target.Id, p);
                if (EC(6, 4) > 0 && target.WarningUntil > Time)
                {
                    foreach (var e in Enemies.ToArray()) if (e.Health > 0 && (e.Definition.Id == "elite" || e.Definition.IsBoss) && Point2.Distance(e.Position, p) < 110) EndlessSlow(e, .8f, .6f);
                }
                readyEndless[h] = Time + Math.Max(1.5f, Growth(6, 1));
            }
            else if (h == 7)
            {
                float radius = Growth(7, 0);
                float pwr = pow * (dianStacks >= 6 ? 1.35f : 1f);
                var primaryDian = AddCircle(7, "spin", dianStacks >= 6 ? "双戟" : "近战", hero.Position, radius, pwr, .04f, .16f);
                primaryDian.MainHand = true;
                if (dianStacks >= 6 && Aw(7) == 1)
                {
                    // 只累计主手第八击开启旋转；旋转副段不反向计数。
                    dianMainHits++;
                    if (dianMainHits >= 8)
                    {
                        dianMainHits = 0;
                        for (int k = 1; k <= 7; k++)
                        {
                            float swirl = pwr * .5f * (k == 7 && EC(7, 5) > 0 ? 1.35f : 1f);
                            float wr = radius * 1.15f * (k == 1 && V13RouteActive(7, 1) ? 1.15f : 1f);
                            AddCircle(7, "whirl", "古之恶来", hero.Position, wr, swirl, .12f * k, .13f);
                        }
                    }
                }
                if (dianStacks >= 6 && Aw(7) == 2 && dianGateTarget == 0)
                {
                    EnemyUnit strong = null;
                    float dwR = DianWeiRadius();
                    foreach (var e in Enemies)
                    {
                        if (e.Health <= 0) continue;
                        if (V13RouteActive(7, 2) && Point2.Distance(e.Position, hero.Position) > dwR) continue;
                        if (strong == null || e.Health > strong.Health) strong = e;
                    }
                    if (strong != null) { dianGateTarget = strong.Id; dianGateHits = 0; }
                }
                // 满层自带副手；双戟牌让副手在未满层更早出现。副手段明确不计主手次数。
                if (dianStacks >= 6 || (EC(7, 3) > 0 && dianStacks >= 4))
                    AddCircle(7, "double", "副手", new Point2(hero.Position.X + 66, hero.Position.Y), radius * .72f, pow * .52f, .18f, .14f);
                if (EC(7, 4) > 0) AddCircle(7, "spin", "恶风", hero.Position, radius * 1.36f, pow * .36f, .26f, .15f);
                if (EC(7, 5) > 0 && EndlessCasts[7] % 3 == 2) AddCircle(7, "spin", "磨盘", hero.Position, radius * 1.2f, pow * .78f, .1f, .18f);
                readyEndless[h] = Time + Math.Max(.35f, 1.05f * (1f - .1f * dianStacks));
            }
            else if (h == 9)
            {
                float markPow = pow * 1.7f * (Growth(9, 2));
                var mark = new EndlessShadow { Hero = 9, EnemyId = target.Id, At = p, End = Time + 3f, Base = markPow };
                endlessShadows.Add(mark);
                Emit("endless_shadow", EndlessRoster.Get(9).Id, hero.Position, p, 3f, "影印").TargetEnemyId = target.Id;
                if (EC(9, 6) > 0)
                {
                    EnemyUnit second = NearestEnemyExcept(p, 260, target.Id);
                    if (second != null) endlessShadows.Add(new EndlessShadow { Hero = 9, EnemyId = second.Id, At = second.Position, End = Time + 3f, Base = markPow * .5f, Sub = true, Splash = EC(9, 8) > 0 });
                }
                readyEndless[h] = Time + Math.Max(1.8f, Growth(9, 1));
            }
            else if (h == 10)
            {
                float radius = Growth(10, 0);
                AddCircle(10, "frost", "寒风", aim, radius, pow * .58f, .08f, .16f);
                if (EC(10, 4) > 0) foreach (var e in Enemies.ToArray()) if (e.Health > 0 && Point2.Distance(e.Position, aim) <= radius) EndlessSlow(e, .7f, .68f);
                if (EC(10, 3) > 0) endlessFrostFields.Add(new EndlessFrostField { At = aim, Radius = radius * .8f, End = Time + 3.6f, Next = Time + .55f });
                if (EC(10, 8) > 0) AddLine(10, "frost", "霜刃", aim, EndlessAlong(aim, RoutePoint(target, -260), 1f), 60, pow * .5f, .12f, .14f).MaxHits = 4;
                readyEndless[h] = Time + 2f;
            }
            else if (h == 11)
            {
                Point2 center = aim;
                float reach = Growth(11, 0), width = Growth(11, 1);
                Point2 start = hero.Position, end = EndlessClamp(EndlessAlong(start, center, 1f + reach / Math.Max(1f, VectorDistance(start, center))));
                bool overlord = endlessRc1 && Aw(11) == 2;
                EnemyUnit marked = target;
                if (overlord)
                {
                    marked = focus.HasValue ? target : EndlessOverlordTarget(target.Position, 0);
                    if (marked == null) marked = target;
                    AddLine(11, "rush", "霸王突进", hero.Position, end, width, pow * .85f, .02f, .09f).MaxHits = 8;
                    for (int strike = 0; strike < 3; strike++)
                    {
                        var thrust = AddLine(11, "overlord_thrust", "江东小霸王·" + (strike + 1),
                            hero.Position, marked.Position, width, pow * .66f, .10f + strike * .20f, .11f);
                        thrust.TargetEnemyId = marked.Id; thrust.Extra = strike + 1;
                    }
                    var drop = AddCircle(11, "overlord_land", "江东小霸王·重落", marked.Position,
                        114 + (EC(11, 8) > 0 ? 42 : 0), pow * 1.15f, .78f, .15f);
                    drop.TargetEnemyId = marked.Id;
                    if (EC(11, 6) > 0)
                    {
                        var extra = AddLine(11, "overlord_thrust", "霸王枪·追刺", hero.Position, marked.Position, width, pow * .7f, .84f, .11f);
                        extra.TargetEnemyId = marked.Id; extra.Extra = 9;
                    }
                    if (EC(11, 5) > 0) AddCircle(11, "land", "急停", end, 125, pow * .62f, .22f, .14f);
                    readyEndless[h] = Time + 2.6f;
                }
                else
                {
                    AddLine(11, "rush", "冲阵", start, end, width, pow, .1f, .22f).MaxHits = 8;
                    if (EC(11, 5) > 0) AddCircle(11, "land", "急停", end, 125, pow * .62f, .22f, .14f);
                    if (EC(11, 8) > 0)
                    {
                        AddCircle(11, "land", "定鼎", end, 155, pow * .7f, .28f, .14f);
                        foreach (var e in Enemies.ToArray()) if (e.Health > 0 && Point2.Distance(e.Position, end) < 155) { e.ArmorBreakUntil = Time + 2.5f; e.ArmorBreakRatio = .32f; }
                    }
                    if (EC(11, 6) > 0)
                    {
                        EnemyUnit strong = EndlessStrongestTarget(-1);
                        if (strong != null) AddLine(11, "rush", "霸王枪", start, strong.Position, width * .7f, pow * .7f, .16f, .16f).MaxHits = 3;
                    }
                    if (EC(11, 7) > 0)
                    {
                        // 三叠不再依赖霸王枪，也不只加一个爆圈；直接做连续三刺。
                        EnemyUnit strong = EndlessStrongestTarget(-1);
                        if (strong != null)
                        {
                            for (int s = 1; s <= 3; s++)
                            {
                                var stab = AddLine(11, "land", "三叠", start, strong.Position, width * .7f, pow * (.42f + .1f * s), .2f + .14f * s, .14f);
                                stab.MaxHits = 2;
                            }
                        }
                    }
                    readyEndless[h] = Time + 5f;
                }
                // 携兵：普通兵按容量被带向落点投影；基础带一人，裹阵扩到最多四人。
                int capacity = 1 + (EC(11, 3) > 0 ? 3 : 0);
                var guards = new List<EnemyUnit>();
                foreach (var e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, end) <= 135f) guards.Add(e);
                var carried = new List<EnemyUnit>();
                var candidates = new List<EnemyUnit>();
                foreach (var e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || e.Definition.IsBoss || guards.Contains(e) || e.Id == target.Id) continue;
                    if (target.Route != null && e.Route != null && e.Route.Id != target.Route.Id) continue;
                    if (EndlessDistLine(e.Position, start, end) > width * .5f + 22f) continue;
                    candidates.Add(e);
                }
                candidates.Sort((x, y) => Point2.Distance(x.Position, start).CompareTo(Point2.Distance(y.Position, start)));
                for (int i = 0; i < candidates.Count && carried.Count < capacity; i++) carried.Add(candidates[i]);
                foreach (var e in carried)
                {
                    float desired = Math.Min(RouteTravelNear(e, end), e.RouteLength * .88f);
                    if (desired > e.Travelled) { ShiftEnemy(e, desired - e.Travelled); SunCarried++; }
                }
                if (V13Rules && !inSynergyResolve) V13OnSunCeCarried(++endlessSeq, carried.Count, guards.Count, end);
                int pairs = Math.Min(3, Math.Min(carried.Count, guards.Count));
                bool hitDamage = EC(11, 4) > 0 || Aw(11) == 1;
                for (int i = 0; i < pairs; i++)
                {
                    EnemyUnit guard = guards[i];
                    if (guard == null || guard.Health <= 0) continue;
                    Point2 at = guard.Position;
                    ShiftEnemy(guard, -24f);
                    if (i == 0 && V13RouteActive(11, 1)) sunCeLandingVulnUntil[guard.Id] = Time + 2f;
                    if (hitDamage)
                    {
                        SunImpacts++;
                        float hitPower = pow * (Aw(11) == 1 ? .48f : .38f) * (EC(11, 4) > 0 ? 1.25f : 1f);
                        AddCircle(11, "blast", Aw(11) == 1 ? "横江破阵" : "迎头", at, 86, hitPower, .06f + .04f * i, .13f);
                    }
                }
            }
            else if (h == 12)
            {
                EnemyUnit victim = AutoEndless ? target : EndlessLowestHealth(h, true) ?? target;
                AddSeed(12, victim, pow, 0, false);
                if (EC(12, 5) > 0)
                {
                    EnemyUnit side = NearestEnemyExcept(victim.Position, 220, victim.Id);
                    if (side != null) AddSeed(12, side, pow * .58f, 1, true);
                }
                readyEndless[h] = Time + 3f;
            }
            else if (h == 13)
            {
                ganAwCharge = 0; ganAwPaid = false;
                var picks = new List<EnemyUnit>();
                var visited = new HashSet<int>();
                float jumpRange = Growth(13, 0);
                Point2 cursor = AutoEndless ? aim : focus ?? new Point2(960, 540);
                bool low = EC(13, 3) > 0;
                for (int i = 0; i < 3 && picks.Count < 5; i++)
                {
                    EnemyUnit next = AutoEndless && i == 0 && (!low || UseDispatchAim(h,target)) ? target : NextGanStation(cursor, visited, low, jumpRange);
                    if (next == null) break;
                    picks.Add(next); visited.Add(next.Id); cursor = next.Position;
                }
                // 夜渡：额外建立一段不按常规跳距筛选的远跳。
                if (EC(13, 5) > 0 && picks.Count < 5 && Enemies.Count > 0)
                {
                    EnemyUnit far = NextGanStation(cursor, visited, false, 4000f);
                    if (far != null) { picks.Add(far); visited.Add(far.Id); cursor = far.Position; }
                }
                float stationScaleBase = (EC(13, 4) > 0 ? .06f : 0f);
                Point2 last = picks.Count > 0 ? picks[0].Position : p;
                for (int i = 0; i < picks.Count; i++)
                {
                    last = picks[i].Position;
                    float stationPow = pow * (1f + stationScaleBase * (i + 1));
                    var leap = AddCircle(13, "leap", "跳袭", last, 78 + 10 * EC(13, 0), stationPow, .08f + i * .22f, .14f);
                    leap.TargetEnemyId = picks[i].Id; leap.Extra = picks[i].Id;
                    leap.Chain = i; leap.RootPower = pow; leap.Visited = visited;
                    leap.Elite = picks[i].Definition.IsBoss || picks[i].Definition.Id == "elite";
                    if (EC(13, 6) > 0 || Aw(13) == 2) AddCircle(13, "leap", "铃响", last, 56, stationPow * .24f, .16f + i * .22f, .12f).Extra = 1;
                }
                if (Aw(13) == 2)
                {
                    var startBell = AddCircle(13, "leap", "铃响", hero.Position, 56, pow * .24f, .1f, .12f);
                    startBell.Extra = 1;
                }
                if (EC(13, 7) > 0 || Aw(13) == 2)
                {
                    // 回营沿已走站点逆序折返，不再原地画圈。
                    float delay = .12f + picks.Count * .22f;
                    int retRoot = ++endlessSeq;
                    for (int i = picks.Count - 1; i >= 0; i--)
                    {
                        var ret = AddCircle(13, "land", "回程", picks[i].Position, 92, pow * .5f, delay + (picks.Count - 1 - i) * .16f, .14f);
                        ret.RootSequence = retRoot;
                    }
                    // 乙已含返程；买回营后才强化起点末击。
                    AddCircle(13, "land", "回营", hero.Position, 108, pow * .82f * (Aw(13) == 2 && EC(13, 7) > 0 ? 1.2f : 1f), delay + picks.Count * .16f, .15f);
                }
                if (picks.Count > 0)
                {
                    if (Aw(13) == 2)
                    {
                        float cutDelay = .16f + picks.Count * .22f;
                        int order = 0;
                        float cutW = 128f;
                        for (int i = picks.Count - 1; i >= 0; i--, order++)
                        {
                            Point2 from = picks[i].Position;
                            Point2 to = i == 0 ? hero.Position : picks[i - 1].Position;
                            // 乙已含截击；买挂铃后延长截击线，买截江后强化截击线。
                            if (EC(13, 6) > 0)
                            {
                                float ex = from.X - to.X, ey = from.Y - to.Y, elen = Math.Max(1f, (float)Math.Sqrt(ex * ex + ey * ey));
                                from = new Point2(from.X + ex / elen * 150f, from.Y + ey / elen * 150f);
                            }
                            var cut = AddLine(13, "cut", "截江", from, to, cutW, pow * .72f * (EC(13, 8) > 0 ? 1.2f : 1f), cutDelay + order * .1f, .18f);
                            cut.MaxHits = 5;
                        }
                    }
                    else if (EC(13, 8) > 0)
                        AddLine(13, "cut", "截江", last, hero.Position, 92, pow * .72f, .16f + picks.Count * .22f, .18f).MaxHits = 5;
                }
                readyEndless[h] = Time + Math.Max(1.6f, Growth(13, 2));
            }
            else if (h == 14)
            {
                EnemyUnit victim = AutoEndless || focus.HasValue ? target : EndlessLowestHealth(14, true);
                if (victim == null) victim = target;
                float threshold = Math.Min(.6f, Growth(14, 2));
                Point2 bombAt = focus.HasValue ? focus.Value : victim.Position;
                var bomb = AddCircle(14, "bomb", "爆弹", bombAt, 85, pow, .34f, .1f);
                bomb.TargetEnemyId = victim.Id; bomb.Extra = 1000;
                bomb.Width = threshold; bomb.FixedCenter = focus.HasValue; bomb.Segment = 1;
                if (EC(14, 7) > 0 && (!CloseoutRules || Aw(14) != 2))
                {
                    EnemyUnit second = null;
                    foreach (var e in Enemies)
                    {
                        if (e.Health <= 0 || e.Id == victim.Id) continue;
                        if (second == null || e.Health / Math.Max(1f, e.MaxHealth) < second.Health / Math.Max(1f, second.MaxHealth)) second = e;
                    }
                    if (second != null)
                    {
                        var qf = AddCircle(14, "bomb", "齐发", second.Position, 80, pow * .72f, .5f, .09f);
                        qf.TargetEnemyId = second.Id; qf.Extra = 1; qf.Width = threshold; qf.Segment = 2;
                    }
                }
                readyEndless[h] = Time + Math.Max(.95f, Growth(14, 0));
            }
            return true;
        }
        private static float VectorDistance(Point2 a, Point2 b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y; return (float)Math.Sqrt(dx * dx + dy * dy);
        }
        private EnemyUnit NearestEnemyExcept(Point2 p, float range, int exclude)
        {
            EnemyUnit best = null; float d = range;
            foreach (var e in Enemies) { if (!CanAim(e) || e.Id == exclude) continue; float cur = Point2.Distance(p, e.Position); if (cur < d) { d = cur; best = e; } }
            return best;
        }
        private EnemyUnit NextGanStation(Point2 from, HashSet<int> visited, bool lowHealth, float range)
        {
            EnemyUnit best = null; float bestScore = float.MaxValue;
            foreach (var e in Enemies)
            {
                if (!CanAim(e) || visited.Contains(e.Id)) continue;
                float d = Point2.Distance(from, e.Position);
                if (d > range) continue;
                float score = lowHealth ? e.Health / Math.Max(1f, e.MaxHealth) + d * .0002f : d;
                if (score < bestScore || (score == bestScore && best != null && e.Id < best.Id)) { bestScore = score; best = e; }
            }
            return best;
        }
        private int AddFire(int h, Point2 at, float radius, float power)
        {
            if (endlessFires.Count >= 6) endlessFires.RemoveAt(0);
            int id = ++endlessZoneSeq;
            endlessFires.Add(new EndlessFire { Id = id, At = at, Radius = radius, Start = Time, End = EndlessCardPreview.FireEnd(Time, EC(2, 1)), Power = power, Hero = h, NextPulse = Time + .36f });
            return id;
        }
        // 火区显示从真实落点时刻开始；规则火伤仍由原有 NextPulse 驱动，不提前或延后判定。
        private void SetLastFireStart(float start)
        {
            if (endlessFires.Count > 0) endlessFires[endlessFires.Count - 1].Start = start;
        }
        private void DetonateSeed(int enemyId, bool manual)
        {
            EndlessSeed seed;
            if (!endlessSeeds.TryGetValue(enemyId, out seed) || seed.Stacks < 3) return;
            endlessSeeds.Remove(enemyId);
            EnemyUnit host = Enemies.Find(x => x.Id == enemyId);
            Point2 at = host != null ? host.Position : seed.At;
            AddCircle(12, "blast", manual ? "夷陵伏火·提前" : "夷陵伏火", at, 130, seed.Power, .02f, .14f);
            var second = AddCircle(12, "blast", "夷陵伏火", at, 130, seed.Power, .26f, .14f);
            if (V13RouteActive(12, 2)) { second.TargetEnemyId = enemyId; second.Phase = "luxun_second"; }
        }
        private void AddSeed(int h, EnemyUnit e, float power, int jumps, bool noSplit, List<Point2> trail = null)
        {
            if (e == null || e.Health <= 0) return;
            EndlessSeed old;
            if (endlessSeeds.TryGetValue(e.Id, out old) && old.Hero == h && h == 12)
            {
                // 合并只续时续力；叠薪必须来自灼烧跳数，不能靠反复施放白拿层数。
                old.End = Math.Max(old.End, EndlessCardPreview.SeedEnd(Time, EC(12, 2))); old.Power = Math.Max(old.Power, power);
                old.NoSplit = old.NoSplit || noSplit;
                return;
            }
            var fresh = new EndlessSeed { Hero = h, EnemyId = e.Id, At = e.Position, End = EndlessCardPreview.SeedEnd(Time, EC(12, 2)), NextTick = Time + .55f, Jumps = jumps, Power = power, NoSplit = noSplit };
            fresh.Trail = trail != null ? new List<Point2>(trail) : new List<Point2>();
            fresh.Trail.Add(e.Position);
            if (fresh.Trail.Count > 4) fresh.Trail.RemoveAt(0);
            endlessSeeds[e.Id] = fresh;
            Emit("endless_seed", EndlessRoster.Get(h).Id, e.Position, e.Position, power, noSplit ? "副火" : "火种").TargetEnemyId = e.Id;
        }
        private void SpreadSeed(EndlessSeed seed, Point2 at)
        {
            if (seed.NoSplit) return;
            int maxJumps = 4 + EC(12, 3);
            if (seed.Jumps >= maxJumps)
            {
                if (EC(12, 8) > 0) AddCircle(seed.Hero, "blast", "焚阵", at, 118, seed.Power * .7f, .02f, .14f);
                return;
            }
            float jumpRange = Growth(12, 0);
            EnemyUnit next = null;
            if (EC(12, 4) > 0)
            {
                float best = float.MaxValue;
                foreach (var e in Enemies)
                {
                    if (e.Health <= 0 || e.Id == seed.EnemyId) continue;
                    if (Point2.Distance(e.Position, at) > jumpRange) continue;
                    float ratio = e.Health / Math.Max(1f, e.MaxHealth);
                    if (ratio < best || (ratio == best && next != null && e.Id < next.Id)) { best = ratio; next = e; }
                }
            }
            else next = NearestEnemyExcept(at, jumpRange, seed.EnemyId);
            if (next == null)
            {
                if (EC(12, 8) > 0) AddCircle(seed.Hero, "blast", "焚阵", at, 118, seed.Power * .7f, .02f, .14f);
                return;
            }
            int jumps = seed.Jumps + 1;
            AddSeed(seed.Hero, next, seed.Power * .86f, jumps, false, seed.Trail);
            if (V13Rules && !inSynergyResolve) V13OnLuXunSeedJump(next, ++endlessSeq);
            if (Aw(12) == 1 && jumps % 3 == 0)
            {
                // 火烧连营：主链最近三名宿主的真实坐标同一时刻爆燃，副链不计。
                var trail = seed.Trail != null ? new List<Point2>(seed.Trail) : new List<Point2>();
                trail.Add(next.Position);
                var hitIds = V13RouteActive(12, 1) ? new HashSet<int>() : null;
                for (int k = Math.Max(0, trail.Count - 3); k < trail.Count; k++)
                {
                    var br = AddCircle(seed.Hero, "blast", "连营", trail[k], 100, seed.Power * .58f, .05f, .14f);
                    if (hitIds != null)
                        foreach (var e in Enemies)
                            if (e.Health > 0 && Point2.Distance(e.Position, trail[k]) <= 100f) hitIds.Add(e.Id);
                }
                if (hitIds != null)
                {
                    EnemyUnit extraN = null; float bestD = 160f;
                    foreach (var e in Enemies)
                    {
                        if (e.Health <= 0 || hitIds.Contains(e.Id)) continue;
                        float d = Point2.Distance(e.Position, next.Position);
                        if (d < bestD || (d == bestD && extraN != null && e.Id < extraN.Id)) { bestD = d; extraN = e; }
                    }
                    if (extraN != null)
                        AddCircle(seed.Hero, "blast", "接炬", extraN.Position, 65, seed.Power * .58f * .40f, .06f, .12f);
                }
            }
        }
        private void AdvanceEndlessStates()
        {
            // 张飞聚怒：阵前有人每秒攒怒，圈内每三人额外加一。
            if (Endless.Roster.Contains(3))
            {
                HeroUnit hf = EndlessUnit(3);
                if (hf != null)
                {
                    EnemyUnit anchor = Enemies.Count > 0 ? EndlessTarget(3) : null;
                    Point2 front = EndlessFocus.HasValue ? EndlessFocus.Value : anchor != null ? anchor.Position : new Point2(1100, 560);
                    float range = 185f + 34f * EC(3, 1);
                    int near = 0;
                    foreach (var e in Enemies) if (e.Health > 0 && Point2.Distance(e.Position, front) <= range) near++;
                    if (near > 0)
                    {
                        // 每三人只取整组，不在两三人之间产生小数蓄怒；洪钟同时扩吼圈与聚怒范围。
                        int groups = near / 3;
                        if (Endless.ShortTrack) groups = Math.Min(groups, 6);
                        float cap = EndlessRc3Rules && EC(3, 5) > 0 ? Math.Max(6f, zhangFeiRage) : 6f;
                        zhangFeiRage = Math.Min(cap, zhangFeiRage + (1f + groups) * (Growth(3, 0)) * (1f / 30f));
                    }
                }
            }
            // 典韦狂意：近身每敌累积一层，上限六；离群掉层，攒劲延缓衰减。
            if (Endless.Roster.Contains(7))
            {
                HeroUnit dw = EndlessUnit(7);
                if (dw != null)
                {
                    int near = 0;
                    foreach (var e in Enemies) if (e.Health > 0 && Point2.Distance(e.Position, dw.Position) <= Growth(7, 0)) near++;
                    int wanted = Math.Min(6, near);
                    if (dianStacks < wanted) dianStacks = wanted;
                    else if (dianStacks > wanted)
                    {
                        // 少敌时死守牌保留狂意；其余按层衰减，离群基础每秒两层，攒劲分级延缓。
                        bool hold = EC(7, 6) > 0 && Enemies.Count <= 2;
                        if (!hold)
                        {
                            dianTimer += 1f / 30f;
                            float decay = Growth(7, 1);
                            if (dianTimer >= decay) { dianTimer = 0; dianStacks = Math.Max(0, dianStacks - 1); }
                        }
                    }
                    if (dianStacks < 6) dianMainHits = 0;
                    if (dianGateTarget != 0)
                    {
                        EnemyUnit locked = Enemies.Find(x => x.Id == dianGateTarget && x.Health > 0);
                        if (locked == null) { dianGateTarget = 0; dianGateHits = 0; }
                        else if (V13Rev2 && V13RouteActive(7, 2))
                        {
                            HeroUnit dwHero = EndlessUnit(7);
                            if (dwHero != null && Point2.Distance(locked.Position, dwHero.Position) > DianWeiRadius())
                            { dianGateTarget = 0; dianGateHits = 0; }
                        }
                    }
                }
            }
            // 夏侯惇警戒线：同一名敌人反复越线只计一次，Boss 也只计一次。
            if (Endless.Roster.Contains(8))
            {
                int max = Aw(8) == 2 ? 9 : 6;
                float line = 370f - 14f * EC(8, 0);
                var crossedNow = new List<EnemyUnit>();
                foreach (var e in Enemies.ToArray())
                {
                    if (e.Health <= 0 || e.Travelled < line) continue;
                    if (xiahouSeen.Add(e.Id)) crossedNow.Add(e);
                }
                // 先汇总本批首次越线者，蓄格与盾可同时订阅，不能第二次 Add 时把整批吞掉。
                foreach (var e in crossedNow)
                {
                    int add = 1 + (e.Definition.IsBoss || e.Definition.Id == "elite" ? 1 : 0);
                    xiahouCharges = Math.Min(max, xiahouCharges + add);
                    if (V13Rules && !inSynergyResolve) V13OnXiahouCross(e);
                    if (xiahouCharges >= max) ReleaseXiahou(max);
                }
                if (xiahouShieldUntil > Time && !xiahouShieldUsed && crossedNow.Count > 0)
                {
                    xiahouShieldUsed = true;
                    EnemyUnit e = crossedNow[0];
                    HeroUnit xh = EndlessUnit(8);
                    if (xh != null)
                    {
                        Point2 front = RoutePoint(e, -60), back = RoutePoint(e, -340);
                        float shW = (120 + 25 * EC(8, 0)) * (V13RouteActive(8, 1) ? 1.25f : 1f);
                        var shieldWave = AddLine(8, "counter", "回潮", front, back, shW, BasePower(8) * .55f, .02f, .16f);
                        shieldWave.MaxHits = 8; shieldWave.Extra = 1;
                        if (EC(8, 5) > 0)
                        {
                            var recoil = AddLine(8, "counter", "反潮", back, front, 130, BasePower(8) * .55f, .01f, .16f);
                            recoil.MaxHits = 8; recoil.Extra = 1;
                        }
                    }
                }
                else if (xiahouShieldUntil <= Time) xiahouShieldUsed = false;
            }
            if (ganBells.Count > 64) { var expiredBells = new List<int>(); foreach (var pair in ganBells) if (pair.Value <= Time) expiredBells.Add(pair.Key); foreach (int id in expiredBells) ganBells.Remove(id); }
            // 司马懿影印到期结算；宿主提前死亡时留原地（迁印牌另行转移）。
            for (int i = endlessShadows.Count - 1; i >= 0; i--)
            {
                var sh = endlessShadows[i];
                if (Time < sh.End) continue;
                endlessShadows.RemoveAt(i);
                EnemyUnit host = Enemies.Find(x => x.Id == sh.EnemyId);
                Point2 at = host != null ? host.Position : sh.At;
                float dmg = sh.Base + sh.Recorded * .3f;
                AddCircle(9, "shadowburst", "影印结算", at, EC(9, 5) > 0 ? 118 : 60, dmg, .02f, .15f);
                if (sh.Sub && sh.Splash) AddCircle(9, "shadowburst", "连坐", at, 86, dmg * .55f, .06f, .14f);
                if (V13Rules && !inSynergyResolve) V13OnSimaShadowExpire(sh, host);
                if (Aw(9) == 2 && !sh.Sub)
                {
                    int n = 0;
                    foreach (var other in Enemies.ToArray())
                    {
                        if (n >= 2 || other.Health <= 0 || other.Id == sh.EnemyId) continue;
                        if (Point2.Distance(other.Position, at) > 190) continue;
                        // 十面埋伏已含副印；买伏笔后扩大副印爆炸半径。
                        float subR = (70 + (EC(9, 6) > 0 ? 30 : 0)) * (n == 0 && V13RouteActive(9, 2) ? 1.25f : 1f);
                        AddCircle(9, "shadowburst", "埋伏", other.Position, subR, dmg * .4f, .07f + .05f * n, .14f);
                        // 十面埋伏自带副印也应触发连坐，但只是溅射，不新增影印记账。
                        if (EC(9, 8) > 0) AddCircle(9, "shadowburst", "连坐", other.Position, 76, dmg * .4f * .55f, .1f + .05f * n, .14f);
                        n++;
                    }
                }
            }
            // 冬营霜地：驻留期间反复给圈内后入者附霜，不再只延迟炸一圈。
            for (int i = endlessFrostFields.Count - 1; i >= 0; i--)
            {
                var field = endlessFrostFields[i];
                if (Time >= field.End) { endlessFrostFields.RemoveAt(i); continue; }
                if (Time < field.Next) continue;
                field.Next = Time + .58f;
                foreach (var e in Enemies.ToArray())
                    if (e.Health > 0 && Point2.Distance(e.Position, field.At) <= field.Radius) AddFrost(e, false);
            }
            // 郭嘉霜冻：冻结结束自然碎冰；每次冻结只碎一次。
            if (endlessFrost.Count > 0)
            {
                var keys = new List<int>(endlessFrost.Keys);
                foreach (int id in keys)
                {
                    EndlessFrost f = endlessFrost[id];
                    EnemyUnit host = Enemies.Find(x => x.Id == id);
                    if (host == null || host.Health <= 0) { endlessFrost.Remove(id); continue; }
                    if (Time - f.LastHit > Growth(10, 1)) { endlessFrost.Remove(id); continue; }
                    if (f.Frozen && Time < f.FreezeEnd && NearExit(host))
                    {
                        ShatterEndlessFrost(host, f, false);
                        continue;
                    }
                    if (f.Frozen && Time >= f.FreezeEnd)
                    {
                        if (endlessRc1 && Aw(10) == 2)
                        {
                            ShatterEndlessFrost(host, f, true);
                            continue;
                        }
                        bool cracked = f.Cracked, natural = f.Natural, noWind = f.NoWind;
                        f.Frozen = false; f.Stacks = 0; f.FreezeEnd = 0f; f.Cracked = false; f.Natural = false; f.NoWind = false;
                        AddCircle(10, "shatter", "碎冰", host.Position, 95 + (EC(10, 7) > 0 ? 45 : 0), BasePower(10) * .8f * (cracked ? 1.25f : 1f), .02f, .14f);
                        if (EC(10, 5) > 0) foreach (var o in Enemies.ToArray()) if (o.Health > 0 && o.Id != id && Point2.Distance(o.Position, host.Position) < 140) AddFrost(o, false);
                        if (Aw(10) == 1 && natural && !noWind)
                        {
                            EnemyUnit tail = EndlessTailTarget(10, id, host.Route);
                            if (tail != null)
                            {
                                // 向队尾送路径寒风；沿途每名新敌只加一霜，派生风不再生风。
                                float extraWind = V13RouteActive(10, 1) ? 60f : 0f;
                                var wind = AddLine(10, "frost", "千里冰封", host.Position, tail.Position, 150 + 28 * EC(10, 0), BasePower(10) * .45f, .12f, .16f);
                                wind.Extra = 9; wind.UseSweep = true; wind.SweepRoute = host.Route;
                                wind.SweepFrom = Math.Max(0f, Math.Min(host.Travelled, tail.Travelled) - extraWind);
                                wind.SweepTo = Math.Max(host.Travelled, tail.Travelled);
                            }
                        }
                    }
                }
            }
            // 飞星：传火有可测的传递间隔，飞星牌缩短它而不是只缩施放周期。
            for (int i = endlessSeedJumps.Count - 1; i >= 0; i--)
            {
                if (Time < endlessSeedJumps[i].When) continue;
                var jump = endlessSeedJumps[i];
                endlessSeedJumps.RemoveAt(i);
                SpreadSeed(jump.Seed, jump.At);
            }
            for (int i = endlessBombSigns.Count - 1; i >= 0; i--)
                if (Time >= endlessBombSigns[i].End) endlessBombSigns.RemoveAt(i);
            // 陆逊火种：独立跳数结算；到期或耗尽爆裂。
            if (endlessSeeds.Count > 0)
            {
                var list = new List<int>(endlessSeeds.Keys);
                foreach (int id in list)
                {
                    EndlessSeed seed;
                    if (!endlessSeeds.TryGetValue(id, out seed)) continue;
                    EnemyUnit host = Enemies.Find(x => x.Id == id);
                    if (host == null || host.Health <= 0)
                    {
                        endlessSeeds.Remove(id);
                        if (V13HeroFixes) HandleLuXunSeedDeath(id, seed, host != null ? host.Position : seed.At);
                        continue;
                    }
                    seed.At = host.Position;
                    if (AutoEndless && seed.Stacks >= 3 && Aw(12) == 2)
                    {
                        if (seed.DetonateAt <= 0f) seed.DetonateAt = Time + 1f;
                        if (Time >= seed.DetonateAt) DetonateSeed(id, false);
                        else if (NearExit(host)) DetonateSeed(id, true);
                        continue;
                    }
                    if (Time >= seed.End)
                    {
                        endlessSeeds.Remove(id);
                        float blast = EC(12, 7) > 0 ? seed.Power * 1.2f : seed.Power * .3f;
                        // 候风不是单纯提高到期伤害，而是留出一秒延迟增伤窗口。
                        AddCircle(12, "blast", "候风", host.Position, EC(12, 7) > 0 ? 120 : 80, blast,
                            EC(12, 7) > 0 ? 1f : .02f, .14f);
                        continue;
                    }
                    if (seed.Stacks >= 3 && Aw(12) == 2)
                    {
                        if (seed.DetonateAt <= 0f) seed.DetonateAt = Time + 1f;
                        if (Time >= seed.DetonateAt) DetonateSeed(id, false);
                        continue;
                    }
                    if (Time >= seed.NextTick)
                    {
                        seed.NextTick = Time + .62f;
                        float dmg = seed.Power * .42f * (1f + .15f * seed.Stacks);
                        EndlessHit(12, host, dmg, false, "fire");
                        // 每次灼烧跳数自然加薪；积薪让每跳再叠一层，夷陵伏火首跳额外一层。
                        int gain = 1 + (EC(12, 6) > 0 ? 1 : 0) + (Aw(12) == 2 && seed.Stacks == 0 ? 1 : 0);
                        seed.Stacks = Math.Min(3, seed.Stacks + gain);
                        if (seed.Stacks >= 3 && Aw(12) == 2 && seed.DetonateAt <= 0f) seed.DetonateAt = Time + 1f;
                    }
                }
            }
            // 周瑜火场：独立跳数；连营相邻火带加层；封江目标灼烧 +45%；赤壁/燎原/赤壁鏖兵。
            if (endlessFires.Count > 0)
            {
                for (int i = endlessFires.Count - 1; i >= 0; i--)
                {
                    var f = endlessFires[i];
                    if (Time < f.End) continue;
                    // 乙路线强化（燎原）：熄灭前取样当前仍处于两片及以上火场交叠处的敌人
                    HashSet<int> overlapIds = null;
                    if (V13RouteActive(2, 2) && EC(2, 7) > 0 && endlessFires.Count >= 2)
                    {
                        overlapIds = new HashSet<int>();
                        for (int ei = 0; ei < Enemies.Count; ei++)
                        {
                            var en = Enemies[ei];
                            if (en.Health <= 0) continue;
                            int cov = 0;
                            for (int fi = 0; fi < endlessFires.Count; fi++)
                                if (Point2.Distance(en.Position, endlessFires[fi].At) <= endlessFires[fi].Radius) cov++;
                            if (cov >= 2) overlapIds.Add(en.Id);
                        }
                    }
                    endlessFires.RemoveAt(i);
                    if (EC(2, 7) > 0 && Enemies.Count > 0)
                    {
                        var wildfire = AddCircle(2, "blast", "燎原", f.At, f.Radius, f.Power * .8f, .02f, .14f);
                        wildfire.ActionKey = "zhou.wildfire"; wildfire.ZoneId = f.Id;
                        if (overlapIds != null && overlapIds.Count > 0)
                        {
                            if (V13Rev2) wildfire.PrimaryTargets = overlapIds;
                            else wildfire.Shared = overlapIds;
                        }
                    }
                }
                if (Time >= endlessBurnAt && endlessFires.Count > 0)
                {
                    endlessBurnAt = Time + Math.Max(.2f, .4f - .04f * EC(2, 5));
                    int blasts = 0;
                    var snap = Enemies.ToArray();
                    for (int i = 0; i < snap.Length; i++)
                    {
                        var e = snap[i];
                        if (e.Health <= 0) continue;
                        int covers = 0, coverZone = 0; bool inBand = false;
                        for (int j = 0; j < endlessFires.Count; j++)
                        {
                            if (Point2.Distance(e.Position, endlessFires[j].At) <= endlessFires[j].Radius)
                            {
                                covers++;
                                if (coverZone == 0) coverZone = endlessFires[j].Id;
                            }
                            else if (j > 0 && (Aw(2) == 1 || EC(2, 3) > 0) && EndlessDistLine(e.Position, endlessFires[j - 1].At, endlessFires[j].At) < 72) inBand = true;
                        }
                        if (covers == 0 && !inBand) continue;
                        if (EC(2, 4) > 0) EndlessSlow(e, .45f, .64f);
                        // 火带只负责连营覆盖；只有两处真实火场同时覆盖才进入赤壁鏖兵的重叠档。
                        float dmg = BasePower(2) * .62f * (Growth(2, 2)) * (Aw(2) == 2 ? (covers >= 2 ? 2f : 1.25f) : 1f);
                        float douse;
                        if (dousedUntilEndless.TryGetValue(e.Id, out douse) && douse > Time) dmg *= 1.45f;
                        int oldRoot = endlessCtxRoot, oldActionRoot = endlessCtxActionRoot, oldZone = endlessCtxZone, oldSequence = endlessCtxSequence;
                        string oldKey = endlessCtxKey, oldPhase = endlessCtxPhase;
                        float oldDirX = endlessCtxDirX, oldDirY = endlessCtxDirY;
                        endlessCtxRoot = 0; endlessCtxActionRoot = 0; endlessCtxZone = coverZone;
                        endlessCtxKey = "zhou.fire.tick"; endlessCtxSequence = 0; endlessCtxPhase = "burn";
                        // 持续火伤不推人；也不能继承外层施法的受力方向。
                        endlessCtxDirX = 0f; endlessCtxDirY = 0f;
                        try { EndlessHit(2, e, dmg, false, "fire"); }
                        finally
                        {
                            endlessCtxRoot = oldRoot; endlessCtxActionRoot = oldActionRoot; endlessCtxZone = oldZone; endlessCtxSequence = oldSequence;
                            endlessCtxKey = oldKey; endlessCtxPhase = oldPhase;
                            endlessCtxDirX = oldDirX; endlessCtxDirY = oldDirY;
                        }
                        if (Aw(2) == 2 && e.Health <= 0 && blasts < 12)
                        {
                            blasts++;
                            var burnout = AddCircle(2, "blast", "爆燃", e.Position, 105 + 9 * Math.Min(3, covers), dmg * .8f, .02f, .14f);
                            burnout.ActionKey = "zhou.burnout";
                        }
                    }
                }
            }
            // 孙尚香预热火签与炸弹屯签：一炮定音已在上限触发；重彩在炸弹结算中触发。
        }
        private readonly Dictionary<int, float> dousedUntilEndless = new Dictionary<int, float>();
        private void ReleaseXiahou(int max)
        {
            HeroUnit xh = EndlessUnit(8);
            if (xh == null) { xiahouCharges = 0; return; }
            EnemyUnit lead = null;
            if (EC(8, 7) > 0)
            {
                // 怒目先择强敌：首领/精锐/蓄力优先，再取高血量目标；没有才回退队首。
                foreach (var e in Enemies)
                {
                    if (e.Health <= 0) continue;
                    if (lead == null) { lead = e; continue; }
                    int newRank = e.Definition.IsBoss ? 4 : e.Definition.Id == "elite" ? 3 : e.WarningUntil > Time ? 2 : 0;
                    int oldRank = lead.Definition.IsBoss ? 4 : lead.Definition.Id == "elite" ? 3 : lead.WarningUntil > Time ? 2 : 0;
                    if (newRank > oldRank || (newRank == oldRank && e.Health > lead.Health)) lead = e;
                }
            }
            if (lead == null) lead = EndlessTarget(8);
            if (lead == null) { xiahouCharges = 0; return; }
            float extra = EC(8, 6) > 0 ? 1.35f : 1f;
            Point2 front = RoutePoint(lead, -50), back = RoutePoint(lead, -(280 + 60 * EC(8, 3)));
            float width = Growth(8, 0);
            xiahouMarkId = EC(8, 7) > 0 || Aw(8) == 2 ? lead.Id : -1;
            EndlessCasts[8]++;
            var wave = AddLine(8, "counter", "回潮反击", front, back, width, BasePower(8) * extra, .04f, .18f);
            wave.MaxHits = 10;
            // 余怒三级保留 1/2/3 格，不再全部压成 1 格。
            xiahouCharges = EC(8, 1);
        }
        private void ShatterEndlessFrost(EnemyUnit host, EndlessFrost frost, bool natural)
        {
            if (!frost.Frozen || host.Health <= 0) return;
            frost.Frozen = false; frost.Stacks = 0; frost.FreezeEnd = 0f; frost.NoWind = false; frost.Natural = false;
            Point2 at = host.Position;
            float power = BasePower(10), radius = 95 + (EC(10, 7) > 0 ? 45 : 0);
            AddCircle(10, "shatter", natural ? "自然碎冰" : AutoEndless ? "临门碎冰" : "集火引碎", at, radius, power * .8f * (frost.Cracked ? 1.25f : 1f), .02f, .14f);
            int marks = (Aw(10) == 2 ? 1 : 0) + (frost.Cracked ? 1 : 0);
            frost.Cracked = false;
            var marked = new List<EnemyUnit>();
            foreach (EnemyUnit e in Enemies.ToArray())
            {
                if (e.Id == host.Id || e.Health <= 0 || Point2.Distance(e.Position, at) > radius + 95) continue;
                EndlessFrost nearby;
                if (Aw(10) == 2 && endlessFrost.TryGetValue(e.Id, out nearby) && (nearby.Frozen || nearby.Cracked))
                {
                    marks += (nearby.Frozen ? 1 : 0) + (nearby.Cracked ? 1 : 0);
                    nearby.Frozen = false; nearby.Cracked = false; nearby.Stacks = 0; nearby.FreezeEnd = 0;
                    marked.Add(e);
                }
                if (EC(10, 5) > 0 && Point2.Distance(e.Position, at) < 140) AddFrost(e, false);
            }
            if (Aw(10) != 2) return;
            var inner = AddCircle(10, "shatter_ring", "碎玉惊雷·内圈", at, radius + 42, power * .55f, .21f, .1f);
            AddCircle(10, "shatter_ring", "碎玉惊雷·外圈", at, radius + 95, power * .48f, .36f, .1f).Hit = inner.Hit;
            marked.Sort((a, b) => a.Id.CompareTo(b.Id));
            for (int i = 0; i < Math.Min(3, marks / 3); i++)
            {
                EnemyUnit pick = null;
                if (i == 0 && V13RouteActive(10, 2))
                {
                    foreach (var e in Enemies)
                        if (e.Health > 0 && (e.Definition.Id == "elite" || e.Definition.IsBoss) && Point2.Distance(e.Position, at) <= radius + 95)
                        { pick = e; break; }
                }
                Point2 strike = pick != null ? pick.Position : (marked.Count == 0 ? at : marked[i % marked.Count].Position);
                var ic = AddCircle(10, "thunder", "碎玉惊雷·冰锥", strike, 65, power * .72f, .49f + .08f * i, .1f);
                if (i == 0 && V13RouteActive(10, 2)) ic.Phase = "first_icicle";
            }
        }
        private void AddFrost(EnemyUnit e, bool natural, bool noWind = false)
        {
            if (e == null || e.Health <= 0) return;
            EndlessFrost f;
            if (!endlessFrost.TryGetValue(e.Id, out f)) { f = new EndlessFrost(); endlessFrost[e.Id] = f; }
            if (f.Frozen) return;
            f.Stacks++; f.LastHit = Time; f.Natural = f.Natural || natural; f.NoWind = f.NoWind || noWind;
            if (f.Stacks >= 2)
            {
                // 普通敌真正冻结一秒；首领只吃缩短减速但仍可碎裂。凝露延长霜痕，不延长冻结。
                f.Frozen = true; f.Stacks = 0; f.FreezeEnd = Time + 1f;
                if (EC(10, 6) > 0) f.Cracked = true;
                EndlessStun(e, 1f);
            }
        }
        private static Point2 OverlapPoint(Point2 a, float ra, Point2 b, float rb)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d <= .001f) return a;
            float lo = Math.Max(0f, d - rb), hi = Math.Min(d, ra);
            if (lo > hi) { float mid = (lo + hi) * .5f; lo = mid; hi = mid; }
            float s = (lo + hi) * .5f / d;
            return new Point2(a.X + dx * s, a.Y + dy * s);
        }
        private void DetonateBombSigns(List<EndlessBombSign> signs)
        {
            if (signs == null || signs.Count == 0) return;
            // 齐发：乙已有合爆，购牌后只加强合爆段，不凭空追加新签。
            float burstMul = EC(14, 7) > 0 ? 1.2f : 1f;
            for (int i = 0; i < signs.Count; i++)
                AddCircle(14, "blast", "一炮定音", signs[i].At, signs[i].Radius + 24f, signs[i].Power * burstMul, .02f + .02f * i, .15f);
            // 只有两处实际伤害圆相交（含相切）才追加一次震荡；重彩牌扩大这次震荡。
            for (int i = 0; i < signs.Count; i++)
                for (int j = i + 1; j < signs.Count; j++)
                {
                    float ri = signs[i].Radius + 24f, rj = signs[j].Radius + 24f;
                    if (Point2.Distance(signs[i].At, signs[j].At) > ri + rj) continue;
                    Point2 mid = OverlapPoint(signs[i].At, ri, signs[j].At, rj);
                    float r = (100f + (EC(14, 8) > 0 ? 50f : 0f)) * (signs.Count >= 3 && V13RouteActive(14, 2) ? 1.20f : 1f);
                    AddCircle(14, "blast", "一炮定音·震荡", mid, r, signs[i].Power * burstMul * .55f, .2f, .14f);
                    return;
                }
        }
        private void ResolveBomb(EndlessAction a)
        {
            EnemyUnit host = Enemies.Find(x => x.Id == a.TargetEnemyId);
            // 逐兔：飞行后追当前最低生命比例残敌，不再切到绝对血量最低；手动指定爆心仍固定。
            if (!a.FixedCenter && EC(14, 5) > 0)
            {
                EnemyUnit chase = EndlessLowestHealth(14, true);
                if (chase != null) host = chase;
            }
            Point2 at = a.FixedCenter ? a.To : (host != null ? host.Position : a.To);
            float threshold = a.Width;
            bool big = host != null && host.Health < threshold * host.MaxHealth;
            float radius = big ? 150f : 86f;
            float power = a.Power * (big ? 1.55f : .8f);
            if (EndlessRc3Rules && EC(14, 6) > 0)
            {
                for (int s = 0; s < endlessBombSigns.Count; s++)
                {
                    var sign = endlessBombSigns[s];
                    if (Time < sign.End && Point2.Distance(at, sign.At) <= sign.Radius + radius)
                    {
                        power *= 1.18f;
                        break;
                    }
                }
            }
            var ev = Emit("endless_bomb", EndlessRoster.Get(14).Id, a.From, at, radius, big ? "大爆" : "小爆");
            ev.TargetEnemyId = a.TargetEnemyId; ev.SkillRange = radius;
            int bombRoot = a.RootSequence == 0 ? a.Sequence : a.RootSequence;
            ev.AttackSequenceId = a.Sequence; ev.RootSequence = bombRoot; ev.Segment = a.Segment; ev.Phase = "confirm";
            ev.ActionKey = "bomb.confirm"; ev.ActionRoot = bombRoot; ev.ImpactAt = Time; ev.DamageTag = "blast";
            var hit = AddCircle(14, "blast", big ? "爆弹大爆" : "爆弹小爆", at, radius, power, .0f, .02f);
            hit.Hit = a.Hit; hit.RootSequence = bombRoot; hit.Phase = "blast";
            if (V13Rules && !inSynergyResolve && a.Extra == 1000) V13OnSunShangxiangMainBomb(bombRoot, at);
            // 重彩只在两枚真实爆炸区域相交（含相切）时追加一次冲击，命中点取交叠区内。
            bool overlap = false; Point2 overlapAt = at;
            for (int i = endlessBombMarks.Count - 1; i >= 0; i--)
            {
                var mark = endlessBombMarks[i];
                if (Time >= mark.End) { endlessBombMarks.RemoveAt(i); continue; }
                if (overlap) continue;
                if (Point2.Distance(at, mark.At) <= radius + mark.Radius)
                {
                    overlap = true;
                    overlapAt = OverlapPoint(at, radius, mark.At, mark.Radius);
                }
            }
            if (overlap && EC(14, 8) > 0)
                AddCircle(14, "blast", "重彩", overlapAt, radius * .75f, power * .32f, .14f, .13f);
            endlessBombMarks.Add(new EndlessBombMark { At = at, Radius = radius, End = Time + 3f });
            if (EC(14, 3) > 0 && a.Extra != 1)
            {
                EnemyUnit near = NearestEnemyExcept(at, 220, a.TargetEnemyId);
                if (near != null) { var b = AddCircle(14, "bomb", "弹跳", near.Position, 66, power * .55f, .22f, .09f); b.TargetEnemyId = near.Id; b.Width = threshold; b.Extra = 1; }
            }
            if (EC(14, 4) > 0)
            {
                for (int k = 0; k < 2; k++) AddCircle(14, "blast", "子母", new Point2(at.X + (k == 0 ? -62 : 62), at.Y + 18), 62, power * .4f, .14f, .12f);
            }
            if (EC(14, 6) > 0 || Aw(14) == 2)
            {
                // 乙自带火签；买预热后才每轮首签额外扩大，后两签与下一轮重新按首签计算。
                float signRadius = 86f + (Aw(14) == 2 && EC(14, 6) > 0 && endlessBombSigns.Count == 0 ? 24f : 0f);
                if (Aw(14) == 2 && endlessBombSigns.Count >= 2)
                {
                    var burst = new List<EndlessBombSign>(endlessBombSigns);
                    burst.Add(new EndlessBombSign { At = at, Radius = signRadius, Power = power * .9f, End = Time + 4f });
                    endlessBombSigns.Clear();
                    DetonateBombSigns(burst);
                }
                else
                {
                    endlessBombSigns.Add(new EndlessBombSign { At = at, Radius = signRadius, Power = power * .9f, End = Time + 4f });
                    while (endlessBombSigns.Count > 3) endlessBombSigns.RemoveAt(0);
                }
            }
            if (Aw(14) == 1 && big && a.Extra != 1 && !a.Chased)
            {
                // 每根首个合格大爆只追一轮：弹跳和齐发不触发，单敌时三弹合一。
                a.Chased = true;
                var candidates = new List<EnemyUnit>();
                foreach (var e in Enemies) if (e.Health > 0 && e.Id != a.TargetEnemyId) candidates.Add(e);
                candidates.Sort((x, y) =>
                {
                    int c = (x.Health / Math.Max(1f, x.MaxHealth)).CompareTo(y.Health / Math.Max(1f, y.MaxHealth));
                    return c != 0 ? c : x.Id.CompareTo(y.Id);
                });
                if (candidates.Count == 0 && host != null && host.Health > 0) candidates.Add(host);
                if (candidates.Count == 1)
                    AddCircle(14, "blast", "枭姬连珠·合一", candidates[0].Position, 70, power * 1.35f, .06f, .13f);
                else
                {
                    if (V13RouteActive(14, 1))
                        candidates.Sort((x, y) => { int c = x.Health.CompareTo(y.Health); return c != 0 ? c : x.Id.CompareTo(y.Id); });
                    for (int n = 0; n < candidates.Count && n < 3; n++)
                    {
                        var ch = AddCircle(14, "blast", "枭姬连珠", candidates[n].Position, 70, power * .45f, .06f + .06f * n, .13f);
                        if (n == 0 && V13RouteActive(14, 1)) ch.Phase = "sx_chase1";
                    }
                }
            }
        }
        public void GetEndlessZones(List<EndlessZoneInfo> into)
        {
            into.Clear();
            for (int i = 0; i < endlessFires.Count; i++) into.Add(new EndlessZoneInfo { Id = endlessFires[i].Id, At = endlessFires[i].At, Radius = endlessFires[i].Radius, Start = endlessFires[i].Start, End = endlessFires[i].End, Hero = endlessFires[i].Hero });
        }
        private void AdvanceEndlessEffects()
        {
            // 当前持续状态均在 AdvanceEndlessStates 中按独立时钟结算；保留入口便于后续阶段追加。
        }
    }
}
