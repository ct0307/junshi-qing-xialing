using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 沙盘会战首局可跳过 3 步引导、军师指南速查弹窗与名将/支援兵详情浮窗。
    public sealed class PvpGuideOverlay
    {
        private const string GuidePrefKey = "Junshi_PvpCampaignGuideSeen";

        public static bool SuppressPersistence;
        private static bool sessionGuideSeen;

        private readonly string[] campaignSteps;

        private static readonly Dictionary<string, string> HeroFlavorLines = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "guan_yu", "许过的诺要有人守到底。" },
            { "zhao_yun", "窄道也要留一线生路。" },
            { "zhang_fei", "怕后队听不清退路。" },
            { "huang_zhong", "最怕众人只盯着远处主旗。" },
            { "zhuge_liang", "想让孩子也认得过桥的信号。" },
            { "ma_chao", "恨追骑踏进逃难的车队。" },
            { "zhou_yu", "知道火起容易，收火难。" },
            { "lu_xun", "总要看清最后一处火星。" },
            { "lv_meng", "怕伏兵惊了来接人的小船。" },
            { "cao_cao", "要知道绕城要付多少代价。" },
            { "sima_yi", "要看计谋失灵时的后招。" },
            { "zhang_liao", "想给石七的车队多争片刻。" },
            { "diao_chan", "留意守门人刻意避开的话。" },
            { "hua_tuo", "知道收兵后才最缺帮手。" },
            { "lu_su", "借来的民船得有钱修补。" },
            { "lv_bu", "要亲眼看看有人肯等多久。" },
            { "zhang_jiao", "认得每口粥锅的分量。" },
            { "guo_jia", "爱留一手让敌人自己入局。" }
        };

        private readonly UiFactory ui;
        private readonly RectTransform root;
        private readonly PvpGuijinArt art;
        private readonly Action onClickSfx;

        private RectTransform prepTipRoot;
        private Text prepTipHeader;
        private Text prepTipBody;
        private UiButton prepTipNextBtn;
        private int prepTipStep;

        private RectTransform manualRoot;

        private RectTransform inspectorRoot;
        private Image inspectorPortrait;
        private Text inspectorName;
        private Text inspectorSub;
        private Text inspectorStats;
        private Text inspectorSkill;
        private Text inspectorQuote;

        public bool IsPrepTipVisible { get { return prepTipRoot != null && prepTipRoot.gameObject.activeSelf; } }
        public bool IsManualOpen { get { return manualRoot != null && manualRoot.gameObject.activeSelf; } }
        public bool IsInspectorOpen { get { return inspectorRoot != null && inspectorRoot.gameObject.activeSelf; } }

        public PvpGuideOverlay(UiFactory ui, RectTransform root, PvpGuijinArt art, Action onClickSfx = null)
        {
            this.ui = ui;
            this.root = root;
            this.art = art;
            this.onClickSfx = onClickSfx;
            campaignSteps = new[]
            {
                "① 出征争隘　先点底栏兵牌，再点中军要隘、北粮仓或南渡口，派名将抢占先机。",
                "② 两步下令　选中名将后，点要隘进军，点敌后小道劫粮，点林隘设伏。斥候逼近时" +
                    (ui.TouchHints ? "点「暴起」截杀。" : "按 V 暴起截杀。"),
                "③ 粮道与节奏　金线表示粮道畅通，红色虚线表示断粮。" +
                    (ui.TouchHints ? "点右下角绝计瞄准，单人可点右上角暂停下令。" : "按 Q 瞄准绝计，单人可按 Space 暂停下令。")
            };

            BuildPrepTipBar();
            BuildManualModal();
            BuildInspectorPopover();
        }

        public static void ResetSessionGuideFlags()
        {
            sessionGuideSeen = false;
        }

        public void ShowPrepGuideIfFirstTime()
        {
            bool seen = SuppressPersistence ? sessionGuideSeen : PlayerPrefs.GetInt(GuidePrefKey, 0) == 1;
            if (seen)
            {
                HidePrepGuide();
                return;
            }
            prepTipStep = 0;
            RefreshPrepTip();
            if (prepTipRoot != null)
            {
                prepTipRoot.SetAsLastSibling();
                prepTipRoot.gameObject.SetActive(true);
            }
        }

        public void HidePrepGuide()
        {
            if (prepTipRoot != null) prepTipRoot.gameObject.SetActive(false);
        }

        public void ShowManual()
        {
            HideInspector();
            if (onClickSfx != null) onClickSfx();
            if (manualRoot != null)
            {
                manualRoot.SetAsLastSibling();
                manualRoot.gameObject.SetActive(true);
            }
        }

        public void HideManual()
        {
            if (onClickSfx != null) onClickSfx();
            if (manualRoot != null) manualRoot.gameObject.SetActive(false);
        }

        public void ShowHeroInspector(HeroDefinition hero, CampaignSquadDto live = null, bool showTalent = false)
        {
            if (hero == null || inspectorRoot == null) return;
            if (onClickSfx != null) onClickSfx();

            CampaignHeroProfile prof = PvpCampaignHeroCatalog.BuildProfile(hero);
            Sprite face = art != null ? art.GetHeroFace(hero.Id) : null;
            inspectorPortrait.sprite = face ?? ui.LoadSprite(UiFactory.PortraitPath(hero.Id));
            inspectorPortrait.color = Color.white;

            string liveTag = live != null ? (" · " + FormatSquadState(live.State)) : "";
            inspectorName.text = hero.Name + liveTag;
            inspectorSub.text = FactionName(hero.Faction) + " · " + PvpCampaignHeroCatalog.ClassDisplayName(prof.Class) + " · 出征 " + prof.DeployCost + " 粮";

            if (live != null && live.State != SquadState.InCamp)
            {
                inspectorStats.text = "兵力 " + Mathf.RoundToInt(live.Health) + "/" + Mathf.RoundToInt(live.MaxHealth)
                    + " · 士气 " + Mathf.RoundToInt(live.Morale)
                    + " · 伤害 " + Mathf.RoundToInt(live.DamageDealt)
                    + " · 击溃 " + live.RoutsCaused;
            }
            else
            {
                inspectorStats.text = "兵力 " + Mathf.RoundToInt(prof.MaxHealth)
                    + " · 攻 " + Mathf.RoundToInt(prof.AttackDamage)
                    + " · 移速 " + Mathf.RoundToInt(prof.MoveSpeed)
                    + " · 射程 " + Mathf.RoundToInt(prof.AttackRange);
            }

            inspectorSkill.text = "【部曲特性】" + prof.TraitSummary + "\n【战法冷却】" + prof.SkillCooldown.ToString("0.0") + "s（倍率 " + prof.SkillDamageMultiplier.ToString("0.00") + "×）";
            string quote;
            if (!HeroFlavorLines.TryGetValue(hero.Id, out quote))
                quote = "归津灯火长明，阵前寸土不让。";
            inspectorQuote.text = "「" + quote + "」";
            var talent = showTalent ? BowangTalent.Find(hero.Id) : null;
            if (talent != null)
            {
                inspectorSkill.text += "\n【博望演练专属 · " + talent.Name + "】";
                inspectorQuote.text = talent.Rule;
            }

            inspectorRoot.SetAsLastSibling();
            inspectorRoot.gameObject.SetActive(true);
        }

        public void ShowAuxInspector(CampaignAuxUnitDef aux)
        {
            if (aux == null || inspectorRoot == null) return;
            if (onClickSfx != null) onClickSfx();

            Sprite pic = art != null ? art.GetArtifact(aux.Kind == "scout" ? "war_drum" : (aux.Kind == "decoy" ? "formation_flags" : "tiger_tally")) : null;
            inspectorPortrait.sprite = pic;
            inspectorPortrait.color = pic != null ? Color.white : new Color(0.25f, 0.35f, 0.40f, 1f);

            inspectorName.text = aux.Name;
            inspectorSub.text = "支援兵种 · " + aux.FoodCost + " 粮 · 冷却 " + Mathf.RoundToInt(aux.CooldownSeconds) + "s" + (aux.UnlockAct >= 2 ? "（第二幕解锁）" : "");
            inspectorStats.text = "兵力 " + Mathf.RoundToInt(aux.MaxHealth) + " · 移速 " + Mathf.RoundToInt(aux.MoveSpeed) + " · 视野 " + Mathf.RoundToInt(aux.VisionRadius) + "px";
            inspectorSkill.text = aux.Kind == "scout"
                ? "【定位】340px 广域探雾，185px（赤壁南湾 155px）强制照破敌方伏兵，秒破疑兵虚旗。"
                : (aux.Kind == "decoy"
                    ? "【定位】在敌方侦知带伪装为满编主力尘烟（明视野亦脱敏），调虎离山或诱敌施放绝计。"
                    : "【定位】高血量护粮冲车，对大营造成 2.2× 攻城伤害，第三幕破营主力！");
            inspectorQuote.text = "「奇正相生，虚实相济。」";

            inspectorRoot.SetAsLastSibling();
            inspectorRoot.gameObject.SetActive(true);
        }

        public void HideInspector()
        {
            if (inspectorRoot != null) inspectorRoot.gameObject.SetActive(false);
        }

        private void BuildPrepTipBar()
        {
            prepTipRoot = ui.Rect(root, "PvP_首局引导浮签", 430, 728, 1060, 78);
            Image bg = ui.Box(prepTipRoot, "引导墨底", 0, 0, 1060, 78, new Color(0.04f, 0.10f, 0.14f, 0.95f), true);
            ui.Border(bg, InkWash.Gold, 1.8f);
            ui.Box(prepTipRoot, "引导金条", 0, 0, 8, 78, InkWash.Gold, false);

            prepTipHeader = AppTheme.Title(ui, prepTipRoot, "", 24, 5, 760, 24, 17, InkWash.Gold);
            prepTipBody = AppTheme.Label(ui, prepTipRoot, "", 24, 30, 790, 44, 16, InkWash.Silk, TextAnchor.MiddleLeft);

            prepTipNextBtn = AppTheme.Button(ui, prepTipRoot, "下一步", 826, 15, 108, 48, () =>
            {
                if (onClickSfx != null) onClickSfx();
                if (prepTipStep + 1 < campaignSteps.Length)
                {
                    prepTipStep++;
                    RefreshPrepTip();
                }
                else
                {
                    MarkGuideSeen();
                    HidePrepGuide();
                }
            }, BattlePalette.Jade, 18);
            prepTipNextBtn.Rect.name = "PvP_引导下一步";
            prepTipNextBtn.Label.color = InkWash.Silk;

            UiButton skipBtn = AppTheme.Button(ui, prepTipRoot, "跳过", 944, 15, 96, 48, () =>
            {
                if (onClickSfx != null) onClickSfx();
                MarkGuideSeen();
                HidePrepGuide();
            }, InkWash.Ink, 18);
            skipBtn.Rect.name = "PvP_引导跳过";
            skipBtn.Label.color = UiFactory.Hex("C8D6DA");

            prepTipRoot.gameObject.SetActive(false);
        }

        private void RefreshPrepTip()
        {
            if (prepTipHeader != null)
                prepTipHeader.text = "军师急训 · 沙盘会战（" + (prepTipStep + 1) + "/3）";
            if (prepTipBody != null)
                prepTipBody.text = campaignSteps[Mathf.Clamp(prepTipStep, 0, campaignSteps.Length - 1)];
            if (prepTipNextBtn != null)
                prepTipNextBtn.Label.text = prepTipStep == campaignSteps.Length - 1 ? "知道了" : "下一步";
        }

        private void MarkGuideSeen()
        {
            if (SuppressPersistence) sessionGuideSeen = true;
            else
            {
                PlayerPrefs.SetInt(GuidePrefKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void BuildManualModal()
        {
            manualRoot = ui.Rect(root, "PvP_演武指南弹窗", 0, 0, 1920, 1080);
            Image dim = ui.Box(manualRoot, "指南遮罩", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.08f, 0.84f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;

            RectTransform modal = UiSkin.OrnatePanel(ui, manualRoot, "指南主卡", 210, 96, 1500, 888, false, 2.2f, true);
            AppTheme.Title(ui, modal, "沙盘会战 · 军师对弈速查指南", 48, 30, 1180, 46, 34, InkWash.Gold);
            ui.Box(modal, "指南顶线", 44, 88, 1412, 2, new Color(0.78f, 0.64f, 0.38f, 0.50f), false);

            string leftText =
                "【胜负与三幕节奏（8～12 分钟）】\n" +
                "• 任一方大营营防（1000）归零或全军军心（1000）归零即分胜负；12:00 按 军心 > 营防 > 要隘数 裁决。\n" +
                "• 第一幕（0:00~3:00）前哨争隘；第二幕（3:00~7:30）解锁 Lv2 箭塔升级、护粮冲车与 2:00 起运粮车；\n" +
                "• 第三幕（7:30~12:00）产粮 +35%、军心消耗 ×1.8、大营壁垒易伤升至 2.8×。\n\n" +
                "【实时粮道与断供反滚雪球】\n" +
                "• 暖金连线代表主道回连己方大营；绯红虚线即「粮道已断」，要隘停产粮草、断粮部曲每秒 -4 士气。\n" +
                "• 击毁敌方运粮车可夺 +65 粮草并重创敌全军军心 -25。\n\n" +
                (ui.TouchHints
                    ? "【触屏操作】\n" +
                      "• 点兵牌选将，再点目标下令。选中场上名将可点鸣金或暴起。\n" +
                      "• 绝计充满后点右下角瞄准，再点沙盘施放。单人可点右上角暂停或调速。"
                    : "【快捷键】\n" +
                      "• 1~6 选主力名将 ｜ Space 单人战术暂停下令 ｜ X 切 1×/1.5×/2×\n" +
                      "• Q 瞄准军师绝计 ｜ B 鸣金收兵 ｜ V 伏兵先手暴起");

            string rightText =
                "【名将交锋、阵前斗将与腹背受敌】\n" +
                "• 近战正面接战触发阵前斗将，斩退对手令全军获 6 秒扬威（+20 士气/+15% 移速）。\n" +
                "• 遭受两侧夹击或伏兵断后时触发「腹背受敌」（承伤 +25%、-7 士气/s、封锁鸣金）。\n" +
                "• 败退回营休整 28s（45% 粮草重整），主动鸣金不扣军心。\n\n" +
                "【三态迷雾、疑兵虚旗与伏兵双触发】\n" +
                "• 中距侦知带（480px）真主力与疑兵均呈相同尘烟；谋士 220px 或斥候可识破疑兵。\n" +
                "• 林隘伏兵绑定所属路段：敌主力进入 150px 自动断后（1.75× 伤 / -25 士气）；\n" +
                "• 斥候进入 250px 预警圈时" + (ui.TouchHints ? "点「暴起」" : "按 V 暴起") + "，240px 内必杀斥候！\n\n" +
                "【排位难度封顶（军功全额发放）】\n" +
                "• 初阵·曹仁≤200（中郎将）｜ 老练·张郃≤750（征虏将军）｜ 毒士·司马懿与好友联机无上限。";

            AppTheme.Label(ui, modal, leftText, 52, 114, 678, 668, 19, InkWash.Silk, TextAnchor.UpperLeft);
            ui.Box(modal, "指南中隔", 748, 114, 2, 660, new Color(0.78f, 0.64f, 0.38f, 0.32f), false);
            AppTheme.Label(ui, modal, rightText, 774, 114, 678, 668, 19, InkWash.Silk, TextAnchor.UpperLeft);

            UiButton closeBtn = AppTheme.Button(ui, modal, "合上兵书", 630, 804, 240, 56, HideManual, InkWash.Ink, 24);
            closeBtn.Rect.name = "PvP_指南关闭";
            closeBtn.Label.color = InkWash.Gold;
            manualRoot.gameObject.SetActive(false);
        }

        private void BuildInspectorPopover()
        {
            inspectorRoot = ui.Rect(root, "PvP_详情浮窗", 620, 290, 680, 310);
            Image bg = ui.Box(inspectorRoot, "详情墨底", 0, 0, 680, 310, new Color(0.03f, 0.08f, 0.12f, 0.96f), true);
            ui.Border(bg, InkWash.Gold, 2f);

            Image frame = ui.Box(inspectorRoot, "详情像框", 24, 24, 118, 118, new Color(0.07f, 0.14f, 0.19f, 1f), true);
            ui.Border(frame, BattlePalette.Copper, 1.4f);
            inspectorPortrait = ui.Box(frame.transform, "详情肖像", 4, 4, 110, 110, Color.white, false);
            inspectorPortrait.preserveAspect = true;

            inspectorName = AppTheme.Title(ui, inspectorRoot, "", 162, 22, 430, 36, 26, InkWash.Gold);
            inspectorSub = AppTheme.Label(ui, inspectorRoot, "", 162, 62, 480, 26, 17, UiFactory.Hex("9AECE0"));
            inspectorStats = AppTheme.Label(ui, inspectorRoot, "", 162, 96, 492, 34, 16, InkWash.Silk, TextAnchor.MiddleLeft);
            inspectorSkill = AppTheme.Label(ui, inspectorRoot, "", 24, 160, 632, 84, 17, InkWash.Silk, TextAnchor.UpperLeft);
            inspectorQuote = AppTheme.Label(ui, inspectorRoot, "", 24, 242, 632, 54, 16, UiFactory.Hex("E8C882"), TextAnchor.MiddleLeft);

            UiButton closeBtn = AppTheme.Button(ui, inspectorRoot, "×", 622, 16, 40, 40, HideInspector, InkWash.Ink, 22);
            closeBtn.Rect.name = "PvP_详情关闭";
            closeBtn.Label.color = InkWash.Gold;
            inspectorRoot.gameObject.SetActive(false);
        }

        private static string FactionName(string f)
        {
            if (f == "shu") return "蜀汉";
            if (f == "wei") return "曹魏";
            if (f == "wu") return "江东";
            return "群雄";
        }

        private static string FormatSquadState(SquadState st)
        {
            if (st == SquadState.InCamp) return "大营待命";
            if (st == SquadState.Marching) return "行军中";
            if (st == SquadState.Garrisoned) return "固守要隘";
            if (st == SquadState.Engaged) return "激战中";
            if (st == SquadState.AmbushPrep) return "潜伏中";
            if (st == SquadState.AmbushHidden) return "隐匿设伏";
            if (st == SquadState.Retreating) return "鸣金撤退";
            return "休整中";
        }
    }
}
