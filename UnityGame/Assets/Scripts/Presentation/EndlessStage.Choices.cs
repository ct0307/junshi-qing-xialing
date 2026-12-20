using UnityEngine;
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
            return ui.LoadSprite("Game/Characters/" + id);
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
            if (seat >= PostNames.Length || d.Opening.Count == 0) { Show(0); return; }
            InkHeading(seat == 0 ? "择 选 主 将" : "召 集 名 将", 48);
            Type(popup, "第 " + (seat + 1) + " 席　" + PostNames[seat] + "阵位　　　现有军功 " + d.Funds +
                "　　入阵后剩余 " + (d.Funds - d.Price), 0, 150, 1920, 55, 29, gold);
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
                CardBase(card, h, 0, false, true);
                Line(card.Rect, 98, 269, 292, 1, Bronze);
                Type(card.Rect, def.Name, 36, 272, 416, 60, 39, silk);
                Line(card.Rect, 82, 493, 324, 1, Bronze);
                Type(card.Rect, EndlessRoster.Tags[h], 44, 329, 400, 44, 26, gold);
                Type(card.Rect, def.Intro, 44, 374, 400, 64, 24, silk);
                bool risk = h == 7 && seat >= 3;
                Type(card.Rect, risk ? "近战半径175，后排可能难接敌" : RecruitAdvice[h],
                    36, 439, 416, 50, 23, risk ? UiFactory.Hex("FFAA83") : UiFactory.Hex("A6E7D8"));
                Type(card.Rect, (seat == 0 ? "主将出阵" : "召集入阵") + "　" + d.Price + " 军功", 30, 500, 428, 54, 27, gold);
            }
            if (seat > 0) Type(popup, "返回战场会保留这三位候选武将", 0, 838, 1920, 48, 23, Mist);
            if (seat == 0) Button(popup, "返回帅帐", 804, 890, 312, 104, Exit).Rect.name = "返回帅帐";
            else Button(popup, "返回战场", 804, 890, 312, 104, () => Show(0)).Rect.name = "返回战场";
        }

        private void SkillCard(UiButton card, int h, int k, int id, bool legal, bool afford)
        {
            bool skill = k >= 3;
            var hero = EndlessRoster.Get(h);
            CardBase(card, h, draft.Awaken[h], false);
            var tint = UiFactory.Hex(skill ? "E3C1FF" : "A0EDFF");
            var ink = UiFactory.Hex(skill ? "593774" : "16556E");
            if (skill) ui.Box(card.Rect, "秘技印", 54, 55, 68, 68, ink, false);
            else ui.Circle(card.Rect, "精进印", 54, 55, 68, 68, ink);
            Type(card.Rect, EndlessCardPreview.Seal(draft, id), 54, 55, 68, 68, 25, tint);
            string tag = EndlessCardPreview.Benefit(draft, id);
            int rank = draft.HeroTotal(h);
            string step = rank + " → " + (rank + 1) + " 阶";
            if (rank + 1 == draft.WakeRank) step += "　可觉醒";
            else if (rank + 1 == draft.RankLimit) step += "　满阶";
            string detail = EndlessCardPreview.Describe(draft, id) + "\n" + hero.Name + "　" + step;
            Type(card.Rect, hero.Name + "　" + hero.Cards[k], 22, 274, 444, 62, 35, silk);
            Type(card.Rect, tag, 36, 340, 416, 44, 26, tint);
            Type(card.Rect, detail, 40, 391, 408, 88, 24, silk);
            Type(card.Rect, !legal ? "前置未满足" : afford ? "研习  " + draft.StudyPrice + " 军功" : "军功不足  " + draft.StudyPrice, 24, 496, 440, 48, 27, gold);
        }

        private void ChooseRoute(int h, int route)
        {
            if (mode != 3 || draft.Pending != h || !Session.EndlessAwaken(route)) return;
            GameAudio.PlayAwaken();
            if (!Session.AutoEndless) { Show(0); Announce(EndlessRoster.Get(h).Ultimates[route - 1] + " 觉醒"); return; }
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
            Portrait(popup, h, originalLook[h] ? 0 : route, 740, 158, 440);
            Type(popup, EndlessRoster.Tags[h] + "　" + EndlessRoster.Tactics[h], 0, 610, 1920, 58, 30, silk);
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
