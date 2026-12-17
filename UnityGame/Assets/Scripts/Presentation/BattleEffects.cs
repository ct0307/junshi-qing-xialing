using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleEffects : IDisposable
    {
        private readonly UiFactory ui;
        private readonly RectTransform parent;
        private readonly RectTransform fieldParent;
        private readonly Dictionary<string, Sprite[]> atlases = new Dictionary<string, Sprite[]>();
        private readonly Dictionary<string, Sprite> vfxSprites = new Dictionary<string, Sprite>();
        private readonly List<Effect> active = new List<Effect>();
        private readonly Stack<Effect> pool = new Stack<Effect>();
        private readonly List<CueStamp> recentCues = new List<CueStamp>();
        private readonly Dictionary<string, float> nextAttackCues = new Dictionary<string, float>();
        private readonly BattleFeedbackState fallbackFeedback = new BattleFeedbackState(.7f);
        private const int MaxEffects = 90;
        private const int MaxNumbers = 14;
        private float gameTime;
        private float sessionTime;
        private float eventAge;
        private Effect killCombo;
        private int pendingRewardAmount;
        private int pendingRewardCount;
        private Point2 pendingRewardSum;
        private float pendingRewardFlushAt = -1f;

        public BattleEffects(UiFactory ui, RectTransform parent, RectTransform fieldParent = null)
        { this.ui = ui; this.parent = parent; this.fieldParent = fieldParent ?? parent; }

        public void Emit(BattleEvent item) { Emit(item, null); }

        public void Emit(BattleEvent item, HeroDefinition hero)
        {
            EmitCore(item, hero, fallbackFeedback.Observe(item), 0);
        }

        public void Emit(BattleEvent item, HeroDefinition hero, BattleFeedbackResult feedback)
        {
            // item.OccurredAt 使用规则时钟 Session.Time，必须与同源时钟 sessionTime 相减，
            // 既避免备战停留期间实秒 gameTime 偏移吞掉全场出手特效，也确保真正过期的历史事件不会重播。
            float age = Mathf.Max(0f, sessionTime - item.OccurredAt);
            EmitCore(item, hero, feedback, age);
        }

        private void EmitCore(BattleEvent item, HeroDefinition hero, BattleFeedbackResult feedback, float age)
        {
            if (item == null) return;
            eventAge = age;
            switch (item.Kind)
            {
                case "drill_slash":
                case "drill_return":
                    float span = item.Kind == "drill_return" ? -item.Amount : item.Amount;
                    Point2 center = item.Position;
                    Streak(new Point2(center.X - span, center.Y + span * .35f),
                        new Point2(center.X + span, center.Y - span * .35f), new Color(.35f, 1f, .75f), .27f, 24, 2);
                    Ring(center, item.Amount * 2, .38f, InkWash.Gold, true, 2);
                    break;
                case "drill_arrow":
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", Color.white, .18f, 102, 46, 1);
                    break;
                case "drill_fire":
                    Sequence("fire", item.Target, .52f, item.Amount * 1.5f, false, 1);
                    Ring(item.Target, item.Amount * 2, .48f, new Color(1f,.42f,.16f,.65f), false, 1);
                    break;
                case "basic_attack":
                    // 普攻按武将流派呈现刀光、枪影、羽箭或策谋弹道，与特色大招保持独立节奏。
                    BasicAttackCue(item, hero);
                    break;
                case "attack":
                    if (IsRepresentative(hero) && item.AttackSequenceId > 0) break;
                    AttackCue(item, hero);
                    break;
                case "skill_cast":
                    RepresentativeCast(item, hero);
                    break;
                case "hit":
                    if (item.Amount > 0 && AllowCue("damage", item.Position, .14f))
                        Floating(item.Position, Mathf.CeilToInt(item.Amount).ToString(), UiFactory.Paper, .6f, false, true);
                    break;
                case "recruit":
                    Sequence("recruit", item.Position, .48f, 160, true);
                    Floating(item.Position, "入阵", UiFactory.Gold, .85f, true);
                    break;
                case "upgrade":
                    Ring(item.Position, 156, .68f, UiFactory.Gold, true);
                    Ring(item.Position, 108, .48f, BattlePalette.Copper, true);
                    Ring(item.Position, 68, .34f, new Color(1f, .96f, .72f, .92f), true);
                    Floating(item.Position, item.HeroLevel >= 3 ? "三阶无双！" : "晋升 " + item.HeroLevel + "阶！", UiFactory.Gold, .92f, true);
                    break;
                case "skill_charge":
                    ChargeCue(item);
                    break;
                case "faction_hit":
                    if (AllowCue("faction", item.Target, .8f)) Ring(item.Target, 46, .22f, BattlePalette.Jade, false);
                    break;
                case "fire":
                    if (hero != null && hero.Skill == "fire") break;
                    bool explosion = !string.IsNullOrEmpty(item.Text) && item.Text.IndexOf("引爆", StringComparison.Ordinal) >= 0;
                    if (AllowCue("fire", item.Target, .25f))
                        Sequence("fire", item.Target, explosion ? .64f : Mathf.Min(3, Mathf.Max(.64f, item.Amount)), explosion ? 145 : 112);
                    break;
                case "stun":
                    if (AllowCue("stun", item.Position, .8f))
                    {
                        Ring(item.Position, 94, .42f, UiFactory.Gold, true);
                        Floating(item.Position, "震慑", UiFactory.Gold, .75f, true);
                    }
                    break;
                case "slow":
                    if (AllowCue("slow", item.Target, .9f))
                    {
                        Ring(item.Target, 96, .55f, UiFactory.Hex("9FD8CB"), true);
                        Floating(item.Target, "迟滞", UiFactory.Hex("C5E6DC"), .7f, true);
                    }
                    break;
                case "boss_warning": Sequence("boss_warning", item.Position, .8f, 240, true, 4); break;
                case "boss_phase":
                    Sequence("boss_warning", item.Position, .8f, 260, true, 4);
                    Floating(item.Position, "战意激昂", UiFactory.Red, 1.2f, true);
                    break;
                case "kill":
                    if (!feedback.Accepted) break;
                    KillCue(item, feedback);
                    if (item.Amount > 0) QueueRewardFloat(item.Position, Mathf.RoundToInt(item.Amount));
                    break;
                case "stratagem_cast":
                    EmitStratagemCast(item);
                    break;
                case "faction_combo":
                    EmitFactionCombo(item);
                    break;
                case "leak":
                    if (AllowCue("leak", item.Position, .65f)) Floating(item.Position, "城防 -" + Mathf.RoundToInt(item.Amount), UiFactory.Red, 1.2f, true);
                    break;
                case "notice":
                    if (!string.IsNullOrEmpty(item.Text) && item.Text.EndsWith("登场", StringComparison.Ordinal))
                        Sequence("boss_warning", item.Position, .8f, 240, true);
                    break;
                case "link_created": case "link_replaced": case "link_hit":
                    LinkCue(item);
                    break;
                default:
                    TryEmitExpandedEvent(item, hero);
                    break;
            }
            eventAge = 0;
        }

        private void BasicAttackCue(BattleEvent item, HeroDefinition hero)
        {
            if (TryExpandedBasicAttack(item, hero)) return;
            string skill = hero == null ? "" : hero.Skill;
            if (TryExpandedAttackCue(item, hero)) return;
            switch (skill)
            {
                case "focus":
                    DualStreak(item.Position, item.Target, new Color(.28f, .92f, .64f, .96f), new Color(.92f, 1f, .92f, .96f), .24f, 14f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 30), .26f, 138, false, 1);
                    break;
                case "cleave":
                    DualStreak(item.Position, item.Target, new Color(1f, .38f, .18f, .98f), new Color(1f, .94f, .74f, .96f), .25f, 16f);
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 32), .28f, 152, false, 1);
                    break;
                case "duelist":
                    DualStreak(item.Position, item.Target, new Color(.96f, .68f, .22f, .96f), new Color(1f, .96f, .80f, .96f), .24f, 15f);
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 30), .26f, 138, false, 1);
                    break;
                case "stun":
                    DualStreak(item.Position, item.Target, new Color(1f, .78f, .24f, .96f), new Color(1f, .97f, .82f, .96f), .24f, 14f);
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 30), .26f, 136, false, 1);
                    break;
                case "splash":
                    DualStreak(item.Position, item.Target, new Color(.44f, .86f, 1f, .96f), new Color(.92f, .98f, 1f, .96f), .24f, 14f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 30), .26f, 136, false, 1);
                    break;
                case "pierce":
                case "knockback":
                case "adaptive":
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", new Color(.78f, 1f, .96f, 1f), .22f, 92f, 44f, 1);
                    Ring(item.Target, 54, .22f, new Color(.74f, .98f, .96f, .90f), false, 1);
                    break;
                case "sniper":
                case "twin":
                case "rain":
                case "execute":
                case "assist":
                case "ambush":
                    Color arrowTint = skill == "execute" ? new Color(1f, .76f, .68f, 1f) : Color.white;
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", arrowTint, .22f, 94f, 46f, 1);
                    Ring(item.Target, 52, .20f, new Color(1f, .86f, .38f, .90f), false, 1);
                    break;
                case "fire":
                case "spread_fire":
                    SpriteProjectile(item.Position, item.Target, "vfx_fire_burst", Color.white, .24f, 58f, 58f, 1);
                    Sequence("fire", new Point2(item.Target.X, item.Target.Y - 26), .30f, 106, false, 1);
                    break;
                case "slow":
                    SpriteProjectile(item.Position, item.Target, "vfx_frost_wind", Color.white, .24f, 56f, 56f, 1);
                    Sequence("frost", new Point2(item.Target.X, item.Target.Y - 28), .28f, 108, false, 1);
                    break;
                case "chain":
                case "disrupt":
                    DualStreak(item.Position, item.Target, new Color(.74f, .48f, 1f, .95f), new Color(.95f, .88f, 1f, .95f), .22f, 11f);
                    Sequence("lightning", new Point2(item.Target.X, item.Target.Y - 30), .26f, 124, false, 1);
                    break;
                case "mark":
                case "vulnerable":
                case "heal":
                    Color orbTint = skill == "vulnerable" ? new Color(1f, .72f, .86f, 1f)
                        : skill == "heal" ? new Color(.76f, 1f, .82f, 1f) : Color.white;
                    SpriteProjectile(item.Position, item.Target, "vfx_frost_wind", orbTint, .23f, 52f, 52f, 1);
                    Sequence("frost", new Point2(item.Target.X, item.Target.Y - 28), .26f, 96, false, 1);
                    break;
                default:
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", Color.white, .22f, 88f, 42f, 1);
                    Ring(item.Target, 48, .20f, UiFactory.Gold, false, 1);
                    break;
            }
        }

        private void AttackCue(BattleEvent item, HeroDefinition hero)
        {
            string skill = hero == null ? "" : hero.Skill;
            string heroId = hero == null ? item.HeroId : hero.Id;
            float next;
            float cueAt = gameTime - eventAge;
            float interval = skill == "slow" ? .18f : skill == "stun" ? .2f : .08f;
            if (!string.IsNullOrEmpty(heroId))
            {
                bool sharedTrajectory = skill == "cleave" || skill == "pierce" || skill == "slow" || skill == "stun";
                string cueKey = heroId;
                if (!sharedTrajectory)
                    cueKey += item.TargetEnemyId > 0 ? ":" + item.TargetEnemyId : ":" + item.Target.X + ":" + item.Target.Y;
                if (nextAttackCues.TryGetValue(cueKey, out next) && cueAt < next) return;
                nextAttackCues[cueKey] = cueAt + interval;
            }
            if (TryExpandedAttackCue(item, hero)) return;
            switch (skill)
            {
                case "focus":
                    Streak(item.Position, item.Target, new Color(.36f, .92f, .68f, .88f), .22f, 9f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 34), .30f, 128);
                    Ring(item.Target, 78, .28f, new Color(.36f, .88f, .62f, .9f), true);
                    break;
                case "cleave":
                    AttackArea(item, hero, true, new Color(1, .68f, .24f, .14f));
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 34), .30f, 158);
                    Ring(item.Target, 84, .26f, new Color(1f, .44f, .22f, .85f), true);
                    break;
                case "duelist":
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 32), .28f, 134);
                    Ring(item.Target, 92, .30f, BattlePalette.Copper, true);
                    Ring(item.Target, 58, .22f, UiFactory.Gold, false);
                    break;
                case "pierce":
                    AttackArea(item, hero, false, new Color(.56f, .96f, .94f, .24f));
                    Streak(item.Position, item.Target, new Color(.84f, .98f, 1f, .88f), .22f, 6f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 32), .24f, 84);
                    break;
                case "knockback":
                    Vector2 direction = new Vector2(item.Target.X - item.Position.X, item.Target.Y - item.Position.Y).normalized;
                    Point2 end = new Point2(item.Target.X + direction.x * 46, item.Target.Y + direction.y * 46);
                    Streak(item.Position, end, new Color(.82f, .96f, .96f, .92f), .24f, 7);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 32), .24f, 84);
                    Ring(item.Target, 68, .26f, UiFactory.Gold, false);
                    break;
                case "adaptive":
                    Streak(item.Position, item.Target, new Color(.52f, .88f, .92f, .86f), .22f, 6f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 32), .24f, 92);
                    Ring(item.Position, 64, .28f, BattlePalette.Jade, false);
                    break;
                case "fire":
                    Projectile(item.Position, item.Target, new Color(1, .56f, .20f, 1), .22f, 22);
                    Ring(item.Target, 64, .28f, new Color(1f, .52f, .18f, .85f), false);
                    break;
                case "spread_fire":
                    Projectile(item.Position, item.Target, new Color(1, .50f, .18f, 1), .22f, 22);
                    Sequence("fire", item.Target, .46f, 114, false);
                    break;
                case "slow":
                    Ring(item.Position, 102, .50f, UiFactory.Hex("7FD8C6"), false);
                    Ring(item.Target, 68, .38f, UiFactory.Hex("B8ECE0"), false);
                    break;
                case "stun":
                    Ring(item.Position, (item.SkillRange > 0 ? item.SkillRange : hero.Range) * 2, .52f, UiFactory.Gold, true);
                    Ring(item.Position, (item.SkillRange > 0 ? item.SkillRange : hero.Range) * 1.1f, .38f, new Color(1f, .58f, .24f, .88f), false);
                    break;
                case "chain":
                    Vector2 chainDelta = new Vector2(item.Target.X - item.Position.X, item.Target.Y - item.Position.Y);
                    Vector2 perp = chainDelta.sqrMagnitude > .01f ? new Vector2(-chainDelta.y, chainDelta.x).normalized * 20f : Vector2.up * 20f;
                    Point2 j1 = new Point2(Mathf.Lerp(item.Position.X, item.Target.X, .34f) + perp.x, Mathf.Lerp(item.Position.Y, item.Target.Y, .34f) + perp.y);
                    Point2 j2 = new Point2(Mathf.Lerp(item.Position.X, item.Target.X, .68f) - perp.x, Mathf.Lerp(item.Position.Y, item.Target.Y, .68f) - perp.y);
                    Color lightning = new Color(.84f, .64f, 1f, .95f);
                    Projectile(item.Position, item.Target, lightning, .19f, 30);
                    Streak(item.Position, j1, lightning, .24f, 5f);
                    Streak(j1, j2, new Color(1f, .92f, .58f, .96f), .24f, 5f);
                    Streak(j2, item.Target, lightning, .24f, 5f);
                    Ring(item.Target, 76, .28f, new Color(.94f, .80f, 1f, .92f), true);
                    break;
                case "mark":
                    Projectile(item.Position, item.Target, UiFactory.Hex("5EC6DE"), .20f, 26);
                    Ring(item.Target, 70, .32f, UiFactory.Hex("8CE0EE"), false);
                    break;
                case "ambush":
                    Projectile(item.Position, item.Target, new Color(.44f, .92f, .78f, 1f), .18f, 26);
                    Streak(new Point2(item.Target.X - 28, item.Target.Y - 26), new Point2(item.Target.X + 28, item.Target.Y + 26),
                        new Color(.36f, .88f, .76f, .95f), .22f, 6f);
                    Streak(new Point2(item.Target.X + 28, item.Target.Y - 26), new Point2(item.Target.X - 28, item.Target.Y + 26),
                        new Color(.96f, .96f, .86f, .95f), .22f, 6f);
                    Ring(item.Target, 62, .26f, BattlePalette.Jade, false);
                    break;
                case "buff":
                    Ring(item.Position, 96, .38f, UiFactory.Gold, false);
                    Streak(item.Position, item.Target, new Color(1f, .84f, .36f, .88f), .24f, 5f);
                    break;
                case "vulnerable":
                    Projectile(item.Position, item.Target, new Color(.96f, .44f, .62f, 1f), .20f, 24);
                    Ring(item.Target, 76, .34f, new Color(.98f, .52f, .68f, .90f), false);
                    break;
                case "link":
                    Streak(item.Position, item.Target, BattlePalette.Copper, .24f, 5f);
                    Ring(item.Target, 68, .30f, UiFactory.Gold, false);
                    break;
                case "disrupt":
                    Projectile(item.Position, item.Target, new Color(.70f, .54f, .92f, 1f), .20f, 26);
                    Ring(item.Target, 84, .34f, new Color(.64f, .48f, .88f, .88f), false);
                    break;
                case "execute":
                    Projectile(item.Position, item.Target, new Color(.98f, .36f, .28f, 1f), .18f, 34);
                    Ring(item.Target, 66, .26f, BattlePalette.Danger, false);
                    break;
                case "splash":
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 32), .26f, 126);
                    Ring(item.Target, 96, .28f, new Color(.96f, .52f, .26f, .86f), false);
                    break;
                case "heal":
                    Projectile(item.Position, item.Target, new Color(.42f, .88f, .54f, 1f), .20f, 22);
                    Ring(item.Position, 84, .36f, new Color(.40f, .86f, .54f, .85f), false);
                    break;
                case "supply":
                    Projectile(item.Position, item.Target, UiFactory.Gold, .20f, 24);
                    Ring(item.Position, 84, .36f, BattlePalette.Copper, false);
                    break;
                case "assist":
                    if (!string.IsNullOrEmpty(item.TriggerHeroId)) AssistCue(item);
                    else Projectile(item.Position, item.Target, UiFactory.Paper, .19f, 30);
                    break;
                case "rain":
                    Projectile(new Point2(item.Target.X - 18, item.Target.Y - 155), item.Target, UiFactory.Gold, .22f, 38);
                    Ring(item.Target, 68, .30f, UiFactory.Gold, false);
                    break;
                case "sniper":
                    Projectile(item.Position, item.Target, new Color(1f, .90f, .52f, 1f), .18f, 34);
                    Ring(item.Target, 66, .26f, UiFactory.Gold, false);
                    break;
                case "twin":
                    Projectile(item.Position, item.Target, UiFactory.Gold, .19f, 32);
                    Ring(item.Target, 48, .22f, new Color(1f, .82f, .38f, .85f), false);
                    break;
                default:
                    Projectile(item.Position, item.Target, UiFactory.Gold, .2f, 22);
                    break;
            }
        }

        private void AttackArea(BattleEvent item, HeroDefinition hero, bool cone, Color color, bool outlineOnly = false)
        {
            Effect effect = Take(.30f, cone);
            if (effect == null) return;
            if (effect.Area == null)
            {
                RectTransform shape = ui.Rect(effect.Root, "瞬时攻击范围", 0, 0, 1, 1);
                effect.Area = shape.gameObject.AddComponent<BattleAttackGraphic>();
            }
            effect.Color = color;
            effect.Area.color = color;
            effect.Area.gameObject.SetActive(true);
            int tier = Mathf.Max(1, item.HeroLevel);
            HeroGrowthProfile growth = HeroGrowth.Resolve(hero, tier);
            effect.Area.Configure(cone, item.SkillRange > 0 ? item.SkillRange : BattleSession.GetMaximumRange(hero, tier),
                new Vector2(item.Target.X - item.Position.X, item.Position.Y - item.Target.Y),
                cone ? (growth.FullCircle ? Mathf.PI : tier >= 2 ? Mathf.PI * .5f : Mathf.Acos(.3f)) : 0,
                growth.LineWidth, outlineOnly);
            UiFactory.Move(effect.Root, item.Position.X, item.Position.Y);
        }

        private void KillCue(BattleEvent item, BattleFeedbackResult feedback)
        {
            Ring(item.Position, 48, .24f, UiFactory.Gold, false);
            if (feedback.Tier == 0 || eventAge >= .8f) return;

            Point2 center = new Point2(Mathf.Clamp(feedback.Center.X, 160, 1760), Mathf.Clamp(feedback.Center.Y, 220, 900));
            if (feedback.CrossedTier && feedback.Tier >= 2)
                Ring(center, feedback.Tier >= 4 ? 120 : feedback.Tier == 3 ? 96 : 72, .3f, feedback.Tier >= 4 ? BattlePalette.Danger : UiFactory.Gold, false);
            if (killCombo == null) killCombo = Floating(center, "连破 ×" + feedback.Count, UiFactory.Gold, .9f, true);
            if (killCombo == null) return;
            killCombo.Age = eventAge;
            killCombo.Label.text = "连破 ×" + feedback.Count;
            killCombo.Label.fontSize = feedback.Tier >= 4 ? 42 : feedback.Tier == 3 ? 37 : feedback.Tier == 2 ? 33 : 29;
            // 最高档中文字体的实际行高为54，保留上下余量避免裁切。
            killCombo.Label.rectTransform.sizeDelta = new Vector2(240, 68);
            killCombo.Pop = feedback.CrossedTier ? (feedback.Tier >= 4 ? .18f : feedback.Tier == 3 ? .14f : feedback.Tier == 2 ? .10f : .06f) : 0;
            killCombo.Root.localScale = Vector3.one;
            killCombo.Label.color = feedback.Tier >= 4 ? BattlePalette.Danger : UiFactory.Gold;
            if (killCombo.LabelOutline == null) killCombo.LabelOutline = killCombo.Label.gameObject.AddComponent<Outline>();
            killCombo.LabelOutline.effectColor = new Color(.06f, .12f, .1f, 1);
            killCombo.LabelOutline.effectDistance = new Vector2(1.25f, -1.25f);
            killCombo.LabelOutline.useGraphicAlpha = true;
            killCombo.LabelOutline.enabled = true;
            UiFactory.Move(killCombo.Label.rectTransform, -120, killCombo.FloatY);
            UiFactory.Move(killCombo.Root, center.X, center.Y);
        }

        public void EmitComboSummary(Point2 center, int count)
        {
            if (count < 5) return;
            Point2 clamped = new Point2(Mathf.Clamp(center.X, 180, 1740), Mathf.Clamp(center.Y, 220, 880));
            Effect summary = Floating(clamped, "连破总计 ×" + count, UiFactory.Gold, 1.15f, true);
            if (summary != null)
            {
                summary.Label.fontSize = 31;
                summary.Label.rectTransform.sizeDelta = new Vector2(260, 60);
                summary.Pop = .12f;
            }
        }

        private void QueueRewardFloat(Point2 position, int gold)
        {
            if (pendingRewardCount == 0)
            {
                pendingRewardSum = position;
                pendingRewardFlushAt = gameTime + 0.16f;
            }
            else
            {
                pendingRewardSum = new Point2(pendingRewardSum.X + position.X, pendingRewardSum.Y + position.Y);
            }
            pendingRewardAmount += gold;
            pendingRewardCount++;
            if (pendingRewardCount >= 5) FlushPendingRewards();
        }

        private void FlushPendingRewards()
        {
            if (pendingRewardCount <= 0 || pendingRewardAmount <= 0) return;
            Point2 pos = new Point2(pendingRewardSum.X / pendingRewardCount, pendingRewardSum.Y / pendingRewardCount);
            Floating(pos, "+" + pendingRewardAmount, UiFactory.Gold, .75f, false, true);
            pendingRewardAmount = 0;
            pendingRewardCount = 0;
            pendingRewardSum = new Point2();
            pendingRewardFlushAt = -1f;
        }

        public void EmitStratagemCast(BattleEvent item)
        {
            if (item == null) return;
            string stratagemId = item.HeroId ?? "rolling_stone";
            Point2 center = new Point2(Mathf.Clamp(item.Position.X, 160, 1760), Mathf.Clamp(item.Position.Y, 200, 840));
            float radius = item.SkillRange > 0 ? item.SkillRange : 180f;
            Sprite seal = ui.LoadSprite("Game/UiSkin/stratagem_seal");
            if (seal != null)
            {
                Effect stamp = Take(.78f, true, 5);
                if (stamp != null)
                {
                    stamp.Image.gameObject.SetActive(true);
                    stamp.Image.sprite = seal;
                    stamp.Image.preserveAspect = true;
                    stamp.Image.color = Color.white;
                    stamp.Color = Color.white;
                    stamp.Pop = .35f;
                    stamp.Image.rectTransform.sizeDelta = new Vector2(144, 144);
                    UiFactory.Move(stamp.Image.rectTransform, -72, -72);
                    UiFactory.Move(stamp.Root, center.X, center.Y - 24f);
                }
            }
            Ring(center, Mathf.Max(220f, radius * 1.45f), .56f, stratagemId == "eight_trigrams" ? BattlePalette.Jade : BattlePalette.Danger, true);

            if (stratagemId == "rolling_stone")
            {
                if (item.RelatedPositions != null && item.RelatedPositions.Length >= 2)
                {
                    Point2 a = item.RelatedPositions[0];
                    Point2 b = item.RelatedPositions[1];
                    Streak(a, b, new Color(0.92f, 0.36f, 0.16f, 0.78f), .52f, 26f);
                    Streak(a, b, new Color(1.0f, 0.72f, 0.28f, 0.65f), .40f, 10f);
                    Sprite stone = ui.LoadSprite("Game/UiSkin/stratagem_rolling_stone");
                    float[] stops = { 0.08f, 0.50f, 0.92f };
                    float[] sizes = { 96f, 114f, 130f };
                    float[] angles = { 18f, -24f, 42f };
                    for (int step = 0; step < stops.Length; step++)
                    {
                        float t = stops[step];
                        Point2 p = new Point2(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, t));
                        Ring(p, sizes[step] * 1.15f, .42f + step * .08f, BattlePalette.Copper, true);
                        SpawnStratagemBadge(stone, p, sizes[step], .48f + step * .08f, 4, angles[step]);
                    }
                }
            }
            else if (stratagemId == "arrow_volley")
            {
                Sprite volley = ui.LoadSprite("Game/UiSkin/stratagem_arrow_volley");
                SpawnStratagemBadge(volley, center, 136f, .62f, 4);
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI * 2f / 12f;
                    float dist = (i % 3 + 1) * radius * 0.28f;
                    Point2 hit = new Point2(center.X + Mathf.Cos(angle) * dist, center.Y + Mathf.Sin(angle) * dist * 0.72f);
                    Point2 sky = new Point2(hit.X - 64f, hit.Y - 210f);
                    Projectile(sky, hit, BattlePalette.Copper, .22f + (i % 4) * .04f, 44f);
                    if (i % 2 == 0) Ring(hit, 72f, .36f, UiFactory.Gold, true);
                }
            }
            else if (stratagemId == "wuchao_fire")
            {
                float duration = item.ExpiresAt > gameTime ? Mathf.Clamp(item.ExpiresAt - gameTime, 1.5f, 4.2f) : 4.0f;
                Sprite fireBadge = ui.LoadSprite("Game/UiSkin/stratagem_wuchao_fire");
                SpawnStratagemBadge(fireBadge, center, 140f, .72f, 4);
                Ring(center, radius * 1.9f, duration, new Color(0.92f, 0.36f, 0.16f, 0.85f), true);
                Sequence("fire", center, duration, radius * 1.5f, true, 4);
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * 2f / 5f;
                    Point2 p = new Point2(center.X + Mathf.Cos(angle) * radius * 0.55f, center.Y + Mathf.Sin(angle) * radius * 0.38f);
                    Sequence("fire", p, duration * 0.85f, 128f, true, 3);
                }
            }
            else if (stratagemId == "east_wind")
            {
                Sprite windBadge = ui.LoadSprite("Game/UiSkin/stratagem_east_wind");
                SpawnStratagemBadge(windBadge, center, 144f, .68f, 4);
                for (int i = -1; i <= 1; i++)
                {
                    Point2 from = new Point2(center.X + 210f, center.Y + i * 54f + 42f);
                    Point2 to = new Point2(center.X - 210f, center.Y + i * 54f - 42f);
                    Streak(from, to, new Color(0.96f, 0.52f, 0.2f, 0.82f), .54f, 12f);
                }
                Sequence("fire", center, 1.1f, radius * 1.35f, true, 4);
                if (item.RelatedPositions != null)
                {
                    for (int i = 0; i < item.RelatedPositions.Length && i < 6; i++)
                    {
                        Point2 p = item.RelatedPositions[i];
                        Streak(center, p, new Color(1f, 0.58f, 0.22f, 0.76f), .46f, 6f);
                        Sequence("fire", p, 0.95f, 108f, true, 3);
                    }
                }
            }
            else if (stratagemId == "eight_trigrams")
            {
                Sprite arrayBadge = ui.LoadSprite("Game/UiSkin/stratagem_eight_trigrams");
                SpawnStratagemBadge(arrayBadge, center, radius * 1.35f, 1.85f, 4);
                Ring(center, radius * 2.0f, 1.85f, BattlePalette.Jade, true);
                Ring(center, radius * 1.35f, 1.55f, BattlePalette.Copper, true);
            }

            int count = Mathf.RoundToInt(item.Amount);
            string headline = stratagemId == "eight_trigrams" ? "八阵定敌 · 破敌 ×" + count
                : stratagemId == "wuchao_fire" ? "火烧乌巢 · 破敌 ×" + count
                : stratagemId == "east_wind" ? "东风连营 · 破敌 ×" + count
                : stratagemId == "arrow_volley" ? "万箭齐发 · 破敌 ×" + count
                : "一令破敌 ×" + count;
            Point2 bannerPos = new Point2(Mathf.Clamp(center.X, 240f, 1680f), Mathf.Clamp(center.Y, 210f, 840f));
            Effect banner = Floating(bannerPos, headline, stratagemId == "eight_trigrams" ? BattlePalette.Jade : BattlePalette.Danger, 1.35f, true);
            if (banner != null)
            {
                banner.Label.fontSize = 36;
                banner.Label.rectTransform.sizeDelta = new Vector2(400, 72);
                banner.Pop = .22f;
                UiFactory.Move(banner.Label.rectTransform, -200, -155);
                banner.Root.SetAsLastSibling();
            }
        }

        private void SpawnStratagemBadge(Sprite sprite, Point2 position, float size, float duration, int priority, float angleDegrees = 0f)
        {
            if (sprite == null) return;
            Effect badge = Take(duration, true, priority);
            if (badge == null) return;
            badge.Image.gameObject.SetActive(true);
            badge.Image.sprite = sprite;
            badge.Image.preserveAspect = true;
            badge.Image.color = Color.white;
            badge.Color = Color.white;
            badge.Pop = .25f;
            badge.Image.rectTransform.pivot = new Vector2(.5f, .5f);
            badge.Image.rectTransform.sizeDelta = new Vector2(size, size);
            badge.Image.rectTransform.localRotation = Quaternion.Euler(0, 0, angleDegrees);
            badge.Image.rectTransform.anchoredPosition = Vector2.zero;
            UiFactory.Move(badge.Root, position.X, position.Y);
        }

        private void EmitFactionCombo(BattleEvent item)
        {
            if (item == null) return;
            string faction = item.HeroId ?? "";
            Color color = BattlePalette.FactionColor(faction);
            if (item.RelatedPositions != null && item.RelatedPositions.Length >= 2)
            {
                for (int i = 0; i < item.RelatedPositions.Length; i++)
                {
                    Ring(item.RelatedPositions[i], 68f, .45f, color, true);
                    for (int j = i + 1; j < item.RelatedPositions.Length; j++)
                        Streak(item.RelatedPositions[i], item.RelatedPositions[j], color, .52f, faction == "qun" ? 6f : 4f);
                    if (faction != "qun")
                        Streak(item.RelatedPositions[i], item.Target, new Color(color.r, color.g, color.b, .72f), .38f, 3.5f);
                }
            }
            Ring(item.Target, item.FactionTier >= 4 ? 190f : 140f, .48f, color, true);
            if (faction == "wu") Sequence("fire", item.Target, .64f, 150f, true);
            else if (faction == "shu") Sequence("slash", item.Target, .36f, 160f, true);
            Point2 textPos = new Point2(Mathf.Clamp(item.Target.X, 180, 1740), Mathf.Clamp(item.Target.Y, 200, 860));
            Effect label = Floating(textPos, item.Text, color, 1.05f, true);
            if (label != null)
            {
                label.Label.fontSize = 27;
                label.Label.rectTransform.sizeDelta = new Vector2(260, 56);
                label.Pop = .14f;
            }
        }

        // 同一小片区域限频，时钟为有效实秒，暂停冻结且不随进军倍率改变。
        private bool AllowCue(string kind, Point2 position, float interval)
        {
            float cueAt = gameTime - eventAge;
            foreach (CueStamp cue in recentCues)
                if (cue.Kind == kind && Point2.Distance(cue.Position, position) < 78 && cueAt < cue.Until) return false;
            if (recentCues.Count >= 64) recentCues.RemoveAt(0);
            recentCues.Add(new CueStamp { Kind = kind, Position = position, Until = cueAt + interval });
            return true;
        }

        private Effect Take(float duration, bool important = false, int priority = 0)
        {
            if (eventAge >= duration) return null;
            int effectivePriority = priority > 0 ? priority : important ? 2 : 0;
            if (active.Count >= MaxEffects)
            {
                if (!important) return null;
                int expendable = active.FindIndex(item => item.Number);
                if (expendable < 0) expendable = active.FindIndex(item => !item.Important);
                if (expendable < 0) expendable = active.FindIndex(item => item.Priority < effectivePriority);
                if (expendable < 0) return null;
                Release(expendable);
            }
            Effect effect;
            if (pool.Count > 0) effect = pool.Pop();
            else
            {
                RectTransform root = ui.Rect(parent, "短暂反馈", 0, 0, 0, 0);
                Image image = ui.Circle(root, "图形", 0, 0, 150, 150, Color.white, true);
                Text label = ui.Label(root, "", -105, -80, 210, 48, 25, UiFactory.Paper, TextAnchor.MiddleCenter);
                Image head = ui.Box(root, "箭镞", -3, -3, 6, 6, Color.white, false);
                head.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                effect = new Effect { Root = root, Image = image, Label = label, Head = head, RingSprite = image.sprite };
            }
            effect.Root.SetParent(parent, false);
            effect.Root.gameObject.SetActive(true);
            effect.Root.SetAsLastSibling();
            effect.Root.localScale = Vector3.one;
            effect.Root.localRotation = Quaternion.identity;
            effect.Image.gameObject.SetActive(false);
            effect.Label.gameObject.SetActive(false);
            effect.Head.gameObject.SetActive(false);
            if (effect.Area != null)
            {
                effect.Area.gameObject.SetActive(false);
                effect.Area.Configure(false, 0, Vector2.right);
                effect.Area.color = Color.clear;
            }
            if (effect.Field != null) effect.Field.gameObject.SetActive(false);
            effect.Label.fontSize = 25;
            if (effect.LabelOutline != null) effect.LabelOutline.enabled = false;
            effect.Label.rectTransform.sizeDelta = new Vector2(210, 48);
            effect.Label.text = "";
            effect.Image.rectTransform.localRotation = Quaternion.identity;
            effect.Image.rectTransform.pivot = new Vector2(0, 1);
            effect.Image.preserveAspect = false;
            effect.Image.sprite = null;
            effect.Frames = null;
            effect.Age = eventAge;
            effect.Duration = duration;
            effect.FrameDuration = duration;
            effect.Floating = false;
            effect.Important = important;
            effect.Priority = effectivePriority;
            effect.Charging = false;
            effect.Number = false;
            effect.Projectile = false;
            effect.Expanding = false;
            effect.Persistent = false;
            effect.FieldId = 0;
            effect.Pop = 0;
            active.Add(effect);
            return effect;
        }

        private void Sequence(string name, Point2 point, float duration, float size, bool important = false, int priority = 0)
        {
            Sprite[] frames = Frames(name);
            if (frames == null || frames.Length == 0) return;
            Effect effect = Take(duration, important, priority);
            if (effect == null) return;
            effect.Frames = frames;
            effect.FrameDuration = name == "fire" ? .64f : duration;
            effect.Image.gameObject.SetActive(true);
            effect.Image.sprite = frames[0];
            effect.Image.color = Color.white;
            effect.Image.rectTransform.sizeDelta = new Vector2(size, size);
            UiFactory.Move(effect.Image.rectTransform, -size * .5f, -size * (name == "slash" ? .5f : .78125f));
            UiFactory.Move(effect.Root, point.X, point.Y);
        }

        private Sprite LoadVfxSprite(string name)
        {
            Sprite cached;
            if (vfxSprites.TryGetValue(name, out cached)) return cached;
            Sprite loaded = ui.LoadSprite("Game/EffectsRelief/" + name);
            vfxSprites[name] = loaded;
            return loaded;
        }

        private void SpriteProjectile(Point2 from, Point2 to, string spriteName, Color tint, float duration, float width, float height, int priority = 1)
        {
            Sprite sp = LoadVfxSprite(spriteName);
            if (sp == null)
            {
                Projectile(from, to, tint, duration, Mathf.Max(46f, width * 0.6f), false, 8f, 14f, priority);
                return;
            }
            Effect effect = Take(duration, false, priority);
            if (effect == null) return;
            effect.Projectile = true;
            effect.Color = tint;
            effect.Start = new Vector2(from.X, from.Y - 64);
            effect.End = new Vector2(to.X, to.Y - 38);
            Vector2 delta = effect.End - effect.Start;
            effect.Root.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            effect.Image.gameObject.SetActive(true);
            effect.Image.sprite = sp;
            effect.Image.color = tint;
            effect.Image.rectTransform.pivot = new Vector2(.5f, .5f);
            effect.Image.rectTransform.sizeDelta = new Vector2(width, height);
            UiFactory.Move(effect.Image.rectTransform, -width * .28f, 0f);
            effect.Head.gameObject.SetActive(false);
            UiFactory.Move(effect.Root, effect.Start.x, effect.Start.y);
        }

        private void DualStreak(Point2 from, Point2 to, Color outerColor, Color coreColor, float duration, float width)
        {
            Streak(from, to, outerColor, duration, width, 1);
            Streak(from, to, coreColor, duration * 0.82f, Mathf.Max(4f, width * 0.36f), 1);
        }

        private void Streak(Point2 from, Point2 to, Color color, float duration, float width, int priority = 0)
        {
            Effect effect = Take(duration, false, priority);
            if (effect == null) return;
            UiFactory.Move(effect.Root, from.X, from.Y - 64);
            Vector2 delta = new Vector2(to.X - from.X, to.Y - from.Y + 23);
            effect.Image.gameObject.SetActive(true);
            effect.Image.color = color;
            effect.Color = color;
            effect.Image.rectTransform.sizeDelta = new Vector2(delta.magnitude, width);
            effect.Image.rectTransform.pivot = new Vector2(0, .5f);
            UiFactory.Move(effect.Image.rectTransform, 0, 0);
            effect.Image.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private void Projectile(Point2 from, Point2 to, Color color, float duration, float length, bool important = false, float thickness = 7.5f, float headSize = 14f, int priority = 0)
        {
            Effect effect = Take(duration, important, priority);
            if (effect == null) return;
            effect.Projectile = true;
            effect.Color = color;
            effect.Start = new Vector2(from.X, from.Y - 64);
            effect.End = new Vector2(to.X, to.Y - 38);
            Vector2 delta = effect.End - effect.Start;
            effect.Root.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            effect.Image.gameObject.SetActive(true);
            effect.Image.color = color;
            effect.Image.rectTransform.sizeDelta = new Vector2(length, thickness);
            UiFactory.Move(effect.Image.rectTransform, -length, -thickness * 0.5f);
            effect.Head.gameObject.SetActive(true);
            effect.Head.rectTransform.sizeDelta = new Vector2(headSize, headSize);
            UiFactory.Move(effect.Head.rectTransform, -headSize * 0.5f, -headSize * 0.5f);
            effect.Head.color = Color.Lerp(color, Color.white, 0.45f);
            UiFactory.Move(effect.Root, effect.Start.x, effect.Start.y);
        }

        private void Ring(Point2 position, float size, float duration, Color color, bool important, int priority = 0)
        {
            Effect effect = Take(duration, important, priority);
            if (effect == null) return;
            effect.Expanding = true;
            effect.Size = size;
            effect.Color = new Color(color.r, color.g, color.b, .84f);
            effect.Image.gameObject.SetActive(true);
            effect.Image.sprite = effect.RingSprite;
            effect.Image.color = effect.Color;
            effect.Image.rectTransform.sizeDelta = new Vector2(size * .35f, size * .35f);
            UiFactory.Move(effect.Image.rectTransform, -size * .175f, -size * .175f);
            UiFactory.Move(effect.Root, position.X, position.Y);
        }

        private Effect Floating(Point2 position, string value, Color color, float duration, bool important = false, bool number = false)
        {
            int numberCount = 0;
            foreach (Effect item in active) if (item.Number) numberCount++;
            if (number && numberCount >= MaxNumbers) return null;
            Effect effect = Take(duration, important);
            if (effect == null) return null;
            effect.Floating = true;
            effect.Number = number;
            effect.Color = color;
            effect.Label.gameObject.SetActive(true);
            effect.Label.text = value;
            effect.Label.color = color;
            effect.Label.fontSize = number ? 21 : 25;
            effect.FloatX = number ? (numberCount % 3 - 1) * 18 : 0;
            UiFactory.Move(effect.Label.rectTransform, -105 + effect.FloatX, number ? -84 : -106);
            effect.FloatY = number ? -84 : -106;
            UiFactory.Move(effect.Root, position.X, position.Y);
            return effect;
        }

        private void Release(int index)
        {
            Effect effect = active[index];
            if (effect.Persistent) liveFields.Remove(effect.FieldId);
            if (effect == killCombo) killCombo = null;
            effect.Root.gameObject.SetActive(false);
            active.RemoveAt(index);
            pool.Push(effect);
        }

        public void Advance(float gameDelta)
        {
            Advance(gameDelta, sessionTime + gameDelta);
        }

        public void Advance(float effectDelta, float currentSessionTime)
        {
            sessionTime = currentSessionTime;
            if (effectDelta <= 0)
            {
                for (int i = active.Count - 1; i >= 0; i--)
                    if (active[i].Persistent && sessionTime >= active[i].Duration) Release(i);
                return;
            }
            gameTime += effectDelta;
            if (pendingRewardCount > 0 && gameTime >= pendingRewardFlushAt) FlushPendingRewards();
            for (int i = recentCues.Count - 1; i >= 0; i--)
                if (gameTime >= recentCues[i].Until) recentCues.RemoveAt(i);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Effect effect = active[i];
                if (effect.Persistent)
                {
                    if (sessionTime >= effect.Duration) Release(i);
                    continue;
                }
                effect.Age += effectDelta;
                if (effect.Age >= effect.Duration)
                {
                    Release(i);
                    continue;
                }
                float progress = effect.Age / effect.Duration;
                if (effect.Frames != null)
                {
                    effect.Image.sprite = effect.Frames[Mathf.FloorToInt(effect.Age / effect.FrameDuration * effect.Frames.Length) % effect.Frames.Length];
                    effect.Image.color = new Color(1, 1, 1, 1 - Mathf.InverseLerp(.78f, 1, progress));
                }
                else
                {
                    Color color = effect.Color;
                    color.a *= 1 - progress;
                    if (effect.Floating)
                    {
                        effect.Label.color = color;
                        effect.Root.localScale = Vector3.one * (1 + effect.Pop * Mathf.Sin(Mathf.Clamp01(effect.Age / .18f) * Mathf.PI));
                        UiFactory.Move(effect.Label.rectTransform, -105 + effect.FloatX, effect.FloatY - progress * 32);
                    }
                    else
                    {
                        if (effect.Area != null && effect.Area.gameObject.activeSelf) effect.Area.color = color;
                        effect.Image.color = color;
                        if (effect.Pop > 0f)
                            effect.Root.localScale = Vector3.one * (1f + effect.Pop * (1f - Mathf.Clamp01(effect.Age / .16f)));
                        if (effect.Projectile)
                        {
                            Vector2 position = Vector2.Lerp(effect.Start, effect.End, progress);
                            UiFactory.Move(effect.Root, position.x, position.y);
                            effect.Head.color = color;
                        }
                        if (effect.Expanding)
                        {
                            float size = effect.Size * (.35f + .65f * progress);
                            effect.Image.rectTransform.sizeDelta = new Vector2(size, size);
                            UiFactory.Move(effect.Image.rectTransform, -size * .5f, -size * .5f);
                        }
                        if (effect.Charging)
                        {
                            float size = Mathf.Lerp(152, 74, progress);
                            effect.Image.rectTransform.sizeDelta = new Vector2(size, size);
                            UiFactory.Move(effect.Image.rectTransform, -size * .5f, -size * .5f);
                            effect.Image.color = new Color(1, .73f, .28f, Mathf.Lerp(.35f, .95f, progress));
                        }
                    }
                }
            }
        }

        private Sprite[] Frames(string name)
        {
            Sprite[] result;
            if (atlases.TryGetValue(name, out result)) return result;
            Texture2D texture = Resources.Load<Texture2D>("Game/EffectsRelief/" + name + "_atlas");
            if (texture == null)
            {
                Sprite reliefSprite = Resources.Load<Sprite>("Game/EffectsRelief/" + name + "_atlas");
                if (reliefSprite != null) texture = reliefSprite.texture;
            }
            if (texture == null) texture = Resources.Load<Texture2D>("Game/Effects/" + name + "_atlas");
            if (texture == null)
            {
                Sprite atlasSprite = Resources.Load<Sprite>("Game/Effects/" + name + "_atlas");
                if (atlasSprite != null) texture = atlasSprite.texture;
            }
            if (texture == null) { atlases[name] = null; return null; }
            int size = texture.height;
            int count = texture.width / size;
            result = new Sprite[count];
            for (int i = 0; i < count; i++)
                result[i] = Sprite.Create(texture, new Rect(i * size, 0, size, size), new Vector2(.5f, .5f), 100);
            atlases[name] = result;
            return result;
        }

        public void Clear()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(i);
            recentCues.Clear();
            nextAttackCues.Clear();
            fallbackFeedback.Clear();
            liveFields.Clear();
            currentFields.Clear();
            staleFields.Clear();
            feedbackHeroes.Clear();
            killCombo = null;
            gameTime = 0;
            sessionTime = 0;
            pendingRewardAmount = 0;
            pendingRewardCount = 0;
            pendingRewardSum = new Point2();
            pendingRewardFlushAt = -1f;
        }

        public void Dispose()
        {
            Clear();
            foreach (Sprite[] frames in atlases.Values)
                if (frames != null) foreach (Sprite sprite in frames)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(sprite);
                    else UnityEngine.Object.DestroyImmediate(sprite);
                }
            atlases.Clear();
            active.Clear();
            pool.Clear();
            recentCues.Clear();
        }

        private sealed class Effect
        {
            public RectTransform Root;
            public Image Image;
            public Image Head;
            public Text Label;
            public Outline LabelOutline;
            public BattleAttackGraphic Area;
            public BattleFieldGraphic Field;
            public Sprite RingSprite;
            public Sprite[] Frames;
            public Color Color;
            public float Age;
            public float Duration;
            public float FrameDuration;
            public bool Floating;
            public bool Important;
            public bool Number;
            public bool Projectile;
            public bool Expanding, Persistent;
            public bool Charging;
            public int Priority;
            public float Pop;
            public int FieldId;
            public float Size, FloatX, FloatY;
            public Vector2 Start, End;
        }

        private sealed class CueStamp
        {
            public string Kind;
            public Point2 Position;
            public float Until;
        }
    }
}
