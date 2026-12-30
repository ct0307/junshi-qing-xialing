using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 可序列化线性同余序列；抽将、抽牌各自独立，跨平台与跨版本重放一致。
    public sealed class EndlessRng
    {
        public uint State;
        public EndlessRng(uint seed) { State = seed == 0 ? 0x9E3779B9u : seed; }
        public int Next(int count)
        {
            if (count <= 1) { State = State * 1664525u + 1013904223u; return 0; }
            State = State * 1664525u + 1013904223u;
            return (int)((State >> 15) % (uint)count);
        }
    }

    public sealed class EndlessDraft
    {
        public const int LegacyCombatRevision = 2;
        public const int CurrentCombatRevision = 3;
        public const int V13RulesVersion = 7;
        public const int V13CombatRevisionRev1 = 1;
        public const string V13ConfigVersionRev1 = "v1.3-alpha1";
        public const int V13CombatRevision = 2;
        public const string V13ConfigVersion = "v1.3-r2";
        public const int V2RulesVersion = 8;
        public const int V2CombatRevisionP1 = 1;
        public const string V2ConfigVersionP1 = "v2.0-p1";
        public const int V2CombatRevisionP15 = 2;
        public const string V2ConfigVersionP15 = "v2.0-p1.5";
        public const int V2CombatRevisionRc1 = 3;
        public const string V2ConfigVersionRc1 = "v2.0-rc1";
        public const int V2CombatRevisionRc2 = 4;
        public const string V2ConfigVersionRc2 = "v2.0-rc2";
        public const int V2CombatRevisionRc3 = 5;
        public const string V2ConfigVersionRc3 = "v2.0-rc3";
        public const int V2CombatRevisionRc4 = 6;
        public const string V2ConfigVersionRc4 = "v2.0-rc4";
        public const int V2CombatRevisionRc5 = 7;
        public const string V2ConfigVersionRc5 = "v2.0-rc5";
        public const int V2CombatRevisionRc6 = 8;
        public const string V2ConfigVersionRc6 = "v2.0-rc6";
        public const int V2CombatRevisionRc7 = 9;
        public const string V2ConfigVersionRc7 = "v2.0-rc7";
        public const int V2CombatRevisionRc8 = 10;
        public const string V2ConfigVersionRc8 = "v2.0-rc8";
        public const int V2CombatRevisionRc9 = 11;
        public const string V2ConfigVersionRc9 = "v2.0-rc9";
        public const int V2CombatRevisionRc10 = 12;
        public const string V2ConfigVersionRc10 = "v2.0-rc10";
        public const int V2CombatRevisionRc11 = 13;
        public const string V2ConfigVersionRc11 = "v2.0-rc11";
        public const int V2CombatRevision = V2CombatRevisionRc10;
        public int Seed, PoolSize, RulesVersion;
        public int CombatRevision { get; private set; }
        public string ConfigVersion { get; private set; }
        public EndlessRng RecruitRng, CardRng;
        public int Funds { get; private set; }
        public int OfferSerial { get; private set; }
        public int RecruitSerial { get; private set; }
        public bool SeatSwapUsed { get; private set; }
        // 物理席位 -> 武将编号（仅规则 7 用于与招募顺序分离）；-1 表示空席。
        public readonly int[] SeatOrder = { -1, -1, -1, -1, -1 };
        public readonly int[] Levels = new int[EndlessRoster.StandardCount];
        public readonly int[] Awaken = new int[EndlessRoster.MaxPool];
        public readonly List<int> Opening = new List<int>(), Guests = new List<int>(), Roster = new List<int>(), Offers = new List<int>();
        public int Pending { get; private set; }
        public EndlessV2Economy V2 { get; private set; }
        private readonly List<int> order = new List<int>();

        public EndlessDraft(int seed, int poolSize = EndlessRoster.MaxPool, int rulesVersion = 6)
            : this(seed, poolSize, rulesVersion, DefaultCombatRevision(rulesVersion <= 0 ? 1 : rulesVersion))
        {
        }
        public static string ConfigVersionFor(int rulesVersion, int combatRevision)
        {
            if (rulesVersion == V2RulesVersion)
            {
                if (combatRevision == V2CombatRevisionP1) return V2ConfigVersionP1;
                if (combatRevision == V2CombatRevisionP15) return V2ConfigVersionP15;
                if (combatRevision == V2CombatRevisionRc1) return V2ConfigVersionRc1;
                if (combatRevision == V2CombatRevisionRc2) return V2ConfigVersionRc2;
                if (combatRevision == V2CombatRevisionRc3) return V2ConfigVersionRc3;
                if (combatRevision == V2CombatRevisionRc4) return V2ConfigVersionRc4;
                if (combatRevision == V2CombatRevisionRc5) return V2ConfigVersionRc5;
                if (combatRevision == V2CombatRevisionRc6) return V2ConfigVersionRc6;
                if (combatRevision == V2CombatRevisionRc7) return V2ConfigVersionRc7;
                if (combatRevision == V2CombatRevisionRc8) return V2ConfigVersionRc8;
                if (combatRevision == V2CombatRevisionRc9) return V2ConfigVersionRc9;
                if (combatRevision == V2CombatRevisionRc10) return V2ConfigVersionRc10;
                if (combatRevision == V2CombatRevisionRc11) return V2ConfigVersionRc11;
                return null;
            }
            if (rulesVersion != V13RulesVersion) return null;
            if (combatRevision == V13CombatRevisionRev1) return V13ConfigVersionRev1;
            if (combatRevision == V13CombatRevision) return V13ConfigVersion;
            return null;
        }
        public static int DefaultCombatRevision(int effectiveRules)
        {
            if (effectiveRules == V2RulesVersion) return V2CombatRevision;
            if (effectiveRules == V13RulesVersion) return V13CombatRevision;
            if (effectiveRules == 6) return CurrentCombatRevision;
            return 0;
        }
        public EndlessDraft(int seed, int poolSize, int rulesVersion, int combatRevision)
        {
            if (rulesVersion < 0 || rulesVersion > V2RulesVersion) throw new ArgumentOutOfRangeException("rulesVersion");
            int effectiveRules = rulesVersion == 0 ? 1 : rulesVersion;
            if (!IsValidCombatRevision(effectiveRules, combatRevision)) throw new ArgumentOutOfRangeException("combatRevision");
            if (poolSize < 3) poolSize = 3;
            if (poolSize > EndlessRoster.MaxPool) poolSize = EndlessRoster.MaxPool;
            Seed = seed; PoolSize = poolSize; RulesVersion = effectiveRules; CombatRevision = combatRevision;
            ConfigVersion = ConfigVersionFor(effectiveRules, combatRevision);
            RecruitRng = new EndlessRng((uint)(seed * 2 + 1));
            CardRng = new EndlessRng((uint)(seed * 2 + 2));
            Funds = (RulesVersion == V2RulesVersion && CombatRevision >= V2CombatRevisionP15) ? 140 : 200;
            Pending = -1; OfferSerial = 0; RecruitSerial = 0; SeatSwapUsed = false;
            for (int i = 0; i < SeatOrder.Length; i++) SeatOrder[i] = -1;
            if (RulesVersion == V2RulesVersion)
            {
                V2 = new EndlessV2Economy();
                V2.BindRevision(CombatRevision);
                if (CombatRevision <= V2CombatRevisionP15)
                    for (int i = 0; i < EndlessV2Defs.Phase1TrioPool.Length; i++) order.Add(EndlessV2Defs.Phase1TrioPool[i]);
                else
                    for (int i = 0; i < poolSize; i++) order.Add(i);
            }
            else
            {
                for (int i = 0; i < poolSize; i++) order.Add(i);
            }
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = RecruitRng.Next(i + 1), x = order[i]; order[i] = order[j]; order[j] = x;
            }
            if (RulesVersion >= 5) { Guests.AddRange(order); DealRecruit(); return; }
            for (int i = 0; i < 3 && i < order.Count; i++) Opening.Add(order[i]);
            for (int i = 3; i < order.Count; i++) Guests.Add(order[i]);
        }
        // 仅在席位变化时抽取。约束通过有限候选池实现，取消和读详情不会推进序列。
        private void DealRecruit()
        {
            Opening.Clear();
            if (Roster.Count >= EndlessRoster.MaxSeats) return;
            var pool = new List<int>(Guests);
            while (Opening.Count < 3 && pool.Count > 0)
            {
                var options = pool;
                if (Opening.Count == 0 && Roster.Count == 0) options = pool.FindAll(EndlessRoster.CanLead);
                else if (Opening.Count == 0 && Roster.Count >= 3) options = pool.FindAll(h => EndlessRoster.RoleGroup(h) != 3);
                else if (Opening.Count == 1) options = pool.FindAll(h => EndlessRoster.RoleGroup(h) != EndlessRoster.RoleGroup(Opening[0]));
                if (options.Count == 0) options = pool;
                int pick = options[RecruitRng.Next(options.Count)];
                Opening.Add(pick); pool.Remove(pick);
            }
            if (Opening.Count > 1)
            {
                int index = RecruitRng.Next(Opening.Count), first = Opening[0];
                Opening[0] = Opening[index]; Opening[index] = first;
            }
            if (RulesVersion == V13RulesVersion || RulesVersion == V2RulesVersion) RecruitSerial++;
        }
        public int PhysicalSeatOf(int h)
        {
            if (RulesVersion != V13RulesVersion) return Roster.IndexOf(h);
            for (int i = 0; i < SeatOrder.Length; i++) if (SeatOrder[i] == h) return i;
            return Roster.IndexOf(h);
        }
        public int HeroAtSeat(int seat)
        {
            if (seat < 0 || seat >= EndlessRoster.MaxSeats) return -1;
            if (RulesVersion != V13RulesVersion) return seat < Roster.Count ? Roster[seat] : -1;
            return SeatOrder[seat];
        }
        public bool CanSwapOnHire(int batch, int swapSeat)
        {
            return RulesVersion == V13RulesVersion && !SeatSwapUsed &&
                batch >= 1 && batch < EndlessRoster.MaxSeats && batch == Roster.Count &&
                swapSeat >= 0 && swapSeat < batch && SeatOrder[swapSeat] >= 0;
        }
        public bool HireChoice(int h, int batch)
        {
            if (RulesVersion < 5 || batch != Roster.Count || Pending >= 0 || Price < 0 || Funds < Price ||
                !Opening.Contains(h) || !Guests.Remove(h)) return false;
            Funds -= Price; Roster.Add(h);
            if (RulesVersion == V13RulesVersion && batch >= 0 && batch < SeatOrder.Length) SeatOrder[batch] = h;
            DealRecruit();
            // 发牌前传授本将第一招，不占研习次数、保底或主将里程碑。
            if (V2Rules && CombatRevision >= V2CombatRevisionRc10 && batch == 0) V2.TeachBasic(h);
            if (V2Rules) { if (V2 != null) V2.DealOffers(this, false); }
            else if (Offers.Count == 0 || (Rc3Rules && Offers.Count < 3)) Draw();
            return true;
        }
        // 规则 7 原子招募+换位：先校验全部条件，再一次性扣费、入阵、交换物理席位、发新候选。
        public bool HireChoiceWithSwap(int h, int batch, int swapSeat, int expectedRecruitSerial = -1)
        {
            if (RulesVersion != V13RulesVersion) return false;
            if (expectedRecruitSerial >= 0 && expectedRecruitSerial != RecruitSerial) return false;
            if (!CanSwapOnHire(batch, swapSeat)) return false;
            if (Pending >= 0 || Price < 0 || Funds < Price) return false;
            if (h < 0 || h >= PoolSize || !Opening.Contains(h) || !Guests.Contains(h)) return false;
            int displaced = SeatOrder[swapSeat];
            if (displaced < 0 || displaced == h || !Roster.Contains(displaced)) return false;
            Guests.Remove(h);
            Funds -= Price;
            Roster.Add(h);
            SeatOrder[batch] = displaced;
            SeatOrder[swapSeat] = h;
            SeatSwapUsed = true;
            DealRecruit();
            if (Offers.Count == 0 || (Rc3Rules && Offers.Count < 3)) Draw();
            return true;
        }
        internal void Earn(int money) { if (money > 0) Funds += money; }
        // 临阵调度专用：只减余额，不动候选、随机序列、等级与觉醒。
        internal void Spend(int money) { if (money > 0 && Funds >= money) Funds -= money; }
        internal void SetPending(int heroId) { Pending = heroId; }
        internal void BumpOfferSerial() { OfferSerial++; }
        public int Level(int id) { return Levels[id]; }
        public int CardLevel(int h, int k) { return Levels[h * EndlessRoster.CardsPerHero + k]; }
        public int HeroTotal(int h)
        {
            int sum = 0; for (int k = 0; k < 9; k++) sum += Levels[h * 9 + k]; return sum;
        }
        public int HeroOwned(int h)
        {
            int sum = 0; for (int k = 0; k < 9; k++) if (Levels[h * 9 + k] > 0) sum++; return sum;
        }
        public bool IsOpen { get { return Roster.Count == 0 && Opening.Count > 0; } }
        public int Price { get { return Roster.Count == 0 ? EndlessRoster.OpenCost : Roster.Count >= EndlessRoster.MaxSeats ? -1 : EndlessRoster.SeatCosts[Roster.Count]; } }
        public bool ShortTrack { get { return RulesVersion >= 6; } }
        // 仅规则 6 的 RC3（CombatRevision=3）及规则 7 显式继承 RC3 正确行为；RC2 保留 ShortTrack 八阶经济。
        public bool Rc3Rules { get { return (RulesVersion == 6 && CombatRevision == CurrentCombatRevision) || RulesVersion == V13RulesVersion; } }
        public bool V13Rules { get { return RulesVersion == V13RulesVersion; } }
        public bool V2Rules { get { return RulesVersion == V2RulesVersion; } }
        public static bool IsValidCombatRevision(int rulesVersion, int combatRevision)
        {
            if (rulesVersion == V2RulesVersion) return combatRevision >= V2CombatRevisionP1 && combatRevision <= V2CombatRevisionRc11;
            if (rulesVersion == V13RulesVersion) return combatRevision == V13CombatRevisionRev1 || combatRevision == V13CombatRevision;
            if (rulesVersion == 6) return combatRevision == LegacyCombatRevision || combatRevision == CurrentCombatRevision;
            return rulesVersion >= 1 && rulesVersion <= 5 && combatRevision == 0;
        }
        public int RankLimit { get { return ShortTrack ? 8 : EndlessRoster.MaxLevel; } }
        public int WakeRank { get { return ShortTrack ? 4 : EndlessRoster.AwakenLevel; } }
        private static readonly int[] Prices = {100,150,220,300,380};
        public int StudyPrice
        {
            get
            {
                if (V2Rules && V2 != null) return V2.StudyPrice;
                if (!ShortTrack) return EndlessRoster.CardCost;
                int count = 0;
                foreach (int hero in Roster) count += HeroTotal(hero);
                return Prices[Math.Min(4, count / 8)];
            }
        }
        public bool IsLegal(int id)
        {
            if (id < 0 || id >= PoolSize * 9) return false;
            int h = id / 9, k = id % 9;
            if (!Roster.Contains(h)) return false;
            if (ShortTrack && HeroTotal(h) >= RankLimit) return false;
            int cap = !ShortTrack && k < 3 ? 3 : 1;
            if (Levels[id] >= cap) return false;
            if (!EndlessRoster.MeetsPrerequisite(this, h, k)) return false;
            return true;
        }
        public List<int> Candidates()
        {
            var list = new List<int>();
            foreach (int h in Roster)
                for (int k = 0; k < 9; k++)
                {
                    int id = h * 9 + k;
                    if (IsLegal(id)) list.Add(id);
                }
            return list;
        }
        public bool HireOpening(int h)
        {
            if (RulesVersion >= 5) return HireChoice(h, 0);
            if (Pending >= 0 || Roster.Count != 0 || Funds < EndlessRoster.OpenCost || !Opening.Contains(h)) return false;
            Funds -= EndlessRoster.OpenCost;
            Roster.Add(h);
            Opening.Clear();
            Guests.Clear();
            foreach (int x in order) if (x != h) Guests.Add(x);
            Draw();
            return true;
        }
        // 从增援池等概率抽取下一人；成功返回其编号，失败返回 -1 且不改变状态。
        public int HireNext()
        {
            if (RulesVersion >= 5 || Pending >= 0 || Roster.Count == 0 || Roster.Count >= EndlessRoster.MaxSeats || Guests.Count == 0) return -1;
            int price = Price; if (price < 0 || Funds < price) return -1;
            int h;
            if (RulesVersion >= 2)
            {
                int index = RecruitRng.Next(Guests.Count);
                h = Guests[index]; Guests.RemoveAt(index);
            }
            else
            {
                // 旧版回放固定取增援池首位；新规则只从当前未上阵者均匀抽取。
                h = Guests[0]; Guests.RemoveAt(0);
            }
            Funds -= price; Roster.Add(h);
            if (Offers.Count == 0) Draw();
            return h;
        }
        private bool FirstPurchase
        {
            get
            {
                if (Roster.Count == 0) return false;
                if (RulesVersion < 2)
                {
                    if (Roster.Count != 1) return false;
                    int only = Roster[0];
                    for (int k = 0; k < 9; k++) if (Levels[only * 9 + k] > 0) return false;
                    return true;
                }
                foreach (int h in Roster)
                {
                    if (Awaken[h] > 0) return false;
                    for (int k = 0; k < 9; k++) if (Levels[h * 9 + k] > 0) return false;
                }
                return true;
            }
        }
        private bool FirstPurchaseAction(int h, int k)
        {
            return RulesVersion < 2 ? EndlessRoster.IsAction(k) : EndlessRoster.IsActionWhitelist(h, k);
        }
        private void Fill(List<int> target, EndlessRng rng, HashSet<int> used, bool leadAction)
        {
            target.Clear();
            int lead = Roster.Count > 0 ? Roster[0] : -1;
            if (leadAction && lead >= 0)
            {
                var acts = new List<int>();
                for (int k = 3; k < 9; k++) { int id = lead * 9 + k; if (FirstPurchaseAction(lead, k) && IsLegal(id)) acts.Add(id); }
                if (acts.Count > 0) { target.Add(acts[rng.Next(acts.Count)]); used.Add(lead); }
            }
            int guard = 0;
            while (target.Count < 3 && guard++ < 64)
            {
                var pools = new List<int>();
                foreach (int h in Roster)
                {
                    if (used.Contains(h)) continue;
                    bool any = false;
                    for (int k = 0; k < 9; k++) { int id = h * 9 + k; if (IsLegal(id) && !target.Contains(id)) { any = true; break; } }
                    if (any) pools.Add(h);
                }
                if (pools.Count == 0)
                {
                    used.Clear();
                    bool leftover = false;
                    foreach (int h in Roster)
                        for (int k = 0; k < 9; k++) { int id = h * 9 + k; if (IsLegal(id) && !target.Contains(id)) { leftover = true; break; } }
                    if (!leftover) break;
                    continue;
                }
                int hero = pools[rng.Next(pools.Count)];
                var cards = new List<int>();
                for (int k = 0; k < 9; k++) { int id = hero * 9 + k; if (IsLegal(id) && !target.Contains(id)) cards.Add(id); }
                if (cards.Count == 0) { used.Add(hero); continue; }
                target.Add(cards[rng.Next(cards.Count)]);
                used.Add(hero);
            }
        }
        private void Draw()
        {
            var used = new HashSet<int>();
            Fill(Offers, CardRng, used, FirstPurchase);
            OfferSerial++;
        }
        public bool CanRefresh
        {
            get
            {
                if (Pending >= 0 || Funds < EndlessRoster.RefreshCost + (ShortTrack ? StudyPrice : 0) || (Rc3Rules ? Offers.Count == 0 : Offers.Count != 3)) return false;
                foreach (int id in Candidates()) if (!Offers.Contains(id)) return true;
                return false;
            }
        }
        public bool Refresh()
        {
            if (!CanRefresh) return false;
            var old = new List<int>(Offers);
            var trialOffers = new List<int>();
            uint saved = CardRng.State;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var used = new HashSet<int>();
                Fill(trialOffers, CardRng, used, FirstPurchase);
                int wantCount = Rc3Rules ? Math.Min(3, Candidates().Count) : 3;
                if (trialOffers.Count < wantCount) continue;
                bool changed = false;
                foreach (int id in trialOffers) if (!old.Contains(id)) { changed = true; break; }
                if (!changed) continue;
                if (FirstPurchase)
                {
                    bool action = false;
                    foreach (int id in trialOffers) if (FirstPurchaseAction(id / 9, id % 9)) { action = true; break; }
                    if (!action) continue;
                }
                Funds -= EndlessRoster.RefreshCost;
                Offers.Clear(); Offers.AddRange(trialOffers); OfferSerial++;
                return true;
            }
            CardRng.State = saved;
            // 当随机抽取恰好反复落在旧牌上时，保留两张并强制替换至少一张，仍保证首抽动作牌。
            var outside = Candidates().FindAll(x => !old.Contains(x));
            if (outside.Count == 0) return false;
            trialOffers.Clear();
            int keep = 2;
            for (int i = 0; i < keep && i < old.Count; i++) trialOffers.Add(old[i]);
            int first = outside[CardRng.Next(outside.Count)];
            trialOffers.Add(first);
            if (FirstPurchase)
            {
                bool action = false;
                foreach (int id in trialOffers) if (FirstPurchaseAction(id / 9, id % 9)) { action = true; break; }
                if (!action)
                {
                    var acts = Candidates().FindAll(x => FirstPurchaseAction(x / 9, x % 9));
                    if (acts.Count > 0) trialOffers[0] = acts[CardRng.Next(acts.Count)];
                }
            }
            Funds -= EndlessRoster.RefreshCost;
            Offers.Clear(); Offers.AddRange(trialOffers); OfferSerial++;
            return true;
        }
        public bool Buy(int id) { return Buy(id, OfferSerial); }
        // 候选轮次用于拒绝上一轮按钮留下的旧点击；上一轮牌即使再次出现，也不能连续成交。
        public bool Buy(int id, int offerSerial)
        {
            if (offerSerial != OfferSerial) return false;
            if (Pending >= 0 || !Offers.Contains(id) || !IsLegal(id) || Funds < StudyPrice) return false;
            Funds -= StudyPrice;
            Levels[id]++;
            int h = id / 9;
            if (HeroTotal(h) == WakeRank && Awaken[h] == 0) Pending = h;
            if (Pending < 0) Draw();
            return true;
        }
        public bool ChooseAwaken(int choice)
        {
            if (Pending < 0 || choice < 1 || choice > 2) return false;
            Awaken[Pending] = choice; Pending = -1;
            if (V2Rules && V2 != null)
            {
                V2.DealOffers(this, true, V2.Rc7PendingPurchasedAwakening);
                V2.Rc7PendingPurchasedAwakening = false;
            }
            else Draw();
            return true;
        }
        // 调试、测试与存档用只读快照；不改变随机状态。
        public EndlessDraftState Capture()
        {
            return new EndlessDraftState { Seed = Seed, PoolSize = PoolSize, RulesVersion = RulesVersion, CombatRevision = CombatRevision, ConfigVersion = ConfigVersion,
                RecruitState = RecruitRng.State, CardState = CardRng.State,
                Funds = Funds, Pending = Pending, OfferSerial = OfferSerial, RecruitSerial = RecruitSerial, SeatSwapUsed = SeatSwapUsed,
                SeatOrder = RulesVersion == V13RulesVersion ? (int[])SeatOrder.Clone() : null,
                Levels = (int[])Levels.Clone(), Awaken = (int[])Awaken.Clone(),
                Order = order.ToArray(), Opening = Opening.ToArray(), Guests = Guests.ToArray(), Roster = Roster.ToArray(), Offers = Offers.ToArray() };
        }
        public static bool ValidateSeatOrder(int[] roster, int[] seatOrder)
        {
            if (roster == null || seatOrder == null || seatOrder.Length != EndlessRoster.MaxSeats) return false;
            var seen = new HashSet<int>();
            for (int i = 0; i < roster.Length; i++)
            {
                int h = seatOrder[i];
                if (h < 0 || !seen.Add(h)) return false;
            }
            for (int i = roster.Length; i < seatOrder.Length; i++)
                if (seatOrder[i] != -1) return false;
            for (int i = 0; i < roster.Length; i++)
                if (!seen.Contains(roster[i])) return false;
            return true;
        }
        public static EndlessDraft Restore(EndlessDraftState s)
        {
            if (s == null || s.RulesVersion < 0 || s.RulesVersion > V2RulesVersion || s.PoolSize < 3 || s.PoolSize > EndlessRoster.MaxPool || s.Levels == null || s.Levels.Length != EndlessRoster.StandardCount ||
                s.Awaken == null || s.Awaken.Length != EndlessRoster.MaxPool || s.Roster == null || s.Roster.Length > EndlessRoster.MaxSeats || s.Funds < 0) return null;
            int effectiveRules = s.RulesVersion > 0 ? s.RulesVersion : 1;
            int effectiveCombat = effectiveRules == 6 && s.CombatRevision == 0 ? CurrentCombatRevision : s.CombatRevision;
            if (!IsValidCombatRevision(effectiveRules, effectiveCombat)) return null;
            if (effectiveRules == V13RulesVersion)
            {
                string expectedConfig = ConfigVersionFor(V13RulesVersion, effectiveCombat);
                if (!string.IsNullOrEmpty(s.ConfigVersion) && s.ConfigVersion != expectedConfig) return null;
                if (s.SeatOrder != null && !ValidateSeatOrder(s.Roster, s.SeatOrder)) return null;
            }
            var d = new EndlessDraft(s.Seed, s.PoolSize, effectiveRules, effectiveCombat);
            d.RecruitRng.State = s.RecruitState == 0 ? 1u : s.RecruitState;
            d.CardRng.State = s.CardState == 0 ? 1u : s.CardState;
            d.Funds = s.Funds; d.Pending = s.Pending; d.OfferSerial = s.OfferSerial;
            d.RecruitSerial = s.RecruitSerial; d.SeatSwapUsed = s.SeatSwapUsed;
            if (!string.IsNullOrEmpty(s.ConfigVersion)) d.ConfigVersion = s.ConfigVersion;
            Array.Copy(s.Levels, d.Levels, s.Levels.Length); Array.Copy(s.Awaken, d.Awaken, s.Awaken.Length);
            d.order.Clear(); d.Guests.Clear(); d.Opening.Clear(); d.Roster.Clear(); d.Offers.Clear();
            if (s.Order != null) d.order.AddRange(s.Order);
            if (s.Opening != null) d.Opening.AddRange(s.Opening);
            if (s.Guests != null) d.Guests.AddRange(s.Guests);
            if (s.Roster != null) d.Roster.AddRange(s.Roster);
            if (s.Offers != null) d.Offers.AddRange(s.Offers);
            for (int i = 0; i < d.SeatOrder.Length; i++) d.SeatOrder[i] = -1;
            if (effectiveRules == V13RulesVersion)
            {
                if (s.SeatOrder != null) Array.Copy(s.SeatOrder, d.SeatOrder, d.SeatOrder.Length);
                else for (int i = 0; i < d.Roster.Count; i++) d.SeatOrder[i] = d.Roster[i];
            }
            return d;
        }
    }

    [Serializable]
    public sealed class EndlessDraftState
    {
        public int Seed, PoolSize, Funds, Pending, RulesVersion, CombatRevision, OfferSerial, RecruitSerial;
        public string ConfigVersion;
        public bool SeatSwapUsed;
        public uint RecruitState, CardState;
        public int[] Levels, Awaken, Order, Opening, Guests, Roster, Offers, SeatOrder;
    }
}
