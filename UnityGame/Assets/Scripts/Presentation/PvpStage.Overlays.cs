using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class PvpStage
    {
        private RectTransform resultOverlay;
        private UiButton resultRematchBtn;

        private void HideOverlays()
        {
            if (resultOverlay != null)
            {
                SafeDestroy(resultOverlay.gameObject);
                resultOverlay = null;
                resultRematchBtn = null;
            }
        }

        private void ShowResultOverlay(CampaignMatchResult result)
        {
            HideOverlays();
            if (toastBg != null) toastBg.gameObject.SetActive(false);
            if (result == null) return;

            bool isDraw = result.Winner == PvpMatchWinner.Draw;
            bool localWon = IsLocalWinner(result);
            CampaignSideStats own = LocalSide == CampaignSide.West ? result.WestStats : result.EastStats;
            CampaignSideStats opp = LocalSide == CampaignSide.West ? result.EastStats : result.WestStats;

            resultOverlay = ui.Rect(root, "PvP_终局战报弹窗", 0, 0, 1920, 1080);
            Image dim = ui.Box(resultOverlay, "战报遮罩", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.08f, 0.84f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;

            RectTransform modal = UiSkin.OrnatePanel(ui, resultOverlay, "战报主卡", 180, 92, 1560, 896, false, 2.4f, true);

            // 顶部胜负标题
            string headline = localWon ? "沙盘大捷 · 军师胜局" : (isDraw ? "势均力敌 · 平局收官" : "折戟沉沙 · 整军再战");
            Color hColor = localWon ? InkWash.Gold : (isDraw ? UiFactory.Hex("9AECE0") : UiFactory.Hex("FF8A76"));
            int mins = Mathf.FloorToInt(result.DurationSeconds / 60f);
            int secs = Mathf.FloorToInt(result.DurationSeconds % 60f);
            AppTheme.Title(ui, modal, headline, 48, 28, 1464, 58, 42, hColor, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, modal, result.Reason + " ｜ 战役耗时 " + string.Format("{0:00}:{1:00}", mins, secs),
                48, 88, 1464, 30, 19, InkWash.Silk, TextAnchor.MiddleCenter);

            ui.Box(modal, "战报顶线", 44, 126, 1472, 2, new Color(0.78f, 0.64f, 0.38f, 0.50f), false);

            // 左区：本局柱石 MVP 归津大立绘
            Image mvpCard = ui.Box(modal, "MVP卡底", 52, 152, 420, 620, new Color(0.04f, 0.10f, 0.14f, 0.94f), true);
            mvpCard.sprite = GuijinTheme.Face(GuijinTheme.Finish.Ink);
            mvpCard.color = Color.white;
            string mvpId = own != null ? own.MvpHeroId : "";
            HeroDefinition mvpHero = !string.IsNullOrEmpty(mvpId) && database != null ? database.FindHero(mvpId) : null;
            AppTheme.Title(ui, mvpCard.transform, "本局柱石", 20, 15, 380, 38, 25, InkWash.Gold, TextAnchor.MiddleCenter);
            Sprite body = guijinArt != null ? guijinArt.GetHeroFullCutout(mvpId) : null;
            GuijinTheme.LakeWindow(ui, mvpCard.transform, 12, 66, 396, 412, .14f);
            GuijinTheme.Light(ui, mvpCard.transform, "战报灯光", 16, 64, 388, 394, new Color(1, .78f, .40f, .32f));
            GuijinTheme.OfficerOnDeck(ui, mvpCard.transform, "MVP立绘",
                body ?? (guijinArt != null ? guijinArt.GetHeroFace(mvpId) : null), 210, 438, 348, 350);
            GuijinTheme.Plate(ui, mvpCard.transform, "柱石窗棂", 12, 66, 396, 412, GuijinTheme.Finish.Rim);
            AppTheme.Title(ui, mvpCard.transform, mvpHero != null ? mvpHero.Name : "众将同心", 20, 496, 380, 38, 28, InkWash.Silk, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, mvpCard.transform,
                "累计输出 " + Mathf.RoundToInt(own != null ? own.MvpHeroDamage : 0f) + " · 击溃敌将 " + (own != null ? own.SquadRoutsCaused : 0) + " 次",
                20, 544, 380, 48, 17, UiFactory.Hex("9AECE0"), TextAnchor.MiddleCenter);

            // 右区：五维双向对比 + 军师复盘锦囊 + 段位与主线军功结算
            Image compBg = ui.Box(modal, "五维对比底", 500, 152, 1008, 360, new Color(0.04f, 0.09f, 0.13f, 0.94f), true);
            ui.Border(compBg, BattlePalette.Copper, 1.6f);
            AppTheme.Title(ui, compBg.transform, "我军", 28, 14, 240, 32, 22, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleLeft);
            AppTheme.Title(ui, compBg.transform, "五维会战复盘", 280, 14, 448, 32, 22, InkWash.Gold, TextAnchor.MiddleCenter);
            AppTheme.Title(ui, compBg.transform, "敌军", 740, 14, 240, 32, 22, UiFactory.Hex("FF7E6B"), TextAnchor.MiddleRight);

            string[] rowNames = { "剩余军心", "剩余营防", "击溃敌将 / 斗将胜", "断粮敌军 / 劫粮车", "奇袭伏击 / 绝计" };
            string[] ownVals =
            {
                Mathf.RoundToInt(own != null ? own.RemainingMomentum : 0f).ToString(),
                Mathf.RoundToInt(own != null ? own.RemainingCampHealth : 0f).ToString(),
                (own != null ? own.SquadRoutsCaused : 0) + " / " + (own != null ? own.DuelWins : 0),
                (own != null ? own.SupplyCutsCaused : 0) + " / " + (own != null ? own.ConvoysRaided : 0),
                (own != null ? own.AmbushTriggers : 0) + " / " + (own != null ? own.StratagemsCast : 0)
            };
            string[] oppVals =
            {
                Mathf.RoundToInt(opp != null ? opp.RemainingMomentum : 0f).ToString(),
                Mathf.RoundToInt(opp != null ? opp.RemainingCampHealth : 0f).ToString(),
                (opp != null ? opp.SquadRoutsCaused : 0) + " / " + (opp != null ? opp.DuelWins : 0),
                (opp != null ? opp.SupplyCutsCaused : 0) + " / " + (opp != null ? opp.ConvoysRaided : 0),
                (opp != null ? opp.AmbushTriggers : 0) + " / " + (opp != null ? opp.StratagemsCast : 0)
            };
            for (int i = 0; i < 5; i++)
            {
                float y = 62f + i * 56f;
                Image row = ui.Box(compBg.transform, "对比行_" + i, 24, y, 960, 46, new Color(0.03f, 0.07f, 0.11f, 0.92f), true);
                AppTheme.Title(ui, row.transform, ownVals[i], 20, 0, 260, 46, 22, UiFactory.Hex("6DE3AA"), TextAnchor.MiddleLeft);
                AppTheme.Label(ui, row.transform, rowNames[i], 280, 0, 400, 46, 23, InkWash.Silk, TextAnchor.MiddleCenter);
                AppTheme.Title(ui, row.transform, oppVals[i], 680, 0, 260, 46, 22, UiFactory.Hex("FF7E6B"), TextAnchor.MiddleRight);
            }

            // 军师数据化复盘锦囊
            Image tipBox = ui.Box(modal, "复盘锦囊", 500, 528, 1008, 112, new Color(0.05f, 0.12f, 0.16f, 0.94f), true);
            ui.Border(tipBox, new Color(0.45f, 0.78f, 0.72f, 0.55f), 1.4f);
            string tipText = BuildAdviceText(own, opp, localWon);
            AppTheme.Label(ui, tipBox.transform, "【军师复盘锦囊】" + tipText, 22, 10, 964, 92, 23, UiFactory.Hex("B8EDE4"), TextAnchor.MiddleLeft);

            // 段位与主线军功结算条（明确标示难度排位封顶，主线军功照常全额发放）
            Image settleBox = ui.Box(modal, "结算入账条", 500, 656, 1008, 116, new Color(0.06f, 0.11f, 0.15f, 0.96f), true);
            ui.Border(settleBox, InkWash.Gold, 1.8f);
            string settleLine;
            if (lastMatchSettlement != null)
            {
                string dStr = (lastMatchSettlement.PointsDelta >= 0 ? "+" : "") + lastMatchSettlement.PointsDelta + " 分";
                string promo = lastMatchSettlement.Promoted ? ("（晋升「" + lastMatchSettlement.RankAfter.Title + "」！）") : "";
                string capNote = lastMatchSettlement.HitRankCap
                    ? ("\n已达当前难度排位上限（" + lastMatchSettlement.RankCapValue + " 分），挑战毒士·司马懿或好友联机可无上限冲顶；主线军功仍已全额发放。")
                    : "";
                settleLine = "段位：" + lastMatchSettlement.RankAfter.Title + "（" + lastMatchSettlement.PointsAfter + " 分，" + dStr + "）" + promo
                    + " ｜ 主线军功 +" + lastMatchSettlement.TotalMeritEarned + capNote;
            }
            else
            {
                settleLine = DrillActive ? "博望演练结束 · 本局不计战绩、段位与军功。" : "对局结果已记录，返回大厅可查阅战绩簿。";
            }
            AppTheme.Label(ui, settleBox.transform, settleLine, 22, 8, 964, 100, 23, InkWash.Gold, TextAnchor.MiddleLeft);

            // 底栏操作按钮：原地一键再战 / 返回大厅
            resultRematchBtn = AppTheme.Button(ui, modal, "再来一局", 618, 792, 396, 76, OnRematchClicked, BattlePalette.Danger, 29);
            resultRematchBtn.Rect.name = "PvP_再来一局";
            resultRematchBtn.Label.color = InkWash.Silk;

            UiButton backLobbyBtn = AppTheme.Button(ui, modal, "返回沙盘大厅", 1044, 792, 348, 76, () =>
            {
                audioDirector.OnUiClick();
                TeardownNetworkAndMatch();
                ShowLobby();
            }, InkWash.Ink, 24);
            backLobbyBtn.Rect.name = "PvP_终局返回";
            backLobbyBtn.Label.color = InkWash.Gold;
        }

        private void OnRematchClicked()
        {
            audioDirector.OnUiClick();
            if (stageMode == StageMode.BotMatch)
            {
                StartSolo(DrillActive, southLesson);
                return;
            }
            SendLocalCommand(new CampaignCommand { Side = LocalSide, Kind = CampaignCommandKind.RequestRematch });
            if (resultRematchBtn != null)
                resultRematchBtn.Label.text = "已发起再战（等待对方）";
        }

        private static string BuildAdviceText(CampaignSideStats own, CampaignSideStats opp, bool won)
        {
            if (own == null || opp == null) return "先选名将，再点目标下令，优先守住中军要隘。";
            if (won)
            {
                if (own.SupplyCutsCaused >= 2 || own.ConvoysRaided >= 2)
                    return "奇正相生！本局成功断绝敌方粮道/劫毁粮车，以补给压制摧毁敌军士气。";
                if (own.AmbushTriggers >= 2)
                    return "林隘设伏精准致命！继续用疑兵调虎离山可进一步扩大夹击战果。";
                return "正面斗将与要隘掌控俱佳！可挑战「毒士·司马懿」或好友联机冲顶军师祭酒。";
            }
            if (opp.SupplyCutsCaused > own.SupplyCutsCaused)
                return "本局后方粮道多次受阻，建议留 1 支铁骑机动回援并善用八阵迷雾解夹击脱困。";
            if (opp.ConvoysRaided > own.ConvoysRaided)
                return "运粮车屡遭敌军截杀，二幕起可用护粮冲车压制并在敌前哨前沿布置反伏斥候。";
            return "正面消耗偏高，残血名将请及时鸣金收兵（避免 -24 军心与 28s 休整空窗）。";
        }
    }
}
