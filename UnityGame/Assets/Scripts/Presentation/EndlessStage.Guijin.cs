using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 仅从独立试玩入口进入，普通新局、旧版本续关均沿用原场景。
        private const int GuijinSeed = 3;
        private bool guijinTrial, guijinQueued, awakeningTrial;
        private Text orderState, orderLabel;
        private Image orderSeal, orderCountdown, orderGlow;
        private Sprite idleSeal, activeSeal;
        private readonly Sprite[] guijinArt = new Sprite[14];
        private readonly Image[] nightLights = new Image[7];
        private readonly Image[] vacantDash = new Image[EndlessRoster.MaxSeats];
        private readonly Image[] vacantStem = new Image[EndlessRoster.MaxSeats];

        private bool diexiaTrial;
        private void StartGuijin(bool awakening, bool diexia = false)
        {
            diexiaTrial = diexia;
            guijinTrial = true;
            awakeningTrial = awakening;
            storage = new EndlessStorage((key, fallback) => fallback, (key, value) => { }, () => { });
            records = storage.LoadRecords();
            telemetry = new TelemetryTracker(NullTelemetrySink.Instance);
            StartNewRun(GuijinSeed);
        }

        private bool PrepareGuijin()
        {
            guijinQueued = false;
            v2SpeedStep = 0;
            starting = false;
            // 按原规则走完前五波，军功、敌军、招募记录均由真实结算产生。
            if (!diexiaTrial && !Session.HireEndlessOpening(0)) return false;
            Session.Start();
            for (int i = 0; i < 9000; i++)
            {
                Session.Tick(1f / 30f);
                Session.DrainEvents();
                if (Session.CurrentWave >= 6 && (diexiaTrial
                    ? Session.Enemies.Exists(e => BattleSession.RouteDistanceOf(e) >= 670f)
                    : Session.Enemies.Count >= 12)) break;
                if (Session.State == BattleState.Defeat || Session.Rc7DecisionWave > 0 || draft.Pending >= 0) break;
                int count = draft.Roster.Count;
                if (count < 3 && draft.Funds >= draft.Price)
                    Session.HireEndlessChoice(count == 1 ? 1 : 3, count);
            }
            foreach (int hero in draft.Roster) SpawnHero(hero);
            Session.SetEndlessV2FocusHero(0);
            speedLabel.text = "1×";
            Show(0);
            GameAudio.BeginBattle("huangjin");
            return true;
        }

        // 统一以原图左上角像素标注图块，按平台实际导入尺寸换算。
        private Sprite NightSlice(Sprite sheet, int w, int h, int x, int y, int width, int height)
        {
            var tex = sheet.texture;
            float sx = (float)tex.width / w, sy = (float)tex.height / h;
            var area = new Rect(x * sx, (h - y - height) * sy, width * sx, height * sy);
            var slice = Sprite.Create(tex, area, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            nightSlices.Add(slice);
            return slice;
        }

        private void LoadGuijin()
        {
            if (guijinArt[0]) return;
            LoadAwakeningArt();
            var trio = ui.LoadSprite("Game/Guijin/Trio");
            guijinArt[0] = NightSlice(trio, 1774,887, 3,65,553,813);
            guijinArt[1] = NightSlice(trio, 1774,887, 588,6,562,864);
            guijinArt[2] = NightSlice(trio, 1774,887, 1153,0,620,871);
            guijinArt[3] = NightSlice(trio, 1774,887, 77,71,371,371);
            guijinArt[4] = NightSlice(trio, 1774,887, 661,91,365,365);
            guijinArt[5] = NightSlice(trio, 1774,887, 1253,105,371,371);
            var guard = ui.LoadSprite("Game/Guijin/Guard");
            guijinArt[6] = NightSlice(guard, 2172,724, 102,280,345,338);
            guijinArt[7] = NightSlice(guard, 2172,724, 590,251,374,377);
            guijinArt[8] = NightSlice(guard, 2172,724, 1077,15,547,626);
            guijinArt[9] = NightSlice(guard, 2172,724, 1645,358,498,245);
            var assault = ui.LoadSprite("Game/Guijin/Assault");
            guijinArt[10] = NightSlice(assault, 2172,724, 83,155,560,523);
            guijinArt[11] = NightSlice(assault, 2172,724, 803,155,524,523);
            guijinArt[12] = NightSlice(assault, 2172,724, 1488,3,620,683);
            var strike = ui.LoadSprite("Game/Guijin/Strike");
            guijinArt[13] = NightSlice(strike, 2172,724, 24,132,544,488);
            LoadNightRoster();
        }

        // 试玩与当前版本普通守关共用画面，存档和开局仍由 guijinTrial 单独控制。
        private bool IsGuijin { get { return IsV2; } }
        private readonly Sprite[] nightHeroes = new Sprite[EndlessRoster.MaxPool];
        private readonly Sprite[] nightFaces = new Sprite[EndlessRoster.MaxPool];
        private readonly Dictionary<string, Sprite> nightEnemies = new Dictionary<string, Sprite>();
        private readonly Image[] nightCrests = new Image[EndlessRoster.MaxPool];
        private readonly List<Sprite> nightSlices = new List<Sprite>();

        // 每组依次为全身矩形和头像方框，均以原始图集的左上角为原点。
        private void BindHero(Sprite sheet, int h, int x, int y, int w, int height, int headX, int headY, int side)
        {
            nightHeroes[h] = NightSlice(sheet,1254,1254,x,y,w,height);
            nightFaces[h] = NightSlice(sheet,1254,1254,headX,headY,side,side);
        }

        private void LoadNightRoster()
        {
            nightHeroes[0] = guijinArt[0]; nightFaces[0] = guijinArt[3];
            nightHeroes[1] = guijinArt[1]; nightFaces[1] = guijinArt[4];
            nightHeroes[3] = guijinArt[2]; nightFaces[3] = guijinArt[5];
            var a = ui.LoadSprite("Game/Guijin/HeroesA");
            BindHero(a, 2,  6,19,375,555,  86,40,246);
            BindHero(a, 4, 396,0,392,579,  458,41,261);
            BindHero(a, 5, 815,15,426,569, 872,42,267);
            BindHero(a, 6,  1,635,393,616, 74,690,259);
            BindHero(a, 7, 400,741,428,511, 487,728,282);
            BindHero(a, 8, 831,678,417,574, 883,684,254);
            var b = ui.LoadSprite("Game/Guijin/HeroesB");
            BindHero(b, 9,  18,34,389,558, 68,55,264);
            BindHero(b,10, 422,33,381,559, 457,56,264);
            BindHero(b,11, 809, 1,427,591, 880,45,266);
            BindHero(b,12,  35,644,371,596, 81,658,256);
            BindHero(b,13, 420,642,383,598, 477,642,267);
            BindHero(b,14, 811,645,440,595, 870,665,274);

            nightEnemies["infantry"] = guijinArt[7];
            nightEnemies["archer"] = guijinArt[10];
            nightEnemies["shield"] = guijinArt[6];
            nightEnemies["twin_blade"] = guijinArt[11];
            nightEnemies["cavalry"] = guijinArt[13];
            nightEnemies["standard_bearer"] = guijinArt[8];
            nightEnemies["boss_zhang_jiao"] = guijinArt[12];
            nightEnemies["boss_guan_yu"] = nightHeroes[0];
            nightEnemies["boss_zhang_liao"] = nightHeroes[6];
            nightEnemies["boss_sima_yi"] = nightHeroes[9];
            var kings = ui.LoadSprite("Game/Guijin/Warlords");
            BindEnemy(kings, "boss_yuan_shao", 0,1,395,589);
            BindEnemy(kings, "boss_xu_chu", 404,9,416,581);
            BindEnemy(kings, "boss_lv_bu", 826,0,425,589);
            BindEnemy(kings, "boss_cao_cao", 0,649,397,581);
            BindEnemy(kings, "boss_meng_huo", 398,646,431,584);
            BindEnemy(kings, "boss_dong_zhuo", 830,669,423,561);
            var v = ui.LoadSprite("Game/Guijin/Vanguard");
            BindEnemy(v, "boss_hua_xiong", 0,1,402,577);
            BindEnemy(v, "boss_yan_liang", 403,36,409,542);
            BindEnemy(v, "boss_wen_chou", 816,34,437,544);
            BindEnemy(v, "boss_gao_shun", 9,645,384,594);
            BindEnemy(v, "elite", 395,681,342,558);
            BindEnemy(v, "armored_cavalry", 744,600,509,634);
            var troops = ui.LoadSprite("Game/Guijin/Legion");
            BindEnemy(troops, "healer", 0,40,366,483);
            BindEnemy(troops, "war_drummer", 402,41,390,482);
            BindEnemy(troops, "talisman_adept", 812,49,423,474);
            BindEnemy(troops, "rattan_guard", 2,731,407,507);
            BindEnemy(troops, "formation_guard", 410,645,399,593);
            BindEnemy(troops, "siege_mauler", 810,648,433,590);
        }

        private void BindEnemy(Sprite sheet, string id, int x, int y, int w, int height)
        {
            nightEnemies.Add(id, NightSlice(sheet,1254,1254,x,y,w,height));
        }

        private void ReleaseGuijin()
        {
            foreach (var sprite in nightSlices)
            {
                if (!sprite) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(sprite);
                else UnityEngine.Object.DestroyImmediate(sprite);
            }
            nightSlices.Clear();
        }

        private Sprite GuijinHero(int h, bool portrait = false)
        {
            if (poses[h,0]) return portrait ? baseFace[h] : poses[h,0];
            return portrait ? nightFaces[h] : nightHeroes[h];
        }

        private Sprite GuijinGuard(EnemyUnit enemy, Troop unit)
        {
            string id = enemy.Definition.Id;
            Sprite art;
            if (!nightEnemies.TryGetValue(id, out art)) return null;
            // 身高用逻辑像素配置。骑兵横向较宽，按原图比例留出马首、马尾。
            if (!enemy.Definition.IsBoss)
            {
                switch (id)
                {
                    case "infantry": case "archer": case "twin_blade": unit.Scale = 82; break;
                    case "shield": case "rattan_guard": unit.Scale = 90; break;
                    case "standard_bearer": case "armored_cavalry": case "siege_mauler": unit.Scale = 108; break;
                    case "elite": case "formation_guard": unit.Scale = 102; break;
                    default: unit.Scale = 96; break;
                }
            }
            if (Session.IsDiexia) unit.Scale = enemy.Definition.IsBoss ? 142f : unit.Scale * .62f;
            float aspect = art.rect.width / art.rect.height;
            unit.Figure.rectTransform.sizeDelta = new Vector2(unit.Scale * aspect, unit.Scale);
            Pivot(unit.Figure.rectTransform, .5f, .045f);
            return art;
        }

        private void LoadNightEffects()
        {
            // 每将三格，分别用于弹道、命中与绝技。裁去格边，防止相邻笔触串色。
            string[] paths = { "Bolts", "Sparks", "Spirits" };
            for (int glyph = 0; glyph < paths.Length; glyph++)
            {
                var sheet = ui.LoadSprite("Game/Guijin/" + paths[glyph]);
                for (int h = 0; h < EndlessRoster.MaxPool; h++)
                {
                    int x = (h % 5) * 324 + 5;
                    int y = (h / 5) * 323 + 5;
                    int height = 312;
                    if (glyph == 0)
                    {
                        y = h < 5 ? 72 : h < 10 ? 346 : 634;
                        height = h < 5 ? 228 : h < 10 ? 255 : 253;
                    }
                    Sprite sprite = NightSlice(sheet,1619,971,x,y,313,height);
                    v2SignatureSprites[h * 3 + glyph] = sprite;
                }
            }
            v2LoadedSignatureCount = EndlessRoster.MaxPool * 3;
        }

        // 未制作独立觉醒形象的武将继续沿用魂纹。
        private void NightCrest(Transform parent, int h, int route, float cx, float cy, float size, bool fieldArt)
        {
            if (fieldArt && IsV2 && (h == 0 || poses[h,0]))
            {
                parent = ui.Rect(army,h == 0 ? "青龙层" : "魂纹层_"+h,0,0,1920,1080);
                parent.SetAsFirstSibling();
            }
            var image = ui.Box(parent, "归津魂纹", cx - size / 2, cy - size / 2, size, size, Color.white, false);
            image.sprite = LoadV2SignatureSprite(h, 2);
            if (poses[h,0]) image.gameObject.AddComponent<GuijinPoseEdge>().Crest = true;
            image.preserveAspect = !poses[h,0];
            ApplyNightCrest(image, route);
            if (fieldArt) nightCrests[h] = image;
        }

        private void ApplyNightCrest(Image image, int route)
        {
            image.enabled = route > 0;
            if (route == 0) return;
            image.color = route == 1 ? new Color(1f,.88f,.58f,.74f) : new Color(.64f,.91f,1f,.78f);
            image.rectTransform.localScale = new Vector3(route == 1 ? 1 : -1, 1, 1);
        }



        private void BuildGuijinField(Sprite ground)
        {
            LoadGuijin();
            guijinQueued = false;
            for (int side = 0; !Session.IsDiexia && side < 2; side++)
            {
                var wing = ui.Rect(view, "归津远岸", side == 0 ? -960 : 1920, 0, 960, 1080).gameObject.AddComponent<RawImage>();
                wing.texture = ground.texture;
                wing.uvRect = new Rect(side == 0 ? .5f : 1, 0, -.5f, 1);
                wing.raycastTarget = false;
                var shade = ui.Box(view, "岸边渐暗", side == 0 ? -960 : 1920, 0, 960, 1080,
                    new Color(.012f,.048f,.088f,.89f), false).gameObject.AddComponent<UiEdgeFeather>();
                shade.FeatherRight = side == 0;
                shade.FeatherWidth = 110;
            }
            Vector2[] lamps = { new Vector2(483,157), new Vector2(1091,159), new Vector2(216,395),
                new Vector2(1627,385), new Vector2(1428,671), new Vector2(1617,706), new Vector2(1780,698) };
            if (Session.IsDiexia) lamps = new[] { new Vector2(340,110), new Vector2(569,375), new Vector2(895,349),
                new Vector2(1306,297), new Vector2(1690,324), new Vector2(594,555), new Vector2(1560,734) };
            for (int i = 0; i < lamps.Length; i++)
            {
                var at = lamps[i];
                nightLights[i] = ui.Picture(field, UiSkin.HeroAuraGlow, at.x - 85, at.y - 85, 170, 170);
                nightLights[i].color = new Color(1f,.55f,.18f,.28f);
            }
            if (Session.IsDiexia) return; // 叠峡原画已绘制五座石台。
            for (int i = 0; i < 5; i++)
            {
                var pos = Session.PostPosition(i);
                ui.Circle(field, "台下暗影", pos.X - 85, pos.Y - 26, 170, 78, new Color(.01f,.04f,.08f,.56f));
                var baseImage = ui.Box(field, "归津阵台_" + i, pos.X - 83, pos.Y - 33, 166, 79, Color.white, false);
                baseImage.sprite = guijinArt[9];
            }
        }

        // 手令只调用现有三秒集火。破招窗口优先，其次敌将，同级优先最接近城门者。
        private bool IssueGuijinOrder()
        {
            EnemyUnit target = null;
            float best = -1;
            foreach (var enemy in Session.Enemies)
            {
                if (enemy.Health <= 0 || enemy.Progress >= 1) continue;
                if (!enemy.Definition.IsBoss && !EndlessV2Enemies.IsSupport(enemy.Definition.Id)) continue;
                bool counter = enemy.WarningUntil > Session.Time || enemy.V2Shield > 0 || enemy.Rc7ActiveUntil > Session.Time;
                float score = (counter ? 4 : 0) + (enemy.Definition.IsBoss ? 2 : 0) + enemy.Progress;
                if (score > best) { best = score; target = enemy; }
            }
            if (target == null || !Session.SetRc7FocusEnemy(target.Id)) return false;
            telemetryManualFocusCount++;
            GameAudio.PlayGuijinFocus();
            return true;
        }

        private void ToggleGuijinOrder()
        {
            if (mode != 0) return;
            bool issued = false;
            if (Session.Rc7FocusEnemyId != 0) Session.SetRc7FocusEnemy(0);
            else if (guijinQueued) guijinQueued = false;
            else
            {
                issued = IssueGuijinOrder();
                guijinQueued = !issued;
            }
            if (!issued) GameAudio.Button();
            RefreshHud();
        }

        private void AdvanceGuijin()
        {
            if (guijinQueued && (Session.Rc7FocusEnemyId != 0 || IssueGuijinOrder())) guijinQueued = false;
            // 金环跟随模拟时钟，不等待低频文本刷新，减闪时也保留读秒。
            orderCountdown.fillAmount = Mathf.Clamp01(Session.Rc7FocusRemaining / 3f);
            if (ReduceFlash) return;
            for (int i = 0; i < nightLights.Length; i++)
            {
                float a = .32f + .08f * Mathf.Sin(playTime * 3.4f + i) + .04f * Mathf.Sin(playTime * 7f + i);
                nightLights[i].color = new Color(1f,.58f,.18f,a);
            }
        }

        private void CommandKey(UiButton button, string key, string emblem)
        {
            GuijinTheme.Artifact(ui, button.Rect, key, emblem, 14, 16, 60, "令牌纹章");
            UiFactory.Move(button.Label.rectTransform, 74, 0);
            UiFactory.FillWidth(button.Label.rectTransform, button.Rect.sizeDelta.x - 84);
        }

        private void BuildGuijinHud(RectTransform host)
        {
            BuildHudHaze(host, true);
            GuijinTheme.Artifact(ui, host, "castle_gate", UiSkin.IconCastlePath, 25, 3, 62, "城门");
            BattleTypography.HeroTitle(Type(host, Session.IsDiexia ? "叠峡回澜" : "无尽演武", 89, 0, 202, 66, 38, gold), 38);
            Line(host, 309, 14, 2, 38, Bronze);
            waveText = Type(host, "", 326, 0, 190, 66, 33, silk);
            Line(host, 532, 14, 2, 38, Bronze);
            wallText = Type(host, "", 548, 0, 208, 66, 31, silk);
            Line(host, 765, 21, 181, 23, Bronze);
            Line(host, 767, 23, 177, 19, Pine);
            wallFill = Line(host, 770, 26, 171, 13, PaleJade);
            Line(host, 981, 14, 2, 38, Bronze);
            GuijinTheme.Artifact(ui, host, "gold_coin", UiSkin.EmblemMeritToken, 1008, 6, 54, "军功钱");
            purse = Type(host, "", 1070, 0, 225, 66, 32, gold, TextAnchor.MiddleLeft);
            purse.name = "军功余额文本";
            killText = Type(host, "", 1284, 0, 175, 66, 24, Mist);
            clockText = Type(host, "", 1458, 0, 126, 66, 24, Mist);
            speedButton = Button(host, "1×", 1604, 2, 139, 62, () => {
                CycleV2Speed();
            }, false, 29);
            speedButton.Rect.name = "同步";
            speedLabel = speedButton.Label;
            var pause = Button(host, "暂停", 1750, 2, 143, 62, () => Show(4), false, 27);
            pause.Rect.name = "暂停";
            UiSkin.Icon(ui, pause.Rect, UiSkin.IconPausePath, 18, 15, 32, gold, "暂停符");
            UiFactory.Move(pause.Label.rectTransform, 46, 0);
            UiFactory.FillWidth(pause.Label.rectTransform, 80);
            // 顶栏按键收窄可见边缘，保留原来的触摸热区。
            foreach (var key in new[] { speedButton, pause })
            {
                var face = key.Button.targetGraphic.rectTransform;
                face.offsetMin = new Vector2(4, 5);
                face.offsetMax = new Vector2(-4, -5);
            }

            for (int i = 0; i < 5; i++)
            {
                int seat = i;
                var b = ui.Button(host, "", 38 + 136 * i, 937, 114, 140, () => {
                    if (seat < draft.Roster.Count) SelectSeat(seat);
                    else if (hireButton.Button.interactable) Show(1);
                }, Color.clear);
                b.Rect.name = "将印_" + i;
                b.Label.enabled = false;
                seatButtons[i] = b.Button;
                BindInspect(b.Rect, seat);
                var frame = ui.Box(b.Rect, "将印像槽", 2, 0, 110, 102, UiFactory.Hex("3D332B"), false);
                frame.gameObject.AddComponent<RectMask2D>();
                postPortrait[i] = ui.Box(frame.transform, "将印造型", 0, -3, 110, 110, Color.white, false);
                var rim = GuijinTheme.Plate(ui, b.Rect, "金线", 2, 0, 110, 102, GuijinTheme.Finish.Rim, 1.3f);
                b.Button.targetGraphic = rim;
                vacantMark[i] = ui.Rect(b.Rect, "空阵位", 36, 30, 42, 42);
                GuijinTheme.Plate(ui, vacantMark[i], "空位墨底", -34, -30, 110, 102, GuijinTheme.Finish.Ink, 1.3f);
                vacantDash[i] = Line(vacantMark[i], 0, 18, 42, 6, Bronze);
                vacantStem[i] = ui.Box(vacantMark[i], "空位加号竖笔", 18, 0, 6, 42, Bronze, false);
                badges[i] = Type(b.Rect, "", -5, 101, 124, 39, 24, silk);
                rankTrack[i] = Line(b.Rect, 4, 95, 106, 5, Pine);
                rankFill[i] = Line(b.Rect, 4, 95, 106, 5, gold);
                BuildV2FocusStars(b.Rect, i);
            }
            hireButton = Button(host, "招募", 734, 956, 236, 92, () => { if (draft.Pending < 0) Show(1); }, true, 29);
            CommandKey(hireButton, "helmet", UiSkin.EmblemDockRoster);
            hireLabel = hireButton.Label;
            var order = ui.Button(host, "军令", 1005, 909, 162, 162, ToggleGuijinOrder, Color.clear, 42, false);
            order.Rect.name = "军令";
            idleSeal = ui.LoadSprite(UiSkin.CommandSealOrbPath);
            activeSeal = ui.LoadSprite(UiSkin.CommandSealChargedPath) ?? idleSeal;
            orderGlow = ui.Picture(order.Rect, UiSkin.CommandSealGlowPath, -38, -38, 238, 238);
            orderGlow.color = new Color(1, .69f, .22f, .53f);
            ui.Circle(order.Rect, "令印底", 0, 0, 162, 162, GuijinTheme.Night);
            orderCountdown = ui.Circle(order.Rect, "集火余时", 1, 1, 160, 160, gold);
            orderCountdown.type = Image.Type.Filled;
            orderCountdown.fillMethod = Image.FillMethod.Radial360;
            orderCountdown.fillOrigin = (int)Image.Origin360.Top;
            orderSeal = ui.Circle(order.Rect, "令印", 6, 6, 150, 150, Color.white);
            order.Button.targetGraphic = orderSeal;
            orderLabel = order.Label;
            orderLabel.transform.SetAsLastSibling();
            BattleTypography.HeroTitle(orderLabel, 43);
            orderLabel.color = UiFactory.Hex("FFE7A6");
            GuijinTheme.Plate(ui, host, "军令状态签", 1175, 950, 148, 104, GuijinTheme.Finish.Ink, 1.6f);
            orderState = Type(host, "", 1178, 953, 142, 98, 24, gold);
            if (HasOrdersUI)
            {
                UiFactory.Move(orderLabel.rectTransform, 0, -12);
                Transform passiveBox = host.Find("军令状态签");
                if (passiveBox != null) passiveBox.gameObject.SetActive(false);
                orderState.gameObject.SetActive(false);
            }
            BuildOrderHudControls(host);
            trainButton = Button(host, "强化", 1335, 956, 290, 92, () => { if (draft.Pending < 0) Show(2); }, true, 29);
            CommandKey(trainButton, "bamboo_scroll", UiSkin.BranchEmblemPath("stratagem"));
            trainLabel = trainButton.Label;
            CommandKey(Button(host, "战绩", 1639, 956, 236, 92, () => Show(5), false, 30), "doctrine_book", UiSkin.EmblemDockAchievements);
            foreach (var text in host.GetComponentsInChildren<Text>(true))
                if (text.enabled) InkShadow(text);
        }

        private string GuijinFundsHint(bool canHire, bool canStudy)
        {
            int hire = canHire && draft.Pending < 0 ? Math.Max(0, draft.Price - draft.Funds) : 0;
            int study = canStudy ? Math.Max(0, draft.StudyPrice - draft.Funds) : 0;
            if (hire > 0 && hire == study) return "还差 " + hire + " 军功即可召集或研习";
            if (hire > 0 && study > 0) return "召集还差 " + hire + " 军功　·　研习还差 " + study + " 军功";
            if (hire > 0) return "召集还差 " + hire + " 军功";
            if (study > 0) return "研习还差 " + study + " 军功";
            return "";
        }

        private void RefreshGuijin(bool canAfford)
        {
            float left = Session.Rc7FocusRemaining;
            orderGlow.enabled = guijinQueued || left > 0;
            var seal = left > 0 ? activeSeal : idleSeal;
            if (seal != null) orderSeal.sprite = seal;
            else orderSeal.color = BattlePalette.Danger;
            orderCountdown.fillAmount = Mathf.Clamp01(left / 3f);
            orderState.color = left > 0 ? PaleJade : gold;
            orderLabel.text = guijinQueued ? "撤令" : left > 0 ? "取消" : "军令";
            orderState.text = guijinQueued ? "待敌将\n或支援兵" : left > 0 ? "集火中\n" + left.ToString("0.0") + " 秒" : "集火\n3 秒";
            UpdateOrderHud();
            for (int i = 0; i < seatButtons.Length; i++)
            {
                bool here = i < draft.Roster.Count;
                seatButtons[i].interactable = here || canAfford;
                postPortrait[i].transform.parent.gameObject.SetActive(here);
                vacantMark[i].gameObject.SetActive(!here);
                vacantStem[i].enabled = canAfford;
                vacantDash[i].color = canAfford ? Bronze : new Color(.56f, .65f, .68f, .58f);
                rankTrack[i].enabled = rankFill[i].enabled = here;
                if (!here) { badges[i].text = ""; continue; }
                int hero = draft.Roster[i];
                var def = EndlessRoster.Get(hero);
                postPortrait[i].sprite = AwakeningSprite(hero, draft.Awaken[hero], true) ?? GuijinHero(hero, true) ?? ui.LoadSprite(UiFactory.PortraitPath(def.Id)) ?? Look(hero, draft.Awaken[hero]);
                badges[i].text = def.Name;
                badges[i].color = draft.V2.FocusHero == hero ? gold : silk;
                rankFill[i].color = draft.Awaken[hero] > 0 ? gold : PaleJade;
                rankFill[i].rectTransform.sizeDelta = new Vector2(draft.Awaken[hero] > 0 ? 106 : 106f * draft.V2.Heroes[hero].BasicCount / 3, 5);
            }
            UpdateV2FocusStars(draft);
        }
    }
}

