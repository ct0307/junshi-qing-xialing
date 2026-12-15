using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 商业级「军师帅帐」主大厅（与纯净启动封面解耦）：
    // 顶部通栏帅帐状态与玉璧军功胶囊 + 左侧可交互/可听语音战吼/可持久化换将的看板名将舞台
    // + 右上雕花出征沙盘（2K 关山地图 + 竖版漆金「出征推演」主印 + 「直入本关」）
    // + 右下四联商业国风器物纹章 Dock（山河舆图 / 名将录 / 军功簿含红点 / 军略阵图）。
    public static class MetaHubView
    {
        private static readonly Color DeepInk = UiFactory.Hex("0B2223");
        private static readonly Color PaperInk = UiFactory.Hex("261D14");

        private static readonly string[] VoicedHeroOrder =
        {
            "zhuge_liang", "guan_yu", "zhou_yu", "lv_bu", "cao_cao",
            "zhang_fei", "liu_bei", "sun_quan", "gao_shun", "jia_xu"
        };

        private static readonly Dictionary<string, string> PrimaryVoiceQuotes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "zhuge_liang", "「八阵已成，破敌！」" },
            { "guan_yu", "「青龙偃月，斩！」" },
            { "zhang_fei", "「燕人张翼德在此！」" },
            { "lv_bu", "「谁敢与我一战！」" },
            { "zhou_yu", "「谈笑间，灰飞烟灭！」" },
            { "cao_cao", "「宁教我负天下人！」" },
            { "liu_bei", "「仁德聚义，守我河山！」" },
            { "sun_quan", "「江东子弟，听令！」" },
            { "gao_shun", "「陷阵之志，有死无生！」" },
            { "jia_xu", "「乱武毒计，寸草不生！」" }
        };

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            // 1. 商业级「军师帅帐」全出血宽屏大厅底图与氛围墨韵
            UiSkin.HubBackdrop(ui, root);
            Image scrim = AppTheme.Box(ui, root, "帅帐暗幕", 0, 0, 1920, 1080, new Color(.012f, .042f, .046f, .26f));
            StageBleed.Attach(scrim, true);
            InkWash.Fade(ui, root, "帅帐页眉墨韵", 0, 1920, 190, true, true);
            InkWash.Fade(ui, root, "帅帐底部墨韵", 810, 1920, 270, false, true);

            // 2. 顶部帅帐通栏（左：统帅标识与进度；右：玉璧军功胶囊 + 封面 + 音量）
            Image topBar = AppTheme.Box(ui, root, "帅帐顶栏底", 0, 0, 1920, 96, InkWash.Glass);
            StageBleed.Attach(topBar, false);
            Image topLine = AppTheme.Box(ui, root, "帅帐顶栏铜线", 0, 95, 1920, 2, BattlePalette.Copper);
            StageBleed.Attach(topLine, false);

            Transform topLeft = StageShift.Create(ui, root, "帅帐顶左", true).transform;
            Transform topRight = StageShift.Create(ui, root, "帅帐顶右", false).transform;
            Transform leftStage = StageShift.Create(ui, root, "帅帐左舞台", true).transform;
            Transform rightHub = StageShift.Create(ui, root, "帅帐右中枢", false).transform;

            int clearedCount = CountClearedLevels(game);
            int totalLevels = game.CampaignLevels.Count;
            int totalWins = meta != null && meta.Profile != null ? meta.Profile.TotalVictories : 0;
            bool doctrineEnabled = meta != null && meta.DoctrineEnabled;
            int doctrineLv = meta != null ? meta.TotalDoctrineLevel : 0;
            string modeStatus = !doctrineEnabled ? "净阵挑战" : (doctrineLv > 0 ? "军略 Lv." + doctrineLv : "军略待启");

            // 顶部左上角统帅圆形头像框（随看板名将实时联动）
            Image avatarRing = ui.Circle(topLeft, "统帅头像金环", 42, 12, 72, 72, InkWash.Gold);
            Image avatarMask = ui.Circle(avatarRing.transform, "统帅头像遮罩", 4, 4, 64, 64, DeepInk);
            avatarMask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Image topAvatarImg = ui.Box(avatarMask.transform, "统帅头像图", -18, -2, 100, 100, Color.white, false);
            topAvatarImg.preserveAspect = true;

            Text hubTitle = AppTheme.Title(ui, topLeft, "军师帅帐", 130, 8, 280, 48, 34, InkWash.Silk);
            hubTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .72f);
            AppTheme.Label(ui, topLeft, "关山已克 " + clearedCount + "/" + totalLevels + "  ·  " + modeStatus + "  ·  累计大捷 " + totalWins + " 场",
                130, 54, 760, 32, 19, InkWash.Gold);

            // 顶部右上角：玉璧军功资源胶囊 + 返回封面 + 声音设置
            int meritBal = meta != null ? meta.MeritBalance : 0;
            UiButton meritBtn = ui.Button(topRight, "", 1324, 16, 282, 64, game.ShowMetaDoctrine, Color.clear);
            meritBtn.Rect.name = "主菜单军功胶囊";
            BattleTypography.Flat(meritBtn.Background);
            meritBtn.Rect.gameObject.AddComponent<UiButtonJuice>();
            UiSkin.MeritCapsule(ui, meritBtn.Rect, "主菜单军功底", 0, 0, 282, 64, "军功  " + meritBal, "主菜单军功数");

            UiButton coverBtn = AppTheme.Button(ui, topRight, "封面", 1624, 19, 134, 58, game.ShowTitle, InkWash.Glass, 23);
            coverBtn.Rect.name = "大厅返回封面";
            UiSkin.ApplyButtonSkin(ui, coverBtn, UiSkin.BtnInk9Slice, 1.15f);
            coverBtn.Background.color = new Color(1, 1, 1, .01f);
            coverBtn.Label.color = InkWash.Silk;
            UiFactory.ExpandHitArea(coverBtn.Background, 8);

            UiButton audioBtn = AppTheme.Button(ui, topRight, "", 1776, 19, 76, 58, game.ShowAudioSettings, InkWash.Glass, 22);
            audioBtn.Rect.name = "声音设置";
            UiSkin.ApplyButtonSkin(ui, audioBtn, UiSkin.BtnInk9Slice, 1.25f);
            audioBtn.Background.color = new Color(1, 1, 1, .01f);
            UiFactory.ExpandHitArea(audioBtn.Background, 10);
            UiSkin.Icon(ui, audioBtn.Rect, UiSkin.IconAudioPath, 21, 12, 34, InkWash.Gold, "音量图标");

            // 3. 左侧交互式看板名将舞台（44 将可切换、10 名招牌将真实中文战吼语音、暖宣纸台词气泡）
            List<HeroDefinition> cycleList = BuildHeroCycleList(database);
            string preferredId = meta != null ? meta.AssistantHeroId : "zhuge_liang";
            int currentIndex = 0;
            for (int i = 0; i < cycleList.Count; i++)
            {
                if (cycleList[i].Id == preferredId) { currentIndex = i; break; }
            }

            Image heroAura = UiSkin.Icon(ui, leftStage, UiSkin.HeroAuraGlow, 76, 200, 640, new Color(.94f, .86f, .64f, .38f), "看板背光");
            ui.Circle(leftStage, "看板接地阴影", 196, 768, 400, 52, new Color(.02f, .06f, .05f, .52f));

            UiButton heroStageBtn = ui.Button(leftStage, "", 56, 168, 680, 680, null, new Color(1f, 1f, 1f, .01f));
            heroStageBtn.Rect.name = "看板名将点击";
            BattleTypography.Flat(heroStageBtn.Background);
            heroStageBtn.Rect.gameObject.AddComponent<UiButtonJuice>();
            Image heroPortrait = ui.Box(heroStageBtn.Rect, "看板名将立绘", 0, 0, 680, 680, Color.white, false);
            heroPortrait.preserveAspect = true;

            // 暖宣纸雕花对话气泡（位于立绘右上方，不遮挡面容且内边距舒展无贴边）
            RectTransform bubble = UiSkin.OrnatePanel(ui, leftStage, "看板台词气泡", 520, 158, 366, 138, true, 2.65f);
            Text bubbleText = AppTheme.Label(ui, bubble, "", 34, 24, 298, 68, 21, PaperInk, TextAnchor.MiddleLeft);
            bubbleText.gameObject.name = "看板台词文本";
            Text bubbleHint = AppTheme.Label(ui, bubble, "", 34, 92, 298, 24, 14, BattlePalette.CopperRim, TextAnchor.MiddleRight);

            // 左下雕花古铜看板名签与 < / > 换将栏
            RectTransform nameplate = UiSkin.OrnatePanel(ui, leftStage, "看板名签底", 64, 868, 788, 148, false, 2.15f);
            Image npFactionBg = AppTheme.Box(ui, nameplate, "看板阵营标底", 122, 26, 54, 34, BattlePalette.FactionShu);
            Text npFactionTxt = AppTheme.Title(ui, npFactionBg.transform, "蜀", 0, 0, 54, 34, 20, InkWash.Silk, TextAnchor.MiddleCenter);
            Text npName = AppTheme.Title(ui, nameplate, "", 188, 16, 230, 52, 38, InkWash.Silk);
            npName.gameObject.name = "看板名将名称";
            npName.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .82f);
            Text npTitle = AppTheme.Label(ui, nameplate, "", 188, 66, 360, 26, 19, InkWash.Gold);
            Image npVoiceTag = AppTheme.Box(ui, nameplate, "看板语音徽", 434, 26, 76, 30, BattlePalette.Danger);
            UiSkin.DrawRectBorder(ui, npVoiceTag.rectTransform, "语音徽边", 0, 0, 76, 30, 1, InkWash.Gold);
            AppTheme.Label(ui, npVoiceTag.transform, "语音", 0, 0, 76, 30, 16, InkWash.Silk, TextAnchor.MiddleCenter);
            Image npRoleIcon = UiSkin.Icon(ui, nameplate, UiSkin.EmblemDockRoster, 608, 20, 58, Color.white, "看板定位纹章");
            Text npCareer = AppTheme.Label(ui, nameplate, "", 122, 96, 544, 30, 18, BattlePalette.CopperInner);

            bool quoteToggle = false;
            Action<bool> refreshHero = playVoice =>
            {
                if (cycleList.Count == 0) return;
                HeroDefinition hero = cycleList[currentIndex];
                Sprite sprite = ui.LoadSprite(hero.SpriteId);
                heroPortrait.sprite = sprite;
                heroPortrait.color = sprite == null ? Color.clear : Color.white;
                topAvatarImg.sprite = sprite;
                topAvatarImg.color = sprite == null ? Color.clear : Color.white;

                Color fCol = BattlePalette.FactionColor(hero.Faction);
                heroAura.color = new Color(Mathf.Lerp(fCol.r, 1f, .52f), Mathf.Lerp(fCol.g, .94f, .52f), Mathf.Lerp(fCol.b, .76f, .52f), .40f);
                npFactionBg.color = fCol;
                npFactionTxt.text = FactionLabel(hero.Faction);
                npName.text = hero.Name;
                npTitle.text = (hero.Title ?? "") + "  ·  " + (hero.Role ?? "");
                Sprite roleSp = ui.LoadSprite(UiSkin.RoleBadgePath(hero.Role));
                npRoleIcon.sprite = roleSp;
                npRoleIcon.color = roleSp == null ? Color.clear : Color.white;

                bool isVoiced = PrimaryVoiceQuotes.ContainsKey(hero.Id);
                npVoiceTag.gameObject.SetActive(isVoiced);

                HeroCareerStat stat = meta != null ? meta.GetHeroStat(hero.Id) : null;
                int deploys = stat != null ? stat.DeployCount : 0;
                int wins = stat != null ? stat.VictoryCount : 0;
                npCareer.text = "生涯出阵 " + deploys + " 次  ·  守关大捷 " + wins + " 场  ·  " + (currentIndex + 1) + "/" + cycleList.Count;

                bubbleText.text = ResolveHeroQuote(hero, quoteToggle);
                bubbleHint.text = isVoiced ? "轻点立绘可听战吼语音" : "轻点立绘听将令";
                UiPanelReveal.Attach(bubble.gameObject, 0.94f, 0.16f);

                if (playVoice)
                {
                    if (!GameAudio.PlayHeroVoicePreview(hero.Id))
                        GameAudio.Button();
                }
            };

            heroStageBtn.Button.onClick.AddListener(() =>
            {
                quoteToggle = !quoteToggle;
                refreshHero(true);
            });

            UiButton prevBtn = AppTheme.Button(ui, nameplate, "‹", 24, 38, 76, 72, () =>
            {
                if (cycleList.Count == 0) return;
                currentIndex = (currentIndex - 1 + cycleList.Count) % cycleList.Count;
                quoteToggle = false;
                if (meta != null) meta.SetAssistantHero(cycleList[currentIndex].Id);
                refreshHero(true);
            }, InkWash.Glass, 38);
            prevBtn.Rect.name = "切换看板上将";
            UiSkin.ApplyButtonSkin(ui, prevBtn, UiSkin.BtnInk9Slice, 1.15f);
            prevBtn.Background.color = new Color(1, 1, 1, .01f);
            prevBtn.Label.color = InkWash.Gold;
            UiFactory.ExpandHitArea(prevBtn.Background, 8);

            UiButton nextBtn = AppTheme.Button(ui, nameplate, "›", 688, 38, 76, 72, () =>
            {
                if (cycleList.Count == 0) return;
                currentIndex = (currentIndex + 1) % cycleList.Count;
                quoteToggle = false;
                if (meta != null) meta.SetAssistantHero(cycleList[currentIndex].Id);
                refreshHero(true);
            }, InkWash.Glass, 38);
            nextBtn.Rect.name = "切换看板下将";
            UiSkin.ApplyButtonSkin(ui, nextBtn, UiSkin.BtnInk9Slice, 1.15f);
            nextBtn.Background.color = new Color(1, 1, 1, .01f);
            nextBtn.Label.color = InkWash.Gold;
            UiFactory.ExpandHitArea(nextBtn.Background, 8);

            refreshHero(false);

            // 4. 右上：雕花古铜「出征推演」沙盘中枢卡（左 2K 推荐关山图 + 右漆金「出征推演」主印与「直入本关」）
            LevelDefinition featured;
            int featuredNo;
            ResolveFeaturedLevel(game, out featured, out featuredNo);

            RectTransform campaignCard = UiSkin.OrnatePanel(ui, rightHub, "大厅出征沙盘", 918, 146, 954, 472, false, 1.65f);
            UiPanelReveal.Attach(campaignCard.gameObject, 0.96f, 0.20f);

            if (featured != null)
            {
                RectTransform mapFrame = ui.Rect(campaignCard, "推荐关山窗", 32, 30, 594, 412);
                Image mapImg = ui.Picture(mapFrame, featured.MapResource, 0, 0, 594, 412);
                mapImg.preserveAspect = false;
                InkWash.Fade(ui, mapFrame, "推荐关山墨韵", 172, 594, 240, false, false);
                UiSkin.DrawRectBorder(ui, mapFrame, "推荐关山金边", 0, 0, 594, 412, 1.5f, BattlePalette.Copper);

                bool allCleared = clearedCount >= totalLevels && totalLevels > 0;
                Image tagBg = AppTheme.Box(ui, mapFrame, "推荐关标底", 16, 16, 224, 38, allCleared ? BattlePalette.Jade : BattlePalette.Danger);
                UiSkin.DrawRectBorder(ui, tagBg.rectTransform, "推荐关标边", 0, 0, 224, 38, 1, InkWash.Gold);
                AppTheme.Label(ui, tagBg.transform, allCleared ? "五关已克 · 竞速精进" : ("第 " + featuredNo + " 关 · 推荐出征"),
                    0, 0, 224, 38, 18, InkWash.Silk, TextAnchor.MiddleCenter);

                AppTheme.Label(ui, mapFrame, "敌将：" + FormatBossNames(database, featured), 22, 268, 550, 30, 19, InkWash.Alert);
                Text lvTitle = AppTheme.Title(ui, mapFrame, featured.Name, 20, 298, 554, 62, 46, InkWash.Silk);
                lvTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .85f);

                bool metaActive = game.IsMetaBonusActiveForBattle();
                RaceRecord race = game.Progress.GetRaceRecord(featured.Id, BattleSession.ResolveRuleVersion(featured, true, metaActive));
                string raceText = race == null ? "尚待建功" : ("最快 " + BattleResultView.FormatRecordTime(race.ElapsedMilliseconds / 1000.0));
                AppTheme.Label(ui, mapFrame, featured.Waves.Count + " 波敌军  ·  " + raceText + "  ·  " + modeStatus,
                    22, 366, 550, 32, 19, InkWash.Gold);
            }

            // 竖版立体朱砂漆金主按钮：「出征推演 -> 山河舆图」
            UiButton campaignBtn = AppTheme.Button(ui, campaignCard, "", 644, 30, 278, 304, game.ShowLevels, BattlePalette.Danger, 36);
            campaignBtn.Rect.name = "大厅出征按钮";
            UiSkin.ApplyButtonSkin(ui, campaignBtn, UiSkin.BtnCrimson9Slice, 1.0f);
            campaignBtn.Background.color = new Color(1, 1, 1, .01f);
            UiSkin.Icon(ui, campaignBtn.Rect, UiSkin.BranchEmblemPath("offense"), 93, 26, 92, Color.white, "出征纹章");
            Text cTitle = AppTheme.Title(ui, campaignBtn.Rect, "出征推演", 12, 128, 254, 60, 42, InkWash.Silk, TextAnchor.MiddleCenter);
            cTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(.18f, .04f, .02f, .88f);
            AppTheme.Box(ui, campaignBtn.Rect, "出征铜线", 54, 198, 170, 1.5f, InkWash.Gold);
            AppTheme.Label(ui, campaignBtn.Rect, "山河舆图  ›", 12, 214, 254, 40, 23, InkWash.Gold, TextAnchor.MiddleCenter);
            UiFactory.ExpandHitArea(campaignBtn.Background, 8);
            UiPulseEffect.Attach(campaignBtn.Rect.gameObject, 0.992f, 1.012f, 2.2f);

            // 紧凑青玉漆金快捷按钮：「直入本关 -> 推荐关敌情」
            LevelDefinition quickTarget = featured;
            UiButton quickBtn = AppTheme.Button(ui, campaignCard, "", 644, 350, 278, 92, () =>
            {
                if (quickTarget != null) game.ShowIntel(quickTarget);
                else game.ShowLevels();
            }, BattlePalette.Jade, 26);
            quickBtn.Rect.name = "大厅直入推荐关";
            UiSkin.ApplyButtonSkin(ui, quickBtn, UiSkin.BtnJade9Slice, 1.05f);
            quickBtn.Background.color = new Color(1, 1, 1, .01f);
            Text qTitle = AppTheme.Title(ui, quickBtn.Rect, "直入本关  ›", 10, 12, 258, 38, 27, InkWash.Silk, TextAnchor.MiddleCenter);
            qTitle.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .72f);
            AppTheme.Label(ui, quickBtn.Rect, quickTarget != null ? quickTarget.Name : "五处关山", 10, 52, 258, 28, 17, InkWash.Gold, TextAnchor.MiddleCenter);
            UiFactory.ExpandHitArea(quickBtn.Background, 6);

            // 5. 右下：四联商业国风器物纹章 Dock（山河舆图 / 名将录 / 军功簿含红点 / 军略阵图）
            const float dockY = 646f;
            const float tileW = 222f;
            const float tileH = 272f;
            const float tileGap = 22f;

            UiButton mapTile = BuildDockTile(ui, rightHub, "山河舆图", "已克 " + clearedCount + "/" + totalLevels + " 关",
                UiSkin.BranchEmblemPath("stratagem"), 918f, dockY, tileW, tileH, game.ShowLevels);
            mapTile.Rect.name = "大厅山河舆图";

            UiButton rosterTile = BuildDockTile(ui, rightHub, "名将录", database.Heroes.Count + "将图鉴",
                UiSkin.EmblemDockRoster, 918f + (tileW + tileGap), dockY, tileW, tileH, game.ShowMetaRoster);
            rosterTile.Rect.name = "主菜单名将录";

            int claimable = meta != null ? meta.ClaimableAchievementCount : 0;
            UiButton achTile = BuildDockTile(ui, rightHub, "军功簿", claimable > 0 ? "可领 " + claimable + " 项" : "功勋成就",
                UiSkin.EmblemDockAchievements, 918f + (tileW + tileGap) * 2f, dockY, tileW, tileH, game.ShowMetaAchievements);
            achTile.Rect.name = "主菜单军功簿";
            if (claimable > 0)
            {
                Image dot = ui.Circle(achTile.Rect, "军功红点", tileW - 44, 10, 36, 36, BattlePalette.Danger);
                AppTheme.Label(ui, dot.rectTransform, claimable > 9 ? "9+" : claimable.ToString(), 0, 0, 36, 36, 18, InkWash.Silk, TextAnchor.MiddleCenter);
                UiPulseEffect.Attach(dot.gameObject, 0.94f, 1.08f, 3.0f);
            }

            string docSub = !doctrineEnabled ? "净阵挑战" : (doctrineLv > 0 ? "军略 Lv." + doctrineLv : "兵书研习");
            UiButton docTile = BuildDockTile(ui, rightHub, "军略阵图", docSub,
                UiSkin.EmblemDockDoctrine, 918f + (tileW + tileGap) * 3f, dockY, tileW, tileH, game.ShowMetaDoctrine);
            docTile.Rect.name = "主菜单军略";

            // 6. 右下底栏轻提示条（与左侧名签底部 1016 像素严丝合缝对齐）
            Image tipBar = AppTheme.Box(ui, rightHub, "帅帐底提示条", 918, 944, 954, 72, new Color(.035f, .105f, .105f, .86f));
            UiSkin.DrawRectBorder(ui, tipBar.rectTransform, "提示条铜边", 0, 0, 954, 72, 1.2f, BattlePalette.Copper);
            AppTheme.Label(ui, tipBar.transform, "轻点左侧名将立绘可听战吼语音  ·  军略洗点全程免费  ·  离线本机热备存档",
                20, 0, 914, 72, 19, InkWash.Gold, TextAnchor.MiddleCenter);
        }

        private static UiButton BuildDockTile(UiFactory ui, Transform parent, string title, string subtitle,
            string emblemPath, float x, float y, float w, float h, Action action)
        {
            UiButton btn = AppTheme.Button(ui, parent, "", x, y, w, h, action, InkWash.Glass, 24);
            UiSkin.ApplyButtonSkin(ui, btn, UiSkin.BtnInk9Slice, 1.0f);
            btn.Background.color = new Color(1f, 1f, 1f, .01f);
            float iconSize = 122f;
            UiSkin.Icon(ui, btn.Rect, emblemPath, (w - iconSize) * 0.5f, 26f, iconSize, Color.white, title + "_纹章");
            AppTheme.Box(ui, btn.Rect, title + "_铜线", 42, 162, w - 84, 1.2f, new Color(BattlePalette.Copper.r, BattlePalette.Copper.g, BattlePalette.Copper.b, .72f));
            Text tLabel = AppTheme.Title(ui, btn.Rect, title, 8, 174, w - 16, 40, 28, InkWash.Silk, TextAnchor.MiddleCenter);
            tLabel.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .78f);
            AppTheme.Label(ui, btn.Rect, subtitle, 8, 218, w - 16, 30, 18, InkWash.Gold, TextAnchor.MiddleCenter);
            UiFactory.ExpandHitArea(btn.Background, 6, 8, 6, 8);
            return btn;
        }

        private static List<HeroDefinition> BuildHeroCycleList(GameDatabase database)
        {
            var result = new List<HeroDefinition>();
            var added = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < VoicedHeroOrder.Length; i++)
            {
                HeroDefinition h = database.FindHero(VoicedHeroOrder[i]);
                if (h != null && added.Add(h.Id)) result.Add(h);
            }
            for (int i = 0; i < database.Heroes.Count; i++)
            {
                HeroDefinition h = database.Heroes[i];
                if (h != null && added.Add(h.Id)) result.Add(h);
            }
            return result;
        }

        private static string ResolveHeroQuote(HeroDefinition hero, bool alternate)
        {
            string voiceLine;
            bool hasVoice = PrimaryVoiceQuotes.TryGetValue(hero.Id, out voiceLine);
            if (!alternate && hasVoice) return voiceLine;
            if (!string.IsNullOrEmpty(hero.SelectionFeature))
                return "「" + hero.SelectionFeature + "，随时听候军师调遣。」";
            if (!string.IsNullOrEmpty(hero.Description))
                return "「" + hero.Description + "」";
            return hasVoice ? voiceLine : "「末将整装待发，请军师下令！」";
        }

        private static int CountClearedLevels(GameFlow game)
        {
            int count = 0;
            for (int i = 0; i < game.CampaignLevels.Count; i++)
                if (game.Progress.IsCleared(game.CampaignLevels[i].Id)) count++;
            return count;
        }

        private static void ResolveFeaturedLevel(GameFlow game, out LevelDefinition featured, out int chapterNo)
        {
            featured = null;
            chapterNo = 1;
            IList<LevelDefinition> levels = game.CampaignLevels;
            if (levels == null || levels.Count == 0) return;
            for (int i = 0; i < levels.Count; i++)
            {
                if (!game.Progress.IsCleared(levels[i].Id))
                {
                    featured = levels[i];
                    chapterNo = i + 1;
                    return;
                }
            }
            featured = levels[levels.Count - 1];
            chapterNo = levels.Count;
        }

        private static string FormatBossNames(GameDatabase database, LevelDefinition level)
        {
            if (level == null || level.BossHeroIds == null || level.BossHeroIds.Count == 0) return "—";
            var names = new List<string>();
            for (int i = 0; i < level.BossHeroIds.Count; i++)
            {
                HeroDefinition h = database.FindHero(level.BossHeroIds[i]);
                names.Add(h == null ? level.BossHeroIds[i] : h.Name);
            }
            return string.Join("、", names.ToArray());
        }

        private static string FactionLabel(string faction)
        {
            if (faction == "shu") return "蜀";
            if (faction == "wei") return "魏";
            if (faction == "wu") return "吴";
            if (faction == "qun") return "群";
            return "将";
        }
    }
}
