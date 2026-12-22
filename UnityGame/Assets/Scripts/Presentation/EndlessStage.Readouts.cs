using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 每席仅复用一个读数。按真实显示时间归并，倍速和火场跳伤不会把屏幕填满。
        private sealed class DamageLabel
        {
            public Text Text;
            public float Start, Direction, VelX, VelY;
            public Vector2 Origin;
            public double Amount;
            public int Enemy;
            public bool Dirty, Boss, Fresh;
        }
        private readonly DamageLabel[] damageLabels = new DamageLabel[EndlessRoster.MaxSeats];
        private readonly List<Vector2> bossFeet = new List<Vector2>();
        private bool showDamage = true;
        private PointerEventData heldPointer;
        private int heldSeat = -1;
        private int heldHero = -1;
        private float heldAt, nextStats;
        private RectTransform inspection;
        private CanvasGroup inspectFade;
        private Vector2 inspectHome;
        private Text inspectStats, inspectActions;
        private Image inspectShare;

        private void BuildReadouts()
        {
            EndInspect();
            inspection = null;
            for (int i = 0; i < damageLabels.Length; i++)
            {
                var label = Type(stable, "", 0, 0, 340, 68, 21, silk);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                Pivot(label.rectTransform);
                label.supportRichText = true;
                label.name = "命中伤害_" + i;
                label.enabled = false;
                var rim = label.gameObject.AddComponent<Outline>();
                rim.effectColor = new Color(.055f,.034f,.015f,.96f);
                rim.effectDistance = new Vector2(1.5f,-1.5f);
                damageLabels[i] = new DamageLabel { Text = label };
            }
        }

        private void ClearDamageLabels()
        {
            ClearV2DamageNumbers();
            for (int i = 0; i < damageLabels.Length; i++)
            {
                var d = damageLabels[i];
                d.Text.enabled = d.Dirty = d.Fresh = false;
                d.Enemy = 0;
                postPortrait[i].rectTransform.localScale = Vector3.one;
            }
        }

        private void RecordDamage(EndlessFeedbackRequest hit)
        {
            if (IsV2) return;
            int seat = draft.V13Rules ? draft.PhysicalSeatOf(hit.HeroIndex) : draft.Roster.IndexOf(hit.HeroIndex);
            if (seat < 0) return;
            var d = damageLabels[seat];
            Troop target;
            bool found = troops.TryGetValue(hit.EnemyId, out target);
            bool boss = found && target.Unit.Definition.IsBoss;
            if (!found)
                foreach (var enemy in Session.Enemies)
                    if (enemy.Id == hit.EnemyId) { boss = enemy.Definition.IsBoss; break; }
            // 同将同敌才合计。群攻优先显示首领或本帧较强的一击，其余仍进战报。
            if (d.Enemy != 0 && playTime - d.Start < .32f)
            {
                if (hit.EnemyId == d.Enemy)
                {
                    d.Amount += hit.ActualDamage;
                    d.Dirty = true;
                    return;
                }
                if (d.Boss || (!boss && (!d.Fresh || hit.ActualDamage <= d.Amount))) return;
            }
            d.Boss = boss;
            d.Enemy = hit.EnemyId;
            d.Start = playTime;
            d.Amount = hit.ActualDamage;
            d.Fresh = d.Dirty = true;
            d.Origin = Spot(hit.Position);
            if (found)
            {
                Vector2 feet = target.Root.anchoredPosition;
                d.Origin = new Vector2(feet.x, -feet.y);
            }
            d.Direction = d.Origin.x < 360 ? 1 : d.Origin.x > 1560 ? -1 :
                (hit.EnemyId + seat) % 2 == 0 ? 1 : -1;
            int hash = Math.Abs(hit.EnemyId * 37 + seat * 19 + (int)playTime);
            d.VelX = d.Direction * (18f + (hash % 28)); // 确定性微散 ±18~±45 px/s
            d.VelY = 120f + ((hash / 7) % 46);          // 向上初速 120~165 px/s
        }

        private bool ObscuresTarget(Vector2 at)
        {
            foreach (Vector2 feet in bossFeet)
                if (Mathf.Abs(at.x - feet.x) < 202 && at.y > feet.y - 198 && at.y < feet.y + 135)
                    return true;
            if (!inspection || !inspection.gameObject.activeSelf) return false;
            return at.x > inspectHome.x - 102 && at.x < inspectHome.x + 690 &&
                at.y > -inspectHome.y - 30 && at.y < -inspectHome.y + inspection.sizeDelta.y + 60;
        }

        // 从受击者肩部向外找空隙，留出向上飘动的余量。没有空间就省略这一条。
        private bool PlaceDamage(DamageLabel d)
        {
            for (int n = 0; n < 12; n++)
            {
                float side = n % 3 == 0 ? 0 : n % 3 == 1 ? d.Direction : -d.Direction;
                float dy = n < 3 ? -110 : n < 6 ? -42 : n < 9 ? -180 : 31;
                Vector2 at = d.Origin + new Vector2(side * 212, dy + side * 12);
                at.x = Mathf.Clamp(at.x, 130, 1790);
                at.y = Mathf.Clamp(at.y, 160, 810);
                if (ObscuresTarget(at)) continue;
                bool free = true;
                foreach (var other in damageLabels)
                    if (other != d && other.Enemy != 0 && !other.Fresh &&
                        Mathf.Abs(other.Origin.x - at.x) < 202 && Mathf.Abs(other.Origin.y - at.y) < 62)
                        free = false;
                if (!free) continue;
                d.Origin = at;
                return true;
            }
            return false;
        }

        private void UpdateReadouts()
        {
            for (int i = 0; i < draft.Roster.Count; i++)
            {
                var d = damageLabels[i];
                if (d.Enemy == 0) continue;
                float elapsed = Mathf.Max(0f, playTime - d.Start);
                float t = elapsed / .72f;
                if (t >= 1 || (d.Fresh ? !PlaceDamage(d) : ObscuresTarget(d.Origin)))
                {
                    d.Enemy = 0;
                    d.Text.enabled = d.Fresh = false;
                    postPortrait[i].rectTransform.localScale = Vector3.one;
                    continue;
                }
                d.Fresh = false;
                int h = draft.V13Rules ? draft.HeroAtSeat(i) : draft.Roster[i];
                if (h < 0) continue;
                bool burst = d.Amount >= 1200;
                bool heavy = !burst && d.Amount >= 400;
                if (d.Dirty)
                {
                    string value = d.Amount < .5 ? "不足1" : d.Amount.ToString("N0");
                    int size = burst ? 40 : heavy ? 32 : 24;
                    string hex = burst ? "#FF9E5E" : heavy ? "#FFE082" : "#FFF6E0";
                    d.Text.text = EndlessRoster.Get(h).Name + "  <size=" + size + "><color=" + hex + "><b>" + value + "</b></color></size>";
                    d.Text.enabled = true;
                    d.Dirty = false;
                }
                float pop = ReduceFlash ? 0 : Mathf.Sin(Mathf.Min(1, t * 3.6f) * Mathf.PI);
                // 出生前 0.14s 弹性缩放 1.45× → 1.0×，强化爆发与暴击打击感
                float birthPunch = (!ReduceFlash && (burst || heavy) && elapsed < 0.14f)
                    ? Mathf.Lerp(burst ? 1.45f : 1.28f, 1f, elapsed / 0.14f) : 1f;
                Color color = Color.Lerp(burst ? UiFactory.Hex("FF9E5E") : heavy ? UiFactory.Hex("FFE082") : HeroHue(h), Color.white, pop * .42f);
                // 末尾 0.25s 平滑淡出
                float remain = Mathf.Max(0f, 0.72f - elapsed);
                color.a = Mathf.Clamp01(remain / 0.25f);
                d.Text.color = color;
                var rt = d.Text.rectTransform;
                rt.localScale = Vector3.one * (birthPunch * (1 + pop * (burst ? .22f : heavy ? .14f : .08f)));
                rt.localRotation = Quaternion.Euler(0, 0, ReduceFlash ? 0 : d.Direction * (2 + pop * 3));
                // 抛物线弹射 + 重力减速
                Vector2 seatSpread = new Vector2((i - 2) * 26f, 0f);
                Vector2 ballistic = new Vector2(d.VelX * elapsed, -(d.VelY * elapsed - 0.5f * 220f * elapsed * elapsed));
                Vector2 finalPos = ReduceFlash ? d.Origin + seatSpread : d.Origin + seatSpread + ballistic;
                finalPos.x = Mathf.Clamp(finalPos.x, 110f, 1810f);
                finalPos.y = Mathf.Clamp(finalPos.y, 120f, 880f);
                Position(rt, finalPos);
                postPortrait[i].rectTransform.localScale = Vector3.one * (1 + pop * .14f);
            }
            int resolvedHero = -1;
            if (heldHero >= 0) resolvedHero = heldHero;
            else if (heldSeat >= 0) resolvedHero = draft.V13Rules ? draft.HeroAtSeat(heldSeat) : (heldSeat < draft.Roster.Count ? draft.Roster[heldSeat] : -1);
            float holdThreshold = IsV2 ? 0.28f : 0.38f;
            if (resolvedHero < 0 || playTime - heldAt < holdThreshold) return;
            if (!inspection || !inspection.gameObject.activeSelf)
            {
                heldPointer.eligibleForClick = false;
                ShowInspect(resolvedHero);
            }
            if (playTime >= nextStats) RefreshInspect(resolvedHero);
            float slide = ReduceFlash ? 1 : Mathf.SmoothStep(0, 1, (playTime - heldAt - holdThreshold) / .14f);
            inspectFade.alpha = .45f + .55f * slide;
            inspection.anchoredPosition = inspectHome + Vector2.right * ((inspectHome.x < 960 ? -42 : 42) * (1 - slide));
        }

        private void BindInspect(RectTransform target, int seat)
        {
            var trigger = target.gameObject.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data => {
                var pointer = (PointerEventData)data;
                int occ = draft.V13Rules ? draft.HeroAtSeat(seat) : (seat < draft.Roster.Count ? draft.Roster[seat] : -1);
                if (pointer.button != PointerEventData.InputButton.Left || heldSeat >= 0 || heldHero >= 0 ||
                    mode != 0 || occ < 0) return;
                heldPointer = pointer;
                heldSeat = seat;
                heldHero = -1;
                heldAt = playTime;
            });
            trigger.triggers.Add(down);
            foreach (var id in new[] { EventTriggerType.PointerUp, EventTriggerType.PointerExit })
            {
                var end = new EventTrigger.Entry { eventID = id };
                end.callback.AddListener(data => {
                    if (heldPointer != data) return;
                    if (id == EventTriggerType.PointerExit) heldPointer.eligibleForClick = false;
                    EndInspect();
                });
                trigger.triggers.Add(end);
            }
        }

        private void BindInspectHero(RectTransform target, int heroId)
        {
            var trigger = target.gameObject.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data => {
                var pointer = (PointerEventData)data;
                if (pointer.button != PointerEventData.InputButton.Left || heldSeat >= 0 || heldHero >= 0 ||
                    mode != 0 || heroId < 0 || !draft.Roster.Contains(heroId)) return;
                heldPointer = pointer;
                heldHero = heroId;
                heldSeat = -1;
                heldAt = playTime;
            });
            trigger.triggers.Add(down);
            foreach (var id in new[] { EventTriggerType.PointerUp, EventTriggerType.PointerExit })
            {
                var end = new EventTrigger.Entry { eventID = id };
                end.callback.AddListener(data => {
                    if (heldPointer != data) return;
                    if (id == EventTriggerType.PointerExit) heldPointer.eligibleForClick = false;
                    EndInspect();
                });
                trigger.triggers.Add(end);
            }
        }

        private void EndInspect()
        {
            if (heldPointer != null && inspection && inspection.gameObject.activeSelf)
                heldPointer.eligibleForClick = false;
            heldPointer = null;
            heldSeat = -1;
            heldHero = -1;
            if (inspection) inspection.gameObject.SetActive(false);
        }

        private void ShowInspect(int h)
        {
            if (IsV2 && draft != null && draft.V2 != null) { ShowV2Inspect(h); return; }
            var def = EndlessRoster.Get(h);
            int route = draft.Awaken[h], count = 0;
            for (int k = 0; k < 9; k++) if (draft.CardLevel(h, k) > 0) count++;
            float height = 371 + 44 * Math.Max(count, 1);
            int seatPos = draft.V13Rules ? draft.PhysicalSeatOf(h) : heldSeat;
            float x = BattleSession.EndlessPostPosition(Math.Max(0, seatPos)).X < 960 ? 1296 : 36;
            foreach (Vector2 feet in bossFeet)
                if (feet.x >= x - 90 && feet.x <= x + 678) { x = x < 960 ? 1296 : 36; break; }
            Remove(inspection);
            inspection = ui.Box(hud, "临阵武技", x, 512 - height * .5f, 588, height,
                new Color(.019f,.092f,.09f,.89f)).rectTransform;
            var p = inspection;
            inspectHome = p.anchoredPosition;
            inspectFade = p.gameObject.AddComponent<CanvasGroup>();
            inspectFade.blocksRaycasts = false;
            Line(p, 25, 0, 538, 2, Bronze);
            var crest = Line(p, 289, -4, 10, 10, gold);
            crest.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
            Line(p, 25, height - 2, 538, 2, Bronze);
            Portrait(p, h, originalLook[h] ? 0 : route, 20, 14, 112);
            Type(p, def.Name, 146, 18, 143, 54, 37, silk, TextAnchor.MiddleLeft);
            Type(p, draft.HeroTotal(h) + "阶　" + def.Role, 286, 22, 270, 50, 24, gold, TextAnchor.MiddleRight);
            Type(p, EndlessRoster.Tactics[h], 146, 73, 420, 42, 23, Mist, TextAnchor.MiddleLeft);
            Line(p, 28, 128, 532, 1, Bronze);
            string legend = route > 0 ? def.Legends[route-1] : draft.WakeRank + "阶可选觉醒路线";
            if (draft.ShortTrack && h == 0 && route == 1) legend = "三破或积满三格续刀，六破龙震";
            Type(p, route > 0 ? def.Ultimates[route-1] : "未觉醒", 28, 136, 146, 50, 24, gold, TextAnchor.MiddleLeft);
            Type(p, legend, 174, 132, 390, 60, 21, silk, TextAnchor.MiddleLeft);
            inspectStats = Type(p, "", 28, 200, 532, 45, 25, silk, TextAnchor.MiddleLeft);
            inspectStats.resizeTextForBestFit = true;
            inspectStats.resizeTextMinSize = 18;
            inspectStats.resizeTextMaxSize = 25;
            Line(p, 28, 251, 532, 6, UiFactory.Hex("375550"));
            inspectShare = Line(p, 28, 251, 1, 6, PaleJade);
            inspectActions = Type(p, "", 28, 261, 532, 42, 21, Mist, TextAnchor.MiddleLeft);
            Type(p, "已学武技", 28, 301, 210, 43, 23, PaleJade, TextAnchor.MiddleLeft);
            Type(p, "战斗中 · 松开收起", 294, 301, 266, 43, 20, Mist, TextAnchor.MiddleRight);
            if (count == 0) Type(p, "尚未研习武技", 28, 345, 532, 42, 23, silk, TextAnchor.MiddleLeft);
            int row = 0;
            for (int k = 0; k < 9; k++)
            {
                int level = draft.CardLevel(h, k);
                if (level == 0) continue;
                float y = 345 + 44 * row++;
                if (row % 2 == 1) ui.Box(p, "武技底纹", 18, y, 552, 43, new Color(.51f,.82f,.72f,.07f), false);
                Type(p, def.Cards[k] + (level > 1 ? " " + level : ""), 28, y, 120, 43, 23, gold, TextAnchor.MiddleLeft);
                Type(p, EndlessCardPreview.Learned(draft, h * 9 + k), 140, y, 422, 43, 22, silk, TextAnchor.MiddleLeft);
            }
            nextStats = 0;
        }

        private void RefreshInspect(int h)
        {
            if (IsV2 && draft.V2 != null) { RefreshV2Inspect(h); return; }
            double sum = 0;
            foreach (int hero in draft.Roster) sum += Session.EndlessDamage[hero];
            float share = sum > 0 ? (float)(Session.EndlessDamage[h] / sum) : 0;
            inspectStats.text = string.Format("伤害 {0:N0}　占比 {1:0.0}%　击破 {2:N0}", Session.EndlessDamage[h], share * 100, Session.EndlessKills[h]);
            inspectShare.rectTransform.sizeDelta = new Vector2(532 * share, 6);
            inspectActions.text = (h == 0 ? "主刀 " : "出手 ") + Session.EndlessCasts[h] + " 次　　" + Contribution(h);
            nextStats = playTime + .15f;
        }
    }
}
