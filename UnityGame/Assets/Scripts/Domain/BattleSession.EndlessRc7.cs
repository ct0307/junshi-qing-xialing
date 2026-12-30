using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed partial class BattleSession
    {
        private const int Rc7CaptainCommand = 18, Rc7TeachingCommand = 19, Rc7UpgradeCommand = 20, Rc7FocusCommand = 21;
        private int rc7CaptainMilestones, rc7FocusId, rc7QueuedAwaken = -1;
        private float rc7FocusUntil;
        private int rc7NextTactic = -1;
        public bool IsV2Rc7 { get { return V2Rules && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc7; } }
        public int Rc7CaptainHero { get { return IsV2Rc7 ? Endless.V2.CaptainHero : -1; } }
        public bool Rc7Specialized { get { return (rc7CaptainMilestones & 2) != 0; } }
        public bool Rc7CaptainHaste { get { return (rc7CaptainMilestones & 8) != 0; } }
        public int Rc7TeachingCount { get; private set; }
        public int Rc7DecisionWave { get; private set; }
        public int Rc7DeepStudyHero { get { return rc7DeepStudyHero; } }
        private int rc7DeepStudyHero = -1;
        public bool Rc7PendingDeepStudy { get; private set; }
        public int Rc7Tactic { get; private set; }
        public int Rc7FinalChoice { get; private set; }
        public int Rc7FinalHero { get { return rc7FinalHero; } }
        private int rc7FinalHero = -1;
        public int Rc7FocusEnemyId
        {
            get
            {
                return IsV2Rc7 && rc7FocusUntil > Time && Rc7IsLiveThreat(rc7FocusId) ? rc7FocusId : 0;
            }
        }
        public float Rc7FocusRemaining { get { return Rc7FocusEnemyId == 0 ? 0f : rc7FocusUntil - Time; } }

        public bool SetRc7Captain(int hero)
        {
            if (!IsV2Rc7 || State == BattleState.Defeat || Rc7CaptainHero >= 0 || !Endless.Roster.Contains(hero)) return false;
            Endless.V2.SetCaptain(hero);
            UpdateRc7Captain();
            LogEndlessCommand(Rc7CaptainCommand, hero);
            SaveRc7RestCommand();
            return true;
        }

        private void UpdateRc7Captain()
        {
            int hero = Rc7CaptainHero;
            if (hero < 0 || Endless.Awaken[hero] <= 0) return;
            int count = Endless.V2.Heroes[hero].Rc7PaidCards;
            if (count >= 4 && (rc7CaptainMilestones & 1) == 0)
            {
                rc7CaptainMilestones |= 1;
                Rc7TeachingCount++;
            }
            if (count >= 7) rc7CaptainMilestones |= 2;
            if (count < 10 || (rc7CaptainMilestones & 4) != 0) return;
            rc7CaptainMilestones |= 4;
            int awakened = 0;
            foreach (int member in Endless.Roster)
                if (member != hero && Endless.Awaken[member] > 0) awakened++;
            if (awakened >= 2) rc7CaptainMilestones |= 8;
            else Rc7TeachingCount++;
        }

        public bool Rc7CanTeach(int hero)
        {
            return IsV2Rc7 && Endless.Roster.Contains(hero) && Endless.Awaken[hero] == 0 &&
                Endless.V2.Heroes[hero].BasicCount < EndlessV2Defs.BasicPickCap;
        }

        public bool ClaimRc7Teaching(int hero)
        {
            if (!IsV2Rc7 || State == BattleState.Defeat || PendingBlock() || Rc7TeachingCount == 0 ||
                hero == Rc7CaptainHero || !Rc7CanTeach(hero)) return false;
            Rc7TeachingCount--;
            TeachRc7Hero(hero);
            LogEndlessCommand(Rc7TeachingCommand, hero);
            SaveRc7RestCommand();
            return true;
        }

        private void TeachRc7Hero(int hero)
        {
            int slot = Endless.V2.TeachBasic(hero);
            HeroUnit unit = EndlessUnit(hero);
            Point2 pos = unit.Position;
            BattleEvent ev = Emit("v2_upgrade_pillar", EndlessRoster.Get(hero).Id, pos, pos, 1, EndlessV2Defs.BasicSkills[hero][slot].Name);
            ev.QualityTier = (int)EndlessV2Quality.Common;
            ev.FromHeroSeat = Endless.Roster.IndexOf(hero);
            if (Endless.V2.Heroes[hero].BasicCount == EndlessV2Defs.BasicPickCap)
            {
                if (Endless.Pending >= 0) rc7QueuedAwaken = hero;
                else Endless.SetPending(hero);
            }
        }

        public bool ChooseRc7Upgrade(int option, int hero = -1, int secondHero = -1)
        {
            if (!IsV2Rc7 || State == BattleState.Defeat || PendingBlock() ||
                option < 0 || option > 3 || hero < -1 || hero >= EndlessRoster.MaxPool ||
                secondHero < -1 || secondHero >= EndlessRoster.MaxPool) return false;
            bool awake = hero >= 0 && Endless.Roster.Contains(hero) && Endless.Awaken[hero] > 0;
            int awakeCount = 0;
            foreach (int h in Endless.Roster) if (Endless.Awaken[h] > 0) awakeCount++;
            if (Rc7DecisionWave == 0)
            {
                if (!Rc7PendingDeepStudy || option != 1 || !awake || secondHero != -1) return false;
                Rc7PendingDeepStudy = false;
                rc7DeepStudyHero = hero;
            }
            else if (Rc7DecisionWave == 18)
            {
                if (option == 1 && secondHero == -1 && (awake || (hero == -1 && awakeCount == 0)))
                {
                    Rc7PendingDeepStudy = hero < 0;
                    rc7DeepStudyHero = hero;
                }
                else if (option == 2)
                {
                    int eligible = 0;
                    foreach (int h in Endless.Roster) if (Rc7CanTeach(h)) eligible++;
                    int needed = Math.Min(2, eligible);
                    if (needed == 0 ? hero != -1 : !Rc7CanTeach(hero)) return false;
                    if (needed < 2 ? secondHero != -1 : secondHero == hero || !Rc7CanTeach(secondHero)) return false;
                    if (hero >= 0) TeachRc7Hero(hero);
                    if (secondHero >= 0) TeachRc7Hero(secondHero);
                    Endless.V2.Rc7AwardedRefreshes += 2 - needed;
                }
                else return false;
            }
            else if (Rc7DecisionWave == 42)
            {
                if (secondHero != -1) return false;
                if (option == 1 ? !awake : hero != -1) return false;
                if (option == 0 || (option == 2 && (Endless.Roster.Count < 3 || awakeCount == 0)) ||
                    (option == 3 && Endless.Roster.Count >= 3 && awakeCount > 0)) return false;
                Rc7FinalChoice = option;
                rc7FinalHero = hero;
            }
            else
            {
                if (hero != -1 || secondHero != -1 || (option == 0 && Rc7DecisionWave == 30)) return false;
                if (option != 0) rc7NextTactic = option;
            }
            Rc7DecisionWave = 0;
            LogEndlessCommand(Rc7UpgradeCommand, option | ((hero + 1) << 2) | ((secondHero + 1) << 6));
            SaveRc7RestCommand();
            return true;
        }

        private bool Rc7IsLiveThreat(int id)
        {
            if (id <= 0) return false;
            foreach (EnemyUnit enemy in Enemies)
                if (enemy.Id == id && enemy.Health > 0f && (enemy.Definition.IsBoss || EndlessV2Enemies.IsSupport(enemy.Definition.Id)))
                    return true;
            return false;
        }

        public bool SetRc7FocusEnemy(int enemyId)
        {
            if (!IsV2Rc7 || State != BattleState.Running || !IsWaveActive || PendingBlock() || enemyId < 0) return false;
            int current = Rc7FocusEnemyId;
            if (enemyId == 0 ? current == 0 : !Rc7IsLiveThreat(enemyId)) return false;
            rc7FocusId = enemyId == current ? 0 : enemyId;
            rc7FocusUntil = rc7FocusId == 0 ? 0f : Time + 3f;
            LogEndlessCommand(Rc7FocusCommand, enemyId);
            return true;
        }

        private void SaveRc7RestCommand()
        {
            // 与自然清波同一固定帧内的选择立即落盘。战斗中仍沿用最后一个清波断点。
            if (LastCheckpoint != null && LastCheckpoint.Time == Time && !IsWaveActive) SaveEndlessCheckpoint();
        }

        private bool Rc7BlocksNextStep()
        {
            return IsV2Rc7 && !IsWaveActive && (Rc7DecisionWave > 0 || Endless.Pending >= 0);
        }

        // 记录触发波，供清波断点校验和战报使用。只在本波内免除后续小兵扣城。
        public int Rc8LastStandWave { get; private set; }
        private bool rc8Guarding;
        private bool IsV2Rc8 { get { return V2Rules && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc8; } }
        public bool IsV2Rc10 { get { return V2Rules && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc10; } }
        public bool IsV2Rc9 { get { return V2Rules && Endless.CombatRevision >= EndlessDraft.V2CombatRevisionRc9; } }
        public bool IsRc9FocusCounterWindow(EnemyUnit target)
        {
            return IsV2Rc9 && target != null && target.Health > 0f && target.Id == Rc7FocusEnemyId &&
                (target.WarningUntil > Time || target.V2Shield > 0f || target.Rc7ActiveUntil > Time);
        }

        private int Rc8CastleLoss(EnemyUnit enemy)
        {
            return Rc8CastleLoss(enemy, enemy.Definition.CastleDamage);
        }

        private int Rc8CastleLoss(EnemyUnit enemy, int overrideDamage)
        {
            int damage = overrideDamage;
            if (enemy.Definition.IsBoss || CurrentWave < 21) return damage;
            if (rc8Guarding) return 0;
            if (Rc8LastStandWave != 0 || damage < CastleHealth) return damage;
            Rc8LastStandWave = CurrentWave;
            rc8Guarding = true;
            Emit("rc8_last_stand", null, enemy.Position, enemy.Position, 0, "背水一战").CalloutText = "背水一战";
            return CastleHealth - 1;
        }

        private void Rc7OnWaveCleared(int wave)
        {
            if (wave == 18 || wave == 30 || wave == 42 || (wave >= 48 && wave % 6 == 0))
                Rc7DecisionWave = wave;
            ResolveRc7Forecast(wave + 1);
            // 在军情判定之后、保存断点之前恢复城防，避免覆盖当波真实战损。
            if (rc8Guarding && wave == Rc8LastStandWave && CastleHealth > 0)
            {
                rc8Guarding = false;
                int repair = Math.Min(8, EffectiveCastleMaxHealth - CastleHealth);
                CastleHealth += repair;
                string message = "城防 +" + repair;
                Emit("rc8_repair", null, new Point2(), new Point2(), repair, message).CalloutText = message;
            }
        }

        private void Rc7OnAwakened()
        {
            if (rc7QueuedAwaken >= 0)
            {
                Endless.SetPending(rc7QueuedAwaken);
                rc7QueuedAwaken = -1;
            }
            UpdateRc7Captain();
            SaveRc7RestCommand();
        }

        private int[] CaptureRc7State()
        {
            var shop = Endless.V2;
            var state = new List<int>
            {
                1, Rc7CaptainHero, rc7CaptainMilestones, Rc7TeachingCount, shop.Rc7CaptainBonusDue, shop.Rc7CaptainBonusCounted,
                shop.Rc7AwardedRefreshes, shop.PaidRefreshIndex, shop.Rc7CaptainBuyOrigin, shop.Rc7PendingPurchasedAwakening ? 1 : 0,
                Rc7DecisionWave, Rc7DeepStudyHero, Rc7PendingDeepStudy ? 1 : 0,
                Rc7Tactic, rc7NextTactic, Rc7FinalChoice, Rc7FinalHero, Endless.Pending, rc7QueuedAwaken, Rc7FocusEnemyId,
                unchecked((int)Endless.RecruitRng.State), unchecked((int)Endless.CardRng.State),
                unchecked((int)(v2CombatRng != null ? v2CombatRng.State : 0u))
            };
            foreach (int id in Endless.Roster)
            {
                HeroV2Stats hero = shop.Heroes[id];
                int basics = 0;
                for (int slot = 0; slot < hero.BasicLearned.Length; slot++)
                    if (hero.BasicLearned[slot]) basics |= 1 << slot;
                state.Add(basics);
                state.Add(Endless.Awaken[id]);
                state.Add(hero.Rc7PaidCards);
                state.Add(hero.Rc7UniqueAffixes);
            }
            foreach (V2Offer offer in shop.Offers)
            {
                state.Add(offer == null ? -1 : offer.HeroId);
                state.Add(offer == null ? -1 : (offer.IsBasicSkill ? -1 - offer.SkillSlot : offer.AffixId));
                state.Add(offer == null ? 0 : (int)offer.Quality);
            }
            CaptureRc7Forecast(state);
            if (IsV2Rc8) state.Add(Rc8LastStandWave);
            return state.ToArray();
        }
    }
}
