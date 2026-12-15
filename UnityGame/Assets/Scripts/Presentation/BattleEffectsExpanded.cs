using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 第一批 19 名新增武将的专属普攻、技能与新战场事件视觉签名，与原 BattleEffects.cs 解耦。
    public sealed partial class BattleEffects
    {
        private bool TryEmitExpandedEvent(BattleEvent item, HeroDefinition hero)
        {
            switch (item.Kind)
            {
                case "poison_spread":
                    DualStreak(item.Position, item.Target, new Color(.22f, .86f, .48f, .92f), new Color(.78f, 1f, .82f, .95f), .28f, 9f);
                    SpawnExpandedVfxSprite("vfx_poison_mist", item.Target, 118f, .65f, new Color(.78f, 1f, .84f, .88f), 2);
                    return true;

                case "poison":
                    float dur = Mathf.Clamp(item.Amount > 0 ? item.Amount : 3.5f, 1.2f, 4.0f);
                    SpawnExpandedVfxSprite("vfx_poison_mist", item.Target, 225f, dur, new Color(.84f, 1f, .88f, .84f), 3);
                    Ring(item.Target, 210f, .55f, new Color(.30f, .88f, .52f, .90f), true, 3);
                    Floating(item.Target, "乱武毒瘴", new Color(.64f, 1f, .76f, 1f), .85f, true);
                    return true;

                case "barricade":
                    bool hardBlock = item.HeroId == "gao_shun";
                    float wallDur = Mathf.Clamp(item.Amount > 0 ? item.Amount : 2.8f, 1.2f, 4.5f);
                    Color wallTint = hardBlock ? new Color(1f, .94f, .80f, .94f) : new Color(.62f, .88f, 1f, .90f);
                    SpawnExpandedVfxSprite("vfx_shield_wall", item.Target, hardBlock ? 175f : 205f, wallDur, wallTint, 4);
                    Ring(item.Target, hardBlock ? 148f : 185f, .46f, hardBlock ? UiFactory.Gold : new Color(.48f, .82f, 1f, .92f), true, 3);
                    Floating(item.Target, hardBlock ? "陷阵盾墙" : "严阵铁律", hardBlock ? UiFactory.Gold : new Color(.76f, .92f, 1f, 1f), .85f, true);
                    return true;

                case "shockwave":
                    float dist = Point2.Distance(item.Position, item.Target);
                    if (dist > 40f)
                    {
                        DualStreak(item.Position, item.Target, new Color(1f, .48f, .20f, .94f), new Color(1f, .96f, .74f, .96f), .36f, 22f);
                        Point2 mid = new Point2((item.Position.X + item.Target.X) * .5f, (item.Position.Y + item.Target.Y) * .5f);
                        SpawnExpandedVfxSprite("vfx_shockwave_gold", mid, Mathf.Clamp(dist * .75f, 150f, 260f), .42f, Color.white, 4);
                        SpawnExpandedVfxSprite("vfx_shockwave_gold", item.Target, 165f, .38f, new Color(1f, .88f, .64f, .92f), 3);
                    }
                    else
                    {
                        float size = Mathf.Clamp(item.Amount > 0 ? item.Amount * 2f : 190f, 150f, 300f);
                        SpawnExpandedVfxSprite("vfx_shockwave_gold", item.Position, size, .44f, Color.white, 4);
                        Ring(item.Position, size, .44f, new Color(1f, .62f, .26f, .90f), true, 3);
                    }
                    if (!string.IsNullOrEmpty(item.Text))
                        Floating(item.Target, item.Text, UiFactory.Gold, .82f, true);
                    return true;

                case "vendetta":
                    DualStreak(item.Position, item.Target, new Color(.96f, .28f, .38f, .95f), new Color(1f, .88f, .72f, .95f), .28f, 10f);
                    Ring(item.Target, 96f, .46f, new Color(1f, .30f, .38f, .94f), true, 3);
                    Ring(item.Target, 58f, .36f, UiFactory.Gold, true, 3);
                    Floating(item.Target, string.IsNullOrEmpty(item.Text) ? "睚眦必报" : item.Text, new Color(1f, .66f, .62f, 1f), .82f, true);
                    return true;

                case "aura":
                    Color auraColor = item.HeroId == "liu_bei" ? new Color(.40f, .92f, .64f, .92f)
                        : item.HeroId == "sun_quan" ? new Color(.32f, .88f, .82f, .92f)
                        : item.HeroId == "chen_gong" ? new Color(.78f, .56f, 1f, .94f)
                        : item.HeroId == "gongsun_zan" ? new Color(.84f, .94f, 1f, .95f)
                        : new Color(.94f, .82f, .46f, .92f);
                    if (Point2.Distance(item.Position, item.Target) > 25f)
                        DualStreak(item.Position, item.Target, auraColor, Color.white, .32f, 9f);
                    Ring(item.Position, 128f, .44f, auraColor, true, 2);
                    if (!string.IsNullOrEmpty(item.Text) && AllowCue("aura." + item.HeroId, item.Position, .55f))
                        Floating(item.Position, item.Text, auraColor, .78f, false);
                    return true;

                case "tactic_nova":
                    float novaSize = Mathf.Clamp(item.Amount > 0 ? item.Amount * 1.9f : 230f, 170f, 310f);
                    SpawnExpandedVfxSprite("vfx_shockwave_gold", item.Position, novaSize, .42f, new Color(1f, .86f, .48f, .95f), 4);
                    Ring(item.Position, novaSize, .40f, new Color(1f, .44f, .18f, .92f), true, 3);
                    if (!string.IsNullOrEmpty(item.Text) && AllowCue("tactic.nova", item.Position, .35f))
                        Floating(item.Position, item.Text, UiFactory.Gold, .80f, true);
                    return true;

                case "tactic_pierce":
                    DualStreak(item.Position, item.Target, new Color(1f, .84f, .32f, .96f), Color.white, .28f, 14f);
                    Ring(item.Target, 84f, .32f, UiFactory.Gold, true, 3);
                    if (!string.IsNullOrEmpty(item.Text) && AllowCue("tactic.pierce." + item.HeroId, item.Target, .45f))
                        Floating(item.Target, item.Text, UiFactory.Gold, .72f, true);
                    return true;

                case "tactic_buff":
                    if (item.Position.X > 1f || item.Position.Y > 1f)
                    {
                        Ring(item.Position, 130f, .45f, UiFactory.Gold, true, 2);
                        if (!string.IsNullOrEmpty(item.Text))
                            Floating(item.Position, item.Text, UiFactory.Gold, .88f, true);
                    }
                    return true;

                default:
                    return false;
            }
        }

        private bool TryExpandedBasicAttack(BattleEvent item, HeroDefinition hero)
        {
            if (hero == null) return false;
            switch (hero.Skill)
            {
                case "frenzy":
                case "wrath_cleave":
                case "shockwave":
                    DualStreak(item.Position, item.Target, new Color(1f, .46f, .22f, .96f), new Color(1f, .94f, .72f, .96f), .24f, 15f);
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 30), .26f, 144, false, 1);
                    return true;

                case "berserk_axe":
                case "conqueror":
                case "raid_reset":
                case "bulwark":
                    Color bladeColor = hero.Skill == "raid_reset" ? new Color(1f, .76f, .28f, .96f)
                        : hero.Skill == "conqueror" ? new Color(1f, .42f, .26f, .96f)
                        : new Color(.76f, .88f, .94f, .96f);
                    DualStreak(item.Position, item.Target, bladeColor, Color.white, .22f, 13f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 28), .24f, 132, false, 1);
                    return true;

                case "armor_break":
                case "phalanx":
                    DualStreak(item.Position, item.Target, new Color(.72f, .86f, .96f, .96f), new Color(1f, .96f, .82f, .96f), .24f, 15f);
                    Ring(item.Target, 62f, .24f, new Color(.84f, .92f, 1f, .92f), false, 1);
                    return true;

                case "anti_armor":
                case "adapt_net":
                case "white_horse":
                case "discipline":
                    Color boltTint = hero.Skill == "white_horse" ? new Color(.88f, .96f, 1f, 1f)
                        : hero.Skill == "discipline" ? new Color(.64f, .86f, 1f, 1f)
                        : new Color(1f, .92f, .64f, 1f);
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", boltTint, .20f, 98f, 44f, 1);
                    Ring(item.Target, 50f, .20f, boltTint, false, 1);
                    return true;

                case "poison_mist":
                    SpriteProjectile(item.Position, item.Target, "vfx_poison_mist", new Color(.78f, 1f, .82f, 1f), .23f, 54f, 54f, 1);
                    Ring(item.Target, 56f, .24f, new Color(.32f, .88f, .52f, .88f), false, 1);
                    return true;

                case "benevolence":
                case "vendetta":
                case "balance_aura":
                case "bastion":
                case "cooldown_tactic":
                    Color orbColor = hero.Skill == "benevolence" ? new Color(.56f, 1f, .76f, 1f)
                        : hero.Skill == "vendetta" ? new Color(1f, .56f, .64f, 1f)
                        : hero.Skill == "cooldown_tactic" ? new Color(.82f, .66f, 1f, 1f)
                        : new Color(.62f, .96f, .92f, 1f);
                    SpriteProjectile(item.Position, item.Target, "vfx_frost_wind", orbColor, .23f, 52f, 52f, 1);
                    Ring(item.Target, 52f, .22f, orbColor, false, 1);
                    return true;

                default:
                    return false;
            }
        }

        private bool TryExpandedAttackCue(BattleEvent item, HeroDefinition hero)
        {
            if (hero == null) return false;
            switch (hero.Skill)
            {
                case "frenzy":
                    AttackArea(item, hero, true, new Color(1f, .42f, .22f, .16f));
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 32), .30f, 152);
                    Ring(item.Target, 84f, .28f, new Color(1f, .44f, .24f, .90f), true);
                    return true;

                case "wrath_cleave":
                    AttackArea(item, hero, true, new Color(.98f, .54f, .24f, .16f));
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 30), .28f, 146);
                    Ring(item.Target, 88f, .28f, UiFactory.Gold, true);
                    return true;

                case "berserk_axe":
                    DualStreak(new Point2(item.Target.X - 30, item.Target.Y - 28), new Point2(item.Target.X + 30, item.Target.Y + 28), new Color(1f, .66f, .28f, .96f), Color.white, .24f, 10f);
                    DualStreak(new Point2(item.Target.X + 30, item.Target.Y - 28), new Point2(item.Target.X - 30, item.Target.Y + 28), new Color(.96f, .42f, .22f, .96f), Color.white, .24f, 10f);
                    Ring(item.Target, 82f, .28f, new Color(1f, .56f, .24f, .90f), true);
                    return true;

                case "armor_break":
                    DualStreak(item.Position, item.Target, new Color(.84f, .94f, 1f, .96f), UiFactory.Gold, .25f, 14f);
                    SpawnExpandedVfxSprite("vfx_shockwave_gold", item.Target, 112f, .32f, new Color(.90f, .96f, 1f, .92f), 2);
                    Ring(item.Target, 88f, .30f, new Color(.82f, .94f, 1f, .94f), true);
                    return true;

                case "conqueror":
                    DualStreak(item.Position, item.Target, new Color(1f, .52f, .24f, .96f), new Color(1f, .96f, .76f, .96f), .22f, 13f);
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 30), .26f, 136);
                    Ring(item.Target, 76f, .24f, UiFactory.Gold, true);
                    return true;

                case "raid_reset":
                    DualStreak(item.Position, item.Target, new Color(1f, .78f, .26f, .98f), Color.white, .20f, 12f);
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 30), .24f, 132);
                    return true;

                case "bulwark":
                    Sequence("slash", new Point2(item.Target.X, item.Target.Y - 30), .28f, 136);
                    Ring(item.Position, 118f, .32f, new Color(.72f, .88f, .72f, .88f), true);
                    return true;

                case "anti_armor":
                    DualStreak(item.Position, item.Target, new Color(.92f, .96f, 1f, .98f), UiFactory.Gold, .22f, 10f);
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", new Color(1f, .96f, .80f, 1f), .18f, 112f, 48f, 2);
                    Ring(item.Target, 76f, .26f, new Color(1f, .94f, .72f, .95f), true);
                    return true;

                case "adapt_net":
                case "white_horse":
                case "discipline":
                    Color arrowColor = hero.Skill == "white_horse" ? new Color(.86f, .96f, 1f, 1f)
                        : hero.Skill == "discipline" ? new Color(.52f, .84f, 1f, 1f)
                        : new Color(.64f, .92f, 1f, 1f);
                    SpriteProjectile(item.Position, item.Target, "vfx_arrow_gold", arrowColor, .20f, 102f, 46f, 1);
                    Ring(item.Target, 62f, .24f, arrowColor, false);
                    return true;

                case "phalanx":
                    DualStreak(item.Position, item.Target, new Color(.72f, .84f, .96f, .95f), UiFactory.Gold, .24f, 12f);
                    Ring(item.Target, 82f, .30f, UiFactory.Gold, true);
                    return true;

                case "poison_mist":
                    SpriteProjectile(item.Position, item.Target, "vfx_poison_mist", new Color(.76f, 1f, .82f, 1f), .22f, 76f, 76f, 2);
                    Ring(item.Target, 92f, .32f, new Color(.32f, .90f, .54f, .90f), true);
                    return true;

                case "shockwave":
                    Sequence("slash_crimson", new Point2(item.Target.X, item.Target.Y - 32), .28f, 148);
                    Ring(item.Target, 84f, .26f, new Color(1f, .60f, .22f, .90f), true);
                    return true;

                case "benevolence":
                case "vendetta":
                case "balance_aura":
                case "bastion":
                case "cooldown_tactic":
                    Color col = hero.Skill == "benevolence" ? new Color(.48f, .96f, .70f, .94f)
                        : hero.Skill == "vendetta" ? new Color(1f, .36f, .44f, .94f)
                        : hero.Skill == "cooldown_tactic" ? new Color(.78f, .54f, 1f, .94f)
                        : new Color(.44f, .92f, .88f, .94f);
                    Projectile(item.Position, item.Target, col, .20f, 26f);
                    Ring(item.Target, 70f, .28f, col, false);
                    return true;

                default:
                    return false;
            }
        }

        private void SpawnExpandedVfxSprite(string spriteName, Point2 position, float size, float duration, Color tint, int priority)
        {
            Sprite sprite = LoadVfxSprite(spriteName);
            if (sprite == null) return;
            Effect effect = Take(duration, priority >= 3, priority);
            if (effect == null) return;
            effect.Image.gameObject.SetActive(true);
            effect.Image.sprite = sprite;
            effect.Image.preserveAspect = true;
            effect.Image.color = tint;
            effect.Color = tint;
            effect.Pop = .22f;
            effect.Image.rectTransform.sizeDelta = new Vector2(size, size);
            UiFactory.Move(effect.Image.rectTransform, -size * .5f, -size * .5f);
            UiFactory.Move(effect.Root, position.X, position.Y - 12f);
        }
    }
}
