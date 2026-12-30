using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class PvpStage
    {
        private enum StageMode
        {
            BotMatch = 0,
            LanHost = 1,
            LanClient = 2
        }

        private sealed class DiscoveredRoomRow
        {
            public GameObject Root;
            public Text Title;
            public UiButton JoinButton;
            public PvpRoomInfo Info;
        }

        public bool InLanPanel { get { return lanPanel != null && lanPanel.gameObject.activeSelf; } }
        public bool InRelayTab { get { return InLanPanel && relaySubPanel != null && relaySubPanel.gameObject.activeSelf; } }
        public bool IsLanHost { get { return stageMode == StageMode.LanHost; } }
        public bool IsLanClient { get { return stageMode == StageMode.LanClient; } }
        public int HostedLanTcpPort { get { return lanTransport != null ? lanTransport.BoundTcpPort : 0; } }
        public string ActiveRelayRoomCode { get { return relayTransport != null ? relayTransport.RoomCode : ""; } }
        public PvpCampaignClientSession LanClientSession { get { return clientSession; } }
        private IPvpTransport ActiveNetTransport { get { return relayTransport != null ? (IPvpTransport)relayTransport : lanTransport; } }

        private StageMode stageMode = StageMode.BotMatch;
        private LanPvpTransport lanTransport;
        private RelayPvpTransport relayTransport;
        private PvpCampaignClientSession clientSession;
        private bool lanHostingWaiting;
        private bool lanClientConnecting;

        private RectTransform lanPanel;
        private RectTransform lanSubPanel;
        private RectTransform relaySubPanel;
        private UiButton lanTabBtn;
        private UiButton relayTabBtn;
        private UiButton lanMapCycleBtn;
        private RectTransform reconnectOverlay;
        private Text reconnectCountdownLabel;
        private UiButton reconnectNowBtn;
        private float reconnectAttemptTimer;

            private UiButton connectionInfoButton;
            private Text connectionInfo;
            private bool showingConnectionInfo;
        private Text lanHostAddressLabel;
        private Text lanHostStatusLabel;
        private UiButton lanHostToggleBtn;
        private InputField lanIpInput;
        private Text lanClientStatusLabel;
        private Text lanScanEmptyLabel;
        private InputField relayServerInput;
        private Text relayRoomCodeLabel;
        private Text relayHostStatusLabel;
        private UiButton relayHostToggleBtn;
        private InputField relayCodeInput;
        private Text relayClientStatusLabel;
        private readonly List<DiscoveredRoomRow> lanRoomRows = new List<DiscoveredRoomRow>();
        private readonly Dictionary<string, PvpRoomInfo> discoveredRoomsByEndpoint = new Dictionary<string, PvpRoomInfo>();
        private readonly List<PvpPacket> discoveryPollScratch = new List<PvpPacket>();

        private void BuildLanPanel()
        {
            lanPanel = ui.Rect(root, "沙盘会战联机房", 0, 0, 1920, 1080);
            Image veil = ui.Box(lanPanel, "联机夜幕", 0, 0, 1920, 1080, new Color(0.03f, 0.08f, 0.12f, 0.92f), false);
            StageBleed.Attach(veil, true);

            Transform topLeft = StageShift.Create(ui, lanPanel, "联机顶左", true).transform;
            UiButton backBtn = AppTheme.Button(ui, topLeft, "返回大厅", 42, 34, 184, 62, () =>
            {
                TeardownNetworkAndMatch();
                ShowLobby();
            }, InkWash.Ink, 24);
            backBtn.Rect.name = "PvP_局域网返回";
            backBtn.Label.color = InkWash.Gold;

            Transform topRight = StageShift.Create(ui, lanPanel, "联机顶右", false).transform;
            lanMapCycleBtn = AppTheme.Button(ui, topRight, "战图：博望古道 ▸", 1540, 34, 338, 62, CycleLanMap, BattlePalette.Jade, 20);
            lanMapCycleBtn.Rect.name = "PvP_联机切图";

            Text title = AppTheme.Title(ui, lanPanel, "沙盘会战 · 好友联机房", 420, 34, 1080, 62, 46, InkWash.Gold, TextAnchor.MiddleCenter);
            UiTextGradient.ApplyGold(title, false);
            connectionInfo = AppTheme.Label(ui, lanPanel, "", 360, 100, 1200, 36, 22,
                UiFactory.Hex("A8D0C6"), TextAnchor.MiddleCenter);
            connectionInfo.name = "PvP_联机说明";
            connectionInfoButton = AppTheme.Button(ui, topLeft, "连接诊断", 242, 34, 174, 62,
                () => ShowConnectionInfo(!showingConnectionInfo), InkWash.Ink, 22);
            connectionInfoButton.Rect.name = "PvP_连接诊断";

            // 双页签：局域网直连 vs 6 位房码跨网中继
            lanTabBtn = AppTheme.Button(ui, lanPanel, "局域网直连（同 Wi-Fi）", 560, 146, 380, 56, () => SwitchLanTab(false), InkWash.Ink, 22);
            lanTabBtn.Rect.name = "PvP_切至LAN";
            relayTabBtn = AppTheme.Button(ui, lanPanel, "6 位房码中继（跨网）", 980, 146, 380, 56, () => SwitchLanTab(true), InkWash.Ink, 22);
            relayTabBtn.Rect.name = "PvP_切至Relay";

            BuildLanSubPanel();
            BuildRelaySubPanel();
            BuildReconnectOverlay();
            SwitchLanTab(false);
            lanPanel.gameObject.SetActive(false);
        }

        private void BuildLanSubPanel()
        {
            lanSubPanel = ui.Rect(lanPanel, "局域网直连子页", 160, 228, 1600, 780);
            // 左卡：建房
            RectTransform hostCard = UiSkin.OrnatePanel(ui, lanSubPanel, "LAN建房卡", 0, 0, 760, 740, false, 2f, true);
            AppTheme.Title(ui, hostCard, "创建沙盘房（房主执西营）", 40, 38, 680, 44, 28, InkWash.Gold);
            GuijinTheme.Rule(ui, hostCard, 42, 105, 676);
            lanHostAddressLabel = AppTheme.Label(ui, hostCard, "本机地址：未启动", 44, 136, 672, 64, 25, UiFactory.Hex("9AECE0"));
            lanHostStatusLabel = AppTheme.Label(ui, hostCard, "建房后，同一局域网的好友可以发现房间。", 44, 226, 672, 110, 26, InkWash.Silk);
            lanHostToggleBtn = AppTheme.Button(ui, hostCard, "创建房间并等待好友", 44, 374, 672, 94, ToggleLanHost, BattlePalette.Danger, 30);
            lanHostToggleBtn.Rect.name = "PvP_LAN建房";
            AppTheme.Label(ui, hostCard, "建房会带上当前六将和绝计。好友加入后，双方有 20 秒布阵。",
                44, 504, 672, 112, 24, GuijinTheme.Mist);

            // 右卡：发现与加入
            RectTransform joinCard = UiSkin.OrnatePanel(ui, lanSubPanel, "LAN加入卡", 840, 0, 760, 740, false, 2f, true);
            AppTheme.Title(ui, joinCard, "加入房间（客军执东营）", 40, 38, 680, 44, 28, InkWash.Gold);
            lanIpInput = CreateInput(joinCard, "PvP_LAN地址框", 40, 108, 460, 56, "127.0.0.1:" + LanPvpTransport.DefaultTcpPort, "输入房主 IP:端口");
            UiButton joinBtn = AppTheme.Button(ui, joinCard, "直连加入", 516, 108, 204, 56, () => ConnectLanClient(lanIpInput.text), BattlePalette.Jade, 22);
            joinBtn.Rect.name = "PvP_LAN直连";
            lanClientStatusLabel = AppTheme.Label(ui, joinCard, "正在监听局域网广播…", 40, 180, 680, 36, 17, UiFactory.Hex("9AECE0"));
            lanScanEmptyLabel = AppTheme.Label(ui, joinCard, "暂未发现附近房间\n等待好友建房，或在上方输入 IP:端口", 40, 344, 680, 132, 26, GuijinTheme.Mist, TextAnchor.MiddleCenter);
        }

        private void BuildRelaySubPanel()
        {
            relaySubPanel = ui.Rect(lanPanel, "中继跨网子页", 160, 228, 1600, 780);
            RectTransform hostCard = UiSkin.OrnatePanel(ui, relaySubPanel, "中继建房卡", 0, 44, 760, 580, false, 2f, true);
            AppTheme.Title(ui, hostCard, "生成 6 位房码（房主执西营）", 40, 38, 680, 44, 28, InkWash.Gold);
            relayServerInput = CreateInput(hostCard, "PvP_中继地址框", 40, 108, 680, 54, "127.0.0.1:" + RelayPvpTransport.DefaultRelayPort, "中继服务器地址");
            relayRoomCodeLabel = AppTheme.Title(ui, hostCard, "房码：------", 40, 194, 480, 62, 38, InkWash.Gold);
            UiButton copyBtn = AppTheme.Button(ui, hostCard, "复制房码", 536, 200, 184, 52, () =>
            {
                if (!string.IsNullOrEmpty(ActiveRelayRoomCode))
                {
                    GUIUtility.systemCopyBuffer = ActiveRelayRoomCode;
                    ShowToast("已复制房码：" + ActiveRelayRoomCode, false);
                }
            }, InkWash.Ink, 18);
            copyBtn.Rect.name = "PvP_复制房码";
            string relayHint = ui.TouchHints ? "填入可用的中继服务器地址，点「创建中继房间」，再把地址和房码发给好友。"
                : "启动 tools/pvp_relay_server.py 后输入地址建房";
            relayHostStatusLabel = AppTheme.Label(ui, hostCard, relayHint, 40, 280, 680, 112, 24, InkWash.Silk);
            relayHostToggleBtn = AppTheme.Button(ui, hostCard, "创建中继房间", 40, 418, 680, 94, ToggleRelayHost, BattlePalette.Danger, 30);
            relayHostToggleBtn.Rect.name = "PvP_Relay建房";

            RectTransform joinCard = UiSkin.OrnatePanel(ui, relaySubPanel, "中继加入卡", 840, 44, 760, 580, false, 2f, true);
            AppTheme.Title(ui, joinCard, "输入房码加入（客军执东营）", 40, 38, 680, 44, 28, InkWash.Gold);
            relayCodeInput = CreateInput(joinCard, "PvP_房码输入框", 40, 108, 440, 56, "", "输入 6 位房间码");
            UiButton pasteBtn = AppTheme.Button(ui, joinCard, "粘贴", 494, 108, 96, 56, () =>
            {
                if (relayCodeInput != null) relayCodeInput.text = (GUIUtility.systemCopyBuffer ?? "").Trim().ToUpperInvariant();
            }, InkWash.Ink, 18);
            pasteBtn.Rect.name = "PvP_粘贴房码";
            UiButton joinBtn = AppTheme.Button(ui, joinCard, "加入", 602, 108, 118, 56, () => ConnectRelayClient(relayCodeInput.text), BattlePalette.Jade, 22);
            joinBtn.Rect.name = "PvP_Relay加入";
            relayClientStatusLabel = AppTheme.Label(ui, joinCard, "先在左侧填入和房主相同的中继地址，再输入 6 位房码，点「加入」。",
                40, 208, 680, 150, 25, UiFactory.Hex("9AECE0"));
        }

        private void BuildReconnectOverlay()
        {
            reconnectOverlay = ui.Rect(root, "PvP_断线重连遮罩", 0, 0, 1920, 1080);
            Image dim = ui.Box(reconnectOverlay, "重连暗底", 0, 0, 1920, 1080, new Color(0.02f, 0.05f, 0.08f, 0.78f), false);
            StageBleed.Attach(dim, true);
            dim.raycastTarget = true;
            RectTransform card = UiSkin.OrnatePanel(ui, reconnectOverlay, "重连卡", 660, 380, 600, 260, false, 2f, true);
            AppTheme.Title(ui, card, "对端连接中断 · 正在等待重连", 36, 44, 528, 46, 26, InkWash.Gold, TextAnchor.MiddleCenter);
            reconnectCountdownLabel = AppTheme.Label(ui, card, "剩余宽限：15s", 36, 108, 528, 44, 22, InkWash.Silk, TextAnchor.MiddleCenter);
            reconnectNowBtn = AppTheme.Button(ui, card, "立即重连", 54, 174, 228, 52, () =>
            {
                reconnectAttemptTimer = 0f;
                if (clientSession != null && !clientSession.ConnectionLostPermanently)
                    clientSession.TryReconnectOnce();
            }, BattlePalette.Jade, 20);
            reconnectNowBtn.Rect.name = "PvP_立即重连";
            UiButton abortBtn = AppTheme.Button(ui, card, "放弃等待返回大厅", 318, 174, 228, 52, () =>
            {
                TeardownNetworkAndMatch();
                ShowLobby();
            }, BattlePalette.Danger, 20);
            abortBtn.Rect.name = "PvP_放弃重连";
            reconnectOverlay.gameObject.SetActive(false);
        }

        private void ShowConnectionInfo(bool show)
        {
            showingConnectionInfo = show;
            connectionInfoButton.Label.text = show ? "收起诊断" : "连接诊断";
            connectionInfo.text = show
                ? "协议 " + Catalog.ProtocolVersion + "　·　地图校验值 MapHash " + Catalog.MapHash
                : "双方需使用相同版本和地图　·　断线后可在 15 秒内重连";
        }

        public void OpenLanPanel()
        {
            audioDirector.OnUiClick();
            HideOverlays();
            if (toastBg != null) toastBg.gameObject.SetActive(false);
            if (lobbyPanel != null) lobbyPanel.gameObject.SetActive(false);
            if (battleRoot != null) battleRoot.gameObject.SetActive(false);
            if (lanPanel != null) lanPanel.gameObject.SetActive(true);
            ShowConnectionInfo(false);
            RefreshLanHeaderButtons();
            StartLanDiscoveryIfNeeded();
        }

        private void SwitchLanTab(bool toRelay)
        {
            audioDirector.OnUiClick();
            if (lanSubPanel != null) lanSubPanel.gameObject.SetActive(!toRelay);
            if (relaySubPanel != null) relaySubPanel.gameObject.SetActive(toRelay);
            if (lanTabBtn != null) AppTheme.SelectTab(lanTabBtn, !toRelay);
            if (relayTabBtn != null) AppTheme.SelectTab(relayTabBtn, toRelay);
        }

        private void CycleLanMap()
        {
            audioDirector.OnUiClick();
            string[] ids = { "pvp_bowang", "pvp_chibi", "pvp_dingjun" };
            int idx = Array.IndexOf(ids, selectedMapId);
            selectedMapId = ids[(idx + 1) % ids.Length];
            if (profileService != null) profileService.PreferredMapId = selectedMapId;
            RefreshLanHeaderButtons();
        }

        private void RefreshLanHeaderButtons()
        {
            if (lanMapCycleBtn != null)
            {
                CampaignMapDef m = Catalog.FindMap(selectedMapId);
                lanMapCycleBtn.Label.text = "战图：" + (m != null ? m.Name : "博望古道") + " ▸";
            }
        }

        private void StartLanDiscoveryIfNeeded()
        {
            if (lanTransport != null) return;
            try
            {
                lanTransport = new LanPvpTransport();
                lanTransport.StartDiscovery(OnLanRoomDiscovered);
            }
            catch (Exception ex)
            {
                if (lanClientStatusLabel != null) lanClientStatusLabel.text = "局域网广播启动失败：" + ex.Message;
            }
        }

        private void OnLanRoomDiscovered(PvpRoomInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.Endpoint)) return;
            if (info.ProtocolVersion != Catalog.ProtocolVersion) return;
            discoveredRoomsByEndpoint[info.Endpoint] = info;
            RebuildDiscoveredRoomRows();
        }

        private void RebuildDiscoveredRoomRows()
        {
            for (int i = 0; i < lanRoomRows.Count; i++)
                SafeDestroy(lanRoomRows[i].Root);
            lanRoomRows.Clear();
            if (lanScanEmptyLabel != null)
                lanScanEmptyLabel.gameObject.SetActive(discoveredRoomsByEndpoint.Count == 0);
            int idx = 0;
            foreach (KeyValuePair<string, PvpRoomInfo> kv in discoveredRoomsByEndpoint)
            {
                if (idx >= 5) break;
                PvpRoomInfo room = kv.Value;
                RectTransform row = ui.Rect(lanSubPanel, "发现房间_" + idx, 880, 232 + idx * 78, 680, 68);
                Image rbg = ui.Box(row, "底", 0, 0, 680, 68, new Color(0.05f, 0.13f, 0.17f, 0.94f), true);
                ui.Border(rbg, BattlePalette.Copper, 1.2f);
                Text lbl = AppTheme.Label(ui, row, room.RoomName + " · " + room.Endpoint, 16, 0, 490, 68, 17, InkWash.Silk, TextAnchor.MiddleLeft);
                string ep = room.Endpoint;
                UiButton jBtn = AppTheme.Button(ui, row, "加入", 522, 12, 140, 44, () => ConnectLanClient(ep), BattlePalette.Jade, 18);
                lanRoomRows.Add(new DiscoveredRoomRow { Root = row.gameObject, Title = lbl, JoinButton = jBtn, Info = room });
                idx++;
            }
        }

        private void ToggleLanHost()
        {
            if (lanHostingWaiting)
            {
                TeardownNetworkAndMatch();
                lanHostToggleBtn.Label.text = "创建房间并等待好友";
                lanHostStatusLabel.text = "已取消建房";
                lanHostAddressLabel.text = "本机地址：未启动";
                return;
            }
            TeardownNetworkAndMatch();
            activeMatchMapId = selectedMapId;
            localSide = CampaignSide.West;
            stageMode = StageMode.LanHost;
            lanTransport = new LanPvpTransport();
            var info = new PvpRoomInfo
            {
                RoomName = "沙盘会战房",
                HostName = "西军军师",
                MapId = activeMatchMapId,
                ProtocolVersion = Catalog.ProtocolVersion,
                MapHash = Catalog.MapHash
            };
            lanTransport.StartHost(info);
            Match = new PvpCampaignMatchController(database, Catalog, codec, activeMatchMapId, GetLocalRoster(), selectedStratagemId, (uint)Environment.TickCount);
            Match.AttachHostTransport(lanTransport);
            lanHostingWaiting = true;
            lanHostToggleBtn.Label.text = "取消等待";
            lanHostAddressLabel.text = "房主地址：" + lanTransport.LocalAddress + ":" + lanTransport.BoundTcpPort;
            lanHostStatusLabel.text = "等待好友加入并核对版本和地图…";
        }

        private void ConnectLanClient(string endpoint)
        {
            if (string.IsNullOrEmpty(endpoint)) { ShowToast("请输入房主 IP:端口", true); return; }
            TeardownNetworkAndMatch();
            stageMode = StageMode.LanClient;
            localSide = CampaignSide.East;
            lanTransport = new LanPvpTransport();
            clientSession = new PvpCampaignClientSession(lanTransport, codec, Catalog.ProtocolVersion, Catalog.MapHash, "东军军师", GetLocalRoster(), selectedStratagemId);
            clientSession.ConnectAndHandshake(endpoint.Trim());
            lanClientConnecting = true;
            lanClientStatusLabel.text = "正在连接 " + endpoint + " …";
        }

        private void ToggleRelayHost()
        {
            if (lanHostingWaiting && relayTransport != null)
            {
                TeardownNetworkAndMatch();
                relayHostToggleBtn.Label.text = "创建中继房间";
                relayRoomCodeLabel.text = "房码：------";
                return;
            }
            TeardownNetworkAndMatch();
            activeMatchMapId = selectedMapId;
            localSide = CampaignSide.West;
            stageMode = StageMode.LanHost;
            string ep = relayServerInput != null ? relayServerInput.text : ("127.0.0.1:" + RelayPvpTransport.DefaultRelayPort);
            relayTransport = new RelayPvpTransport(ep);
            relayTransport.StartHost(new PvpRoomInfo
            {
                RoomName = "跨网沙盘房",
                HostName = "西军军师",
                MapId = activeMatchMapId,
                ProtocolVersion = Catalog.ProtocolVersion,
                MapHash = Catalog.MapHash
            });
            if (string.IsNullOrEmpty(relayTransport.RoomCode))
            {
                relayHostStatusLabel.text = string.IsNullOrEmpty(relayTransport.LastError) ? "中继连接失败" : relayTransport.LastError;
                TeardownNetworkAndMatch();
                return;
            }
            Match = new PvpCampaignMatchController(database, Catalog, codec, activeMatchMapId, GetLocalRoster(), selectedStratagemId, (uint)Environment.TickCount);
            Match.AttachHostTransport(relayTransport);
            lanHostingWaiting = true;
            relayRoomCodeLabel.text = "房码：" + relayTransport.RoomCode;
            relayHostToggleBtn.Label.text = "关闭房间";
            relayHostStatusLabel.text = "等待好友输入房码加入…";
        }

        private void ConnectRelayClient(string code)
        {
            string clean = (code ?? "").Trim().ToUpperInvariant();
            if (clean.Length != 6) { ShowToast("请输入 6 位房间码", true); return; }
            TeardownNetworkAndMatch();
            stageMode = StageMode.LanClient;
            localSide = CampaignSide.East;
            string ep = relayServerInput != null ? relayServerInput.text : ("127.0.0.1:" + RelayPvpTransport.DefaultRelayPort);
            relayTransport = new RelayPvpTransport(ep);
            clientSession = new PvpCampaignClientSession(relayTransport, codec, Catalog.ProtocolVersion, Catalog.MapHash, "东军军师", GetLocalRoster(), selectedStratagemId);
            clientSession.ConnectAndHandshake(clean);
            lanClientConnecting = true;
            relayClientStatusLabel.text = "正在通过中继配对 " + clean + " …";
        }

        private void PollLanDiscovery()
        {
            if (lanTransport != null && InLanPanel && !lanHostingWaiting && !lanClientConnecting)
            {
                discoveryPollScratch.Clear();
                lanTransport.Poll(discoveryPollScratch);
            }

            if (lanHostingWaiting && Match != null && ActiveNetTransport != null)
            {
                Match.Update(0f);
                if (Match.HandshakeAccepted)
                {
                    lanHostingWaiting = false;
                    EnterBattleScreen();
                }
            }
            else if (lanClientConnecting && clientSession != null)
            {
                clientSession.Update(0f);
                if (clientSession.HandshakeAccepted)
                {
                    lanClientConnecting = false;
                    activeMatchMapId = clientSession.ActiveMapId;
                    EnterBattleScreen();
                }
                else if (!string.IsNullOrEmpty(clientSession.HandshakeError))
                {
                    lanClientConnecting = false;
                    if (lanClientStatusLabel != null) lanClientStatusLabel.text = clientSession.HandshakeError;
                    if (relayClientStatusLabel != null) relayClientStatusLabel.text = clientSession.HandshakeError;
                }
            }
        }

        private void UpdateReconnectOverlay(bool waiting, float remain, bool permanent)
        {
            if (reconnectOverlay == null) return;
            bool show = waiting || permanent;
            reconnectOverlay.gameObject.SetActive(show);
            if (!show) return;
            reconnectOverlay.SetAsLastSibling();
            if (reconnectNowBtn != null)
            {
                bool canRetry = stageMode == StageMode.LanClient && !permanent;
                reconnectNowBtn.Button.interactable = canRetry;
                reconnectNowBtn.Background.color = canRetry ? BattlePalette.Jade : new Color(0.14f, 0.16f, 0.19f, 0.72f);
            }
            if (reconnectCountdownLabel != null)
                reconnectCountdownLabel.text = permanent
                    ? "重连窗口已超时，对局已锁定"
                    : ("剩余宽限：" + Mathf.CeilToInt(remain) + "s");
        }

        private void TeardownNetworkAndMatch()
        {
            lanHostingWaiting = false;
            lanClientConnecting = false;
            if (lanTransport != null) { lanTransport.Dispose(); lanTransport = null; }
            if (relayTransport != null) { relayTransport.Dispose(); relayTransport = null; }
            clientSession = null;
            Match = null;
            aiBot = null;
            if (reconnectOverlay != null) reconnectOverlay.gameObject.SetActive(false);
        }

        private InputField CreateInput(Transform parent, string name, float x, float y, float w, float h, string initial, string placeholder)
        {
            Image bg = ui.Box(parent, name + "_底", x, y, w, h, new Color(0.02f, 0.06f, 0.10f, 0.96f), true);
            ui.Border(bg, BattlePalette.Copper, 1.5f);
            Text txt = AppTheme.Label(ui, bg.transform, initial, 14, 4, w - 28, h - 8, 20, InkWash.Silk, TextAnchor.MiddleLeft);
            Text ph = AppTheme.Label(ui, bg.transform, placeholder, 14, 4, w - 28, h - 8, 18, UiFactory.Hex("6B808A"), TextAnchor.MiddleLeft);
            var input = bg.gameObject.AddComponent<InputField>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.text = initial;
            input.name = name;
            return input;
        }
    }
}
