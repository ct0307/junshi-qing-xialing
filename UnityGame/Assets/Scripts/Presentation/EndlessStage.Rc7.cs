using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private const int Rc7CaptainMode = 11, Rc7DecisionMode = 12, Rc7TeachingMode = 13;
        private int rc7ConfirmCaptain = -1, rc7DecisionPick = -1, rc7PracticeFirst = -1;
        private readonly List<EnemyUnit> rc7Threats = new List<EnemyUnit>(2);
        private readonly List<EnemyUnit> rc7Support = new List<EnemyUnit>(3);
        private readonly List<EnemyUnit> rc7Urgent = new List<EnemyUnit>(2);
        private readonly Text[] rc8Warnings = new Text[2];
        private Image rc8FocusRing;
        private Text rc9FocusLabel;
        private Text rc8CastleNotice;
        private float rc8CastleUntil;
        private readonly Text[] rc7Marks = new Text[5];
        private readonly Image[] rc7LinkLines = new Image[5];
        private readonly Text[] rc7RouteArrows = new Text[2];
        private readonly Image[] rc7CastleIcons = new Image[2];
        private RectTransform rc7Readouts;
        private Image rc7LevyRing;
        private Text rc7Alert;
        private float rc7AlertUntil, rc7LinksUntil;
        private BattleEvent rc7LastLink;
        private static readonly string[,] Rc7DeepStudyText =
        {
            { "刀气折返扫三兵", "单刀三连，末刀加重" }, { "再穿两人", "末突忽略部分护甲" },
            { "首入火场减速", "终结技点爆火场" }, { "震吼拉得更远", "第二道声波重击受控兵" },
            { "骑阵留下尾迹", "回冲额外削盾" }, { "锁定强敌三箭加重", "箭雨增两处落点" },
            { "二段突袭削盾加快", "空余穿袭补打近城兵" }, { "巨旋收尾再扫三兵", "单挑三击后大招更重" },
            { "震波减速快骑", "反震后强敌易伤" }, { "引爆后给下一强敌留印", "印爆波及三兵" },
            { "解冻保留短减速", "强敌吃半额冻伤增益" }, { "终点牵引散兵", "破强敌盾后下一击加重" },
            { "火种击杀续传", "大招补打带火强敌" }, { "追加两次跳斩", "首击落单强敌增伤" },
            { "炸倒三兵触发快射", "重炮穿盾补伤" }
        };

        private bool captainHintSeen;

        private void Rc7ShopControls()
        {
            int h = Session.Rc7CaptainHero;
            if (h < 0)
            {
                Button(popup, "立为主将", 128, 20, 254, 66, () =>
                {
                    captainHintSeen = true;
                    rc7ConfirmCaptain = -1;
                    Show(Rc7CaptainMode);
                }, false, 26);
                Type(popup, "免费指定　觉醒后 4 张传艺 / 7 张专精 / 10 张协力", 128, 87, 540, 36, 20, PaleJade, TextAnchor.MiddleLeft);
                if (!captainHintSeen && draft.Roster.Count > 0 && draft.V2.Heroes[draft.Roster[0]].Rc7PaidCards >= 2)
                {
                    captainHintSeen = true;
                    Type(popup, "推荐", 388, 29, 78, 46, 23, gold).name = "立将提示";
                }
            }
            else
            {
                int paid = draft.V2.Heroes[h].Rc7PaidCards;
                Type(popup, "主将 " + EndlessRoster.Get(h).Name + " · 已购 " + paid + " 张", 128, 32, 480, 53, 24, gold, TextAnchor.MiddleLeft);
                string next = paid < 4 ? "传艺 4 张" : paid < 7 ? "专精 7 张" : paid < 10 ? "协力 10 张" : draft.Awaken[h] == 0 ? "待觉醒" : Session.Rc7CaptainHaste ? "协力已成" : "传艺加授";
                Type(popup, next, 128, 84, 480, 32, 20, PaleJade, TextAnchor.MiddleLeft);
            }
            if (Session.Rc7TeachingCount > 0)
                Button(popup, "免费传艺 ×" + Session.Rc7TeachingCount, 1490, 40, 296, 72, () => Show(Rc7TeachingMode), true, 24);
            else if (Session.Rc7PendingDeepStudy && draft.Roster.Exists(hh => draft.Awaken[hh] > 0))
                Button(popup, "领取深修", 1490, 40, 296, 72, () => { rc7DecisionPick = 1; Show(Rc7DecisionMode); }, true, 24);
        }

        private void Rc7CaptainPanel()
        {
            InkHeading("立 为 主 将", 104);
            if (rc7ConfirmCaptain < 0)
            {
                Type(popup, "本局仅此一位。研习聚焦仍可随时切换。", 410, 230, 1100, 70, 31, silk);
                Rc7HeroButtons(_ => true, h => { rc7ConfirmCaptain = h; Show(Rc7CaptainMode); });
            }
            else
            {
                int hero = rc7ConfirmCaptain;
                var def = EndlessRoster.Get(hero);
                Image frame = ui.Box(popup, "主将确认书", 410, 246, 1100, 566, Color.white, false);
                Rc8Frame(frame);
                var panel = frame.rectTransform;
                var wash = ui.Picture(panel, IsGuijin ? "Game/Guijin/Lakeside" : "Game/UiSkin/cover_mountain_wash", 16, 16, 1068, 534);
                wash.preserveAspect = false;
                wash.color = new Color(.60f, .77f, .64f, .36f);
                Image portrait = ui.Box(panel, "主将候选立绘", 230, 280, 394, 474, Color.white, false);
                Pivot(portrait.rectTransform);
                portrait.sprite = IsGuijin ? Look(hero, draft.Awaken[hero]) : ui.LoadSprite(UiSkin.HeroShowcasePath(def.Id)) ?? Look(hero, draft.Awaken[hero]);
                portrait.preserveAspect = true;
                Line(panel, 442, 70, 2, 422, Bronze);
                Type(panel, EndlessV2Defs.SpecialtyTag(hero) + "　" + EndlessRoster.Tags[hero], 464, 54, 584, 48, 26, PaleJade);
                BattleTypography.HeroTitle(Type(panel, "立" + def.Name + "为主将？", 464, 108, 584, 82, 48, gold), 48);
                Type(panel, "本局仅此一位，确认后不可更换", 464, 194, 584, 58, 28, silk);
                int paid = draft.V2.Heroes[hero].Rc7PaidCards;
                Type(panel, "已购个人牌 " + paid + " 张，计入主将养成", 464, 254, 584, 52, 26, silk);
                Type(panel, "觉醒后　4 张传艺　7 张专精　10 张协力", 464, 304, 584, 44, 25, PaleJade);
                Type(panel, "协力需两名队友已觉醒，否则再获一次传艺", 464, 348, 584, 38, 22, Mist);
                Button(panel, "确认立将", 556, 398, 400, 104, () =>
                {
                    if (!Session.SetRc7Captain(rc7ConfirmCaptain)) { GameAudio.Reject(); return; }
                    PersistCheckpoint();
                    Show(2);
                }, true, 34);
            }
            Button(popup, rc7ConfirmCaptain < 0 ? "返回研习" : "重选武将", 760, 870, 400, 92,
                () => { if (rc7ConfirmCaptain < 0) Show(2); else { rc7ConfirmCaptain = -1; Show(Rc7CaptainMode); } });
        }

        private void Rc7TeachingPanel()
        {
            InkHeading("主 将 传 艺", 104);
            Type(popup, "为一名未觉醒的队友免费学一招 · 学满三招可觉醒", 390, 232, 1140, 64, 29, silk);
            Predicate<int> legal = h => h != Session.Rc7CaptainHero && Session.Rc7CanTeach(h);
            if (!draft.Roster.Exists(legal)) Type(popup, "当前没有可传艺的队友，机会保留。", 480, 472, 960, 74, 32, gold);
            Rc7HeroButtons(legal, h =>
            {
                if (!Session.ClaimRc7Teaching(h)) { GameAudio.Reject(); return; }
                PersistCheckpoint();
                Show(draft.Pending >= 0 ? 3 : 2);
            });
            Button(popup, "返回研习", 760, 870, 400, 92, () => Show(2));
        }

        private void Rc7HeroButtons(Predicate<int> legal, Action<int> select, bool deepStudy = false)
        {
            List<int> heroes = draft.Roster.FindAll(legal);
            float left = 960f - (heroes.Count - 1) * 160f - 148;
            var panel = popup;
            for (int i = 0; i < heroes.Count; i++)
            {
                int hero = heroes[i];
                var b = ui.Button(panel, "", left + 320f * i, 352, 296, 446, () =>
                {
                    if (popup == panel) select(hero);
                }, Color.clear);
                b.Rect.name = "军议武将_" + hero;
                Rc8Frame(b.Background);
                if (!ReduceFlash) UiCardHover.Attach(b.Rect.gameObject, 8f, 1.018f);
                int route = draft.Awaken[hero];
                var stats = draft.V2.Heroes[hero];
                BustPortrait(b.Rect, hero, route, 54, 32, 188);
                BattleTypography.HeroTitle(Type(b.Rect, EndlessRoster.Get(hero).Name, 16, 230, 264, 60, 36, gold), 36);
                Type(b.Rect, EndlessV2Defs.SpecialtyTag(hero), 16, 287, 264, 44, 24, PaleJade);
                Line(b.Rect, 46, 341, 204, 1.5f, Bronze);
                string info = deepStudy ? Rc7DeepStudyText[hero, route - 1] :
                    mode == Rc7CaptainMode ? "已购个人牌 " + stats.Rc7PaidCards + " 张" :
                    route > 0 ? "已觉醒" : "已学 " + stats.BasicCount + "/3 招";
                Type(b.Rect, info, 14, 350, 268, 70, 23, silk);
            }
        }

        private void Rc8Frame(Image frame)
        {
            frame.sprite = ui.LoadSprite(UiSkin.FrameDark9Slice);
            frame.type = Image.Type.Sliced;
            frame.color = Color.white;
            GuijinTheme.LinePanel(ui, frame, GuijinTheme.Ink);
        }

        private void Rc7UpgradeOption(int index, string title, string art, string tag, string description, Action select)
        {
            int wave = Session.Rc7DecisionWave;
            int count = wave == 18 ? 2 : wave != 42 ? 3 : draft.Roster.Exists(h => draft.Awaken[h] > 0) ? 2 : 1;
            float center = 960 + (count == 1 ? 0 : index - (count - 1) * .5f) * 504;
            var panel = popup;
            var b = ui.Button(panel, "", center - 230, 308, 460, 520, () =>
            {
                if (mode == Rc7DecisionMode && popup == panel) select();
            }, Color.clear);
            b.Rect.name = "军议战术_" + index;
            if (!ReduceFlash) UiCardHover.Attach(b.Rect.gameObject, 8f, 1.018f);
            Rc8Frame(b.Background);
            var wash = ui.Picture(b.Rect, IsGuijin ? "Game/Guijin/Lakeside" : "Game/UiSkin/cover_mountain_wash", 14, 264, 432, 242);
            wash.preserveAspect = false;
            wash.color = new Color(.42f, .61f, .53f, .25f);
            string path = art.Length == 2 ? UiSkin.EndlessSkillArtRoot + "skill_art_" + art : UiSkin.CommercialRoot + art;
            var picture = ui.Picture(b.Rect, path, 230, 136, 330, 220);
            if (IsGuijin)
            {
                // 军令与对应战斗意象保持一致。
                int spirit = art == "07" ? 5 : art == "01" ? 7 : art == "05" ? 10 :
                    art == "08" ? 9 : art == "02" ? 11 : art == "03" ? 0 : art == "emblem_branch_synergy" ? 2 : 4;
                picture.sprite = LoadV2SignatureSprite(spirit, 2);
            }
            Pivot(picture.rectTransform);
            picture.name = "军议插画";
            Line(b.Rect, 65, 249, 330, 2, Bronze);
            var titleLabel = Type(b.Rect, title, 16, 258, 428, 60, 39, gold);
            BattleTypography.HeroTitle(titleLabel, 39, false);
            Type(b.Rect, tag, 16, 319, 428, 44, 25, PaleJade);
            Type(b.Rect, description, 24, 363, 412, 130, 28, silk);
            if (wave >= 48 && Session.Rc7Tactic == index + 1)
            {
                ui.Box(b.Rect, "战术印底", 18, 20, 106, 40, UiFactory.Hex("85351F"));
                Type(b.Rect, "生效中", 18, 20, 106, 40, 23, silk);
            }
        }

        private void Rc7DecisionPanel()
        {
            int wave = Session.Rc7DecisionWave;
            InkHeading(wave == 0 ? "深 修" : "第 " + wave + " 波 · 战 术 军 议", 104);
            Type(popup, wave == 0 ? "选择一位已觉醒武将" : "免费选择 · 不占研习槽", 480, 235, 960, 62, 29, silk);
            if (HasOrdersUI && wave > 0)
            {
                string councilInfo = BuildRc11CouncilSummary(wave);
                if (!string.IsNullOrEmpty(councilInfo))
                    Type(popup, councilInfo, 180, 274, 1560, 32, 20, PaleJade);
            }
            int awakened = draft.Roster.FindAll(h => draft.Awaken[h] > 0).Count;
            if (rc7DecisionPick == 1 && (wave == 18 || wave == 0 || wave == 42))
            {
                Rc7HeroButtons(h => draft.Awaken[h] > 0, h => FinishRc7Decision(1, h), wave != 42);
                Button(popup, "返回选择", 760, 870, 400, 92, () =>
                { rc7DecisionPick = -1; Show(wave == 0 ? 2 : Rc7DecisionMode); });
                return;
            }
            if (wave == 18)
            {
                if (rc7DecisionPick == 2)
                {
                    Rc7HeroButtons(h => Session.Rc7CanTeach(h) && h != rc7PracticeFirst, h =>
                    {
                        if (rc7PracticeFirst >= 0) FinishRc7Decision(2, rc7PracticeFirst, h);
                        else if (draft.Roster.FindAll(Session.Rc7CanTeach).Count == 1) FinishRc7Decision(2, h);
                        else { rc7PracticeFirst = h; Show(Rc7DecisionMode); }
                    });
                    if (rc7PracticeFirst >= 0)
                        Type(popup, "已选 " + EndlessRoster.Get(rc7PracticeFirst).Name + " · 再选一位", 480, 294, 960, 50, 28, gold);
                    Button(popup, "返回选择", 760, 870, 400, 92, ResetRc7Decision);
                }
                else
                {
                    Rc7UpgradeOption(0, awakened == 0 ? "暂存深修" : "深修", "08", "觉醒进阶", awakened == 0 ? "保留一次深修机会\n武将觉醒后可用" : "选择一名已觉醒武将\n强化当前觉醒路线", () =>
                    {
                        if (awakened == 0) FinishRc7Decision(1);
                        else { rc7DecisionPick = 1; Show(Rc7DecisionMode); }
                    });
                    Rc7UpgradeOption(1, "合练", "02", "双将研习", "两位武将各学一招\n空位换免费重抽", () =>
                    {
                        if (!draft.Roster.Exists(Session.Rc7CanTeach)) FinishRc7Decision(2);
                        else { rc7DecisionPick = 2; Show(Rc7DecisionMode); }
                    });
                }
            }
            else if (wave == 42)
            {
                if (awakened > 0) Rc7UpgradeOption(0, "独当一面", "03", "单将追击", "指定一将每两次自然大招\n追加 35% 伤害残影", () =>
                { rc7DecisionPick = 1; Show(Rc7DecisionMode); });
                if (awakened > 0 && draft.Roster.Count >= 3)
                    Rc7UpgradeOption(1, "众志成城", "emblem_branch_synergy", "协同齐射", "三将各自出手后齐射\n每人 45% 伤害 · 冷却 4 秒", () => FinishRc7Decision(2));
                else Rc7UpgradeOption(1, "全军提速", "node_doc_syn_combo_cd", "攻速提升", "全队攻速增加 8%", () => FinishRc7Decision(3));
            }
            else
            {
                Rc7UpgradeOption(0, "追击令", "07", "击杀追击", "击杀后向前补一击\n造成 60% 伤害\n冷却 3 秒", () => FinishRc7Decision(1));
                Rc7UpgradeOption(1, "破阵令", "01", "击破护盾", "主动攻击对护盾的\n伤害提高 35%\n不增加对生命的伤害", () => FinishRc7Decision(2));
                Rc7UpgradeOption(2, "寒锋令", "05", "控制增伤", "减速或冻结期间\n小兵受到伤害 +12%\n敌将受到伤害 +6%", () => FinishRc7Decision(3));
                if (wave >= 48) Button(popup, "保留当前战术", 760, 870, 400, 92, () => FinishRc7Decision(0));
            }
        }

        private void ResetRc7Decision()
        {
            rc7DecisionPick = rc7PracticeFirst = -1;
            Show(Rc7DecisionMode);
        }

        private void FinishRc7Decision(int option, int hero = -1, int second = -1)
        {
            if (!Session.ChooseRc7Upgrade(option, hero, second)) { GameAudio.Reject(); return; }
            rc7DecisionPick = rc7PracticeFirst = -1;
            PersistCheckpoint();
            Show(draft.Pending >= 0 ? 3 : 0);
        }

        private static string Rc7SupportIcon(string id)
        {
            switch (id)
            {
                case "healer": return "✚";
                case "war_drummer": return "鼓";
                case "talisman_adept": return "符";
                case "standard_bearer": return "旗";
                default: return "◆";
            }
        }

        // 只接受战场内的短按。接触武将后继续保留长按查阅，不额外覆盖透明按钮。
        private Vector2 rc8Press;
        private float rc8PressTime;
        private int rc8Pointer = -1;

        private void ReadRc8Tap()
        {
            Vector2 screen;
            bool began, ended;
            int pointer;
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (Input.touchCount > 1 || touch.phase == TouchPhase.Canceled) { rc8Pointer = -1; return; }
                screen = touch.position;
                pointer = touch.fingerId;
                began = touch.phase == TouchPhase.Began;
                ended = touch.phase == TouchPhase.Ended;
            }
            else
            {
                screen = Input.mousePosition;
                pointer = -2;
                began = Input.GetMouseButtonDown(0);
                ended = Input.GetMouseButtonUp(0);
                if (!began && !ended && !Input.GetMouseButton(0)) { rc8Pointer = -1; return; }
            }
            if (!began && rc8Pointer != pointer) return;
            Point2 p;
            if (!TryScreenFocus(screen, out p)) { rc8Pointer = -1; return; }
            Vector2 at = Spot(p);
            if (began)
            {
                rc8Press = at;
                rc8Pointer = pointer;
                rc8PressTime = Time.unscaledTime;
            }
            if ((at - rc8Press).sqrMagnitude > 32f * 32f || Time.unscaledTime - rc8PressTime >= .28f)
            { rc8Pointer = -1; return; }
            if (!ended) return;
            rc8Pointer = -1;
            TryRc8Focus(at);
        }

        private bool TryRc8Focus(Vector2 at)
        {
            if (!IsV2 || appSuspended || mode != 0 || Session.State != BattleState.Running ||
                (inspection && inspection.gameObject.activeSelf)) return false;
            int candidate = 0;
            float best = float.PositiveInfinity;
            foreach (var pair in troops)
            {
                Troop t = pair.Value;
                EnemyUnit e = t.Unit;
                bool boss = e.Definition.IsBoss;
                if (e.Health <= 0 || e.Progress >= 1 || (!boss && !EndlessV2Enemies.IsSupport(e.Definition.Id))) continue;
                Vector2 foot = t.Root.anchoredPosition + view.anchoredPosition;
                foot.y = -foot.y;
                Vector2 label = boss ? t.Warn.rectTransform.anchoredPosition : Vector2.zero;
                Vector2 bar = boss ? new Vector2(label.x + BossNameWidth * .5f, -label.y + BossPlateHeight * .5f)
                    : foot - Vector2.up * t.Scale * .82f;
                Vector2 delta = at - bar;
                float score;
                if (Mathf.Abs(delta.x) <= (boss ? BossNameWidth * .5f - 2 : 30) && Mathf.Abs(delta.y) <= (boss ? BossPlateHeight * .5f : 12))
                    score = delta.sqrMagnitude;
                else
                {
                    // 两将交叠时先判分离后的血条；点兵身按中心距离，完全重叠优先后绘制目标。
                    delta = at - (foot - Vector2.up * t.Scale * .37f);
                    if (Mathf.Abs(delta.x) > t.Scale * .36f || Mathf.Abs(delta.y) > t.Scale * .42f) continue;
                    score = 10000f + delta.sqrMagnitude;
                }
                if (score > best || (score == best && candidate != 0 &&
                    t.Root.GetSiblingIndex() <= troops[candidate].Root.GetSiblingIndex())) continue;
                best = score;
                candidate = e.Id;
            }
            if (candidate == 0 || !Session.SetRc7FocusEnemy(candidate)) return false;
            telemetryManualFocusCount++;
            if (Session.Rc7FocusEnemyId == candidate) GameAudio.PlayGuijinFocus();
            else GameAudio.Button();
            return true;
        }

        private void UpdateRc8EnemyMarks()
        {
            Troop focus;
            if (troops.TryGetValue(Session.Rc7FocusEnemyId, out focus) && focus.Unit.Health > 0 && focus.Unit.Progress < 1)
            {
                bool counterWindow = Session.IsRc9FocusCounterWindow(focus.Unit);
                rc8FocusRing.enabled = true;
                rc8FocusRing.color = counterWindow ? UiFactory.Hex("FFD35A") : UiFactory.Hex("FF573C");
                rc8FocusRing.rectTransform.anchoredPosition = focus.Root.anchoredPosition;
                rc8FocusRing.rectTransform.sizeDelta = focus.Unit.Definition.IsBoss ? new Vector2(184, 62) : new Vector2(100, 36);
                if (rc9FocusLabel != null)
                {
                    rc9FocusLabel.enabled = IsV2;
                    if (rc9FocusLabel.enabled)
                    {
                        rc9FocusLabel.text = counterWindow ? "集火破招 +32%" : "全军集火 +18%";
                        rc9FocusLabel.color = counterWindow ? UiFactory.Hex("FFE27A") : UiFactory.Hex("FFB09E");
                        Vector2 foot = focus.Root.anchoredPosition;
                        rc9FocusLabel.rectTransform.anchoredPosition = new Vector2(foot.x, foot.y + (focus.Unit.Definition.IsBoss ? 128f : 74f));
                    }
                }
            }
            else
            {
                rc8FocusRing.enabled = false;
                if (rc9FocusLabel != null) rc9FocusLabel.enabled = false;
            }
            for (int i = 0; i < rc8Warnings.Length; i++)
            {
                Text label = rc8Warnings[i];
                label.enabled = false;
                if (i >= rc7Threats.Count) continue;
                EnemyUnit e = rc7Threats[i];
                Troop t;
                if (!e.Definition.IsBoss || e.WarningUntil <= Session.Time || e.Progress >= 1 ||
                    !troops.TryGetValue(e.Id, out t)) continue;
                label.enabled = true;
                label.alignment = t.WarningAbove ? TextAnchor.LowerCenter : TextAnchor.UpperCenter;
                label.rectTransform.anchoredPosition = t.Warn.rectTransform.anchoredPosition
                    + new Vector2(0, t.WarningAbove ? BossWarningHeight : -BossPlateHeight);
                label.text = e.Rc7SkillName + " " + (e.WarningUntil - Session.Time).ToString("0.0") + "秒";
                if (e.Definition.Id == "boss_dong_zhuo") label.text += "\n回血 " + e.Rc7HealStacks * 2 + "%";
            }
        }

        private void BuildRc7Readouts()
        {
            rc7Readouts = ui.Rect(hud, "战场军情", 0, 0, 1920, 1080);
            rc7Alert = Type(rc7Readouts, "", 710, 774, 500, 48, 29, UiFactory.Hex("FFBD80"));
            rc7Alert.enabled = false;
            InkShadow(rc7Alert);
            rc8CastleUntil = 0;
            rc8CastleNotice = Type(rc7Readouts, "", 1470, 786, 400, 62, 34, gold);
            rc8CastleNotice.enabled = false;
            InkShadow(rc8CastleNotice);
            rc8FocusRing = ui.Circle(army, "集火标记", 0, 0, 174, 44, UiFactory.Hex("FF573C"), true);
            Sprite ring = ui.LoadSprite(UiSkin.NodeGlowRing);
            if (ring != null) rc8FocusRing.sprite = ring;
            rc8FocusRing.preserveAspect = false;
            Pivot(rc8FocusRing.rectTransform);
            var rim = rc8FocusRing.gameObject.AddComponent<Outline>();
            rim.effectColor = UiFactory.Hex("FFBA45");
            rim.effectDistance = new Vector2(1.8f, 1.6f);
            rc8FocusRing.enabled = false;
            rc9FocusLabel = Type(rc7Readouts, "", 0, 0, 210, 32, 22, UiFactory.Hex("FFB09E"), TextAnchor.MiddleCenter);
            rc9FocusLabel.raycastTarget = false;
            rc9FocusLabel.enabled = false;
            InkShadow(rc9FocusLabel);
            for (int i = 0; i < rc8Warnings.Length; i++)
            {
                var warning = Type(rc7Readouts, "", 0, 0, BossNameWidth, BossWarningHeight, 22, UiFactory.Hex("FFD37F"), TextAnchor.UpperCenter);
                warning.enabled = false;
                InkShadow(warning);
                rc8Warnings[i] = warning;
            }
            for (int i = 0; i < rc7Marks.Length; i++)
            {
                rc7Marks[i] = Type(rc7Readouts, "", 0, 0, 170, 32, 22, i < 2 ? UiFactory.Hex("FF9071") : PaleJade);
                InkShadow(rc7Marks[i]);
                rc7LinkLines[i] = ui.Box(rc7Readouts, "军情连线", 0, 0, 0, 2, new Color(.94f, .73f, .38f, .69f), false);
            }
            for (int i = 0; i < rc7RouteArrows.Length; i++)
            {
                rc7RouteArrows[i] = Type(rc7Readouts, "»", 0, 0, 58, 54, 44, UiFactory.Hex("FFC17A"));
                Pivot(rc7RouteArrows[i].rectTransform);
                InkShadow(rc7RouteArrows[i]);
                rc7CastleIcons[i] = ui.Picture(rc7Readouts, UiSkin.IconCastlePath, 0, 0, 29, 29);
                rc7CastleIcons[i].color = UiFactory.Hex("FFAB79");
                rc7CastleIcons[i].raycastTarget = false;
            }
            rc7LevyRing = ui.Circle(field, "暴敛范围", 0, 0, 320, 320, new Color(.82f, .33f, .92f, .82f), true);
            Pivot(rc7LevyRing.rectTransform);
            rc7LevyRing.enabled = false;
        }

        private void UpdateRc7Readouts()
        {
            if (!IsV2) { if (rc7Readouts) rc7Readouts.gameObject.SetActive(false); return; }
            if (!rc7Readouts) BuildRc7Readouts();
            rc7Readouts.gameObject.SetActive(mode == 0);
            Session.GetRc7Threats(rc7Threats);
            UpdateRc8EnemyMarks();
            rc8CastleNotice.enabled = playTime < rc8CastleUntil;
            rc7Alert.enabled = playTime < rc7AlertUntil;
            rc7Support.Clear();
            rc7Urgent.Clear();
            foreach (EnemyUnit e in Session.Enemies)
            {
                if (e.Health <= 0 || e.Progress >= 1f) continue;
                if (EndlessV2Enemies.IsSupport(e.Definition.Id)) rc7Support.Add(e);
                if (e.Progress >= .86f) rc7Urgent.Add(e);
            }
            rc7Support.Sort((a, b) => Session.GetRc7ThreatCountdown(a).CompareTo(Session.GetRc7ThreatCountdown(b)));
            rc7Urgent.Sort((a, b) =>
            {
                int loss = b.Definition.CastleDamage.CompareTo(a.Definition.CastleDamage);
                return loss == 0 ? b.Progress.CompareTo(a.Progress) : loss;
            });
            for (int i = 0; i < rc7Marks.Length; i++)
            {
                EnemyUnit e = i < 2 ? (i < rc7Urgent.Count ? rc7Urgent[i] : null) : (i - 2 < rc7Support.Count ? rc7Support[i - 2] : null);
                rc7Marks[i].enabled = e != null;
                bool siege = e != null && i < 2 && e.Definition.Id == "siege_mauler" &&
                    (Session.Rc8LastStandWave == 0 || Session.Rc8LastStandWave != Session.CurrentWave);
                if (i < 2) rc7CastleIcons[i].enabled = siege;
                if (e == null) continue;
                Vector2 at = Spot(e.Position);
                float top = Mathf.Clamp(at.y + (i < 2 ? 34 : -77) + e.V2LaneOffset, 110, 879);
                // 临城和支援图标避开已分离的将名与血槽。
                foreach (var threat in rc7Threats)
                {
                    Troop boss;
                    if (!threat.Definition.IsBoss || !troops.TryGetValue(threat.Id, out boss)) continue;
                    Vector2 plate = boss.Warn.rectTransform.anchoredPosition;
                    bool above = boss.WarningAbove && threat.WarningUntil > Session.Time;
                    float start = -plate.y - (above ? BossWarningHeight : 0);
                    float end = -plate.y + (above ? BossPlateHeight : BossBlockHeight);
                    if (Mathf.Abs(plate.x + 88 - at.x) < 148 && top + 32 > start && top < end)
                        top = above ? end + 6 : Mathf.Max(110, start - 42);
                }
                Position(rc7Marks[i].rectTransform, new Vector2(Mathf.Clamp(at.x - 85, 18, 1732), top));
                rc7Marks[i].text = i >= 2 ? Rc7SupportIcon(e.Definition.Id) :
                    siege ? "−4" : e.Definition.Id.Contains("cavalry") ? "»» 快骑" : "▲ 临城";
                if (siege) rc7CastleIcons[i].rectTransform.anchoredPosition = rc7Marks[i].rectTransform.anchoredPosition + new Vector2(37, 0);
            }
            UpdateRc7GroundWarnings();
            UpdateRc7Links();
        }

        private void UpdateRc7GroundWarnings()
        {
            EnemyUnit levy = rc7Threats.Find(e => e.Definition.Id == "boss_dong_zhuo" && e.WarningUntil > Session.Time);
            rc7LevyRing.enabled = levy != null;
            if (levy != null) Position(rc7LevyRing.rectTransform, Spot(levy.Position));

            EnemyUnit rush = rc7Threats.Find(e => (e.Definition.Id == "boss_zhang_liao" || e.Definition.Id == "boss_guan_yu") &&
                e.WarningUntil > Session.Time);
            for (int i = 0; i < rc7RouteArrows.Length; i++)
            {
                var arrow = rc7RouteArrows[i];
                arrow.enabled = rush != null;
                if (rush == null) continue;
                float along = BattleSession.RouteDistanceOf(rush) + (i == 0 ? 70f : 154f);
                Vector2 a = Spot(Session.SoldierPositionAt(rush, along - 14f));
                Vector2 b = Spot(Session.SoldierPositionAt(rush, along + 14f));
                Position(arrow.rectTransform, (a + b) * .5f);
                arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Angle(a, b));
            }
        }

        private void UpdateRc7Links()
        {
            for (int i = 0; i < rc7LinkLines.Length; i++)
            {
                var line = rc7LinkLines[i];
                bool visible = rc7LastLink != null && rc7LastLink.RelatedPositions != null && i < rc7LastLink.RelatedPositions.Length &&
                    playTime < rc7LinksUntil;
                line.enabled = visible;
                if (!visible) continue;
                Vector2 from = Spot(rc7LastLink.Position), to = Spot(rc7LastLink.RelatedPositions[i]);
                Vector2 delta = to - from;
                Position(line.rectTransform, from);
                line.rectTransform.sizeDelta = new Vector2(delta.magnitude, 2f);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
        }

        private void HandleRc7Event(BattleEvent ev)
        {
            if (rc7Readouts == null) BuildRc7Readouts();
            if (ev.Kind == "rc8_last_stand" || ev.Kind == "rc8_repair")
            {
                bool repaired = ev.Kind == "rc8_repair";
                rc8CastleNotice.text = repaired && playTime < rc8CastleUntil ? "背水一战  " + ev.CalloutText : ev.CalloutText;
                rc8CastleNotice.color = repaired ? PaleJade : gold;
                rc8CastleUntil = playTime + 1.8f;
                return;
            }
            if (ev.RelatedPositions != null && (ev.Kind == "rc7_support" || ev.Kind == "rc7_warning" || ev.Kind == "rc7_cast"))
            {
                rc7LastLink = ev;
                rc7LinksUntil = playTime + (ev.Kind == "rc7_warning" ? ev.Amount : .65f);
            }
            string text = ev.Kind == "rc7_interrupt" ? "打断 · " + ev.Text : ev.Kind == "rc7_shield_break" ? "破盾" :
                ev.Kind == "rc7_stage" ? ev.Text : "";
            if (string.IsNullOrEmpty(text)) return;
            rc7Alert.text = text;
            rc7AlertUntil = playTime + 1.4f;
        }
    }
}
