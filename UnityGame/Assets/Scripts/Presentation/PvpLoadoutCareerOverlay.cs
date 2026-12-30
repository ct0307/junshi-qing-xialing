using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 沙盘会战 44 将全池 6 将主力军阵编成（3 套自存军阵 + 阵营筛选 + 职阶配比总览 + 2/4 真实羁绊 + 3 绝计）与战绩簿弹窗。
    public sealed class PvpLoadoutCareerOverlay
    {
        private static readonly Color CardBg = GuijinTheme.Ink;
        private static readonly Color SubBg = new Color(0.045f, 0.105f, 0.145f, 0.94f);
        private const int PageSize = 12;

        private readonly UiFactory ui;
        private readonly RectTransform root;
        private readonly GameDatabase database;
        private readonly PvpCampaignCatalog catalog;
        private readonly PvpGuijinArt art;
        private readonly PvpProfileService profileService;
        private readonly Action onLoadoutChanged;
        private readonly Action onClickSfx;
        private readonly Action<string, bool> onToast;
        private readonly Action<HeroDefinition> onInspectHero;

        private RectTransform loadoutRoot;
        private RectTransform heroGridHost;
        private readonly UiButton[] slotTabs = new UiButton[3];
        private readonly Dictionary<string, UiButton> factionTabs = new Dictionary<string, UiButton>();
        private readonly Dictionary<string, UiButton> stratagemBtns = new Dictionary<string, UiButton>();
        private Text pageLabel;
        private UiButton prevPageBtn;
        private UiButton nextPageBtn;
        private Text synergyPreviewLabel;
        private Text classSummaryLabel;
        private Text classAdviceLabel;
        private Text summaryLabel;
        private RectTransform classBarsHost;

        private int editingSlotIndex;
        private string filterFaction = "all";
        private int heroPage;
        private readonly List<string> draftHeroes = new List<string>();
        private string draftStratagemId = "camp_fire_chain";

        private RectTransform careerRoot;
        private RectTransform careerBodyHost;

        public bool IsLoadoutOpen { get { return loadoutRoot != null && loadoutRoot.gameObject.activeSelf; } }
        public bool IsCareerOpen { get { return careerRoot != null && careerRoot.gameObject.activeSelf; } }

        public PvpLoadoutCareerOverlay(
            UiFactory ui,
            RectTransform root,
            GameDatabase database,
            PvpCampaignCatalog catalog,
            PvpGuijinArt art,
            PvpProfileService profileService,
            Action onLoadoutChanged,
            Action onClickSfx,
            Action<string, bool> onToast = null,
            Action<HeroDefinition> onInspectHero = null)
        {
            this.ui = ui;
            this.root = root;
            this.database = database;
            this.catalog = catalog;
            this.art = art;
            this.profileService = profileService;
            this.onLoadoutChanged = onLoadoutChanged;
            this.onClickSfx = onClickSfx;
            this.onToast = onToast;
            this.onInspectHero = onInspectHero;

            BuildLoadoutModal();
            BuildCareerModal();
        }

        public void ShowLoadout()
        {
            HideCareer();
            ClickSfx();
            editingSlotIndex = profileService != null && profileService.Profile != null ? profileService.Profile.ActiveLoadoutIndex : 0;
            filterFaction = "all";
            heroPage = 0;
            LoadSlotIntoDraft(editingSlotIndex);
            RefreshLoadoutView();
            if (loadoutRoot != null)
            {
                loadoutRoot.SetAsLastSibling();
                loadoutRoot.gameObject.SetActive(true);
            }
        }

        public void HideLoadout()
        {
            if (loadoutRoot != null) loadoutRoot.gameObject.SetActive(false);
        }

        public void ShowCareer()
        {
            HideLoadout();
            ClickSfx();
            RebuildCareerBody();
            if (careerRoot != null)
            {
                careerRoot.SetAsLastSibling();
                careerRoot.gameObject.SetActive(true);
            }
        }

        public void HideCareer()
        {
            if (careerRoot != null) careerRoot.gameObject.SetActive(false);
        }

        public void HideAll()
        {
            HideLoadout();
            HideCareer();
        }

        private void ClickSfx()
        {
            if (onClickSfx != null) onClickSfx();
        }

        private void LoadSlotIntoDraft(int slotIdx)
        {
            editingSlotIndex = Mathf.Clamp(slotIdx, 0, PvpProgressionEngine.MaxLoadoutSlots - 1);
            draftHeroes.Clear();
            draftStratagemId = "camp_fire_chain";
            if (profileService != null && profileService.Profile != null && editingSlotIndex < profileService.Profile.Loadouts.Count)
            {
                PvpLoadoutSlot slot = profileService.Profile.Loadouts[editingSlotIndex];
                if (slot.HeroIds != null)
                {
                    for (int i = 0; i < slot.HeroIds.Count && draftHeroes.Count < PvpProgressionEngine.MaxLoadoutHeroes; i++)
                        draftHeroes.Add(slot.HeroIds[i]);
                }
                if (!string.IsNullOrEmpty(slot.StratagemId))
                    draftStratagemId = PvpProgressionEngine.MapLegacyStratagemId(slot.StratagemId);
            }
        }

        private void BuildLoadoutModal()
        {
            loadoutRoot = ui.Rect(root, "PvP_编阵弹窗", 0, 0, 1920, 1080);
            Image dim = ui.Box(loadoutRoot, "编阵遮罩", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.07f, 0.84f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;

            RectTransform modal = UiSkin.OrnatePanel(ui, loadoutRoot, "编阵主卡", 110, 76, 1700, 928, false, 2.2f, true);

            Sprite flags = art != null ? art.GetArtifact("formation_flags") : null;
            if (flags != null)
            {
                Image ic = ui.Box(modal, "编阵旗徽", 40, 26, 56, 56, Color.white, false);
                ic.sprite = flags;
                ic.preserveAspect = true;
            }
            AppTheme.Title(ui, modal, "整军编阵 · 44 将 6 将主力军阵（沙盘会战通用）", 108, 30, 880, 48, 32, InkWash.Gold);

            string[] slotLabels = { "常备一阵", "常备二阵", "常备三阵" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                UiButton tb = AppTheme.Button(ui, modal, slotLabels[i], 1030 + i * 198, 28, 184, 50, () =>
                {
                    ClickSfx();
                    SaveCurrentDraft(false);
                    LoadSlotIntoDraft(idx);
                    RefreshLoadoutView();
                }, InkWash.Ink, 21);
                tb.Rect.name = "PvP_军阵槽_" + i;
                slotTabs[i] = tb;
            }

            ui.Box(modal, "编阵顶线", 40, 92, 1620, 2, new Color(0.78f, 0.64f, 0.38f, 0.50f), false);

            // 左侧：阵营筛选 + 翻页 + 44 将归津网格 + 真实 2/4 羁绊预览
            Image leftPanel = ui.Box(modal, "全将池区", 40, 108, 1094, 704, SubBg, true);
            ui.Border(leftPanel, BattlePalette.Copper, 1.6f);

            string[] fKeys = { "all", "shu", "wei", "wu", "qun", "selected", "talents" };
            string[] fLabels = { "全部", "蜀·11", "魏·11", "吴·11", "群·11", "已选·6", "博望绝活" };
            factionTabs.Clear();
            for (int i = 0; i < fKeys.Length; i++)
            {
                string fk = fKeys[i];
                UiButton fb = AppTheme.Button(ui, leftPanel.transform, fLabels[i], 18 + i * 105, 8, 99, 54, () =>
                {
                    ClickSfx();
                    filterFaction = fk;
                    heroPage = 0;
                    RefreshLoadoutView();
                }, InkWash.Ink, 19);
                fb.Rect.name = "PvP_阵营筛_" + fk;
                factionTabs[fk] = fb;
            }

            prevPageBtn = AppTheme.Button(ui, leftPanel.transform, "◂ 上页", 760, 8, 102, 54, () =>
            {
                if (heroPage > 0) { ClickSfx(); heroPage--; RefreshLoadoutView(); }
            }, InkWash.Ink, 17);
            prevPageBtn.Rect.name = "PvP_编阵上页";
            pageLabel = AppTheme.Label(ui, leftPanel.transform, "1 / 4", 868, 14, 96, 42, 18, InkWash.Gold, TextAnchor.MiddleCenter);
            nextPageBtn = AppTheme.Button(ui, leftPanel.transform, "下页 ▸", 970, 8, 102, 54, () =>
            {
                ClickSfx();
                heroPage++;
                RefreshLoadoutView();
            }, InkWash.Ink, 17);
            nextPageBtn.Rect.name = "PvP_编阵下页";

            heroGridHost = ui.Rect(leftPanel.transform, "武将网格容器", 18, 68, 1058, 566);

            Image synBar = ui.Box(leftPanel.transform, "羁绊预览底", 18, 642, 1058, 48, new Color(0.03f, 0.08f, 0.11f, 0.94f), true);
            ui.Border(synBar, new Color(0.45f, 0.78f, 0.72f, 0.55f), 1.2f);
            synergyPreviewLabel = AppTheme.Label(ui, synBar.transform, "", 16, 4, 1026, 40, 21, UiFactory.Hex("9AECE0"), TextAnchor.MiddleLeft);
            synergyPreviewLabel.name = "PvP_编阵羁绊预览";

            // 右侧上：3 大会战绝计
            Image stratPanel = ui.Box(modal, "军策选择区", 1154, 108, 506, 362, SubBg, true);
            ui.Border(stratPanel, InkWash.Gold, 1.6f);
            AppTheme.Title(ui, stratPanel.transform, "军师绝计流派（3 选 1）", 18, 12, 470, 32, 22, InkWash.Gold);

            stratagemBtns.Clear();
            string[] stratOrder = { "camp_fire_chain", "camp_eight_mist", "camp_forced_rally" };
            string[] stratIcons = { "imperial_seal", "map_scroll", "war_drum" };
            for (int i = 0; i < stratOrder.Length; i++)
            {
                string sid = stratOrder[i];
                CampaignStratagemDef sCfg = catalog != null ? catalog.FindStratagem(sid) : null;
                if (sCfg == null) continue;
                UiButton sb = ui.Button(stratPanel.transform, "", 16, 52 + i * 98, 474, 90, () =>
                {
                    ClickSfx();
                    draftStratagemId = sid;
                    RefreshLoadoutView();
                }, CardBg, 18);
                sb.Rect.name = "PvP_选军策_" + sid;
                ui.Border(sb.Background, BattlePalette.Copper, 1.5f);
                Sprite ic = art != null ? art.GetArtifact(stratIcons[i]) : null;
                if (ic != null)
                {
                    Image pic = ui.Box(sb.Rect, "军策徽", 10, 16, 56, 56, Color.white, false);
                    pic.sprite = ic;
                    pic.preserveAspect = true;
                }
                AppTheme.Title(ui, sb.Rect, sCfg.Name + "（" + Mathf.RoundToInt(sCfg.DurationSeconds) + "s）", 74, 8, 390, 28, 20, InkWash.Gold);
                AppTheme.Label(ui, sb.Rect, sCfg.Description, 74, 38, 390, 48, 14, InkWash.Silk, TextAnchor.UpperLeft);
                stratagemBtns[sid] = sb;
            }

            // 右侧下：当前 6 将兵团职阶配比总览（替换旧攻城主将 4 选 2）
            Image classPanel = ui.Box(modal, "职阶配比区", 1154, 486, 506, 326, SubBg, true);
            ui.Border(classPanel, UiFactory.Hex("5CC9C2"), 1.6f);
            AppTheme.Title(ui, classPanel.transform, "当前 6 将兵团职阶配比", 18, 12, 470, 32, 22, UiFactory.Hex("9AECE0"));
            classSummaryLabel = AppTheme.Label(ui, classPanel.transform, "", 18, 46, 470, 26, 16, InkWash.Silk, TextAnchor.MiddleLeft);
            classBarsHost = ui.Rect(classPanel.transform, "职阶条容器", 18, 78, 470, 178);
            classAdviceLabel = AppTheme.Label(ui, classPanel.transform, "", 18, 262, 470, 50, 16, UiFactory.Hex("FFD986"), TextAnchor.UpperLeft);

            // 底栏摘要与保存启用按钮
            summaryLabel = AppTheme.Label(ui, modal, "", 44, 836, 980, 54, 20, InkWash.Silk, TextAnchor.MiddleLeft);
            UiButton cancelBtn = AppTheme.Button(ui, modal, "取消", 1160, 834, 180, 58, () =>
            {
                ClickSfx();
                HideLoadout();
            }, InkWash.Ink, 24);
            cancelBtn.Rect.name = "PvP_编阵取消";
            UiButton saveBtn = AppTheme.Button(ui, modal, "保存并启用此阵", 1364, 834, 296, 58, () =>
            {
                if (draftHeroes.Count < PvpProgressionEngine.MaxLoadoutHeroes)
                {
                    if (onToast != null) onToast("请先编满 6 名主力名将（当前 " + draftHeroes.Count + "/6）", true);
                    return;
                }
                ClickSfx();
                SaveCurrentDraft(true);
                HideLoadout();
                if (onToast != null) onToast("已启用「" + SlotName(editingSlotIndex) + "」，将在下次开战生效", false);
            }, BattlePalette.Jade, 24);
            saveBtn.Rect.name = "PvP_编阵保存";
            saveBtn.Label.color = InkWash.Silk;

            loadoutRoot.gameObject.SetActive(false);
        }

        private void ToggleDraftHero(string heroId)
        {
            if (draftHeroes.Contains(heroId))
            {
                if (draftHeroes.Count > 1) draftHeroes.Remove(heroId);
                else if (onToast != null) onToast("至少需保留 1 名主力名将", true);
            }
            else if (draftHeroes.Count < PvpProgressionEngine.MaxLoadoutHeroes)
            {
                draftHeroes.Add(heroId);
            }
            else if (onToast != null)
            {
                onToast("主力军阵已满 6 将，请先取消一名已入选武将再替换", true);
            }
            RefreshLoadoutView();
        }

        private void SaveCurrentDraft(bool notify)
        {
            if (profileService != null)
                profileService.UpdateLoadout(editingSlotIndex, draftHeroes, draftStratagemId);
            if (notify && onLoadoutChanged != null)
                onLoadoutChanged();
        }

        private void RefreshLoadoutView()
        {
            for (int i = 0; i < slotTabs.Length; i++)
                if (slotTabs[i] != null) AppTheme.SelectTab(slotTabs[i], i == editingSlotIndex);

            foreach (KeyValuePair<string, UiButton> kv in factionTabs)
            {
                AppTheme.SelectTab(kv.Value, kv.Key == filterFaction);
                if (kv.Key == "selected") kv.Value.Label.text = "已选·" + draftHeroes.Count;
            }

            foreach (KeyValuePair<string, UiButton> kv in stratagemBtns)
            {
                bool chosen = kv.Key == draftStratagemId;
                kv.Value.Background.color = chosen ? new Color(0.14f, 0.34f, 0.28f, 0.98f) : CardBg;
            }

            var filtered = new List<HeroDefinition>();
            if (filterFaction == "selected")
            {
                for (int i = 0; i < draftHeroes.Count; i++)
                {
                    HeroDefinition h = database != null ? database.FindHero(draftHeroes[i]) : null;
                    if (h != null) filtered.Add(h);
                }
            }
            else if (database != null && database.Heroes != null)
            {
                for (int i = 0; i < database.Heroes.Count; i++)
                {
                    HeroDefinition h = database.Heroes[i];
                    if (h == null) continue;
                    if (filterFaction == "all" || h.Faction == filterFaction ||
                        (filterFaction == "talents" && BowangTalent.Find(h.Id) != null)) filtered.Add(h);
                }
            }

            int totalPages = Mathf.Max(1, (filtered.Count + PageSize - 1) / PageSize);
            heroPage = Mathf.Clamp(heroPage, 0, totalPages - 1);
            if (pageLabel != null) pageLabel.text = (heroPage + 1) + " / " + totalPages;
            if (prevPageBtn != null) prevPageBtn.Button.interactable = heroPage > 0;
            if (nextPageBtn != null) nextPageBtn.Button.interactable = heroPage < totalPages - 1;

            if (heroGridHost != null)
            {
                ClearChildren(heroGridHost);
                int start = heroPage * PageSize;
                for (int i = 0; i < PageSize && start + i < filtered.Count; i++)
                {
                    HeroDefinition h = filtered[start + i];
                    CampaignHeroProfile prof = PvpCampaignHeroCatalog.BuildProfile(h);
                    bool chosen = draftHeroes.Contains(h.Id);
                    int col = i % 6;
                    int row = i / 6;
                    float cx = col * 177f;
                    float cy = row * 282f;
                    string hid = h.Id;
                    UiButton card = ui.Button(heroGridHost, "", cx, cy, 168, 268, () =>
                    {
                        ClickSfx();
                        ToggleDraftHero(hid);
                    }, Color.white, 16);
                    card.Rect.name = "PvP_全池将_" + hid;
                    card.Background.sprite = GuijinTheme.Face(chosen ? GuijinTheme.Finish.SelectedPortrait : GuijinTheme.Finish.Portrait);
                    ui.Box(card.Rect, "阵营顶条", 51, 6, 66, 4, FactionColor(h.Faction), false);

                    Sprite face = art != null ? art.GetHeroFace(hid) : null;
                    Image pic = ui.Box(card.Rect, "归津像", 18, 14, 132, 132, Color.white, false);
                    pic.sprite = face ?? ui.LoadSprite(UiFactory.PortraitPath(hid));
                    pic.preserveAspect = true;
                    var fade = ui.Box(card.Rect, "将牌收墨", 9, 89, 150, 168, Color.white, false);
                    fade.sprite = GuijinTheme.Face(GuijinTheme.Finish.Caption);

                    Image clsBadge = ui.Box(card.Rect, "职阶徽", 10, 12, 54, 28, ClassBadgeColor(prof.Class), false);
                    clsBadge.sprite = GuijinTheme.Face(GuijinTheme.Finish.Pennant);
                    AppTheme.Label(ui, clsBadge.transform, prof.ClassTag, 0, 0, 54, 24, 16, Color.white, TextAnchor.MiddleCenter);

                    AppTheme.Title(ui, card.Rect, h.Name, 6, 150, 156, 32, 25, InkWash.Silk, TextAnchor.MiddleCenter);
                    var talent = BowangTalent.Find(hid);
                    if (talent != null)
                    {
                        var band = ui.Box(card.Rect, "博望绝活", 19, 120, 130, 29, new Color(.06f, .18f, .16f, .96f), false);
                        AppTheme.Label(ui, band.transform, "博望 · " + talent.Name, 0, 0, 130, 29, 16, InkWash.Gold, TextAnchor.MiddleCenter);
                    }
                    string purpose = filterFaction == "talents" && talent != null ? talent.Tactic :
                        FactionTag(h.Faction) + " · 速" + Mathf.RoundToInt(prof.MoveSpeed);
                    AppTheme.Label(ui, card.Rect, purpose, 6, 182, 156, 26, 17, UiFactory.Hex("A8D0C6"), TextAnchor.MiddleCenter);
                    AppTheme.Label(ui, card.Rect, "出征 " + prof.DeployCost + " 粮", 6, 207, 156, 26, 17, InkWash.Gold, TextAnchor.MiddleCenter);
                    AppTheme.Label(ui, card.Rect, chosen ? "✓ 已入选" : "点击编入", 6, 232, 156, 26, 20,
                        chosen ? UiFactory.Hex("FFE28A") : GuijinTheme.Mist, TextAnchor.MiddleCenter);

                    if (onInspectHero != null)
                    {
                        HeroDefinition capHero = h;
                        UiButton qHero = ui.Button(card.Rect, "?", 110, 5, 52, 52, () => onInspectHero(capHero),
                            new Color(0.08f, 0.20f, 0.24f, 0.94f), 23);
                        qHero.Rect.name = "PvP_全池详_" + hid;
                        qHero.Label.color = InkWash.Gold;
                        qHero.Label.verticalOverflow = VerticalWrapMode.Overflow;
                        ui.Border(qHero.Background, BattlePalette.Copper, 1f);
                    }
                }
                if (filterFaction == "selected" && art != null && filtered.Count > 0)
                    ShowLineup(filtered);
            }

            if (synergyPreviewLabel != null)
                synergyPreviewLabel.text = "阵容羁绊　" + FormatRosterSynergyPreview(draftHeroes, database);

            RefreshClassComposition();

            if (summaryLabel != null)
            {
                CampaignStratagemDef sCfg = catalog != null ? catalog.FindStratagem(draftStratagemId) : null;
                summaryLabel.text = "已选主力 " + draftHeroes.Count + "/6 将 ｜ 绝计："
                    + (sCfg != null ? sCfg.Name : "火烧连营")
                    + " ｜ 槽位：" + SlotName(editingSlotIndex);
                if (filterFaction == "talents")
                    summaryLabel.text = "博望绝活 · 仅限本地演练　点「?」查看触发条件　已选 " + draftHeroes.Count + "/6 将";
            }
        }

        private void RefreshClassComposition()
        {
            int van = 0, cav = 0, arc = 0, str = 0, spe = 0;
            for (int i = 0; i < draftHeroes.Count; i++)
            {
                HeroDefinition hd = database != null ? database.FindHero(draftHeroes[i]) : null;
                if (hd == null) continue;
                SquadClass cls = PvpCampaignHeroCatalog.ResolveClass(hd.Skill ?? "");
                if (cls == SquadClass.Vanguard) van++;
                else if (cls == SquadClass.Cavalry) cav++;
                else if (cls == SquadClass.Archer) arc++;
                else if (cls == SquadClass.Strategist) str++;
                else spe++;
            }

            if (classSummaryLabel != null)
                classSummaryLabel.text = "前排顶线 " + van + " · 机动突击 " + cav + " · 远程火力 " + (arc + str) + " · 奇兵后勤 " + spe;

            if (classBarsHost != null)
            {
                ClearChildren(classBarsHost);
                string[] labels = { "重盾镇守", "铁骑突击", "强弓狙击", "谋士奇谋", "奇兵后勤" };
                int[] counts = { van, cav, arc, str, spe };
                Color[] colors =
                {
                    UiFactory.Hex("6CA0DC"),
                    UiFactory.Hex("E87E4E"),
                    UiFactory.Hex("E8C05A"),
                    UiFactory.Hex("5CC9C2"),
                    UiFactory.Hex("7CD68E")
                };
                for (int i = 0; i < 5; i++)
                {
                    float y = i * 35f;
                    AppTheme.Label(ui, classBarsHost, labels[i], 0, y, 96, 28, 16, InkWash.Silk, TextAnchor.MiddleLeft);
                    Image track = ui.Box(classBarsHost, "职阶底_" + i, 102, y + 5, 310, 18, new Color(0.03f, 0.06f, 0.09f, 0.95f), true);
                    float ratio = Mathf.Clamp01(counts[i] / 4f);
                    if (ratio > 0.01f)
                        ui.Box(track.transform, "职阶填_" + i, 0, 0, 310f * ratio, 18, colors[i], false);
                    AppTheme.Label(ui, classBarsHost, counts[i] + " 将", 420, y, 50, 28, 16, colors[i], TextAnchor.MiddleRight);
                }
            }

            if (classAdviceLabel != null)
            {
                var tips = new List<string>();
                if (van == 0) tips.Add("缺重盾（建议补 1 将固守中军要隘抗骑）");
                if (cav == 0) tips.Add("缺铁骑（跨路劫粮车与抓弓谋偏慢）");
                if (str == 0) tips.Add("缺谋士（难以 220px 自动识破敌军疑兵）");
                if (spe == 0) tips.Add("无奇兵/后勤（可选吕蒙快伏或华佗/鲁肃续航）");
                classAdviceLabel.text = tips.Count == 0
                    ? "军阵均衡：兼备顶线、机动、反疑兵与奇兵续航！"
                    : ("军师建议：" + string.Join("；", tips.ToArray()));
            }
        }

        private void BuildCareerModal()
        {
            careerRoot = ui.Rect(root, "PvP_战绩弹窗", 0, 0, 1920, 1080);
            Image dim = ui.Box(careerRoot, "战绩遮罩", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.07f, 0.84f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;

            RectTransform modal = UiSkin.OrnatePanel(ui, careerRoot, "战绩主卡", 180, 92, 1560, 896, false, 2.2f, true);
            AppTheme.Title(ui, modal, "沙盘会战 · 段位封顶与生涯战绩簿", 48, 30, 1180, 48, 34, InkWash.Gold);
            ui.Box(modal, "战绩顶线", 44, 90, 1472, 2, new Color(0.78f, 0.64f, 0.38f, 0.50f), false);

            careerBodyHost = ui.Rect(modal, "战绩内容容器", 44, 106, 1472, 686);

            UiButton closeBtn = AppTheme.Button(ui, modal, "返回大厅", 660, 808, 240, 56, () =>
            {
                ClickSfx();
                HideCareer();
            }, InkWash.Ink, 24);
            closeBtn.Rect.name = "PvP_战绩关闭";
            closeBtn.Label.color = InkWash.Gold;

            careerRoot.gameObject.SetActive(false);
        }

        private void RebuildCareerBody()
        {
            if (careerBodyHost == null) return;
            ClearChildren(careerBodyHost);
            PvpProfileData p = profileService != null ? profileService.Profile : new PvpProfileData();
            PvpRankInfo rank = PvpProgressionEngine.ResolveRank(p.RankPoints);

            // 左栏：段位与 AI 难度封顶阶梯
            Image left = ui.Box(careerBodyHost, "段位阶梯区", 0, 0, 540, 686, SubBg, true);
            ui.Border(left, InkWash.Gold, 1.6f);
            AppTheme.Title(ui, left.transform, rank.Title + " · " + p.RankPoints + " 分", 24, 18, 492, 42, 30, InkWash.Gold, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, left.transform,
                "最高 " + p.PeakRankPoints + " 分 ｜ 连胜 " + p.CurrentWinStreak + "（最佳 " + p.BestWinStreak + "）",
                24, 62, 492, 28, 17, UiFactory.Hex("9AECE0"), TextAnchor.MiddleCenter);

            Image capTip = ui.Box(left.transform, "排位封顶提示", 22, 100, 496, 104, new Color(0.08f, 0.14f, 0.18f, 0.96f), true);
            ui.Border(capTip, BattlePalette.Copper, 1.2f);
            AppTheme.Label(ui, capTip.transform,
                "排位难度封顶规则（主线军功全难度照常全额发放）\n• 初阵·曹仁：最高至 中郎将（200 分）\n• 老练·张郃：最高至 征虏将军（750 分）\n• 毒士·司马懿 / 好友联机：无上限冲顶军师祭酒",
                14, 6, 468, 92, 14, UiFactory.Hex("FFE296"), TextAnchor.MiddleLeft);

            PvpRankInfo[] allRanks = PvpProgressionEngine.GetAllRanks();
            for (int i = 0; i < allRanks.Length; i++)
            {
                PvpRankInfo r = allRanks[i];
                bool cur = r.TierIndex == rank.TierIndex;
                bool unlocked = p.RankPoints >= r.MinPoints;
                Image row = ui.Box(left.transform, "段位行_" + i, 22, 216 + i * 48, 496, 42,
                    cur ? new Color(0.16f, 0.34f, 0.28f, 0.96f) : new Color(0.04f, 0.08f, 0.12f, 0.90f), true);
                ui.Border(row, cur ? InkWash.Gold : new Color(0.45f, 0.38f, 0.25f, 0.45f), cur ? 1.8f : 1f);
                AppTheme.Title(ui, row.transform, (cur ? "▸ " : "") + r.Title, 14, 0, 180, 42, 19,
                    unlocked ? InkWash.Gold : UiFactory.Hex("7C9098"), TextAnchor.MiddleLeft);
                AppTheme.Label(ui, row.transform, r.MinPoints + " 分起", 200, 0, 120, 42, 16, InkWash.Silk, TextAnchor.MiddleCenter);
                AppTheme.Label(ui, row.transform, r.PromotionBonusMerit > 0 ? ("晋升 +" + r.PromotionBonusMerit + " 军功") : "初始军阶",
                    330, 0, 152, 42, 15, UiFactory.Hex("A8E0D4"), TextAnchor.MiddleRight);
            }

            // 生涯六维核心统计
            int winRate = p.TotalMatches > 0 ? Mathf.RoundToInt(100f * p.Wins / p.TotalMatches) : 0;
            string statsText =
                "总场次 " + p.TotalMatches + "（" + p.Wins + "胜 " + p.Draws + "平 " + p.Losses + "负 · " + winRate + "%）\n" +
                "斗将斩退 " + p.TotalDuelWins + " 次 ｜ 击溃名将 " + p.TotalBossesSlain + " 次\n" +
                "断粮敌军 " + p.TotalSupplyCuts + " 次 ｜ 劫毁粮车 " + p.TotalConvoysRaided + " 队\n" +
                "奇袭伏击 " + p.TotalAmbushesTriggered + " 次 ｜ 斥候破伏 " + p.TotalScoutsSpotted + " 次\n" +
                "绝计施放 " + p.TotalStratagemsCast + " 次 ｜ 破司马懿 " + p.DefeatedMasterAiCount + " 场";
            Image statBox = ui.Box(left.transform, "生涯统计框", 22, 524, 496, 144, new Color(0.03f, 0.07f, 0.11f, 0.96f), true);
            ui.Border(statBox, BattlePalette.Copper, 1.2f);
            AppTheme.Label(ui, statBox.transform, statsText, 16, 8, 464, 128, 16, InkWash.Silk, TextAnchor.MiddleLeft);

            // 右栏：分图精通 + 最近 10 场战史
            Image right = ui.Box(careerBodyHost, "战史精通区", 564, 0, 908, 686, SubBg, true);
            ui.Border(right, BattlePalette.Copper, 1.6f);
            AppTheme.Title(ui, right.transform, "三图精通", 24, 14, 240, 32, 22, InkWash.Gold);

            string[] mIds = { "pvp_bowang", "pvp_chibi", "pvp_dingjun" };
            string[] mNames = { "博望古道", "赤壁连环岸", "定军山险道" };
            for (int i = 0; i < mIds.Length; i++)
            {
                PvpMapMasteryEntry me = p.MapMastery != null ? p.MapMastery.Find(x => x != null && x.MapId == mIds[i]) : null;
                int mc = me != null ? me.Matches : 0;
                int mw = me != null ? me.Wins : 0;
                Image chip = ui.Box(right.transform, "图精通_" + mIds[i], 24 + i * 294, 54, 278, 64, new Color(0.04f, 0.09f, 0.13f, 0.95f), true);
                ui.Border(chip, new Color(0.45f, 0.78f, 0.72f, 0.55f), 1.2f);
                AppTheme.Title(ui, chip.transform, mNames[i], 14, 6, 250, 26, 18, InkWash.Silk);
                AppTheme.Label(ui, chip.transform, mc > 0 ? (mc + " 战 " + mw + " 胜（" + Mathf.RoundToInt(100f * mw / mc) + "%）") : "尚无出战记录",
                    14, 34, 250, 24, 15, UiFactory.Hex("9AECE0"));
            }

            AppTheme.Title(ui, right.transform, "最近 10 场沙盘会战战史", 24, 134, 480, 32, 22, InkWash.Gold);
            if (p.RecentMatches == null || p.RecentMatches.Count == 0)
            {
                AppTheme.Label(ui, right.transform, "尚未有沙盘会战记录，速入战局运筹帷幄！", 24, 220, 860, 60, 22, UiFactory.Hex("8FA4AB"), TextAnchor.MiddleCenter);
                return;
            }
            for (int i = 0; i < p.RecentMatches.Count && i < 10; i++)
            {
                PvpRecentMatchEntry rm = p.RecentMatches[i];
                bool win = rm.Outcome == "win";
                bool draw = rm.Outcome == "draw";
                Color col = win ? UiFactory.Hex("6DE3AA") : (draw ? InkWash.Gold : UiFactory.Hex("FF8470"));
                Image row = ui.Box(right.transform, "战史行_" + i, 24, 174 + i * 49, 860, 42,
                    new Color(0.035f, 0.08f, 0.12f, 0.92f), true);
                ui.Border(row, new Color(0.55f, 0.45f, 0.30f, 0.35f), 1f);
                AppTheme.Title(ui, row.transform, win ? "胜" : (draw ? "平" : "负"), 10, 0, 40, 42, 18, col, TextAnchor.MiddleCenter);
                AppTheme.Label(ui, row.transform, MapShortName(rm.MapId) + " vs " + rm.OpponentLabel, 56, 0, 260, 42, 15, InkWash.Silk, TextAnchor.MiddleLeft);
                AppTheme.Label(ui, row.transform, rm.ScoreSummary ?? "—", 322, 0, 290, 42, 15, UiFactory.Hex("B8D0D8"), TextAnchor.MiddleCenter);
                string deltaStr = (rm.PointsDelta >= 0 ? "+" : "") + rm.PointsDelta + " 分";
                AppTheme.Label(ui, row.transform, deltaStr + " · +" + rm.MeritEarned + " 军功", 620, 0, 228, 42, 15, col, TextAnchor.MiddleRight);
            }
        }

        public static string FormatRosterSynergyPreview(IList<string> heroIds, GameDatabase db)
        {
            if (heroIds == null || heroIds.Count == 0 || db == null) return "未编入名将";
            int shu = 0, wei = 0, wu = 0, qun = 0;
            for (int i = 0; i < heroIds.Count; i++)
            {
                HeroDefinition h = db.FindHero(heroIds[i]);
                if (h == null) continue;
                if (h.Faction == "shu") shu++;
                else if (h.Faction == "wei") wei++;
                else if (h.Faction == "wu") wu++;
                else if (h.Faction == "qun") qun++;
            }
            var parts = new List<string>();
            if (shu >= 2) parts.Add("蜀" + (shu >= 4 ? "4(斗将/攻隘+16%)" : "2(斗将/攻隘+8%)"));
            if (wei >= 2) parts.Add("魏" + (wei >= 4 ? "4(普攻+16%/士气损-22%)" : "2(普攻+8%/士气损-12%)"));
            if (wu >= 2) parts.Add("吴" + (wu >= 4 ? "4(战法/伏击+16%)" : "2(战法/伏击+8%)"));
            if (qun >= 2) parts.Add("群" + (qun >= 4 ? "4(孤军伤减+20%)" : "2(孤军伤减+10%)"));
            if (parts.Count == 0) return "蜀" + shu + " 魏" + wei + " 吴" + wu + " 群" + qun + "（满 2/4 同阵营激活）";
            return string.Join(" ｜ ", parts.ToArray());
        }

        private string SlotName(int idx)
        {
            if (profileService != null && profileService.Profile != null && idx >= 0 && idx < profileService.Profile.Loadouts.Count)
                return profileService.Profile.Loadouts[idx].Name;
            return "常备一阵";
        }

        private static string MapShortName(string mapId)
        {
            if (mapId == "pvp_chibi") return "赤壁";
            if (mapId == "pvp_dingjun") return "定军山";
            return "博望";
        }

        private static string FactionTag(string f)
        {
            if (f == "shu") return "蜀";
            if (f == "wei") return "魏";
            if (f == "wu") return "吴";
            return "群";
        }

        // 已选页最多一排，第二排展示同一支队伍。换人时随名单重绘，图层不接收输入。
        private void ShowLineup(List<HeroDefinition> lineup)
        {
            var deck = ui.Rect(heroGridHost, "军阵临水合影", 0, 283, 1053, 267);
            GuijinTheme.LakeWindow(ui, deck, 0, 0, 1053, 267, .5f);
            float first = 526.5f - 88.5f * (lineup.Count - 1);
            for (int i = 0; i < lineup.Count; i++)
            {
                Sprite body = art.FieldBody(art.GetHeroBody(lineup[i].Id));
                GuijinTheme.OfficerOnDeck(ui, deck, "合影_" + lineup[i].Id, body, first + i * 177, 222, 168, 194);
            }
            GuijinTheme.Plate(ui, deck, "合影铜框", 0, 0, 1053, 267, GuijinTheme.Finish.Rim);
        }

        private static Color FactionColor(string f)
        {
            if (f == "shu") return UiFactory.Hex("4CAF78");
            if (f == "wei") return UiFactory.Hex("5A9BE0");
            if (f == "wu") return UiFactory.Hex("E06348");
            return UiFactory.Hex("B88CE0");
        }

        private static Color ClassBadgeColor(SquadClass cls)
        {
            if (cls == SquadClass.Vanguard) return UiFactory.Hex("3E6D9C");
            if (cls == SquadClass.Cavalry) return UiFactory.Hex("B55436");
            if (cls == SquadClass.Archer) return UiFactory.Hex("9E7B2E");
            if (cls == SquadClass.Strategist) return UiFactory.Hex("2E7F7C");
            return UiFactory.Hex("3E7C4F");
        }

        private static void ClearChildren(RectTransform host)
        {
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                GameObject go = host.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(go);
                else UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
