using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private static readonly Color PaleJade = UiFactory.Hex("AEE8D2");
        private static readonly Color Bronze = GuijinTheme.Bronze;
        private static readonly Color Mist = GuijinTheme.Mist;
        private static readonly Color Pine = UiFactory.Hex("112F2D");
        private Text waveText, wallText, killText, clockText;
        private Image wallFill;
        private readonly Image[] rankTrack = new Image[5];
        private readonly RectTransform[] vacantMark = new RectTransform[5];
        private readonly Image[] rankFill = new Image[5];
        private readonly Image[] postPortrait = new Image[5];
        private readonly Text[] postDetail = new Text[5];

        private Image Line(Transform parent, float x, float y, float w, float h, Color color)
        {
            return ui.Box(parent, "细线", x, y, w, h, color, false);
        }

        private void InkHeading(string title, float y)
        {
            if (IsGuijin)
            {
                GuijinTheme.Rule(ui, popup, 480, y + 44, 184);
                GuijinTheme.Rule(ui, popup, 1256, y + 44, 184);
                var titleText = Type(popup, title, 672, y, 576, 88, 53, silk);
                BattleTypography.HeroTitle(titleText, 53, false);
                UiTextGradient.ApplyGold(titleText, false);
                return;
            }
            Sprite scrollSprite = ui.LoadSprite(UiSkin.BannerScrollTitle);
            if (scrollSprite != null)
            {
                Image banner = ui.Box(popup, "标题卷轴横幅", 600, y - 16, 720, 120, Color.white, false);
                banner.sprite = scrollSprite;
                banner.preserveAspect = false;
                banner.raycastTarget = false;
            }
            else
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 960 + side * 290;
                    Line(popup, side < 0 ? x - 235 : x, y + 43, 235, 2, Bronze);
                    var bead = Line(popup, x, y + 35, 12, 12, gold);
                    bead.rectTransform.localRotation = Quaternion.Euler(0, 0, -45);
                }
            }
            Text heading = Type(popup, title, 680, y, 560, 88, 53, silk);
            BattleTypography.HeroTitle(heading, 53, false);
        }

        // 触摸热区保留在按钮根节点。九宫格图随按压变暗，不影响其中文字。
        private Image Lacquer(UiButton key, string path)
        {
            Image skin = UiSkin.ApplyButtonSkin(ui, key, path, 1.4f);
            if (skin == null) return null;
            key.Button.targetGraphic = skin;
            var colors = key.Button.colors;
            colors.pressedColor = new Color(.59f, .67f, .63f, 1);
            colors.disabledColor = new Color(.47f, .54f, .51f, .78f);
            colors.fadeDuration = .08f;
            key.Button.colors = colors;
            return skin;
        }

        private static void InkShadow(Text text)
        {
            var shade = text.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(.018f, .042f, .038f, .86f);
            shade.effectDistance = new Vector2(1.3f, -1.6f);
        }

        // 仅内缩可见的玉片，保留原按钮的触摸范围。禁用态再单独淡化底纹。
        private void FloatKey(UiButton key, string path, float opacity, float inset, float disabled)
        {
            Image skin = Lacquer(key, path);
            if (skin == null) return;
            skin.color = new Color(1, 1, 1, opacity);
            skin.rectTransform.offsetMin = new Vector2(4, inset);
            skin.rectTransform.offsetMax = new Vector2(-4, -inset);
            var colors = key.Button.colors;
            colors.disabledColor = new Color(.72f, .78f, .74f, disabled);
            colors.fadeDuration = .14f;
            key.Button.colors = colors;
        }

        // 上下墨晕随屏幕宽度延伸，控件仍在安全区内，靠战场一侧自然淡出。
        private void BuildHudHaze(RectTransform host, bool night)
        {
            GuijinTheme.HudHaze(ui, host, "夜战顶栏", true, 0, night ? 154 : 185, night ? 70 : 96);
            GuijinTheme.HudHaze(ui, host, "夜战底栏", false, 813, 267, night ? 145 : 140);
        }

        private void BuildInkHud(RectTransform host)
        {
            BuildHudHaze(host, false);
            Type(host, "无尽演武", 22, 14, 164, 68, 33, gold);
            Line(host, 199, 31, 1, 34, InkWash.Gold);
            waveText = Type(host, "", 216, 14, 170, 68, 33, silk);
            ui.Picture(host, UiSkin.IconCastlePath, 406, 23, 52, 52).color = gold;
            wallText = Type(host, "", 466, 8, 205, 60, 29, silk, TextAnchor.MiddleLeft);
            Line(host, 466, 70, 171, 7, UiFactory.Hex("41504A"));
            wallFill = Line(host, 466, 70, 171, 7, PaleJade);
            Line(host, 668, 31, 1, 34, InkWash.Gold);
            killText = Type(host, "", 681, 17, 177, 62, 26, Mist);
            clockText = Type(host, "", 858, 17, 132, 62, 26, Mist);
            ui.Picture(host, UiSkin.EmblemMeritToken, 1024, 22, 54, 54);
            purse = Type(host, "军功 0", 1090, 16, 190, 64, 30, gold, TextAnchor.MiddleLeft);
            purse.name = "军功余额文本";
            speedButton = Button(host, "同步 1×", 1292, 10, 171, 78,
                () => { if (IsV2) CycleV2Speed(); else { speed = 3 - speed; speedLabel.text = "同步 " + speed + "×"; } }, false, 26);
            speedButton.Rect.name = "同步";
            speedLabel = speedButton.Label;
            FloatKey(speedButton, UiSkin.BtnJade9Slice, .63f, 8, 1);
            FloatKey(Button(host, "暂停", 1476, 10, 145, 78, () => Show(4), false, 26), UiSkin.BtnInk9Slice, .44f, 8, 1);
            FloatKey(Button(host, "返回帅帐", 1634, 10, 246, 78, () => { confirmExit = true; Show(4); }, false, 26), UiSkin.BtnInk9Slice, .44f, 8, 1);

            for (int i = 0; i < 5; i++)
            {
                int seat = i;
                var b = ui.Button(host, "", 24 + 224 * i, 954, 216, 103, () => SelectSeat(seat), Color.clear);
                b.Rect.name = "将印_" + i;
                string slotSkin = ui.LoadSprite(UiSkin.HudSlotTray9Slice) != null ? UiSkin.HudSlotTray9Slice : UiSkin.BtnJade9Slice;
                FloatKey(b, slotSkin, slotSkin == UiSkin.HudSlotTray9Slice ? .90f : .53f, 2, .32f);
                var mark = ui.Rect(b.Rect, "空阵位", 93, 19, 30, 30);
                vacantMark[i] = mark;
                Line(mark, 0, 14, 30, 2, InkWash.Gold);
                Line(mark, 14, 0, 2, 30, InkWash.Gold);
                seatButtons[i] = b.Button;
                if (Session.AutoEndless) BindInspect(b.Rect, seat);
                Image slotPortFrame = ui.Box(b.Rect, "将印像槽", 10, 9, 68, 68, new Color(.03f, .10f, .10f, .92f), false);
                slotPortFrame.gameObject.AddComponent<RectMask2D>();
                UiSkin.DrawRectBorder(ui, slotPortFrame.rectTransform, "将印像边", 0, 0, 68, 68, 1.5f, Bronze);
                postPortrait[i] = ui.Box(slotPortFrame.transform, "将印造型", 2, 2, 64, 64, Color.white, false);
                postPortrait[i].preserveAspect = true;
                b.Label.enabled = false;
                badges[i] = Type(b.Rect, "", 83, 7, 126, 42, 23, silk);
                badges[i].resizeTextForBestFit = true;
                badges[i].resizeTextMinSize = 18;
                badges[i].resizeTextMaxSize = 23;
                badges[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                postDetail[i] = Type(b.Rect, "", 81, 46, 130, 36, 20, PaleJade);
                rankTrack[i] = Line(b.Rect, 14, 87, 188, 4, Pine);
                rankFill[i] = Line(b.Rect, 14, 87, 188, 4, gold);
                BuildV2FocusStars(b.Rect, i);
            }
            string hireSkin = ui.LoadSprite(UiSkin.HudBtnCrimson9Slice) != null ? UiSkin.HudBtnCrimson9Slice : UiSkin.BtnJade9Slice;
            hireButton = Button(host, "招募", 1162, 954, 229, 103, () => { if (draft.Pending < 0) Show(1); }, false, 29);
            hireLabel = hireButton.Label;
            FloatKey(hireButton, hireSkin, .92f, 6, .34f);
            string trainSkin = ui.LoadSprite(UiSkin.HudBtnJade9Slice) != null ? UiSkin.HudBtnJade9Slice : UiSkin.BtnJade9Slice;
            trainButton = Button(host, "强化", 1403, 954, 237, 103, () => { if (draft.Pending < 0) Show(2); }, false, 29);
            trainLabel = trainButton.Label;
            FloatKey(trainButton, trainSkin, .88f, 6, .34f);
            FloatKey(Button(host, "战绩", 1652, 954, 228, 103, () => Show(5), false, 29), UiSkin.BtnInk9Slice, .48f, 6, 1);
            foreach (var label in host.GetComponentsInChildren<Text>(true))
                if (label.enabled) InkShadow(label);
        }

        private void UpdateInkHud(EndlessDraft d)
        {
            int t = (int)Session.Time;
            waveText.text = "第 " + Math.Max(1, Session.CurrentWave) + " 波";
            killText.text = "击破 " + Session.DefeatedCount;
            clockText.text = string.Format("{0:00}:{1:00}", t / 60, t % 60);
            wallText.text = "城防 " + Session.CastleHealth + "/" + Session.EffectiveCastleMaxHealth;
            float wall = Mathf.Clamp01((float)Session.CastleHealth / Math.Max(1, Session.EffectiveCastleMaxHealth));
            wallFill.rectTransform.sizeDelta = new Vector2(171 * wall, IsGuijin ? 13 : 7);
            wallFill.color = wall <= .3f ? UiFactory.Hex("FF8064") : IsGuijin ? UiFactory.Hex("44BD79") : PaleJade;
            wallText.color = wall <= .3f ? wallFill.color : silk;
            purse.text = "军功 " + d.Funds;
            if (IsGuijin) return;
            for (int i = 0; i < seatButtons.Length; i++)
            {
                bool here = i < d.Roster.Count && i < Session.Heroes.Count;
                seatButtons[i].interactable = here;
                if (postPortrait[i].transform.parent != null && postPortrait[i].transform.parent.name == "将印像槽")
                    postPortrait[i].transform.parent.gameObject.SetActive(here);
                postPortrait[i].enabled = here;
                rankTrack[i].enabled = rankFill[i].enabled = here;
                vacantMark[i].gameObject.SetActive(!here);
                postDetail[i].enabled = here;
                if (!here)
                {
                    badges[i].text = PostNames[i] + "阵位";
                    badges[i].color = Mist;
                    badges[i].rectTransform.anchoredPosition = new Vector2(47, -49);
                    continue;
                }
                badges[i].rectTransform.anchoredPosition = new Vector2(83, -7);
                int h = d.V13Rules ? d.HeroAtSeat(i) : d.Roster[i];
                if (h < 0) continue;
                int rank = d.HeroTotal(h), route = d.Awaken[h];
                var def = EndlessRoster.Get(h);
                var look = officers[h];
                Sprite bust = ui.LoadSprite(UiFactory.PortraitPath(def.Id));
                postPortrait[i].sprite = bust != null ? bust : (look != null ? look.sprite : null);
                postPortrait[i].enabled = postPortrait[i].sprite != null;
                badges[i].text = def.Name + (IsV2 && d.V2 != null ? (d.Awaken[h] > 0 ? " 精" + d.V2.Heroes[h].QualityBuyCount : " 招" + d.V2.Heroes[h].BasicCount + "/3") : (" " + rank + "阶"));
                bool glow = (!ReduceFlash && glowHero == h && playTime < rankGlowUntil) || IsSynergyGlowingHero(h) || (IsV2 && playTime < v2SeatFlashUntil[i]);
                int inspectH = heldHero >= 0 ? heldHero : (heldSeat >= 0 ? (d.V13Rules ? d.HeroAtSeat(heldSeat) : (heldSeat < d.Roster.Count ? d.Roster[heldSeat] : -1)) : -1);
                bool inspecting = inspectH == h && inspection && inspection.gameObject.activeSelf;
                badges[i].color = selectedSeat == i || glow || inspecting ? gold : silk;
                rankFill[i].color = glow || inspecting ? Color.white : route > 0 ? gold : PaleJade;
                postDetail[i].text = route > 0 ? def.Ultimates[route - 1] : (IsV2 && d.V2 != null ? "立招 " + d.V2.Heroes[h].BasicCount + "/3" : "距觉醒 " + Math.Max(0, d.WakeRank - rank) + " 阶");
                postDetail[i].color = route > 0 ? gold : PaleJade;
                rankFill[i].rectTransform.sizeDelta = new Vector2(IsV2 && d.V2 != null ? (route > 0 ? 188f : 188f * d.V2.Heroes[h].BasicCount / 3f) : (188f * rank / d.RankLimit), 4);
                seatButtons[i].transform.localScale = Vector3.one * (selectedSeat == i ? 1.03f : 1);
            }
            UpdateV2FocusStars(d);
            UpdateV13HudAndBanners(d);
        }

        private static readonly string[,] RouteFocus = {
            { "群战续斩", "锁敌双斩" }, { "返刺溅射", "连续突进" }, { "封锁长路", "集中爆发" },
            { "聚敌爆发", "连吼追击" }, { "多路增援", "折返夹击" }, { "直线穿透", "集火队首" },
            { "伏兵追袭", "连袭强敌" }, { "近身群攻", "单体撕伤" }, { "反震防守", "追砸强敌" },
            { "集中引爆", "多处引爆" }, { "持续控场", "碎冰连击" }, { "携兵冲撞", "单点突刺" },
            { "连锁点燃", "蓄火双爆" }, { "蓄势突袭", "折返截击" }, { "追击残敌", "蓄签群爆" }
        };

        private static readonly string[] SpecialtyNames = { "主刀", "返刺", "落火与灼烧", "怒吼", "冲骑", "满弓", "扇斩", "旋击", "反击", "影印结算", "碎冰", "冲阵", "火种灼烧", "跳袭", "爆炸" };
        private string Contribution(int h)
        {
            if (IsV2 && Session != null)
            {
                double bossDmg = Session.EndlessBossDamage[h];
                int crits = Session.EndlessV2Crits[h];
                string bossStr = bossDmg >= 10000 ? (bossDmg / 10000.0).ToString("0.0") + "万" : Math.Round(bossDmg).ToString("N0");
                return "破将 " + bossStr + " · 暴击 " + crits;
            }
            if (h == 0) return "续刀 " + Session.GuanChains + "　龙震 " + Session.GuanShocks;
            if (h == 11) return "携兵 " + Session.SunCarried + "　冲撞 " + Session.SunImpacts;
            return SpecialtyNames[h] + "命中 " + Session.SpecialtyHits[h];
        }

        private void ReportMetric(float x, float width, string label, string value, bool prominent = false)
        {
            Type(popup, label, x, 102, width, 40, 25, Mist);
            Type(popup, value, x, 138, width, 55, 35, prominent ? gold : silk);
            if (!prominent) Line(popup, x + width, 120, 1, 56, Bronze);
        }

        private void DrawBattleReport(bool lost)
        {
            InkHeading(lost ? "城 破 结 算" : "演 武 战 绩", 10);
            double sum = 0, peak = 0;
            foreach (int h in draft.Roster)
            {
                sum += Session.EndlessDamage[h];
                peak = Math.Max(peak, Session.EndlessDamage[h]);
            }
            int t = (int)Session.Time;
            ReportMetric(210, 260, "守关波次", "第 " + Session.CurrentWave + " 波");
            ReportMetric(470, 280, "生存时间", string.Format("{0:00}:{1:00}", t / 60, t % 60));
            ReportMetric(750, 280, "击破", Session.DefeatedCount.ToString("N0"));
            ReportMetric(1030, 260, "漏兵", Session.LeakedCount.ToString());
            ReportMetric(1290, 420, "全队总伤害", sum.ToString("N0"), true);
            // 战场透过墨底显出轮廓，表格只保留分栏和上下收边。
            // 未满五席时收起空行，武技明细始终紧跟最后一名武将。
            float compact = Mathf.Max(0, 5 - draft.Roster.Count) * 79;
            var sheet = ui.Box(popup, "本局战报", 150, 209 + compact * .5f, 1620, 600 - compact, GuijinTheme.Glass, false).rectTransform;
            GuijinTheme.Plate(ui, sheet, "战绩描金", 0, 0, 1620, 600 - compact, GuijinTheme.Finish.Rim);
            ui.Box(sheet, "表头", 28, 25, 1564, 60, GuijinTheme.Ink, false);
            Type(sheet, "武将与觉醒", 148, 34, 350, 48, 23, PaleJade, TextAnchor.MiddleLeft);
            Type(sheet, "击破", 465, 34, 135, 48, 23, PaleJade, TextAnchor.MiddleRight);
            Type(sheet, "伤害", 620, 34, 215, 48, 23, PaleJade, TextAnchor.MiddleRight);
            Type(sheet, "全队伤害占比", 894, 34, 300, 48, 23, PaleJade, TextAnchor.MiddleLeft);
            Type(sheet, "专属贡献", 1280, 34, 250, 48, 23, PaleJade);
            Line(sheet, 60, 85, 1500, 1, Bronze);
            Text detail = Type(sheet, "轻点武将查看出手次数与已学武技", 60, 503 - compact, 1500, 74, 25, Mist);
            Image selected = null;
            int row = 0;
            foreach (int h in draft.Roster)
            {
                int hero = h;
                var def = EndlessRoster.Get(h);
                int rank = IsV2 && draft.V2 != null ? (draft.V2.Heroes[h].BasicCount + draft.V2.Heroes[h].QualityBuyCount) : draft.HeroTotal(h), route = draft.Awaken[h];
                float share = sum > 0 ? (float)(Session.EndlessDamage[h] / sum) : 0;
                bool leader = peak > 0 && Session.EndlessDamage[h] == peak;
                var entry = ui.Button(sheet, "", 60, 94 + row * 79, 1500, 76, null,
                    leader ? new Color(.9f,.65f,.26f,.13f) : row % 2 == 0 ? new Color(.38f,.65f,.88f,.085f) : Color.clear);
                entry.Rect.name = "战报_" + h;
                entry.Label.enabled = false;
                var marker = Line(entry.Rect, 0, 6, 4, 64, gold);
                marker.enabled = false;
                entry.Button.onClick.AddListener(() => {
                    if (selected != null) selected.enabled = false;
                    selected = marker;
                    marker.enabled = true;
                    detail.text = def.Name + (hero == 0 ? "　主刀 " : "　出手 ") + Session.EndlessCasts[hero] + " 次　　" + CardsOf(hero);
                    GameAudio.Button();
                });
                BustPortrait(entry.Rect, h, originalLook[h] ? 0 : route, 10, 6, 64);
                Type(entry.Rect, def.Name, 88, 6, 108, 64, 28, leader ? gold : silk, TextAnchor.MiddleLeft);
                Type(entry.Rect, rank + "阶", 196, 7, 80, 62, 22, Mist);
                Type(entry.Rect, route == 0 ? "未觉醒" : def.Ultimates[route-1], 281, 7, 158, 62, 23, route == 0 ? Mist : gold, TextAnchor.MiddleLeft);
                Type(entry.Rect, Session.EndlessKills[h].ToString("N0"), 443, 6, 97, 64, 26, silk, TextAnchor.MiddleRight);
                Type(entry.Rect, Session.EndlessDamage[h].ToString("N0"), 552, 6, 223, 64, 29, leader ? gold : silk, TextAnchor.MiddleRight);
                Line(entry.Rect, 834, 33, 238, 10, UiFactory.Hex("2A4743"));
                if (share > 0)
                {
                    Line(entry.Rect, 834, 33, 238 * share, 10, leader ? gold : PaleJade);
                    Line(entry.Rect, 834 + 238 * share - 1, 30, 2, 16, leader ? silk : PaleJade);
                }
                Type(entry.Rect, (share * 100).ToString("0.0") + "%", 1081, 6, 106, 64, 26, leader ? gold : silk, TextAnchor.MiddleRight);
                Type(entry.Rect, Contribution(h), 1196, 6, 304, 64, 22, Mist);
                row++;
            }
            Line(sheet, 60, 495 - compact, 1500, 1, Bronze);
            int best = (int)records.BestTime;
            DrawV13ReportDetails(sheet, lost);
            DrawRc11ReportExtras(sheet, lost);
            Type(popup, string.Format("历史最佳　　第 {0} 波　　 最长生存 {1:00}:{2:00}　　 最多击破 {3:N0}",
                records.BestWave, best / 60, best % 60, records.BestKills), 0, 986, 1920, 34, 24, Mist);
        }
    }
}

