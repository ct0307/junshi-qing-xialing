using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 无尽演武 V1.3 (B4/C/D/E) 界面扩展分部：阵位预览与单次换位、觉醒关键牌提示、联动连线、主题挑战与增强战报。
    public sealed partial class EndlessStage
    {
        private int previewHero = -1;
        private int previewSwapSeat = -1;
        private int previewBatch = -1;
        private int previewRecruitSerial = -1;
        private PointerEventData recruitHoldPointer;
        private int recruitHoldHero = -1;
        private float recruitHoldStart;
        private float challengeBriefUntil;
        private string challengeBriefText;
        private int lastBriefWaveShown;
        private int lastSegmentStartAnnounced;
        private float synergyLineUntil;
        private int synergyGlowA = -1, synergyGlowB = -1;
        private string synergyLineText;
        private Image synergyLinkImg;
        private Text synergyBannerTxt;

        private string BuildThreatForecastLine(int wave)
        {
            var cur = EndlessThemes.DefForWave(wave);
            string curBoss = EndlessThemes.BossNameForWave(wave);
            int nextWave = EndlessThemes.SegmentEndWave(wave) + 1;
            var nxt = EndlessThemes.DefForWave(nextWave);
            string nxtBoss = EndlessThemes.BossNameForWave(nextWave);
            return string.Format("当前威胁：{0}（{1} · 敌将{2}）　｜　下段预告：{3}（敌将{4}）",
                cur.Name, cur.GoalTitle, curBoss, nxt.Name, nxtBoss);
        }

        private bool IsSynergyGlowingHero(int h)
        {
            return playTime < synergyLineUntil && (h == synergyGlowA || h == synergyGlowB);
        }

        private void OnSynergyVisual(EndlessFeedbackRequest r)
        {
            if (r == null || !Session.V13Rules) return;
            var def = EndlessSynergies.Get(r.Segment);
            if (def == null) return;
            synergyGlowA = def.HeroA;
            synergyGlowB = def.HeroB;
            synergyLineUntil = playTime + 1.5f;
            bool first = r.Phase == "first";
            synergyLineText = first ? ("联动 · " + def.Name + "：" + def.TriggerText) : ("联动 · " + def.Name);
            // 优先级：敌将警报/低城防 > 段末简报 > 联动提示
            bool lowHp = Session.CastleHealth > 0 && (float)Session.CastleHealth / Math.Max(1, Session.EffectiveCastleMaxHealth) <= 0.30f;
            bool highAlert = alertUntil > playTime || lowHp || challengeBriefUntil > playTime ||
                (bossBanner != null && bossBanner.gameObject.activeInHierarchy);
            if (first && !highAlert)
                Announce(synergyLineText);
            if (first && !ReduceFlash && air != null && officers[def.HeroA] != null && officers[def.HeroB] != null)
            {
                Vector2 pa = new Vector2(officers[def.HeroA].rectTransform.anchoredPosition.x, -officers[def.HeroA].rectTransform.anchoredPosition.y) + new Vector2(0, -76);
                Vector2 pb = new Vector2(officers[def.HeroB].rectTransform.anchoredPosition.x, -officers[def.HeroB].rectTransform.anchoredPosition.y) + new Vector2(0, -76);
                float dist = Vector2.Distance(pa, pb);
                if (dist > 4f)
                {
                    if (synergyLinkImg == null)
                    {
                        synergyLinkImg = ui.Box(air, "联动连线", 0, 0, 100, 6, gold, false);
                        Pivot(synergyLinkImg.rectTransform, .5f, .5f);
                        synergyLinkImg.raycastTarget = false;
                    }
                    synergyLinkImg.gameObject.SetActive(true);
                    synergyLinkImg.rectTransform.sizeDelta = new Vector2(dist, 6f);
                    Position(synergyLinkImg.rectTransform, (pa + pb) * .5f);
                    synergyLinkImg.rectTransform.localRotation = Quaternion.Euler(0, 0, Angle(pa, pb));
                    synergyLinkImg.color = new Color(1f, .86f, .42f, .92f);
                }
            }
            if (first && air != null)
            {
                if (synergyBannerTxt == null)
                {
                    synergyBannerTxt = Type(air, "", 560, 132, 800, 42, 24, gold);
                    synergyBannerTxt.raycastTarget = false;
                    InkShadow(synergyBannerTxt);
                }
                synergyBannerTxt.text = synergyLineText;
                synergyBannerTxt.gameObject.SetActive(true);
            }
        }

        private void HideSynergyVisual()
        {
            if (synergyLinkImg != null) synergyLinkImg.gameObject.SetActive(false);
            if (synergyBannerTxt != null) synergyBannerTxt.gameObject.SetActive(false);
        }

        private void UpdateSynergyVisual()
        {
            bool active = playTime < synergyLineUntil && mode == 0;
            if (synergyLinkImg != null)
            {
                if (!active || ReduceFlash) synergyLinkImg.gameObject.SetActive(false);
                else
                {
                    float a = Mathf.Clamp01((synergyLineUntil - playTime) / 0.5f);
                    synergyLinkImg.color = new Color(1f, .86f, .42f, a * .92f);
                }
            }
            if (synergyBannerTxt != null)
            {
                if (!active) synergyBannerTxt.gameObject.SetActive(false);
                else
                {
                    float a = Mathf.Clamp01((synergyLineUntil - playTime) / 0.4f);
                    synergyBannerTxt.color = new Color(gold.r, gold.g, gold.b, a);
                }
            }
        }

        private void OpenRecruitPreview(int heroId)
        {
            if (draft == null || draft.Roster.Count >= PostNames.Length || !draft.Opening.Contains(heroId)) return;
            previewHero = heroId;
            previewSwapSeat = -1;
            previewBatch = draft.Roster.Count;
            previewRecruitSerial = draft.RecruitSerial;
            Show(10);
        }

        private void BindRecruitHold(RectTransform target, int heroId, Action onClick)
        {
            var trigger = target.gameObject.AddComponent<EventTrigger>();
            bool held = false;
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(data =>
            {
                var p = (PointerEventData)data;
                if (p.button != PointerEventData.InputButton.Left || mode != 1) return;
                recruitHoldPointer = p;
                recruitHoldHero = heroId;
                recruitHoldStart = Time.unscaledTime;
                held = false;
            });
            trigger.triggers.Add(down);
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(data =>
            {
                if (recruitHoldPointer != data) return;
                bool triggeredHold = held || (Time.unscaledTime - recruitHoldStart >= 0.42f);
                recruitHoldPointer = null;
                recruitHoldHero = -1;
                if (triggeredHold)
                {
                    ((PointerEventData)data).eligibleForClick = false;
                    OpenRecruitPreview(heroId);
                }
            });
            trigger.triggers.Add(up);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(data =>
            {
                if (recruitHoldPointer != data) return;
                recruitHoldPointer = null;
                recruitHoldHero = -1;
            });
            trigger.triggers.Add(exit);
        }

        private void TickRecruitHold()
        {
            if (mode == 1 && recruitHoldHero >= 0 && recruitHoldPointer != null &&
                Time.unscaledTime - recruitHoldStart >= 0.42f)
            {
                int h = recruitHoldHero;
                recruitHoldPointer.eligibleForClick = false;
                recruitHoldPointer = null;
                recruitHoldHero = -1;
                OpenRecruitPreview(h);
            }
        }

        private void RecruitPreviewPanel()
        {
            var d = draft;
            if (previewHero < 0 || !d.Opening.Contains(previewHero) || d.Roster.Count != previewBatch)
            {
                Show(1);
                return;
            }
            var def = EndlessRoster.Get(previewHero);
            int targetSeat = previewSwapSeat >= 0 ? previewSwapSeat : previewBatch;
            var info = Session.GetEndlessHeroPreview(previewHero, targetSeat);

            // 保持地图可见，只用轻量遮罩标出实际道路与五个阵位
            var topBar = ui.Box(popup, "预览顶条", 0, 0, 1920, 108, new Color(.03f, .09f, .09f, .92f), false);
            StageBleed.Attach(topBar, false);
            Type(topBar.transform, "阵位与覆盖预览 · " + def.Name, 36, 12, 820, 56, 36, gold, TextAnchor.MiddleLeft);
            Type(topBar.transform, info != null ? (info.RangeLabel + "　·　" + info.CoverageSummary) : "",
                36, 62, 1200, 38, 22, PaleJade, TextAnchor.MiddleLeft);

            // 绘制全部 5 个物理席位与覆盖圈/箭头（非固定射程绝不画假圈）
            if (info != null) DrawPreviewOverlay(popup, info, UiFactory.Hex("6DE8C1"));
            if (previewSwapSeat >= 0)
            {
                int displaced = d.HeroAtSeat(previewSwapSeat);
                if (displaced >= 0)
                {
                    var dInfo = Session.GetEndlessHeroPreview(displaced, previewBatch);
                    if (dInfo != null) DrawPreviewOverlay(popup, dInfo, gold);
                }
            }

            for (int seat = 0; seat < PostNames.Length; seat++)
            {
                Point2 pos = BattleSession.EndlessPostPosition(seat);
                Vector2 sp = Spot(pos);
                int occupant = d.HeroAtSeat(seat);
                bool isTarget = seat == targetSeat;
                bool isNewDefault = seat == previewBatch;
                Color bg = isTarget ? new Color(.14f, .44f, .36f, .94f)
                    : (isNewDefault && previewSwapSeat >= 0) ? new Color(.52f, .38f, .14f, .94f)
                    : new Color(.06f, .15f, .15f, .86f);
                var badge = ui.Box(popup, "阵位标注_" + seat, sp.x - 86, sp.y - 34, 172, 68, bg, false);
                UiSkin.DrawRectBorder(ui, badge.rectTransform, "框", 0, 0, 172, 68, 2f, isTarget ? PaleJade : Bronze);
                string title = PostNames[seat];
                if (isTarget) title += " ← " + def.Name;
                else if (isNewDefault && previewSwapSeat >= 0 && occupant >= 0) title += " (原)";
                else if (occupant >= 0) title += " · " + EndlessRoster.Get(occupant).Name;
                else if (isNewDefault) title += " (默认)";
                Type(badge.transform, title, 4, 4, 164, 60, 20, silk);
            }

            // 底部控制条：试换已上阵武将（第 2～5 席共一次免费机会）
            var bottom = ui.Box(popup, "预览底条", 0, 840, 1920, 240, new Color(.03f, .09f, .09f, .94f), false);
            StageBleed.Attach(bottom, false);
            bool canSwap = d.V13Rules && !d.SeatSwapUsed && previewBatch >= 1 && previewBatch < EndlessRoster.MaxSeats;
            if (canSwap)
            {
                Type(bottom.transform, "本局尚有 1 次免费换位机会：点击已上阵武将可试换", 48, 12, 1200, 38, 22, gold, TextAnchor.MiddleLeft);
                var defBtn = Button(bottom.transform, "默认" + PostNames[previewBatch], 48, 56, 210, 58, () =>
                {
                    previewSwapSeat = -1;
                    Show(10);
                }, previewSwapSeat < 0, 22);
                defBtn.Rect.name = "预览默认席位";
                for (int s = 0; s < previewBatch; s++)
                {
                    int seatIdx = s;
                    int occ = d.HeroAtSeat(seatIdx);
                    if (occ < 0) continue;
                    string label = "换" + PostNames[seatIdx] + "·" + EndlessRoster.Get(occ).Name;
                    var swapBtn = Button(bottom.transform, label, 276 + s * 260, 56, 244, 58, () =>
                    {
                        previewSwapSeat = seatIdx;
                        Show(10);
                    }, previewSwapSeat == seatIdx, 20);
                    swapBtn.Rect.name = "试换_" + seatIdx;
                }
            }
            else
            {
                string why = previewBatch == 0 ? "主将固定出阵左上" : d.SeatSwapUsed ? "本局免费换位机会已使用" : "不可换位";
                Type(bottom.transform, why, 48, 42, 900, 44, 24, Mist, TextAnchor.MiddleLeft);
            }

            string confirmText;
            if (previewSwapSeat >= 0)
            {
                int displaced = d.HeroAtSeat(previewSwapSeat);
                string dispName = displaced >= 0 ? EndlessRoster.Get(displaced).Name : "原将";
                confirmText = def.Name + "入" + PostNames[previewSwapSeat] + "，" + dispName + "移至" + PostNames[previewBatch] + "，消耗 " + d.Price + " 军功";
            }
            else confirmText = def.Name + "入" + PostNames[previewBatch] + "，消耗 " + d.Price + " 军功";

            Type(bottom.transform, confirmText, 48, 128, 1080, 54, 26, gold, TextAnchor.MiddleLeft);

            var okBtn = Button(bottom.transform, "确认入阵", 1210, 122, 300, 86, () =>
            {
                if (mode != 10 || draft != d || d.Roster.Count != previewBatch || !d.Opening.Contains(previewHero))
                { GameAudio.Reject(); Show(1); return; }
                bool ok;
                if (previewBatch == 0) { PickOpening(previewHero); return; }
                if (previewSwapSeat >= 0)
                    ok = Session.HireEndlessChoiceWithSwap(previewHero, previewBatch, previewSwapSeat, previewRecruitSerial);
                else
                    ok = Session.HireEndlessChoice(previewHero, previewBatch);
                if (!ok) { GameAudio.Reject(); Show(1); return; }
                SpawnHero(previewHero);
                if (previewSwapSeat >= 0) RebuildHeroViewsAfterSwap();
                Show(0);
                Announce(confirmText);
                GameAudio.PlayHeroVoicePreview(def.Id);
            }, true, 28);
            okBtn.Rect.name = "确认入阵";
            okBtn.Button.interactable = d.Funds >= d.Price && d.Pending < 0;

            var backBtn = Button(bottom.transform, "取消返回", 1546, 122, 290, 86, () => Show(1), false, 28);
            backBtn.Rect.name = "取消预览";
        }

        private void DrawPreviewOverlay(RectTransform parent, EndlessHeroPreviewInfo info, Color color)
        {
            Vector2 sp = Spot(info.Post);
            if (info.HasFixedRange && info.Kind == EndlessRangeKind.Circle)
            {
                if (info.EffectRadius > info.StartRadius + 1f)
                {
                    float d2 = info.EffectRadius * 2f;
                    var outer = ui.Circle(parent, "预览波及圈_" + info.HeroId, sp.x - info.EffectRadius, sp.y - info.EffectRadius, d2, d2,
                        new Color(color.r, color.g, color.b, .10f));
                    outer.raycastTarget = false;
                }
                float d1 = info.StartRadius * 2f;
                var inner = ui.Circle(parent, "预览起手圈_" + info.HeroId, sp.x - info.StartRadius, sp.y - info.StartRadius, d1, d1,
                    new Color(color.r, color.g, color.b, .20f));
                inner.raycastTarget = false;
            }
            else if (info.Kind == EndlessRangeKind.Line)
            {
                // 直线英雄（黄忠/孙策）：按将位指向最近古道路段的真实方向与射程绘制。
                Point2 roadPt = Session.GetNearestRoadPoint(info.Post);
                Vector2 rp = Spot(roadPt);
                Vector2 dir = rp - sp;
                if (dir.sqrMagnitude < 1f) dir = Vector2.right;
                dir.Normalize();
                float maxLen = info.StartRadius > 0f ? Mathf.Min(info.StartRadius, 460f) : Mathf.Min(info.EffectRadius, 420f);
                if (maxLen < 120f) maxLen = 280f;
                Vector2 end = sp + dir * maxLen;
                float ang = Angle(sp, end);
                var line = ui.Box(parent, "预览方向示例_" + info.HeroId, 0, 0, maxLen, 10,
                    new Color(color.r, color.g, color.b, .58f), false);
                Pivot(line.rectTransform, 0f, .5f);
                Position(line.rectTransform, sp);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);
                line.raycastTarget = false;
                var tip = ui.Circle(parent, "预览方向端点_" + info.HeroId, end.x - 10, end.y - 10, 20, 20, color);
                tip.raycastTarget = false;
            }
            else if (info.Kind == EndlessRangeKind.WarningLine)
            {
                // 警戒线：按古道真实里程点与法向绘制垂直警戒横标。
                Point2 wp = Session.GetEndlessRoutePointAt(info.WarningLineTravel);
                Point2 wt = Session.GetEndlessRouteTangentAt(info.WarningLineTravel);
                Vector2 wsp = Spot(wp);
                float perpAng = Mathf.Atan2(-wt.Y, wt.X) * Mathf.Rad2Deg + 90f;
                var bar = ui.Box(parent, "预览警戒线_" + info.HeroId, 0, 0, 140, 8,
                    new Color(color.r, color.g, color.b, .86f), false);
                Pivot(bar.rectTransform, .5f, .5f);
                Position(bar.rectTransform, wsp);
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, perpAng);
                bar.raycastTarget = false;
                var tag = Type(parent, "警戒线 " + (int)Math.Round(info.WarningLineTravel), wsp.x - 100, wsp.y - 106, 200, 34, 20, color);
                tag.raycastTarget = false;
            }
        }

        private void RebuildHeroViewsAfterSwap()
        {
            if (Session == null || draft == null) return;
            for (int i = 0; i < draft.Roster.Count; i++)
            {
                int h = draft.Roster[i];
                int physSeat = draft.PhysicalSeatOf(h);
                if (physSeat < 0) continue;
                Vector2 p = Spot(BattleSession.EndlessPostPosition(physSeat));
                if (officers[h] != null) Position(officers[h].rectTransform, p);
                if (officerAura[h] != null) Position(officerAura[h].rectTransform, p + new Vector2(0, -86));
                Transform area = stable != null ? stable.Find("查阅武将_" + i) : null;
                if (area != null)
                {
                    var rt = area as RectTransform;
                    if (rt != null) rt.anchoredPosition = new Vector2(p.x - 105, -(p.y - 190));
                }
            }
        }

        private void UpdateV13HudAndBanners(EndlessDraft d)
        {
            if (!Session.V13Rules) return;
            int cw = Math.Max(1, Session.CurrentWave);
            bool lowHp = Session.CastleHealth > 0 && (float)Session.CastleHealth / Math.Max(1, Session.EffectiveCastleMaxHealth) <= 0.30f;
            bool highAlert = alertUntil > playTime || lowHp || (bossBanner != null && bossBanner.gameObject.activeInHierarchy);
            // 段首波（7/13/19/25/31/37...）短时主题 + 动态敌将 + 目标播报（让位于敌将/低血警报）
            if (cw >= 7 && (cw - 7) % 6 == 0 && cw != lastSegmentStartAnnounced && mode == 0)
            {
                lastSegmentStartAnnounced = cw;
                if (!highAlert)
                {
                    var td = EndlessThemes.DefForWave(cw);
                    string bn = EndlessThemes.BossNameForWave(cw);
                    Announce(td.Name + " · " + td.GoalTitle + "（敌将：" + bn + "）");
                }
            }
            // 段末 1.5 秒简报（让位于敌将警报）
            if (Session.EndlessChallenge != null && Session.EndlessChallenge.LastBriefWave > lastBriefWaveShown &&
                !string.IsNullOrEmpty(Session.EndlessChallenge.LastBrief))
            {
                lastBriefWaveShown = Session.EndlessChallenge.LastBriefWave;
                challengeBriefText = Session.EndlessChallenge.LastBrief;
                challengeBriefUntil = playTime + 1.5f;
                if (!highAlert) Announce(challengeBriefText);
            }
        }

        private void DrawV13ReportDetails(RectTransform sheet, bool lost)
        {
            if (!Session.V13Rules) return;
            var vb = records.GetVersionBest(Session.Endless.RulesVersion, Session.Endless.CombatRevision);
            string bestTag = vb != null
                ? string.Format("同版最佳 第 {0} 波（差 {1:+0;-0;0} 波）", vb.BestWave, Session.CurrentWave - vb.BestWave)
                : records.BestWave > 0 ? string.Format("旧版最佳 第 {0} 波", records.BestWave) : "首次记录";
            string breach = "";
            if (Session.LeakedCount > 0 && Session.FirstBreach != null && Session.LastBreach != null)
            {
                if (Session.FirstBreach.Wave == Session.LastBreach.Wave && Session.FirstBreach.EnemyName == Session.LastBreach.EnemyName)
                    breach = string.Format("突破：第 {0} 波 {1}", Session.FirstBreach.Wave, Session.FirstBreach.EnemyName);
                else
                    breach = string.Format("首破：第{0}波{1} · 末破：第{2}波{3}",
                        Session.FirstBreach.Wave, Session.FirstBreach.EnemyName, Session.LastBreach.Wave, Session.LastBreach.EnemyName);
            }
            // 各组联动实伤与触发数明细
            var synParts = new List<string>();
            int synTotal = 0; double synDmg = 0;
            for (int i = 0; i < EndlessSynergies.GroupCount; i++)
            {
                int cnt = Session.SynergyTriggeredTotal[i];
                if (cnt <= 0) continue;
                synTotal += cnt; synDmg += Session.SynergyDamageTotal[i];
                synParts.Add(EndlessSynergies.Get(i).Name + "×" + cnt + "(" + Session.SynergyDamageTotal[i].ToString("N0") + ")");
            }
            string synInfo = synTotal > 0 ? string.Format(" · 联动 {0} 次（{1:N0} 含于将伤）：{2}", synTotal, synDmg, string.Join(" / ", synParts.ToArray())) : "";
            // 挑战段明细（含未完成“未守完”与零精锐“不评”）
            var segParts = new List<string>();
            if (Session.EndlessChallenge != null)
            {
                foreach (var h in Session.EndlessChallenge.History)
                {
                    var td = EndlessThemes.All[h.ThemeId];
                    string st = !h.Completed ? "未守完" : h.Unrated ? "不评" : (h.Passed ? "成" : "败");
                    segParts.Add(td.ShortTag + ":" + st);
                }
            }
            string chInfo = Session.EndlessChallenge != null
                ? string.Format(" · 挑战 {0}/{1} 段", Session.EndlessChallenge.PassedSegments, Session.EndlessChallenge.CompletedSegments)
                : "";
            if (segParts.Count > 0) chInfo += " [" + string.Join(" ", segParts.ToArray()) + "]";
            // 兵种实损明细
            var lossParts = new List<string>();
            var lossCopy = new List<EndlessDamageLossEntry>(Session.EndlessLossByType);
            lossCopy.Sort((a, b) => b.CastleDamage.CompareTo(a.CastleDamage));
            for (int i = 0; i < lossCopy.Count && i < 4; i++)
                if (lossCopy[i].CastleDamage > 0)
                    lossParts.Add(lossCopy[i].EnemyName + "×" + lossCopy[i].Leaks + "(-" + lossCopy[i].CastleDamage + ")");
            string lossText = lossParts.Count > 0 ? "实损：" + string.Join("、", lossParts.ToArray()) : "本局无城防实损";
            if (Session.TotalCastleHealed > 0) lossText += "（期间恢复 +" + Session.TotalCastleHealed + "，不抵扣实损）";
            // 觉醒与关键牌摘要
            var keyParts = new List<string>();
            for (int i = 0; i < draft.Roster.Count; i++)
            {
                int hid = draft.Roster[i];
                int aw = draft.Awaken[hid];
                if (aw <= 0) continue;
                var rb = EndlessRouteBuffs.Get(hid, aw);
                if (rb == null) continue;
                bool hasKey = draft.CardLevel(hid, rb.KeyCardSlot) > 0;
                keyParts.Add(EndlessRoster.Get(hid).Name + (aw == 1 ? "甲" : "乙") + (hasKey ? "★" + rb.KeyCardName : ""));
            }
            string keyInfo = keyParts.Count > 0 ? " · 觉醒：" + string.Join(" ", keyParts.ToArray()) : "";
            string advice = lost ? EndlessReportHelper.BuildAdvice(Session.EndlessLossByType) : "";
            Type(popup, bestTag + (breach.Length > 0 ? "　" + breach : "") + chInfo + keyInfo, 0, 811, 1920, 30, 17, PaleJade);
            Type(popup, lossText + synInfo, 0, 956, 1920, 28, 17, silk);
            if (!string.IsNullOrEmpty(advice))
                Type(popup, advice, 0, 1030, 1920, 28, 17, gold);
        }
    }
}
