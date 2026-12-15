using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public static class CatalogValidator
    {
        private static readonly HashSet<string> HeroSkills = new HashSet<string>(new[] { "focus", "sniper", "duelist", "twin", "cleave", "pierce", "fire", "spread_fire", "rain", "mark", "stun", "slow", "knockback", "chain", "ambush", "buff", "vulnerable", "link", "assist", "disrupt", "execute", "splash", "adaptive", "heal", "supply", "benevolence", "frenzy", "vendetta", "berserk_axe", "armor_break", "discipline", "adapt_net", "wrath_cleave", "balance_aura", "conqueror", "raid_reset", "bulwark", "bastion", "phalanx", "cooldown_tactic", "poison_mist", "anti_armor", "shockwave", "white_horse" });
        private static readonly HashSet<string> EnemySkills = new HashSet<string>(new[] { "normal", "shield", "runner", "armored", "healer", "charge", "summon", "guard", "rage", "disrupt" });
        private static readonly HashSet<string> StratagemIds = new HashSet<string>(new[] { "rolling_stone", "arrow_volley", "wuchao_fire", "east_wind", "eight_trigrams" });
        private static readonly HashSet<string> TerrainTags = new HashSet<string>(new[] { "vantage", "lone", "flank" });
        private static readonly HashSet<string> TacticRarities = new HashSet<string>(new[] { "common", "rare", "epic" });
        private static readonly HashSet<string> TacticArchetypes = new HashSet<string>(new[] { "stratagem", "faction", "aoe", "single", "snowball" });
        private static readonly HashSet<string> KnownHeroRoles = new HashSet<string>(new[] { "定点破阵", "群体清场", "路线拦截", "协同谋略", "灵活补位" });
        private static readonly HashSet<string> KnownTacticHooks = new HashSet<string>(new[] { "stratagem_haste_6s", "burst_bonus_charge", "stratagem_refund_35", "combo_reset_charge", "elite_death_splash", "fodder_fire_nova", "boss_step_gold", "skill_bonus_pierce" });
        public static List<string> Validate(GameDatabase database)
        {
            List<string> errors = new List<string>();
            if (database == null) { errors.Add("游戏目录为空"); return errors; }
            if (database.SchemaVersion != 1) errors.Add("不支持的目录版本");
            if (database.Heroes == null || database.Enemies == null || database.Levels == null) { errors.Add("角色、敌军与关卡列表不能为空"); return errors; }
            HashSet<string> heroes = new HashSet<string>(), enemies = new HashSet<string>(), levels = new HashSet<string>();
            bool hasSelectionTraits = database.Heroes.Exists(hero => hero != null &&
                (!string.IsNullOrWhiteSpace(hero.SelectionFeature) || !string.IsNullOrWhiteSpace(hero.SelectionStrength) ||
                 !string.IsNullOrWhiteSpace(hero.SelectionLimitation) || !string.IsNullOrWhiteSpace(hero.SelectionUseCase)));
            foreach (HeroDefinition hero in database.Heroes)
            {
                if (hero == null) { errors.Add("角色条目为空"); continue; }
                Unique(heroes, hero.Id, "角色", errors);
                if (hasSelectionTraits)
                {
                    if (string.IsNullOrWhiteSpace(hero.SelectionFeature)) errors.Add("选将特点为空：" + hero.Id);
                    if (string.IsNullOrWhiteSpace(hero.SelectionStrength)) errors.Add("选将优点为空：" + hero.Id);
                    if (string.IsNullOrWhiteSpace(hero.SelectionLimitation)) errors.Add("选将局限为空：" + hero.Id);
                    if (string.IsNullOrWhiteSpace(hero.SelectionUseCase)) errors.Add("选将适合情形为空：" + hero.Id);
                }
                if (!string.IsNullOrEmpty(hero.Faction) && !FactionRules.IsKnown(hero.Faction)) errors.Add("角色阵营未知：" + hero.Id);
                if (!HeroSkills.Contains(hero.Skill ?? "")) errors.Add("角色技能未知：" + hero.Id);
                if (hero.Cost <= 0 || !Positive(hero.Range) || !Positive(hero.Damage) || !Positive(hero.AttackInterval)) errors.Add("角色价格、射程、伤害与攻速必须大于零：" + hero.Id);
            }
            foreach (EnemyDefinition enemy in database.Enemies)
            {
                if (enemy == null) { errors.Add("敌军条目为空"); continue; }
                Unique(enemies, enemy.Id, "敌军", errors);
                if (!string.IsNullOrEmpty(enemy.Skill) && !EnemySkills.Contains(enemy.Skill)) errors.Add("敌军技能未知：" + enemy.Id);
                if (!Positive(enemy.MaxHealth) || !Positive(enemy.Speed) || !Nonnegative(enemy.Armor) || enemy.Armor > 0.8f || enemy.CastleDamage <= 0 || enemy.GoldReward < 0) errors.Add("敌军属性无效：" + enemy.Id);
                if (enemy.IsBoss && !heroes.Contains(enemy.CharacterId ?? "")) errors.Add("Boss角色身份不存在：" + enemy.Id);
            }
            foreach (LevelDefinition level in database.Levels)
            {
                if (level == null) { errors.Add("关卡条目为空"); continue; }
                Unique(levels, level.Id, "关卡", errors);
                if (level.InitialGold < 0 || !Nonnegative(level.IncomePerSecond) || level.CastleMaxHealth <= 0) errors.Add("关卡经济或城防数值无效：" + level.Id);
                if (level.Routes == null || level.Slots == null || level.Waves == null || level.BossHeroIds == null || level.RecommendedRoster == null) { errors.Add("关卡列表字段为空：" + level.Id); continue; }
                HashSet<string> routes = new HashSet<string>(), declaredBosses = new HashSet<string>(), actualBosses = new HashSet<string>();
                HashSet<int> slots = new HashSet<int>();
                if (DeploymentRules.Active(level) && !DeploymentRules.ValidDefinition(level.Deployment)) errors.Add("部署区域配置无效：" + level.Id);
                foreach (RouteDefinition route in level.Routes)
                {
                    if (route == null) { errors.Add("路线条目为空：" + level.Id); continue; }
                    Unique(routes, route.Id, "路线", errors);
                    if (route.Points == null || route.Points.Count < 2) { errors.Add("路线至少需要两个点：" + route.Id); continue; }
                    float length = 0;
                    for (int i = 0; i < route.Points.Count; i++)
                    {
                        Point2 p = route.Points[i]; if (!Finite(p.X) || !Finite(p.Y)) errors.Add("路线坐标无效：" + route.Id);
                        if (i > 0) length += Point2.Distance(route.Points[i - 1], p);
                    }
                    if (!Positive(length)) errors.Add("路线长度无效：" + route.Id);
                }
                foreach (SlotDefinition slot in level.Slots)
                {
                    if (slot == null) { errors.Add("阵位条目为空：" + level.Id); continue; }
                    if (!slots.Add(slot.Id)) errors.Add("阵位编号重复：" + slot.Id);
                    if (!Finite(slot.Position.X) || !Finite(slot.Position.Y)) errors.Add("阵位坐标无效：" + slot.Id);
                    if (!string.IsNullOrEmpty(slot.TerrainTag) && !TerrainTags.Contains(slot.TerrainTag)) errors.Add("阵位地形标签未知：" + slot.Id);
                    if (DeploymentRules.Active(level) && !DeploymentRules.IsLegal(level, slot.Position)) errors.Add("网格落点不合法：" + slot.Id);
                }
                foreach (string id in level.BossHeroIds) { if (!heroes.Contains(id ?? "")) errors.Add("关卡Boss身份不存在：" + id); if (!declaredBosses.Add(id ?? "")) errors.Add("关卡Boss身份重复：" + id); }
                if (level.Waves.Count == 0) errors.Add("关卡至少需要一波敌军：" + level.Id);
                foreach (WaveDefinition wave in level.Waves)
                {
                    if (wave == null || wave.Groups == null) { errors.Add("波次条目为空：" + level.Id); continue; }
                    if (!Nonnegative(wave.StartDelay)) errors.Add("波间延迟无效：" + level.Id);
                    foreach (SpawnGroup group in wave.Groups)
                    {
                        if (group == null) { errors.Add("出兵组为空：" + level.Id); continue; }
                        if (!enemies.Contains(group.EnemyId ?? "")) errors.Add("出兵敌军不存在：" + group.EnemyId);
                        if (!routes.Contains(group.RouteId ?? "")) errors.Add("出兵路线不存在：" + group.RouteId);
                        if (group.Count <= 0 || !Nonnegative(group.Interval) || !Nonnegative(group.Delay) || !Positive(group.HealthScale) || !Positive(group.SpeedScale)) errors.Add("出兵数量或倍率无效：" + level.Id);
                        EnemyDefinition enemy = database.Enemies.Find(x => x != null && x.Id == group.EnemyId);
                        if (enemy != null && enemy.IsBoss) actualBosses.Add(enemy.CharacterId);
                    }
                }
                foreach (string id in actualBosses) if (!declaredBosses.Contains(id)) errors.Add("Boss排除名单缺少：" + id);
                HashSet<string> recommended = new HashSet<string>();
                foreach (string id in level.RecommendedRoster)
                {
                    if (!heroes.Contains(id ?? "")) errors.Add("推荐角色不存在：" + id);
                    if (!recommended.Add(id ?? "")) errors.Add("推荐角色重复：" + id);
                    if (declaredBosses.Contains(id ?? "") || actualBosses.Contains(id ?? "")) errors.Add("推荐阵容包含本关Boss：" + id);
                }
                if (recommended.Count > 10) errors.Add("推荐阵容超过10人：" + level.Id);
                if (level.Routes.Count == 0 || level.Slots.Count == 0) errors.Add("关卡缺少路线或阵位：" + level.Id);
                if (level.WavePacing != null && level.WavePacing.Enabled)
                {
                    if (level.WavePacing.EarlyCountdownThreshold < 0 || !Positive(level.WavePacing.CountdownSeconds))
                        errors.Add("波次提前衔接参数无效：" + level.Id);
                }
                if (level.Stratagem != null && level.Stratagem.Enabled)
                {
                    if (string.IsNullOrEmpty(level.Stratagem.Id) || !StratagemIds.Contains(level.Stratagem.Id) ||
                        level.Stratagem.MaxCharge <= 0 || !Positive(level.Stratagem.AutoDelaySeconds) ||
                        !Positive(level.Stratagem.AimSlowScale) || level.Stratagem.AimSlowScale > 1f)
                        errors.Add("计策配置无效：" + level.Id);
                }
                if (level.FactionCombo != null && level.FactionCombo.Enabled)
                {
                    if (!Positive(level.FactionCombo.ProximityDistance) || !Positive(level.FactionCombo.TwoHeroCooldown) || !Positive(level.FactionCombo.FourHeroCooldown))
                        errors.Add("阵营合击配置无效：" + level.Id);
                }
                if (level.TacticDraft != null && level.TacticDraft.Enabled)
                {
                    if (database.TacticCards == null || database.TacticCards.Count < 3)
                        errors.Add("启用波间军策但军策卡池不足 3 张：" + level.Id);
                    if (level.TacticDraft.TriggerWaves == null || level.TacticDraft.TriggerWaves.Count == 0)
                        errors.Add("波间军策缺少触发波次：" + level.Id);
                    else
                    {
                        int prevWave = 0;
                        for (int tw = 0; tw < level.TacticDraft.TriggerWaves.Count; tw++)
                        {
                            int waveNo = level.TacticDraft.TriggerWaves[tw];
                            if (waveNo <= prevWave || waveNo >= level.Waves.Count)
                                errors.Add("波间军策触发波次无效：" + level.Id + "#" + waveNo);
                            prevWave = waveNo;
                        }
                    }
                    if (level.TacticDraft.FreeRerollsPerBattle < 0 || level.TacticDraft.MaxRewardRerollsPerDraft < 0 || level.TacticDraft.MaxRewardTakeAllPerBattle < 0)
                        errors.Add("波间军策重策/激励配额无效：" + level.Id);
                }
            }
            if (database.TacticCards != null && database.TacticCards.Count > 0)
            {
                HashSet<string> tacticIds = new HashSet<string>();
                foreach (TacticCardDefinition card in database.TacticCards)
                {
                    if (card == null) { errors.Add("军策条目为空"); continue; }
                    Unique(tacticIds, card.Id, "军策", errors);
                    if (string.IsNullOrWhiteSpace(card.Name) || string.IsNullOrWhiteSpace(card.Summary)) errors.Add("军策名称或摘要为空：" + card.Id);
                    if (!TacticRarities.Contains(card.Rarity ?? "")) errors.Add("军策品质无效：" + card.Id);
                    if (!TacticArchetypes.Contains(card.Archetype ?? "")) errors.Add("军策流派无效：" + card.Id);
                    if (card.MaxStacks <= 0) errors.Add("军策最大叠层必须大于零：" + card.Id);
                    if (!string.IsNullOrEmpty(card.RequireFaction) && !FactionRules.IsKnown(card.RequireFaction)) errors.Add("军策阵营条件未知：" + card.Id);
                    if (!string.IsNullOrEmpty(card.TargetFaction) && !FactionRules.IsKnown(card.TargetFaction)) errors.Add("军策阵营目标未知：" + card.Id);
                    if (!string.IsNullOrEmpty(card.RequireRole) && !KnownHeroRoles.Contains(card.RequireRole)) errors.Add("军策定位条件未知：" + card.Id);
                    if (!string.IsNullOrEmpty(card.TargetRole) && !KnownHeroRoles.Contains(card.TargetRole)) errors.Add("军策定位目标未知：" + card.Id);
                    if (!string.IsNullOrEmpty(card.HookId) && !KnownTacticHooks.Contains(card.HookId)) errors.Add("军策钩子标识未知：" + card.Id);
                    if (card.RequireFactionMinCount < 0 || card.RequireRoleMinCount < 0) errors.Add("军策入池人数条件不能为负：" + card.Id);
                    if (card.LowHpThreshold > 1f) errors.Add("军策残血比例阈值不能大于1：" + card.Id);
                    if (!Nonnegative(card.DamageAdd) || !Nonnegative(card.AttackSpeedAdd) || !Nonnegative(card.RangeAdd) ||
                        !Nonnegative(card.ArmorPierceAdd) || !Nonnegative(card.UpgradeCostDiscount) || !Nonnegative(card.StratagemChargeAdd) ||
                        !Nonnegative(card.StratagemRadiusAdd) || !Nonnegative(card.StratagemBossStunAdd) || !Nonnegative(card.FactionComboCooldownReduce) ||
                        !Nonnegative(card.FactionComboDistanceAdd) || !Nonnegative(card.FactionComboDamageAdd) || !Nonnegative(card.FactionComboRadiusAdd) ||
                        !Nonnegative(card.BurnDurationAdd) || !Nonnegative(card.StatusTargetDamageAdd) || !Nonnegative(card.LowHpThreshold) ||
                        !Nonnegative(card.LowHpDamageAdd) || !Nonnegative(card.BossDamageAdd) || !Nonnegative(card.ShieldEliteDamageAdd) ||
                        !Nonnegative(card.Tier3DamageAdd) || !Nonnegative(card.Tier3AttackSpeedAdd) || !Nonnegative(card.PerTier3HeroDamageAdd) ||
                        !Nonnegative(card.PerTier3HeroDamageCap) || !Nonnegative(card.FallbackDamageAdd) ||
                        card.InstantGold < 0 || card.InstantCastleHeal < 0 || card.InstantFreeUpgradeCount < 0 ||
                        card.FallbackGold < 0 || card.CleanWaveCastleHeal < 0)
                        errors.Add("军策数值不能为负：" + card.Id);
                }
            }
            if (database.Meta != null && database.Meta.Enabled)
            {
                if (string.IsNullOrWhiteSpace(database.Meta.RuleVersion) || string.IsNullOrWhiteSpace(database.Meta.RuleVersionPure) ||
                    database.Meta.RuleVersion == database.Meta.RuleVersionPure)
                    errors.Add("局外系统规则版本与净阵版本配置无效");

                var validBranches = new HashSet<string>(new[] { "offense", "economy", "stratagem", "synergy" });
                var validEffects = new HashSet<string>(new[] {
                    "global_damage", "armor_pierce", "global_range",
                    "initial_gold", "upgrade_discount", "castle_health",
                    "stratagem_charge", "stratagem_radius", "free_reroll",
                    "combo_cooldown", "combo_damage", "status_damage"
                });
                var validMetrics = new HashSet<string>(new[] {
                    "total_battles", "level_clear", "cleared_levels_count", "perfect_levels_count",
                    "faction_win", "total_kills", "highest_burst", "total_tactics",
                    "unique_heroes_deployed", "total_tier3", "doctrine_total_level"
                });

                if (database.Meta.LevelRewards == null || database.Meta.LevelRewards.Count == 0)
                    errors.Add("启用局外系统但缺少关卡军功奖励表");
                else
                {
                    HashSet<string> rewardLevels = new HashSet<string>();
                    foreach (LevelMeritReward r in database.Meta.LevelRewards)
                    {
                        if (r == null) { errors.Add("关卡军功奖励条目为空"); continue; }
                        Unique(rewardLevels, r.LevelId, "关卡军功奖励", errors);
                        if (r.BaseVictoryMerit <= 0 || r.FirstClearBonus <= 0 || r.DefeatMinMerit <= 0 || !Nonnegative(r.DefeatWaveRatioScale))
                            errors.Add("关卡军功奖励数值无效：" + r.LevelId);
                    }
                    foreach (LevelDefinition lv in database.Levels)
                        if (lv != null && !rewardLevels.Contains(lv.Id))
                            errors.Add("关卡缺少军功奖励配置：" + lv.Id);
                }

                if (database.Meta.Doctrines == null || database.Meta.Doctrines.Count == 0)
                    errors.Add("启用局外军略但缺少军略节点配置");
                else
                {
                    HashSet<string> docIds = new HashSet<string>();
                    foreach (MetaDoctrineDefinition doc in database.Meta.Doctrines)
                    {
                        if (doc == null) { errors.Add("军略节点为空"); continue; }
                        Unique(docIds, doc.Id, "军略", errors);
                        if (string.IsNullOrWhiteSpace(doc.Name) || !validBranches.Contains(doc.Branch ?? "") || !validEffects.Contains(doc.EffectKey ?? ""))
                            errors.Add("军略名称、分支或效果键无效：" + doc.Id);
                        if (doc.MaxLevel <= 0 || doc.LevelCosts == null || doc.LevelCosts.Count != doc.MaxLevel || !Positive(doc.ValuePerLevel))
                            errors.Add("军略等级或成本配置无效：" + doc.Id);
                        else
                        {
                            for (int ci = 0; ci < doc.LevelCosts.Count; ci++)
                                if (doc.LevelCosts[ci] <= 0) errors.Add("军略升级成本必须为正：" + doc.Id);
                        }
                    }
                }
                if (database.Meta.Achievements == null || database.Meta.Achievements.Count == 0)
                    errors.Add("启用局外军功簿但缺少成就配置");
                else
                {
                    HashSet<string> achIds = new HashSet<string>();
                    foreach (MetaAchievementDefinition ach in database.Meta.Achievements)
                    {
                        if (ach == null) { errors.Add("军功成就为空"); continue; }
                        Unique(achIds, ach.Id, "军功成就", errors);
                        if (string.IsNullOrWhiteSpace(ach.Name) || !validMetrics.Contains(ach.Metric ?? ""))
                            errors.Add("军功成就名称或指标无效：" + ach.Id);
                        if (ach.Target <= 0 || ach.RewardMerit <= 0)
                            errors.Add("军功成就目标或奖励必须为正：" + ach.Id);
                    }
                }
            }
            if (database.Heroes.Count == 0 || database.Enemies.Count == 0 || database.Levels.Count == 0) errors.Add("目录内容不能为空");
            return errors;
        }
        private static void Unique(HashSet<string> values, string id, string kind, List<string> errors)
        { if (string.IsNullOrEmpty(id)) errors.Add(kind + "编号为空"); else if (!values.Add(id)) errors.Add(kind + "编号重复：" + id); }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        private static bool Positive(float value) { return Finite(value) && value > 0; }
        private static bool Nonnegative(float value) { return Finite(value) && value >= 0; }
    }
}
