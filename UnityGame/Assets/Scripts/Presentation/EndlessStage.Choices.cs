using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private static readonly string[] originalPosts = { "左上", "右上", "中下", "左下", "右下" };
        private static readonly string[] valleyPosts = { "桥头", "西坡", "水车", "荷塘", "城前" };
        private string[] PostNames { get { return Session != null && Session.IsDiexia ? valleyPosts : originalPosts; } }

        private Sprite Look(int h, int route)
        {
            if (IsGuijin && GuijinHero(h) != null) return AwakeningSprite(h, route, false) ?? GuijinHero(h);
            string id = EndlessRoster.Get(h).Id;
            if (route == 1 || route == 2)
            {
                var sprite = ui.LoadSprite("Game/Endless/AwakenV11/" + id + (route == 1 ? "_a" : "_b"));
                if (sprite != null) return sprite;
            }
            if (IsV2)
            {
                var v2Base = ui.LoadSprite("Game/Endless/V2Base/" + id);
                if (v2Base != null) return v2Base;
                var relief = ui.LoadSprite("Game/CharactersRelief/" + id);
                if (relief != null) return relief;
            }
            return ui.LoadSprite("Game/Characters/" + id);
        }

        private void BustPortrait(RectTransform parent, int h, int route, float x, float y, float size)
        {
            Color borderCol = route > 0 ? gold : Bronze;
            Image slot = ui.Box(parent, "半身像槽", x, y, size, size, new Color(.06f, .15f, .14f, .96f), false);
            slot.rectTransform.gameObject.AddComponent<RectMask2D>();
            string id = EndlessRoster.Get(h).Id;
            Sprite bust = IsGuijin ? AwakeningSprite(h, route, true) ?? GuijinHero(h, true) : ui.LoadSprite(UiFactory.PortraitPath(id));
            Image image = ui.Box(slot.transform, "高清半身像", 2, 2, size - 4, size - 4, Color.white, false);
            image.sprite = bust != null ? bust : Look(h, route);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            UiSkin.DrawRectBorder(ui, slot.rectTransform, "半身像细边", 0, 0, size, size, 1.5f, borderCol);
        }

        private void Portrait(RectTransform parent, int h, int route, float x, float y, float size, bool onStage = false)
        {
            if (IsGuijin && onStage && route == 0)
            {
                // 双戟等横向造型不能塞回方框。按原图缩放，把战场使用的脚点对齐台影。
                var body = Look(h, 0);
                if (body != null)
                {
                    float scale = Mathf.Min(size / body.rect.height, size * 1.55f / body.rect.width);
                    Vector2 shape = body.rect.size * scale;
                    float center = x + size * .5f, floor = y + size;
                    float pivot = poses[h, 0] ? sole[h, 0] : .5f;
                    GuijinTheme.Light(ui, parent, "台影", center - size * .66f, floor - size * .13f,
                        size * 1.32f, size * .22f, new Color(.018f, .014f, .01f, .94f));
                    var pose = ui.Box(parent, "武将造型", center - pivot * shape.x, floor - shape.y, shape.x, shape.y, Color.white, false);
                    pose.sprite = body;
                    pose.preserveAspect = true;
                    return;
                }
            }
            if (h == 0 && AwakeningIndex(h,route) >= 0)
            {
                GuanPortrait(parent,route,x,y,size);
                return;
            }
            int i = AwakeningIndex(h,route);
            if (i >= 0)
            {
                Sprite pose = ascended[i];
                float maxWidth = size >= 160 ? size*1.31f : size*.92f;
                float scale = Mathf.Min(maxWidth/pose.rect.width,size*.91f/pose.rect.height);
                Vector2 bodySize = pose.rect.size*scale;
                Rect frame = new Rect(x+(size-bodySize.x)*.5f,y+size*.97f-bodySize.y,bodySize.x,bodySize.y);
                var back = ui.Box(parent,"归津魂纹",0,0,0,0,Color.white,false);
                back.sprite = veils[i];
                back.preserveAspect = i == ZhaoPursuit || i >= FirstBranch;
                back.gameObject.AddComponent<GuijinPoseEdge>().Crest = true;
                PlaceVeil(back,i,frame,-1,.75f,0,false);
                if (i == ZhaoPursuit)
                {
                    var ghost = ui.Box(parent,"白马虚影预览",0,0,0,0,new Color(.9f,.97f,1,.78f),false);
                    ghost.sprite = steedSpirit;
                    ghost.preserveAspect = true;
                    PlaceSteed(ghost.rectTransform,frame,-1,.75f,0);
                }
                var figure = ui.Box(parent,"武将造型",frame.x,frame.y,frame.width,frame.height,Color.white,false);
                figure.sprite = pose;
                figure.preserveAspect = true;
                return;
            }
            if (IsGuijin && route > 0) NightCrest(parent, h, route, x + size * .5f, y + size * .51f, size * .92f, false);
            var image = ui.Box(parent, "武将造型", x, y, size, size, Color.white, false);
            image.sprite = Look(h, route);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
        }

        // 与上一行的固有招式分工，这行回答什么时候值得招。
        private static readonly string[] RecruitAdvice = {
            "适合拦截成排的敌兵", "直路上能串起更多敌兵", "适合压住密集路口", "敌群越密，蓄怒越快", "适合迎击排成长队的敌兵",
            "每三箭满弓，适合守长直道", "优先应对蓄力与精锐", "贴近道路才能持续输出", "敌兵越线后才会反击", "适合与高频攻击的武将配合",
            "适合拖住快要突围的敌群", "适合把散兵带进敌群", "敌人相邻时容易传火", "敌兵相隔太远会断跳", "适合接在群攻之后收尾"
        };

        private static readonly int[][] TrialGroups = {
            new[] { 0,1,5,7 }, new[] { 3,4,6,8 }, new[] { 2,9,10,12 }, new[] { 11,13,14 }
        };
        private static readonly string[] TrialNames = { "关羽 · 赵云 · 黄忠 · 典韦", "张飞 · 马超 · 张辽 · 夏侯惇",
            "周瑜 · 司马懿 · 郭嘉 · 陆逊", "孙策 · 甘宁 · 孙尚香" };

        private void TrialTabs()
        {
            for (int j = 0; j < TrialGroups.Length; j++)
            {
                int pageId = j;
                bool selected = draft.Opening[0] == TrialGroups[j][0];
                var tab = Button(popup,TrialNames[j],88+j*438,157,420,71,() => {
                    if (mode != 1 || !awakeningTrial || draft.Roster.Count != 0) return;
                    draft.Opening.Clear();
                    draft.Opening.AddRange(TrialGroups[pageId]);
                    Show(1);
                },selected,23);
                tab.Rect.name = "试招分组_" + j;
            }
        }

        private void ChoicePanel()
        {
            var d = draft;
            int seat = d.Roster.Count;
            if (seat >= V2MaxSeats || d.Opening.Count == 0) { Show(0); return; }
            InkHeading(awakeningTrial && seat == 0 ? "觉 醒 试 招" : seat == 0 ? (IsV2 ? "择 选 首 将" : "择 选 主 将") : "召 集 名 将", 48);
            if (awakeningTrial && seat == 0) TrialTabs();
            else Type(popup, "第 " + (seat + 1) + " 席　" + PostNames[seat] + "阵位　　　现有军功 " + d.Funds +
                "　　入阵后剩余 " + (d.Funds - d.Price), 0, 150, 1920, 55, 29, gold);
            if (Session.V13Rules)
            {
                var threatBar = Type(popup, BuildThreatForecastLine(Mathf.Max(1, Session.CurrentWave)), 0, 194, 1920, 32, 19, PaleJade);
                threatBar.raycastTarget = false;
            }
            for (int i = 0; i < d.Opening.Count; i++)
            {
                int h = d.Opening[i]; var def = EndlessRoster.Get(h);
                bool four = awakeningTrial && seat == 0 && d.Opening.Count == 4;
                float offset = i - (d.Opening.Count - 1) * .5f;
                var holder = popup;
                if (four)
                {
                    holder = ui.Rect(popup, "试招卡位", 960 + offset * 446 - 244 * .87f, 256, 488, 602);
                    holder.localScale = Vector3.one * .87f;
                }
                var card = ui.Button(holder, "", four ? 0 : 716 + offset * 520, four ? 0 : 232, 488, 602, () =>
                {
                    if (mode != 1 || draft != d || seat != d.Roster.Count) return;
                    if (seat == 0) { PickOpening(h); return; }
                    if (!Session.HireEndlessChoice(h, seat)) { GameAudio.Reject(); return; }
                    SpawnHero(h); Show(0); Announce(def.Name + " 入阵　军功余 " + d.Funds);
                    GameAudio.PlayHeroVoicePreview(def.Id);
                }, Color.clear);
                card.Rect.name = "招募_" + h;
                card.Button.interactable = d.Funds >= d.Price && d.Pending < 0;
                if (!ReduceFlash)
                {
                    UiCardHover.Attach(card.Rect.gameObject);
                    UiStaggerReveal.Attach(card.Rect.gameObject, i * .045f, 16, .18f);
                }
                CardBase(card, h, 0, false, true, i / (float)Mathf.Max(1, d.Opening.Count - 1));
                if (!IsGuijin) Line(card.Rect, 98, 269, 292, 1, Bronze);
                var officer = Type(card.Rect, def.Name, 36, 272, 416, 60, 39, silk);
                BattleTypography.Display(officer, 39);
                if (IsGuijin) UiTextGradient.ApplyGold(officer, false);
                if (IsGuijin) GuijinTheme.Plate(ui, card.Rect, "出阵签", 64, 505, 360, 65, GuijinTheme.Finish.Jade, 1.4f);
                else Line(card.Rect, 82, 493, 324, 1, Bronze);
                Type(card.Rect, EndlessRoster.Tags[h], 44, 329, 400, 44, 26, gold);
                if (IsV2)
                {
                    var spec = EndlessV2Defs.HeroSpecialty[h];
                    string specText = EndlessV2Defs.SpecialtyTag(h);
                    Color specCol = spec == V2HeroSpecialty.BossKiller ? UiFactory.Hex("FF7B6B") : spec == V2HeroSpecialty.WaveClear ? UiFactory.Hex("6EC2A9") : UiFactory.Hex("F4C760");
                    Color specBg = spec == V2HeroSpecialty.BossKiller ? new Color(0.38f, 0.08f, 0.07f, 0.94f) : spec == V2HeroSpecialty.WaveClear ? new Color(0.06f, 0.25f, 0.21f, 0.94f) : new Color(0.32f, 0.22f, 0.05f, 0.94f);
                    bool boss = spec == V2HeroSpecialty.BossKiller;
                    int badgeWidth = boss ? 362 : 156;
                    var badge = ui.Box(card.Rect, "定位标签_" + h, 244 - badgeWidth / 2, IsGuijin ? 16 : 26, badgeWidth, 36, specBg, false).rectTransform;
                    UiSkin.DrawRectBorder(ui, badge, "定位边", 0, 0, badgeWidth, 36, 2f, specCol);
                    Type(badge, specText, 0, 0, 156, 36, IsGuijin ? 21 : 19, Color.Lerp(specCol, silk, .36f));
                    if (boss)
                    {
                        bool rc5 = d.CombatRevision >= EndlessDraft.V2CombatRevisionRc5;
                        float bonus = rc5 ? EndlessV2Defs.BossKillerBonusPctRc5 : EndlessV2Defs.BossKillerBonusPct;
                        float pen = rc5 ? EndlessV2Defs.BossKillerArmorPenPctRc5 : EndlessV2Defs.BossKillerArmorPenPct;
                        Type(badge, "对将×" + (1f + bonus).ToString("0.00") + "　破甲" + (pen * 100).ToString("0") + "%", 144, 0, 210, 36, 20, silk);
                    }
                }
                string body = def.Intro;
                if (IsV2)
                {
                    body = EndlessV2Defs.V2RecruitAdvice[h];
                    if (seat == 0 && !awakeningTrial)
                        body += "\n赠招 · " + V2SkillDescription(EndlessV2Defs.BasicSkills[h][0]);
                }
                var summary = Type(card.Rect, body, 22, 374, 444, 60, IsGuijin ? 21 : IsV2 ? 19 : 24, IsV2 ? UiFactory.Hex("F8E5B8") : silk);
                if (IsGuijin) summary.lineSpacing = .94f;
                bool risk = !IsV2 && h == 7 && seat >= 3;
                string adviceLine = IsV2 ? def.Ultimates[0] + "  /  " + def.Ultimates[1] : (risk ? "近战半径175，后排可能难接敌" : RecruitAdvice[h]);
                if (Session.V13Rules)
                {
                    string syn = Session.EndlessActiveSynergySummary(h);
                    if (!string.IsNullOrEmpty(syn)) adviceLine += " · " + syn;
                }
                if (seat == 0 && IsV2)
                    adviceLine = awakeningTrial ? def.Ultimates[0] + "  /  " + def.Ultimates[1]
                        : "出阵即学  ·  " + EndlessV2Defs.BasicSkills[h][0].Name + "　再学两招可觉醒";
                Type(card.Rect, adviceLine,
                    24, 436, 440, 56, IsGuijin ? 20 : IsV2 ? 19 : 21, risk ? UiFactory.Hex("FFAA83") : UiFactory.Hex("A6E7D8"));
                Type(card.Rect, awakeningTrial && seat == 0 ? "试招选路" : (seat == 0 ? (IsV2 ? "首将出阵" : "主将出阵") : "召集入阵") + "　" + d.Price + " 军功", 30, IsGuijin ? 514 : 500, 428, 46, 26, IsGuijin ? silk : gold);
                if (Session.V13Rules)
                {
                    BindRecruitHold(card.Rect, h, null);
                    var previewBtn = Button(popup, "看阵位", (716 + (i - (d.Opening.Count - 1) * .5f) * 520) + 174, 838, 140, 40,
                        () => OpenRecruitPreview(h), false, 20);
                    previewBtn.Rect.name = "看阵位_" + h;
                }
            }
            if (seat == 0 && awakeningTrial) Type(popup,"任选一将，直接体验两路觉醒  ·  独立试招不保存",0,834,1920,45,24,gold);
            if (seat > 0) Type(popup, Session.V13Rules ? "返回保留候选；长按或点“看阵位”可预览覆盖与试换" : "返回战场会保留这三位候选武将", 0, 882 - (Session.V13Rules ? 0 : 44), 1920, 44, 21, Mist);
            if (seat == 0) Button(popup, "返回帅帐", 804, 890, 312, 104, Exit).Rect.name = "返回帅帐";
            else Button(popup, "返回战场", 804, 890, 312, 104, () => Show(0)).Rect.name = "返回战场";
        }

        private void SkillCard(UiButton card, int h, int k, int id, bool legal, bool afford)
        {
            bool skill = k >= 3;
            var hero = EndlessRoster.Get(h);
            int rank = draft.HeroTotal(h);
            bool willWake = rank + 1 == draft.WakeRank;
            bool willMax = rank + 1 == draft.RankLimit;
            string skillArtPath = UiSkin.EndlessSkillArtPath(hero.Cards[k], EndlessCardPreview.Benefit(draft, id), k, willWake);
            Sprite skillArt = ui.LoadSprite(skillArtPath);
            if (skillArt != null)
            {
                float cardW = card.Rect.sizeDelta.x;
                Image backdrop = ui.Picture(card.Rect, "Game/UiSkin/cover_mountain_wash", 46, 46, cardW - 92, 220);
                backdrop.preserveAspect = false;
                backdrop.color = Tone[h % Tone.Length];
                Image frame = card.Background;
                frame.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = 2.25f;
                frame.color = willWake ? new Color(1f, .92f, .72f) : Color.white;
                float artW = Mathf.Min(cardW - 92f, 220f * 1.5f), artH = artW / 1.5f;
                Image emblem = ui.Box(card.Rect, "武技意象图", cardW * .5f - artW * .5f, 46f + 110f - artH * .5f, artW, artH, Color.white, false);
                emblem.sprite = skillArt;
                emblem.preserveAspect = true;
                emblem.raycastTarget = false;
                // 角落保留迷你半身头像标明归属武将
                BustPortrait(card.Rect, h, draft.Awaken[h], cardW - 98f, 198f, 48f);
            }
            else
            {
                CardBase(card, h, draft.Awaken[h], false);
            }
            int cardSlot = card.Rect.parent != null ? card.Rect.GetSiblingIndex() : 0;
            if (!ReduceFlash) UiStaggerReveal.Attach(card.Rect.gameObject, (cardSlot % 3) * .045f, 16, .18f);
            var tint = UiFactory.Hex(skill ? "E3C1FF" : "A0EDFF");
            var ink = UiFactory.Hex(skill ? "593774" : "16556E");
            if (skill) ui.Box(card.Rect, "秘技印", 54, 55, 68, 68, ink, false);
            else ui.Circle(card.Rect, "精进印", 54, 55, 68, 68, ink);
            Type(card.Rect, EndlessCardPreview.Seal(draft, id), 54, 55, 68, 68, 25, tint);
            string tag = EndlessCardPreview.Benefit(draft, id);
            string badgeLabel = willWake ? "将觉醒!" : willMax ? "满阶" : (skill ? "秘技" : "精进");
            Color badgeBg = willWake || willMax ? UiFactory.Hex("B88224") : (skill ? UiFactory.Hex("8A2C23") : UiFactory.Hex("1D6B5F"));
            var corner = ui.Box(card.Rect, "角标", 342, 55, 96, 36, badgeBg, false);
            Type(corner.transform, badgeLabel, 0, 0, 96, 36, 20, silk);
            string step = rank + " → " + (rank + 1) + " 阶";
            if (willWake) step += "　可觉醒";
            else if (willMax) step += "　满阶";
            string rawDesc = EndlessCardPreview.Describe(draft, id);
            int arrow = rawDesc.IndexOf("→", System.StringComparison.Ordinal);
            if (arrow >= 0 && arrow + 1 < rawDesc.Length)
                rawDesc = rawDesc.Substring(0, arrow + 1) + " <color=#7BFFB8><b>" + rawDesc.Substring(arrow + 1).Trim() + "</b></color>";
            string detail = rawDesc + "\n" + hero.Name + "　" + step;
            BattleTypography.Display(Type(card.Rect, hero.Name + "　" + hero.Cards[k], 22, 274, 444, 62, 35, silk), 35);
            Type(card.Rect, tag, 36, 340, 416, 44, 26, tint);
            Text detailTxt = Type(card.Rect, detail, 40, 391, 408, 88, 24, silk);
            detailTxt.supportRichText = true;
            var costBar = ui.Box(card.Rect, "费用底条", 44, 492, 400, 50, new Color(.06f, .13f, .12f, .82f), false);
            Line(costBar.transform, 0, 0, 400, 1, Bronze);
            if (legal) UiSkin.Icon(ui, costBar.transform, UiSkin.EmblemMeritToken, 86, 11, 28, Color.white, "玉璧");
            Type(costBar.transform, !legal ? "前置未满足" : afford ? "研习  " + draft.StudyPrice + " 军功" : "军功不足  " + draft.StudyPrice,
                legal ? 28 : 0, 0, legal ? 372 : 400, 50, 26, gold);
        }

        private void ChooseRoute(int h, int route)
        {
            if (mode != 3 || draft.Pending != h || !Session.EndlessAwaken(route)) return;
            telemetry.RecordFirstAwaken(EndlessRoster.Get(h).Id, route, Session.CurrentWave, Session.Time);
            if (!IsV2) GameAudio.PlayAwaken();
            if (!Session.AutoEndless) { Show(0); Announce(EndlessRoster.Get(h).Ultimates[route - 1] + " 觉醒"); return; }
            if (IsV2)
            {
                officers[h].sprite = Look(h, route);
                Show(0);
                PlayV2AwakenTransform(h, route);
                return;
            }
            detailHero = h;
            officers[h].sprite = Look(h, route);
            revealLeft = .8f;
            Show(9);
        }

        private void HeroPanel(bool reveal)
        {
            int h = detailHero, route = draft.Awaken[h];
            var def = EndlessRoster.Get(h);
            string name = route == 0 ? draft.WakeRank + " 阶可觉醒" : def.Ultimates[route - 1];
            Type(popup, def.Name + "　" + (reveal ? "觉醒 · " + name : draft.HeroTotal(h) + " 阶"), 0, 64, 1920, 90, 54, gold);
            int shownRoute = originalLook[h] ? 0 : route;
            Sprite heroShowcase = !IsGuijin && shownRoute == 0 ? ui.LoadSprite(UiSkin.HeroShowcasePath(def.Id)) : null;
            if (heroShowcase != null)
            {
                var pic = ui.Box(popup, "武将高定展示", 790, 152, 340, 448, Color.white, false);
                pic.sprite = heroShowcase;
                pic.preserveAspect = true;
            }
            else
            {
                Portrait(popup, h, shownRoute, 740, 158, 440);
            }
            string specLine = IsV2 ? EndlessV2Defs.SpecialtyTag(h) + "　" : "";
            Type(popup, specLine + EndlessRoster.Tags[h] + "　" + EndlessRoster.Tactics[h], 0, 610, 1920, 58, 30, silk);
            Type(popup, route == 0 ? def.Intro + "　·　" + name : name + "　·　" + def.Legends[route - 1], 0, 673, 1920, 58, 29, gold);
            if (!reveal)
            {
                string skills = "";
                for (int k = 0; k < 9; k++)
                    if (draft.CardLevel(h, k) > 0) skills += def.Cards[k] + (k < 3 && !draft.ShortTrack ? " " + draft.CardLevel(h, k) : "") + "　";
                Type(popup, skills.Length == 0 ? "尚未研习武技" : skills, 0, 742, 1920, 50, 25, silk);
                if (route > 0)
                    Button(popup, originalLook[h] ? "显示觉醒外观" : "显示原貌", 548, 850, 360, 102, () =>
                    {
                        originalLook[h] = !originalLook[h];
                        officers[h].sprite = Look(h, originalLook[h] ? 0 : route);
                        if (h == 1 && steedImage) UpdateSteed(Spot(Session.Heroes[draft.Roster.IndexOf(h)].Position),route);
                        Show(8);
                    }).Rect.name = "切换外观";
            }
            Button(popup, reveal ? "跳过" : "返回战场", !reveal && route > 0 ? 1012 : 780, 850, 360, 102, () => Show(0)).Rect.name = "返回战场";
        }
    }
}
