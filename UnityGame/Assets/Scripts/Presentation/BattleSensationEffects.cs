using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleEffects
    {
        private static bool IsRepresentative(HeroDefinition hero)
        { return hero != null && (hero.Skill == "cleave" || hero.Skill == "fire" || hero.Skill == "slow"); }

        private void ChargeCue(BattleEvent item)
        {
            Effect effect = Take(Mathf.Max(.1f, item.Amount), true);
            if (effect == null) return;
            effect.Charging = true;
            effect.Image.gameObject.SetActive(true);
            effect.Image.sprite = effect.RingSprite;
            effect.Color = new Color(1, .73f, .28f, .85f);
            effect.Image.color = effect.Color;
            effect.Image.rectTransform.sizeDelta = new Vector2(152, 152);
            UiFactory.Move(effect.Image.rectTransform, -76, -76);
            UiFactory.Move(effect.Root, item.Position.X, item.Position.Y);
        }

        private void RepresentativeCast(BattleEvent item, HeroDefinition hero)
        {
            if (hero != null && ui.Guijin.HasSignature(hero.Id))
            {
                // 伏击、连射等短时多次触发共用同一处光效，保留敌军和脚下阵位的可读性。
                if (AllowCue("spirit", item.Position, .62f))
                    SpawnStratagemBadge(ui.Guijin.GetSpirit(hero.Id), new Point2(item.Position.X, item.Position.Y - 153), 78f, .38f, 1);
                if (AllowCue("spark", item.Target, .16f))
                    SpawnStratagemBadge(ui.Guijin.GetSpark(hero.Id), new Point2(item.Target.X, item.Target.Y - 28), 96f, .28f, 1);
            }
            if (!IsRepresentative(hero)) return;
            if (hero.Skill == "cleave")
            {
                // 主斩只来自真实施放，扇面保留规则角度；命中事件只负责敌人受击。
                AttackArea(item, hero, true, new Color(1, .68f, .24f, .20f));
                Sequence("slash", new Point2((item.Position.X + item.Target.X) * .5f, (item.Position.Y + item.Target.Y) * .5f - 32), .32f, 208, true);
                Ring(item.Target, 108, .32f, new Color(1f, .44f, .20f, .88f), true);
            }
            else if (hero.Skill == "fire")
            {
                Ring(item.Position, 96, .34f, new Color(1, .62f, .26f), true);
                Projectile(item.Position, item.Target, new Color(1, .56f, .20f), .22f, 32, true);
                Sequence("fire", item.Target, .52f, 154, true);
            }
            else
            {
                Ring(item.Position, 128, .44f, UiFactory.Hex("7FD8C6"), true);
                Projectile(item.Position, item.Target, UiFactory.Hex("8CE6D4"), .25f, 30, true);
                // 一阶仅迟滞；持续风眼完全取自规则快照，不能用动画虚构。
            }
        }
    }
}
