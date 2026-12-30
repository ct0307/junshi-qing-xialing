using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class CampaignHeroProfile
    {
        public string HeroId;
        public string Name;
        public string Faction;
        public string SkillId;
        public SquadClass Class;
        public int DeployCost;
        public float MaxHealth;
        public float AttackDamage;
        public float AttackInterval;
        public float MoveSpeed;
        public float AttackRange;
        public float VisionRadius;
        public float SkillCooldown;
        public float SkillDamageMultiplier;
        public float SkillMoraleDamage;
        public float SkillRadius;
        public float SkillSlowSeconds;
        public bool IsFireSkill;
        public bool AppliesVulnerable;
        public bool IsLogistics;
        public bool IsAmbushSpecialist;
        public bool CanExposeDecoy;
        public float LogisticsFoodBonus;
        public float RecoverySpeedBonus;
        public float OutOfSupplyMitigation;
        public string ClassTag;
        public string TraitSummary;
    }

    public sealed class FactionSynergySnapshot
    {
        public int ShuCount;
        public int WeiCount;
        public int WuCount;
        public int QunCount;

        public float GetDuelAndSiegeBonus(string faction)
        {
            if (faction != "shu") return 0f;
            if (ShuCount >= 4) return 0.16f;
            if (ShuCount >= 2) return 0.08f;
            return 0f;
        }

        public float GetBasicBonus(string faction)
        {
            if (faction != "wei") return 0f;
            if (WeiCount >= 4) return 0.16f;
            if (WeiCount >= 2) return 0.08f;
            return 0f;
        }

        public float GetMoraleLossScale(string faction)
        {
            // 魏阵营羁绊：2/4 将全军士气损失 -12% / -22%。
            if (WeiCount >= 4) return 0.78f;
            if (WeiCount >= 2) return 0.88f;
            return 1.0f;
        }

        public float GetSkillAndAmbushBonus(string faction)
        {
            if (faction != "wu") return 0f;
            if (WuCount >= 4) return 0.16f;
            if (WuCount >= 2) return 0.08f;
            return 0f;
        }

        public float GetQunSoloBonus(bool isolated)
        {
            if (!isolated) return 0f;
            if (QunCount >= 4) return 0.20f;
            if (QunCount >= 2) return 0.10f;
            return 0f;
        }
    }

    // 只读读取 database-meta.json 44 将，确定性映射到沙盘会战五大兵团职阶与阵营羁绊。
    public static class PvpCampaignHeroCatalog
    {
        public static SquadClass ResolveClass(string skill)
        {
            switch (skill)
            {
                case "stun":
                case "duelist":
                case "knockback":
                case "berserk_axe":
                case "armor_break":
                case "discipline":
                case "wrath_cleave":
                case "bulwark":
                case "phalanx":
                case "shockwave":
                    return SquadClass.Vanguard;

                case "focus":
                case "cleave":
                case "pierce":
                case "splash":
                case "frenzy":
                case "conqueror":
                case "raid_reset":
                case "white_horse":
                case "adaptive":
                    return SquadClass.Cavalry;

                case "sniper":
                case "twin":
                case "rain":
                case "execute":
                case "anti_armor":
                    return SquadClass.Archer;

                case "ambush":
                case "bastion":
                case "heal":
                case "supply":
                case "benevolence":
                    return SquadClass.Specialist;

                default:
                    return SquadClass.Strategist;
            }
        }

        public static string ClassDisplayName(SquadClass cls)
        {
            if (cls == SquadClass.Vanguard) return "重盾镇守";
            if (cls == SquadClass.Cavalry) return "铁骑突击";
            if (cls == SquadClass.Archer) return "强弓狙击";
            if (cls == SquadClass.Strategist) return "谋士奇谋";
            return "奇兵后勤";
        }

        public static CampaignHeroProfile BuildProfile(HeroDefinition hero)
        {
            if (hero == null) throw new ArgumentNullException("hero");

            string skill = hero.Skill ?? "";
            SquadClass cls = ResolveClass(skill);
            float t = Clamp((hero.Cost - 90f) / 70f, 0f, 1f);
            float dmgTilt = Clamp((hero.Damage - 12f) / 34f, 0f, 1f);
            float factor = 0.65f * t + 0.35f * dmgTilt;
            int deployCost = (int)Math.Round(85f + t * 35f);
            deployCost = Math.Max(85, Math.Min(120, deployCost));

            float skillCd = hero.SkillCooldown > 0.1f ? hero.SkillCooldown * 1.65f : 6.2f;
            skillCd = Clamp(skillCd, 5.5f, 7.5f);

            var p = new CampaignHeroProfile
            {
                HeroId = hero.Id,
                Name = hero.Name,
                Faction = hero.Faction ?? "qun",
                SkillId = skill,
                Class = cls,
                DeployCost = deployCost,
                SkillCooldown = skillCd,
                IsFireSkill = (skill == "fire" || skill == "spread_fire"),
                AppliesVulnerable = (skill == "vulnerable" || skill == "mark" || skill == "armor_break" || skill == "vendetta")
            };

            if (cls == SquadClass.Vanguard)
            {
                p.MaxHealth = Round1(1020f + factor * 140f);
                p.AttackDamage = Round1(44f + factor * 10f);
                p.AttackInterval = 0.95f;
                p.MoveSpeed = 64f;
                p.AttackRange = 105f;
                p.VisionRadius = 220f;
                p.SkillDamageMultiplier = (skill == "duelist" || skill == "armor_break" || skill == "wrath_cleave") ? 1.75f : 1.62f;
                p.SkillMoraleDamage = (skill == "stun" || skill == "knockback" || skill == "shockwave") ? 14f : 10f;
                p.SkillRadius = 115f;
                p.ClassTag = "重盾";
                p.TraitSummary = "防骑减伤30%｜固守减伤20%｜正面顶线";
            }
            else if (cls == SquadClass.Cavalry)
            {
                p.MaxHealth = Round1(860f + factor * 120f);
                p.AttackDamage = Round1(52f + factor * 12f);
                p.AttackInterval = 0.92f;
                p.MoveSpeed = 92f;
                p.AttackRange = 110f;
                p.VisionRadius = 235f;
                p.SkillDamageMultiplier = (skill == "cleave" || skill == "focus" || skill == "conqueror") ? 1.80f : 1.68f;
                p.SkillMoraleDamage = 12f;
                p.SkillRadius = 110f;
                p.ClassTag = "铁骑";
                p.TraitSummary = "首击冲锋1.45×｜克制弓谋+22%｜劫粮奇袭";
            }
            else if (cls == SquadClass.Archer)
            {
                p.MaxHealth = Round1(680f + factor * 80f);
                p.AttackDamage = Round1(46f + factor * 10f);
                p.AttackInterval = 0.90f;
                p.MoveSpeed = 72f;
                p.AttackRange = 255f;
                p.VisionRadius = 285f;
                p.SkillDamageMultiplier = (skill == "sniper" || skill == "execute" || skill == "anti_armor") ? 1.72f : 1.55f;
                p.SkillMoraleDamage = 8f;
                p.SkillRadius = skill == "rain" ? 145f : 65f;
                p.ClassTag = "强弓";
                p.TraitSummary = "破甲重盾+25%｜贴身攻速-25%｜远距点杀";
            }
            else if (cls == SquadClass.Strategist)
            {
                p.MaxHealth = Round1(680f + factor * 100f);
                p.AttackDamage = Round1(38f + factor * 10f);
                p.AttackInterval = 1.0f;
                p.MoveSpeed = 70f;
                p.AttackRange = 235f;
                p.VisionRadius = 285f;
                p.SkillDamageMultiplier = p.IsFireSkill ? 1.58f : 1.42f;
                p.SkillMoraleDamage = 12f;
                p.SkillRadius = 155f;
                p.SkillSlowSeconds = (skill == "slow" || skill == "mark" || skill == "disrupt" || skill == "adapt_net" || skill == "poison_mist") ? 2.6f : 0f;
                p.CanExposeDecoy = true;
                p.ClassTag = "谋士";
                p.TraitSummary = "220px识破疑兵｜克重盾+18%｜群控削士气";
            }
            else
            {
                bool isAmbush = (skill == "ambush" || skill == "bastion");
                if (isAmbush)
                {
                    p.IsAmbushSpecialist = true;
                    p.MaxHealth = Round1(800f + factor * 80f);
                    p.AttackDamage = Round1(42f + factor * 6f);
                    p.AttackInterval = 0.90f;
                    p.MoveSpeed = 82f;
                    p.AttackRange = 110f;
                    p.VisionRadius = 240f;
                    p.SkillDamageMultiplier = 1.75f;
                    p.SkillMoraleDamage = 15f;
                    p.SkillRadius = 115f;
                    p.ClassTag = "奇兵";
                    p.TraitSummary = "设伏1.8s｜断后夹击+30%｜林隘截杀";
                }
                else
                {
                    p.IsLogistics = true;
                    p.MaxHealth = Round1(780f + factor * 80f);
                    p.AttackDamage = Round1(36f + factor * 6f);
                    p.AttackInterval = 1.02f;
                    p.MoveSpeed = 74f;
                    p.AttackRange = 190f;
                    p.VisionRadius = 235f;
                    p.SkillDamageMultiplier = 1.25f;
                    p.SkillMoraleDamage = 6f;
                    p.SkillRadius = 220f;
                    p.ClassTag = "后勤";
                    if (skill == "supply")
                    {
                        p.LogisticsFoodBonus = 1.2f;
                        p.TraitSummary = "4s回血4.5%+6士气｜所在隘产粮+1.2/s";
                    }
                    else if (skill == "heal")
                    {
                        p.RecoverySpeedBonus = 0.20f;
                        p.TraitSummary = "4s回血4.5%+6士气｜全军休整-20%";
                    }
                    else
                    {
                        p.OutOfSupplyMitigation = 0.40f;
                        p.TraitSummary = "4s回血4.5%+6士气｜友军抗断粮-40%";
                    }
                }
            }

            return p;
        }

        public static float GetClassCounterMultiplier(SquadClass attacker, SquadClass defender, bool defenderGarrisoned)
        {
            float mult = 1.0f;
            if (attacker == SquadClass.Cavalry && (defender == SquadClass.Archer || defender == SquadClass.Strategist))
                mult *= 1.22f;
            else if (attacker == SquadClass.Cavalry && defender == SquadClass.Vanguard)
                mult *= 0.70f;
            else if (attacker == SquadClass.Archer && defender == SquadClass.Vanguard)
                mult *= 1.25f;
            else if (attacker == SquadClass.Strategist && defender == SquadClass.Vanguard)
                mult *= 1.18f;

            if (defender == SquadClass.Vanguard && defenderGarrisoned)
                mult *= 0.80f;
            return mult;
        }

        public static FactionSynergySnapshot EvaluateSynergy(IList<CampaignSquadRuntime> activeSquads)
        {
            var snap = new FactionSynergySnapshot();
            if (activeSquads == null) return snap;
            for (int i = 0; i < activeSquads.Count; i++)
            {
                CampaignSquadRuntime sq = activeSquads[i];
                if (sq == null || sq.Profile == null) continue;
                if (sq.State == SquadState.InCamp || sq.State == SquadState.Recovering) continue;
                string f = sq.Profile.Faction;
                if (f == "shu") snap.ShuCount++;
                else if (f == "wei") snap.WeiCount++;
                else if (f == "wu") snap.WuCount++;
                else if (f == "qun") snap.QunCount++;
            }
            return snap;
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        private static float Round1(float v)
        {
            return (float)Math.Round(v, 1);
        }
    }
}
