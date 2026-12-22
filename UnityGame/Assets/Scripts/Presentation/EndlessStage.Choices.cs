using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private static readonly string[] PostNames = { "左上", "右上", "中下", "左下", "右下" };

        private Sprite Look(int h, int route)
        {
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
            Sprite bust = ui.LoadSprite(UiFactory.PortraitPath(id));
            Image image = ui.Box(slot.transform, "高清半身像", 2, 2, size - 4, size - 4, Color.white, false);
            image.sprite = bust != null ? bust : Look(h, route);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            UiSkin.DrawRectBorder(ui, slot.rectTransform, "半身像细边", 0, 0, size, size, 1.5f, borderCol);
        }

        private void Portrait(RectTransform parent, int h, int route, float x, float y, float size)
        {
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

        private void ChoicePanel()
        {
            var d = draft;
            int seat = d.Roster.Count;
            if (seat >= V2MaxSeats || d.Opening.Count == 0) { Show(0); return; }
            InkHeading(seat == 0 ? (IsRc7 ? "择 选 首 将" : "择 选 主 将") : "召 集 名 将", 48);
            Type(popup, "第 " + (seat + 1) + " 席　" + PostNames[seat] + "阵位　　　现有军功 " + d.Funds +
                "　　入阵后剩余 " + (d.Funds - d.Price), 0, 150, 1920, 55, 29, gold);
            if (Session.V13Rules)
            {
                var threatBar = Type(popup, BuildThreatForecastLine(Mathf.Max(1, Session.CurrentWave)), 0, 194, 1920, 32, 19, PaleJade);
                threatBar.raycastTarget = false;
            }
            for (int i = 0; i < d.Opening.Count; i++)
            {
                int h = d.Opening[i]; var def = EndlessRoster.Get(h);
                var card = ui.Button(popup, "", 716 + (i - (d.Opening.Count - 1) * .5f) * 520, 232, 488, 602, () =>
                {
                    if (mode != 1 || draft != d || seat != d.Roster.Count) return;
                    if (seat == 0) { PickOpening(h); return; }
                    if (!Session.HireEndlessChoice(h, seat)) { GameAudio.Reject(); return; }
                    SpawnHero(h); Show(0); Announce(def.Name + " 入阵　军功余 " + d.Funds);
                    GameAudio.PlayHeroVoicePreview(def.Id);
                }, Color.clear);
                card.Rect.name = "招募_" + h;
                card.Button.interactable = d.Funds >= d.Price && d.Pending < 0;
                UiStaggerReveal.Attach(card.Rect.gameObject, i * 0.07f, 22f, 0.22f);
                CardBase(card, h, 0, false, true);
                Line(card.Rect, 98, 269, 292, 1, Bronze);
                BattleTypography.Display(Type(card.Rect, def.Name, 36, 272, 416, 60, 39, silk), 39);
                Line(card.Rect, 82, 493, 324, 1, Bronze);
                Type(card.Rect, EndlessRoster.Tags[h], 44, 329, 400, 44, 26, gold);
                if (IsV2)
                {
                    var spec = EndlessV2Defs.HeroSpecialty[h];
                    string specText = EndlessV2Defs.SpecialtyTag(h);
                    Color specCol = spec == V2HeroSpecialty.BossKiller ? UiFactory.Hex("FF7B6B") : spec == V2HeroSpecialty.WaveClear ? UiFactory.Hex("6EC2A9") : UiFactory.Hex("F4C760");
                    Color specBg = spec == V2HeroSpecialty.BossKiller ? new Color(0.38f, 0.08f, 0.07f, 0.94f) : spec == V2HeroSpecialty.WaveClear ? new Color(0.06f, 0.25f, 0.21f, 0.94f) : new Color(0.32f, 0.22f, 0.05f, 0.94f);
                    var badge = ui.Box(card.Rect, "定位标签_" + h, 166, 26, 156, 36, specBg, false).rectTransform;
                    UiSkin.DrawRectBorder(ui, badge, "定位边", 0, 0, 156, 36, 2f, specCol);
                    Type(badge, specText, 0, 0, 156, 36, 19, specCol);
                }
                Type(card.Rect, IsRc6 && EndlessV2Defs.HeroSpecialty[h] == V2HeroSpecialty.BossKiller
                    ? "对兵单发 3.50× · 临城优先救急\n破将 ×1.55 · 破甲 35% · 碎伤 1.2%"
                    : IsV2 ? EndlessV2Defs.SpecialtyExplain(h) : def.Intro, 26, 374, 436, 56, IsV2 ? 19 : 24, IsV2 ? UiFactory.Hex("F8E5B8") : silk);
                bool risk = !IsV2 && h == 7 && seat >= 3;
                string adviceLine = IsV2 ? EndlessV2Defs.V2RecruitAdvice[h] : (risk ? "近战半径175，后排可能难接敌" : RecruitAdvice[h]);
                if (Session.V13Rules)
                {
                    string syn = Session.EndlessActiveSynergySummary(h);
                    if (!string.IsNullOrEmpty(syn)) adviceLine += " · " + syn;
                }
                Type(card.Rect, adviceLine,
                    24, 436, 440, 52, IsV2 ? 19 : 21, risk ? UiFactory.Hex("FFAA83") : UiFactory.Hex("A6E7D8"));
                Type(card.Rect, (seat == 0 ? (IsRc7 ? "首将出阵" : "主将出阵") : "召集入阵") + "　" + d.Price + " 军功", 30, 500, 428, 46, 26, gold);
                if (Session.V13Rules)
                {
                    BindRecruitHold(card.Rect, h, null);
                    var previewBtn = Button(popup, "看阵位", (716 + (i - (d.Opening.Count - 1) * .5f) * 520) + 174, 838, 140, 40,
                        () => OpenRecruitPreview(h), false, 20);
                    previewBtn.Rect.name = "看阵位_" + h;
                }
            }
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
            UiStaggerReveal.Attach(card.Rect.gameObject, (cardSlot % 3) * 0.06f, 22f, 0.22f);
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
            GameAudio.PlayAwaken();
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
            Sprite heroShowcase = shownRoute == 0 ? ui.LoadSprite(UiSkin.HeroShowcasePath(def.Id)) : null;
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
                        Show(8);
                    }).Rect.name = "切换外观";
            }
            Button(popup, reveal ? "跳过" : "返回战场", !reveal && route > 0 ? 1012 : 780, 850, 360, 102, () => Show(0)).Rect.name = "返回战场";
        }
    }
}
