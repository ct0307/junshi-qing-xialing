using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 武将与帅帐共用原画坐标，操作控件独立适配安全区。
    public static class MetaHubView
    {
        private static readonly Color DeepInk = GuijinTheme.Night;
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

        [Serializable]
        private sealed class HeroFrame
        {
            public string id = "";
            public float x = 0, y = 0, size = 0;
        }

        [Serializable]
        private sealed class HeroFrames
        {
            public List<HeroFrame> items = new List<HeroFrame>();
        }

        public static void Build(RectTransform root, GameFlow game, UiFactory ui, GameDatabase database, MetaProfileService meta)
        {
            RectTransform scene = ui.Rect(root, "帅帐舞台", 0, 0, 1920, 1080);
            Image hubBg = ui.Picture(scene, UiSkin.HubCommandTentBg, 0, 0, 1920, 1080);
            hubBg.name = "帅帐全景图";
            hubBg.preserveAspect = false;
            if (hubBg.sprite != null && hubBg.sprite.texture != null)
            {
                for (int side = 0; side < 2; side++)
                {
                    RawImage wing = ui.Rect(scene, "帅帐远翼_" + side, side == 0 ? -960 : 1920, 0, 960, 1080).gameObject.AddComponent<RawImage>();
                    wing.texture = hubBg.sprite.texture;
                    wing.uvRect = new Rect(side == 0 ? 0.5f : 1f, 0f, -0.5f, 1f);
                    wing.raycastTarget = false;
                    wing.transform.SetAsFirstSibling();
                    UiEdgeFeather shade = ui.Box(scene, "帅帐翼影_" + side, side == 0 ? -960 : 1920, 0, 960, 1080,
                        new Color(0.015f, 0.048f, 0.062f, 0.90f), false).gameObject.AddComponent<UiEdgeFeather>();
                    shade.FeatherRight = side == 0;
                    shade.FeatherWidth = 100f;
                    shade.transform.SetSiblingIndex(wing.transform.GetSiblingIndex() + 1);
                }
            }
            RectTransform top = ui.Rect(root, "帅帐页头", 0, 0, 1920, 1080);
            RectTransform bottom = ui.Rect(root, "帅帐页脚", 0, 0, 1920, 1080);
            InkWash.Fade(ui, top, "帐顶墨韵", 0, 1920, 207, true, true);
            InkWash.Fade(ui, bottom, "地面墨韵", 776, 1920, 304, false, true);
            RectTransform plate = ui.Rect(root, "名将切换", 0, 0, 540, 116);
            RectTransform modes = ui.Rect(root, "沙盘军令", 0, 0, 552, 424);
            RectTransform dock = ui.Rect(root, "帅帐功能", 0, 0, 940, 180);

            BuildHeader(top, game, ui, meta);
            RectTransform heroBreather = BuildAssistant(scene, plate, ui, database, meta, game);
            BuildCampaign(modes, game, ui);
            BuildDock(dock, game, ui, meta);
            HubAtmosphereFX.Attach(ui, scene, heroBreather);
            scene.gameObject.AddComponent<HubLayout>().Configure(top, bottom, plate, modes, dock);
        }

        private static void BuildHeader(RectTransform top, GameFlow game, UiFactory ui, MetaProfileService meta)
        {
            Transform left = StageShift.Create(ui, top, "帅帐顶左", true).transform;
            Transform right = StageShift.Create(ui, top, "帅帐顶右", false).transform;
            // 宽屏裁走屋檐时，关山计数会落在梅灯上，仅在字后压暗。
            SoftShade(ui, left, "题签衬墨", -26, -27, 712, 194, new Color(.012f, .033f, .062f, .99f));
            RoundButton(ui, left, "大厅返回封面", 56, UiSkin.IconBackPath, game.ShowTitle);
            Heading(ui, left, "军师帅帐", 137, 32, 212, 76, 44);
            ui.Box(left, "顶栏分隔", 348, 54, 2, 34, BattlePalette.Copper, false);
            Text mountainCount = AppTheme.Label(ui, left, "关山　" + CountClearedLevels(game) + " / " + game.CampaignLevels.Count,
                378, 36, 300, 68, 25, InkWash.Gold);
            mountainCount.gameObject.name = "关山计数";
            if (game.StoryEnabled)
            {
                // 开启归津志时仅收窄关山计数，为顶左入口让位；其他顶栏与底部入口保持原位。
                mountainCount.rectTransform.sizeDelta = new Vector2(190f, mountainCount.rectTransform.sizeDelta.y);
                UiButton storyHub = AppTheme.Button(ui, left, "归津志", 592, 32, 194, 76,
                    () => game.OpenStoryFromHub(), BattlePalette.Jade, 28);
                storyHub.Rect.name = "StoryHub";
                UiSkin.ApplyButtonSkin(ui, storyHub, UiSkin.BtnJade9Slice, 1.15f);
                storyHub.Label.color = InkWash.Silk;
                BattleTypography.Display(storyHub.Label, 28);
                GuijinTheme.Artifact(ui, storyHub.Rect, "bamboo_scroll", UiSkin.EmblemDockRoster, 18, 11, 53, "归津志竹简");
                storyHub.Label.rectTransform.sizeDelta = new Vector2(116, 76);
                UiFactory.Move(storyHub.Label.rectTransform, 66, 0);
                UiFactory.ExpandHitArea(storyHub.Background, 6);
            }
            UiButton merit = ui.Button(right, "", 1496, 39, 260, 64, game.ShowMetaDoctrine, Color.clear);
            merit.Rect.name = "主菜单军功胶囊";
            UiSkin.MeritCapsule(ui, merit.Rect, "主菜单军功底", 0, 0, 260, 64, "军功  " + meta.MeritBalance, "主菜单军功数");
            UiFactory.ExpandHitArea(merit.Background, 14);
            RoundButton(ui, right, "声音设置", 1790, UiSkin.IconAudioPath, game.ShowAudioSettings);
        }

        private static void RoundButton(UiFactory ui, Transform parent, string name, float x, string path, Action action)
        {
            var button = ui.Button(parent, "", x, 39, 64, 64, action, Color.clear);
            button.Rect.name = name;
            ui.Circle(button.Rect, "金边", 0, 0, 64, 64, BattlePalette.Copper);
            ui.Circle(button.Rect, "墨底", 2, 2, 60, 60, DeepInk);
            UiSkin.Icon(ui, button.Rect, path, 13, 13, 38, InkWash.Silk, "图标");
            UiFactory.ExpandHitArea(button.Background, 24);
        }

        private static RectTransform BuildAssistant(RectTransform scene, RectTransform plate, UiFactory ui, GameDatabase database, MetaProfileService meta, GameFlow game)
        {
            var frames = JsonUtility.FromJson<HeroFrames>(Resources.Load<TextAsset>("Game/hub-bounds").text);
            var heroes = BuildHeroCycleList(database);
            int index = Math.Max(0, heroes.FindIndex(h => h.Id == meta.AssistantHeroId));
            // 定稿原画中轴 x=543，落脚点 y=853。旧立绘范围按 680 高归一化。
            const float ratio = 460f / 680f;
            SoftShade(ui, scene, "看板背光", 214, 276, 658, 614, new Color(.045f, .077f, .1f, .76f));
            RawImage groundShadow = SoftShade(ui, scene, "接地阴影", 356, 819, 374, 63, new Color(.044f, .024f, .012f, .99f));
            var actor = ui.Button(scene, "", 543 - 420 * ratio, 853 - 700 * ratio, 840 * ratio, 700 * ratio, null, Color.clear, 20, false);
            actor.Rect.name = "看板名将点击";
            actor.Rect.gameObject.AddComponent<UiButtonJuice>();
            Image body = ui.Box(actor.Rect, "看板名将立绘", 0, 0, 460, 460, new Color(.94f, .91f, .86f), false);
            var shadow = body.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(-3, -4);
            shadow.effectColor = new Color(.05f, .03f, .01f, .32f);

            var bubble = UiSkin.OrnatePanel(ui, scene, "看板台词气泡", 670, 342, 394, 154, true, 2.65f);
            Text line = AppTheme.Label(ui, bubble, "", 32, 18, 330, 84, 22, PaperInk);
            line.name = "看板台词文本";
            Text career = AppTheme.Label(ui, bubble, "", 32, 102, 330, 32, 18, BattlePalette.CopperRim);
            GuijinTheme.Plate(ui, plate, "名将铭牌", 18, 13, 504, 90, GuijinTheme.Finish.Ink);
            var faction = ui.Box(plate, "阵营印", 124, 29, 46, 58, UiFactory.Hex("942D20"), false);
            UiSkin.DrawRectBorder(ui, faction.rectTransform, "印边", 0, 0, 46, 58, 2, InkWash.Gold);
            Text seal = Heading(ui, faction.transform, "", 0, 0, 46, 58, 31);
            Text name = Heading(ui, plate, "", 178, 12, 188, 92, 46);
            name.name = "看板名将名称";
            var voice = ui.Button(plate, "", 364, 20, 66, 76, null, Color.clear, 20, false);
            voice.Rect.name = "看板语音";
            UiSkin.Icon(ui, voice.Rect, UiSkin.IconAudioPath, 10, 15, 46, InkWash.Gold, "名将语音");
            bool storyHintActive = false;

            Action refresh = () =>
            {
                storyHintActive = false;
                HeroDefinition hero = heroes[index];
                HeroFrame frame = frames.items.Find(item => item.id == hero.Id);
                Sprite showcase = ui.LoadSprite(UiSkin.HeroShowcasePath(hero.Id));
                body.rectTransform.pivot = new Vector2(0, 1);
                if (showcase != null)
                {
                    body.sprite = showcase;
                    body.preserveAspect = true;
                    body.color = Color.white;
                    body.material = null;
                    bool compact = ui.IsGuijinSprite(showcase);
                    if (compact)
                    {
                        // 脚底作为呼吸和转身的支点，看板的点击区沿用原尺寸。
                        GuijinTheme.PlaceOfficer(ui, body, actor.Rect.sizeDelta.x * .5f, actor.Rect.sizeDelta.y, 521f, 502f);
                    }
                    else
                    {
                        body.rectTransform.sizeDelta = new Vector2(510f, 700f);
                        UiFactory.Move(body.rectTransform, 29f, -214f);
                    }
                    if (groundShadow != null) groundShadow.gameObject.SetActive(compact);
                }
                else
                {
                    body.sprite = ui.LoadSprite(hero.SpriteId);
                    body.preserveAspect = false;
                    body.color = new Color(.94f, .91f, .86f);
                    body.material = hero.Id == "lv_bu" || hero.Id == "diao_chan" ? RibbonMaterial() : null;
                    body.rectTransform.sizeDelta = Vector2.one * (frame == null ? 540 : frame.size * ratio);
                    UiFactory.Move(body.rectTransform, frame == null ? 0 : frame.x * ratio, frame == null ? -30 : frame.y * ratio);
                    if (groundShadow != null) groundShadow.gameObject.SetActive(true);
                }
                seal.text = FactionLabel(hero.Faction);
                name.text = hero.Name;
                voice.Rect.gameObject.SetActive(PrimaryVoiceQuotes.ContainsKey(hero.Id));
                line.fontSize = 22;
                line.text = ResolveHeroQuote(hero, true);
                HeroCareerStat stat = meta.GetHeroStat(hero.Id);
                career.text = hero.Role + "　出阵 " + (stat == null ? 0 : stat.DeployCount) + "　胜 " + (stat == null ? 0 : stat.VictoryCount);
                bubble.gameObject.SetActive(false);
            };
            actor.Button.onClick.AddListener(() =>
            {
                HeroDefinition hero = heroes[index];
                if (storyHintActive)
                {
                    // 主动静默提示状态下首次点立绘直接切回本人台词并沿用原语音路径，不只关闭气泡。
                    storyHintActive = false;
                    bubble.gameObject.SetActive(true);
                    line.fontSize = 22;
                    line.text = ResolveHeroQuote(hero, false);
                    if (!GameAudio.PlayHeroVoicePreview(hero.Id)) GameAudio.Button();
                    return;
                }
                bool show = !bubble.gameObject.activeSelf;
                bubble.gameObject.SetActive(show);
                if (!show) return;
                line.fontSize = 22;
                line.text = ResolveHeroQuote(hero, false);
                UiPanelReveal.Attach(bubble.gameObject, .94f, .16f);
                if (!GameAudio.PlayHeroVoicePreview(hero.Id)) GameAudio.Button();
            });
            voice.Button.onClick.AddListener(() =>
            {
                if (storyHintActive) refresh();
                GameAudio.PlayHeroVoicePreview(heroes[index].Id);
            });
            Action<int> cycle = step =>
            {
                index = (index + step + heroes.Count) % heroes.Count;
                meta.SetAssistantHero(heroes[index].Id);
                refresh();
                if (!GameAudio.PlayHeroVoicePreview(heroes[index].Id)) GameAudio.Button();
            };
            for (int i = 0; i < 2; i++)
            {
                int step = i == 0 ? -1 : 1;
                var arrow = ui.Button(plate, i == 0 ? "‹" : "›", i == 0 ? 0 : 434, 0, 106, 116,
                    () => cycle(step), Color.clear, 58, false);
                arrow.Rect.name = i == 0 ? "切换看板上将" : "切换看板下将";
                arrow.Label.color = InkWash.Gold;
            }
            refresh();
            string storyHint;
            if (game != null && game.TryTakeStoryHubHint(out storyHint) && !string.IsNullOrEmpty(storyHint))
            {
                // 首次 refresh 完成后静默放一次剧情提示，不播放任何语音；放不下时按气泡正文尺寸缩短。
                line.fontSize = 20;
                line.text = FitBubbleText(line, storyHint, 330f, 84f);
                bubble.gameObject.SetActive(true);
                storyHintActive = true;
                UiPanelReveal.Attach(bubble.gameObject, .94f, .16f);
            }
            return body.rectTransform;
        }

        // 现有气泡正文区为 330×84；超出时逐字缩短并加省略号，不改变气泡与正文框尺寸。
        private static string FitBubbleText(Text target, string text, float width, float height)
        {
            string value = text ?? "";
            if (target == null) return value;
            target.rectTransform.sizeDelta = new Vector2(width, height);
            target.text = value;
            if (string.IsNullOrEmpty(value) || target.preferredHeight <= height + 1f) return value;
            string prefix = value;
            while (prefix.Length > 1)
            {
                prefix = prefix.Substring(0, prefix.Length - 1);
                target.text = prefix + "…";
                if (target.preferredHeight <= height + 1f) return target.text;
            }
            target.text = "…";
            return target.text;
        }

        private static void BuildCampaign(RectTransform modes, GameFlow game, UiFactory ui)
        {
            LevelDefinition featured;
            int number;
            ResolveFeaturedLevel(game, out featured, out number);
            SoftShade(ui, modes, "关山墨韵", -120, -129, 792, 548, new Color(.022f, .064f, .106f, .81f));
            string numberText = number <= 5 ? "一二三四五"[number - 1].ToString() : number.ToString();
            Heading(ui, modes, "第 " + numberText + " 关", 161, 0, 230, 57, 33);
            GuijinTheme.Rule(ui, modes, 106, 28, 84);
            GuijinTheme.Rule(ui, modes, 362, 28, 84);
            Text stageName = Heading(ui, modes, featured.Name, 0, 54, 552, 114, 82);
            BattleTypography.HeroTitle(stageName, 82, false);
            UiTextGradient.ApplyGold(stageName, false);
            var campaign = AppTheme.Button(ui, modes, "出 征", 65, 201, 422, 116,
                () => game.BeginRecommended(featured), BattlePalette.Danger, 54);
            campaign.Rect.name = "大厅出征";
            if (UiSkin.ApplyPlaqueSkin(ui, campaign, UiSkin.PlaqueCampaignCrimson, 62f, 16f) == null)
                UiSkin.ApplyButtonSkin(ui, campaign, UiSkin.BtnCrimson9Slice, 1.2f);
            UiVisualEffects.ApplySheen(campaign);
            BattleTypography.HeroTitle(campaign.Label, 54, false);
            campaign.Label.color = InkWash.Silk;
            var drill = AppTheme.Button(ui, modes, "无尽演武", 98, 337, 356, 85, game.ShowEndlessV1, BattlePalette.Jade, 36);
            if (UiSkin.ApplyPlaqueSkin(ui, drill, UiSkin.PlaqueEndlessJade, 52f, 10f) == null)
                UiSkin.ApplyButtonSkin(ui, drill, UiSkin.BtnJade9Slice, 1.2f);
            drill.Label.color = InkWash.Silk;
            BattleTypography.Display(drill.Label, 36);
            drill.Rect.name = "无尽演武";
            UiFactory.ExpandHitArea(drill.Background, 8, 6, 8, 8);
            // 博望古道·非对称攻守演武（PvP）入口，位于无尽演武正下方且与底部 4 联 Dock 保留 >= 60px 净空。
            var pvpEntry = AppTheme.Button(ui, modes, "沙盘会战 · 军师对弈", 82, 442, 388, 78, game.ShowPvp, InkWash.Ink, 30);
            pvpEntry.Rect.name = "沙盘演武";
            UiSkin.ApplyButtonSkin(ui, pvpEntry, UiSkin.BtnInk9Slice, 1.25f);
            pvpEntry.Label.color = InkWash.Gold;
            BattleTypography.Display(pvpEntry.Label, 30);
            UiFactory.ExpandHitArea(pvpEntry.Background, 8, 8, 8, 8);
        }

        private static void BuildDock(RectTransform dock, GameFlow game, UiFactory ui, MetaProfileService meta)
        {
            string[] titles = { "山河舆图", "名将录", "军功簿", "军略阵图" };
            string[] ids = { "大厅山河舆图", "主菜单名将录", "主菜单军功簿", "主菜单军略" };
            string[] art = { UiSkin.BranchEmblemPath("stratagem"), UiSkin.EmblemDockRoster, UiSkin.EmblemDockAchievements, UiSkin.EmblemDockDoctrine };
            string[] icons = { "map_scroll", "helmet", "jade_pendant", "formation_flags" };
            Action[] actions = { game.ShowLevels, game.ShowMetaRoster, game.ShowMetaAchievements, game.ShowMetaDoctrine };
            var tray = GuijinTheme.Plate(ui, dock, "帅帐令牌托", 4, 42, 932, 138, GuijinTheme.Finish.Ink);
            tray.color = new Color(1, 1, 1, .91f);
            for (int i = 0; i < titles.Length; i++)
            {
                UiButton button = ui.Button(dock, "", 12 + i * 235, 0, 211, 180, actions[i], Color.clear);
                button.Rect.name = ids[i];
                if (i > 0) ui.Box(dock, "令牌间隔", i * 235, 75, 1.5f, 72, GuijinTheme.Bronze, false);
                button.Rect.gameObject.AddComponent<UiButtonJuice>();
                GuijinTheme.Light(ui, button.Rect, "器物落影", 23, 83, 165, 38, new Color(.02f, .015f, .01f, .8f));
                GuijinTheme.Artifact(ui, button.Rect, icons[i], art[i], 46, -2, 119, titles[i] + "_纹章");
                Heading(ui, button.Rect, titles[i], 0, 118, 211, 52, 31);
                if (i != 2 || meta.ClaimableAchievementCount <= 0) continue;
                Image dot = ui.Circle(button.Rect, "军功红点", 128, 4, 36, 36, BattlePalette.Danger);
                Heading(ui, dot.transform, Mathf.Min(99, meta.ClaimableAchievementCount).ToString(), 0, 0, 36, 36, 18);
                UiPulseEffect.Attach(dot.gameObject, .94f, 1.08f, 3);
            }
        }

        private static Text Heading(UiFactory ui, Transform parent, string text, float x, float y, float width, float height, int size)
        {
            Text label = AppTheme.Title(ui, parent, text, x, y, width, height, size, InkWash.Silk, TextAnchor.MiddleCenter);
            label.gameObject.AddComponent<Shadow>().effectColor = new Color(.04f, .02f, .01f, .87f);
            return label;
        }

        private static Material ribbon;
        private static Material RibbonMaterial()
        {
            if (ribbon == null)
            {
                var shader = Resources.Load<Shader>("Game/HubRibbon");
                if (shader != null && shader.isSupported)
                    ribbon = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            return ribbon;
        }

        private static Texture2D shade;
        private static RawImage SoftShade(UiFactory ui, Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            if (shade == null)
            {
                const int n = 96;
                shade = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float d = Vector2.Distance(new Vector2(i, j), Vector2.one * 47.5f) / 47.5f;
                        shade.SetPixel(i, j, new Color(1, 1, 1, 1 - Mathf.SmoothStep(0, 1, d)));
                    }
                shade.hideFlags = HideFlags.DontSave;
                shade.Apply(false, true);
            }
            RawImage image = ui.Rect(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = shade;
            image.color = color;
            return image;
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
