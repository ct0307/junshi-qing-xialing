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
        public int Seed, PoolSize, RulesVersion;
        public EndlessRng RecruitRng, CardRng;
        public int Funds { get; private set; }
        public int OfferSerial { get; private set; }
        public readonly int[] Levels = new int[EndlessRoster.StandardCount];
        public readonly int[] Awaken = new int[EndlessRoster.MaxPool];
        public readonly List<int> Opening = new List<int>(), Guests = new List<int>(), Roster = new List<int>(), Offers = new List<int>();
        public int Pending { get; private set; }
        private readonly List<int> order = new List<int>();

        public EndlessDraft(int seed, int poolSize = EndlessRoster.MaxPool, int rulesVersion = 6)
        {
            if (poolSize < 3) poolSize = 3;
            if (poolSize > EndlessRoster.MaxPool) poolSize = EndlessRoster.MaxPool;
            Seed = seed; PoolSize = poolSize; RulesVersion = rulesVersion <= 0 ? 1 : rulesVersion;
            RecruitRng = new EndlessRng((uint)(seed * 2 + 1));
            CardRng = new EndlessRng((uint)(seed * 2 + 2));
            Funds = 200; Pending = -1; OfferSerial = 0;
            for (int i = 0; i < poolSize; i++) order.Add(i);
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
        }
        public bool HireChoice(int h, int batch)
        {
            if (RulesVersion < 5 || batch != Roster.Count || Pending >= 0 || Price < 0 || Funds < Price ||
                !Opening.Contains(h) || !Guests.Remove(h)) return false;
            Funds -= Price; Roster.Add(h);
            DealRecruit();
            if (Offers.Count == 0 || (ShortTrack && Offers.Count < 3)) Draw();
            return true;
        }
        internal void Earn(int money) { if (money > 0) Funds += money; }
        // 临阵调度专用：只减余额，不动候选、随机序列、等级与觉醒。
        internal void Spend(int money) { if (money > 0 && Funds >= money) Funds -= money; }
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
        public int RankLimit { get { return ShortTrack ? 8 : EndlessRoster.MaxLevel; } }
        public int WakeRank { get { return ShortTrack ? 4 : EndlessRoster.AwakenLevel; } }
        private static readonly int[] Prices = {100,150,220,300,380};
        public int StudyPrice
        {
            get
            {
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
                if (Pending >= 0 || Funds < EndlessRoster.RefreshCost + (ShortTrack ? StudyPrice : 0) || (ShortTrack ? Offers.Count == 0 : Offers.Count != 3)) return false;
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
                int wantCount = ShortTrack ? Math.Min(3, Candidates().Count) : 3;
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
            Draw();
            return true;
        }
        // 调试、测试与存档用只读快照；不改变随机状态。
        public EndlessDraftState Capture()
        {
            return new EndlessDraftState { Seed = Seed, PoolSize = PoolSize, RulesVersion = RulesVersion, RecruitState = RecruitRng.State, CardState = CardRng.State,
                Funds = Funds, Pending = Pending, OfferSerial = OfferSerial, Levels = (int[])Levels.Clone(), Awaken = (int[])Awaken.Clone(),
                Order = order.ToArray(), Opening = Opening.ToArray(), Guests = Guests.ToArray(), Roster = Roster.ToArray(), Offers = Offers.ToArray() };
        }
        public static EndlessDraft Restore(EndlessDraftState s)
        {
            if (s == null || s.RulesVersion > 6 || s.PoolSize < 3 || s.PoolSize > EndlessRoster.MaxPool || s.Levels == null || s.Levels.Length != EndlessRoster.StandardCount ||
                s.Awaken == null || s.Awaken.Length != EndlessRoster.MaxPool || s.Roster == null || s.Roster.Length > EndlessRoster.MaxSeats || s.Funds < 0) return null;
            var d = new EndlessDraft(s.Seed, s.PoolSize, s.RulesVersion > 0 ? s.RulesVersion : 1);
            d.RecruitRng.State = s.RecruitState == 0 ? 1u : s.RecruitState;
            d.CardRng.State = s.CardState == 0 ? 1u : s.CardState;
            d.Funds = s.Funds; d.Pending = s.Pending; d.OfferSerial = s.OfferSerial;
            Array.Copy(s.Levels, d.Levels, s.Levels.Length); Array.Copy(s.Awaken, d.Awaken, s.Awaken.Length);
            d.order.Clear(); d.Guests.Clear(); d.Opening.Clear(); d.Roster.Clear(); d.Offers.Clear();
            if (s.Order != null) d.order.AddRange(s.Order);
            if (s.Opening != null) d.Opening.AddRange(s.Opening);
            if (s.Guests != null) d.Guests.AddRange(s.Guests);
            if (s.Roster != null) d.Roster.AddRange(s.Roster);
            if (s.Offers != null) d.Offers.AddRange(s.Offers);
            return d;
        }
    }

    [Serializable]
    public sealed class EndlessDraftState
    {
        public int Seed, PoolSize, Funds, Pending, RulesVersion, OfferSerial;
        public uint RecruitState, CardState;
        public int[] Levels, Awaken, Order, Opening, Guests, Roster, Offers;
    }
}
