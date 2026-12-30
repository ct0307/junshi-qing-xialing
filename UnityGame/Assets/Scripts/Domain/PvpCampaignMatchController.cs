using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 沙盘会战房主权威控制器：复用现有 IPvpTransport / PvpPacket，提供防窥 10Hz 快照、15s 断线挂起重连、战吼与一键再战。
    public sealed class PvpCampaignMatchController
    {
        private readonly GameDatabase baseDb;
        private readonly PvpCampaignCatalog catalog;
        private readonly IPvpJsonCodec codec;
        private readonly List<PvpPacket> pollBuffer = new List<PvpPacket>();
        private readonly List<PvpEmotePayload> receivedEmotes = new List<PvpEmotePayload>();

        private IPvpTransport hostTransport;
        private PvpCampaignSession session;
        private string mapId;
        private List<string> hostRoster = new List<string>();
        private List<string> clientRoster = new List<string>();
        private string hostStratagemId = "camp_fire_chain";
        private string clientStratagemId = "camp_eight_mist";
        private uint matchSeed;

        private bool awaitingRehandshake;
        private bool hostRematchRequested;
        private bool clientRematchRequested;
        private int packetSequence;
        private int lastSnapshotStep;

        public string MapId { get { return mapId; } }
        public CampaignPhase Phase { get { return session != null ? session.Phase : CampaignPhase.Lobby; } }
        public CampaignMatchResult Result { get { return session != null ? session.Result : null; } }
        public PvpCampaignSession Session { get { return session; } }
        public bool HandshakeAccepted { get; private set; }
        public bool WaitingForReconnect { get; private set; }
        public float ReconnectGraceRemaining { get; private set; }
        public bool PeerDisconnectedPermanently { get; private set; }
        public bool HostRematchRequested { get { return hostRematchRequested; } }
        public bool ClientRematchRequested { get { return clientRematchRequested; } }
        public int LastSnapshotSequence { get; private set; }

        public PvpCampaignMatchController(
            GameDatabase baseDb,
            PvpCampaignCatalog catalog,
            IPvpJsonCodec codec,
            string mapId,
            IList<string> hostRoster,
            string hostStratagemId,
            uint seed = 1001u)
        {
            if (baseDb == null) throw new ArgumentNullException("baseDb");
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (codec == null) throw new ArgumentNullException("codec");

            this.baseDb = baseDb;
            this.catalog = catalog;
            this.codec = codec;
            CampaignMapDef map = catalog.FindMap(mapId);
            this.mapId = map != null ? map.Id : "pvp_bowang";
            this.hostRoster = hostRoster != null ? new List<string>(hostRoster) : new List<string>();
            this.clientRoster = map != null ? new List<string>(map.RecommendedRoster) : new List<string>();
            this.hostStratagemId = string.IsNullOrEmpty(hostStratagemId) ? "camp_fire_chain" : hostStratagemId;
            matchSeed = seed == 0u ? 1001u : seed;
            ReconnectGraceRemaining = PvpCampaignClientSession.ReconnectGraceSeconds;
        }

        public void AttachHostTransport(IPvpTransport transport)
        {
            hostTransport = transport;
        }

        public void SetClientLoadoutForLocal(IList<string> roster, string stratagemId)
        {
            clientRoster = roster != null ? new List<string>(roster) : new List<string>();
            if (!string.IsNullOrEmpty(stratagemId)) clientStratagemId = stratagemId;
        }

        public void StartLocalMatch()
        {
            if (session != null && session.Phase != CampaignPhase.MatchResult) return;
            HandshakeAccepted = true;
            CreateNewSession();
        }

        public PvpCommandResult SubmitHostCommand(CampaignCommand cmd)
        {
            if (cmd == null) return PvpCommandResult.Fail("指令不能为空");
            if (cmd.Kind == CampaignCommandKind.RequestRematch) return HandleRematch(true);
            if (session == null) return PvpCommandResult.Fail("对局尚未开始");
            if (cmd.Side != CampaignSide.West) return PvpCommandResult.Fail("房主仅可操控西军");
            PvpCommandResult res = session.Execute(cmd);
            if (res.Ok)
            {
                if (cmd.Kind == CampaignCommandKind.SubmitLoadout)
                {
                    hostRoster = new List<string>(session.InternalState.WestRoster);
                    hostStratagemId = session.InternalState.WestStratagemId;
                }
                else if (cmd.Kind == CampaignCommandKind.SelectStratagem)
                {
                    hostStratagemId = session.InternalState.WestStratagemId;
                }
            }
            return res;
        }

        public PvpCommandResult SubmitBotOrClientCommand(CampaignCommand cmd)
        {
            if (cmd == null) return PvpCommandResult.Fail("指令不能为空");
            if (cmd.Kind == CampaignCommandKind.RequestRematch) return HandleRematch(false);
            if (session == null) return PvpCommandResult.Fail("对局尚未开始");
            if (cmd.Side != CampaignSide.East) return PvpCommandResult.Fail("客机/AI 仅可操控东军");
            PvpCommandResult res = session.Execute(cmd);
            if (res.Ok)
            {
                if (cmd.Kind == CampaignCommandKind.SubmitLoadout)
                {
                    clientRoster = new List<string>(session.InternalState.EastRoster);
                    clientStratagemId = session.InternalState.EastStratagemId;
                }
                else if (cmd.Kind == CampaignCommandKind.SelectStratagem)
                {
                    clientStratagemId = session.InternalState.EastStratagemId;
                }
            }
            return res;
        }

        public void SendEmote(int emoteId, string senderName)
        {
            var payload = new PvpEmotePayload { EmoteId = emoteId, FromHost = true, SenderName = senderName ?? "西军军师" };
            if (hostTransport != null && hostTransport.IsConnected)
            {
                SendPacket(PvpPacketKind.Emote, payload);
            }
        }

        public List<PvpEmotePayload> DrainEmotes()
        {
            var copy = new List<PvpEmotePayload>(receivedEmotes);
            receivedEmotes.Clear();
            return copy;
        }

        public void Update(float deltaSeconds)
        {
            if (hostTransport != null)
            {
                pollBuffer.Clear();
                hostTransport.Poll(pollBuffer);
                for (int i = 0; i < pollBuffer.Count; i++)
                    HandlePacket(pollBuffer[i]);

                if (HandshakeAccepted && !PeerDisconnectedPermanently)
                {
                    if (!hostTransport.IsConnected)
                    {
                        if (!WaitingForReconnect)
                        {
                            WaitingForReconnect = true;
                            awaitingRehandshake = true;
                            ReconnectGraceRemaining = PvpCampaignClientSession.ReconnectGraceSeconds;
                        }
                        ReconnectGraceRemaining = Math.Max(0f, ReconnectGraceRemaining - Math.Max(0f, deltaSeconds));
                        if (ReconnectGraceRemaining <= 0f)
                        {
                            PeerDisconnectedPermanently = true;
                            WaitingForReconnect = false;
                            awaitingRehandshake = false;
                        }
                        return;
                    }
                    else if (WaitingForReconnect && !awaitingRehandshake)
                    {
                        WaitingForReconnect = false;
                    }
                }
            }

            if (session == null || WaitingForReconnect) return;

            session.Tick(deltaSeconds);

            int interval = catalog.Balance != null && catalog.Balance.SnapshotIntervalSteps > 0
                ? catalog.Balance.SnapshotIntervalSteps
                : 3;
            if (hostTransport != null && hostTransport.IsConnected &&
                (session.FixedStepCount - lastSnapshotStep >= interval || session.Phase == CampaignPhase.MatchResult))
            {
                lastSnapshotStep = session.FixedStepCount;
                SendSnapshotAndEvents(PvpPacketKind.Snapshot);
            }
        }

        public CampaignSnapshot BuildHostSnapshot(int sequence = 0)
        {
            if (session == null) return null;
            CampaignSnapshot snap = session.BuildSnapshot(CampaignSide.West, false, sequence);
            snap.HostRematchRequested = hostRematchRequested;
            snap.ClientRematchRequested = clientRematchRequested;
            return snap;
        }

        public List<CampaignEventDto> DrainHostEvents()
        {
            return session != null ? session.DrainViewEvents(CampaignSide.West, false) : new List<CampaignEventDto>();
        }

        private void CreateNewSession()
        {
            hostRematchRequested = false;
            clientRematchRequested = false;
            lastSnapshotStep = 0;
            session = new PvpCampaignSession(baseDb, catalog, mapId, hostRoster, clientRoster, hostStratagemId, clientStratagemId, matchSeed++);
            if (hostTransport != null && hostTransport.IsConnected)
            {
                SendSnapshotAndEvents(PvpPacketKind.FullSync);
            }
        }

        private PvpCommandResult HandleRematch(bool fromHost)
        {
            if (session == null || session.Phase != CampaignPhase.MatchResult)
                return PvpCommandResult.Fail("仅终局可发起再战");
            if (fromHost) hostRematchRequested = true;
            else clientRematchRequested = true;

            if (hostRematchRequested && clientRematchRequested)
            {
                CreateNewSession();
            }
            else if (hostTransport != null && hostTransport.IsConnected)
            {
                SendSnapshotAndEvents(PvpPacketKind.Snapshot);
            }
            return PvpCommandResult.Success();
        }

        private void HandlePacket(PvpPacket pkt)
        {
            if (pkt == null) return;
            if (pkt.Kind == PvpPacketKind.Handshake)
            {
                PvpHandshakePayload req = codec.Deserialize<PvpHandshakePayload>(pkt.PayloadJson);
                if (PeerDisconnectedPermanently)
                {
                    SendPacket(PvpPacketKind.HandshakeAck, new PvpHandshakeAckPayload
                    {
                        Accepted = false,
                        Reason = "重连窗口已超时，对局已锁定",
                        ProtocolVersion = catalog.ProtocolVersion,
                        MapHash = catalog.MapHash,
                        MapId = mapId
                    });
                    return;
                }
                if (req == null || req.ProtocolVersion != catalog.ProtocolVersion)
                {
                    SendPacket(PvpPacketKind.HandshakeAck, new PvpHandshakeAckPayload
                    {
                        Accepted = false,
                        Reason = "协议版本不匹配（需 " + catalog.ProtocolVersion + "）",
                        ProtocolVersion = catalog.ProtocolVersion,
                        MapHash = catalog.MapHash,
                        MapId = mapId
                    });
                    return;
                }
                if (req.MapHash != catalog.MapHash)
                {
                    SendPacket(PvpPacketKind.HandshakeAck, new PvpHandshakeAckPayload
                    {
                        Accepted = false,
                        Reason = "地图校验值不一致，请同步至同一版本",
                        ProtocolVersion = catalog.ProtocolVersion,
                        MapHash = catalog.MapHash,
                        MapId = mapId
                    });
                    return;
                }

                if (req.RosterHeroIds != null && req.RosterHeroIds.Count > 0)
                    clientRoster = new List<string>(req.RosterHeroIds);
                if (!string.IsNullOrEmpty(req.StratagemId))
                    clientStratagemId = req.StratagemId;

                bool isReconnect = HandshakeAccepted && WaitingForReconnect;
                HandshakeAccepted = true;
                awaitingRehandshake = false;
                WaitingForReconnect = false;
                ReconnectGraceRemaining = PvpCampaignClientSession.ReconnectGraceSeconds;

                SendPacket(PvpPacketKind.HandshakeAck, new PvpHandshakeAckPayload
                {
                    Accepted = true,
                    Reason = isReconnect ? "reconnected" : "ok",
                    ProtocolVersion = catalog.ProtocolVersion,
                    MapHash = catalog.MapHash,
                    MapId = mapId
                });

                if (session == null) CreateNewSession();
                else SendSnapshotAndEvents(PvpPacketKind.FullSync);
                return;
            }

            if (!HandshakeAccepted) return;

            if (pkt.Kind == PvpPacketKind.Heartbeat)
            {
                SendPacket(PvpPacketKind.Heartbeat, pkt.PayloadJson ?? "");
                return;
            }

            if (pkt.Kind == PvpPacketKind.Emote)
            {
                PvpEmotePayload emote = codec.Deserialize<PvpEmotePayload>(pkt.PayloadJson);
                if (emote != null) receivedEmotes.Add(emote);
                return;
            }

            if (pkt.Kind == PvpPacketKind.Command)
            {
                CampaignCommand cmd = codec.Deserialize<CampaignCommand>(pkt.PayloadJson);
                PvpCommandResult res;
                if (cmd == null) res = PvpCommandResult.Fail("无效指令载荷");
                else if (cmd.Kind == CampaignCommandKind.RequestRematch) res = HandleRematch(false);
                else if (cmd.Side != CampaignSide.East) res = PvpCommandResult.Fail("严禁越权操控对方阵营");
                else
                {
                    res = session != null ? session.Execute(cmd) : PvpCommandResult.Fail("对局未就绪");
                    if (res.Ok && session != null)
                    {
                        if (cmd.Kind == CampaignCommandKind.SubmitLoadout)
                        {
                            clientRoster = new List<string>(session.InternalState.EastRoster);
                            clientStratagemId = session.InternalState.EastStratagemId;
                        }
                        else if (cmd.Kind == CampaignCommandKind.SelectStratagem)
                        {
                            clientStratagemId = session.InternalState.EastStratagemId;
                        }
                    }
                }

                if (!res.Ok)
                {
                    SendPacket(PvpPacketKind.CommandReject, res);
                }
            }
        }

        private void SendSnapshotAndEvents(PvpPacketKind kind)
        {
            if (session == null) return;
            LastSnapshotSequence++;
            CampaignSnapshot clientSnap = session.BuildSnapshot(CampaignSide.East, false, LastSnapshotSequence);
            clientSnap.HostRematchRequested = hostRematchRequested;
            clientSnap.ClientRematchRequested = clientRematchRequested;
            SendPacket(kind, clientSnap);

            List<CampaignEventDto> evs = session.DrainViewEvents(CampaignSide.East, false);
            if (evs.Count > 0)
            {
                SendPacket(PvpPacketKind.Events, new CampaignEventBatchPayload { Events = evs });
            }
        }

        private void SendPacket<T>(PvpPacketKind kind, T payload)
        {
            if (hostTransport == null || !hostTransport.IsConnected) return;
            packetSequence++;
            string json = payload is string ? (payload as string) : codec.Serialize(payload);
            hostTransport.Send(new PvpPacket
            {
                Kind = kind,
                Sequence = packetSequence,
                PayloadJson = json
            });
        }
    }
}
