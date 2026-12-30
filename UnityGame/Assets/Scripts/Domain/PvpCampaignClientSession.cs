using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    // 沙盘会战客机联机会话：负责握手、6 将军阵上行、防窥快照消费、3s 心跳 RTT 与 15s 自动重连。
    public sealed class PvpCampaignClientSession
    {
        public const float HeartbeatIntervalSeconds = 3.0f;
        public const float ReconnectGraceSeconds = 15.0f;

        private readonly IPvpTransport transport;
        private readonly IPvpJsonCodec codec;
        private readonly string protocolVersion;
        private readonly string mapHash;
        private readonly string playerName;
        private readonly List<string> rosterHeroIds;
        private readonly string stratagemId;
        private readonly List<PvpPacket> pollBuffer = new List<PvpPacket>();
        private readonly List<CampaignEventDto> eventQueue = new List<CampaignEventDto>();
        private readonly List<PvpEmotePayload> emoteQueue = new List<PvpEmotePayload>();

        private string lastEndpoint = "";
        private int sequence;
        private float heartbeatTimer;
        private float clockSeconds;
        private float lastHeartbeatSentAt = -1f;
        private bool wasConnected;

        public bool HandshakeAccepted { get; private set; }
        public string HandshakeError { get; private set; }
        public string ActiveMapId { get; private set; }
        public string LastRejectReason { get; private set; }
        public float RttMilliseconds { get; private set; }
        public bool WaitingForReconnect { get; private set; }
        public float ReconnectGraceRemaining { get; private set; }
        public bool ConnectionLostPermanently { get; private set; }
        public CampaignSnapshot LatestSnapshot { get; private set; }

        public PvpCampaignClientSession(
            IPvpTransport transport,
            IPvpJsonCodec codec,
            string protocolVersion,
            string mapHash,
            string playerName,
            IList<string> rosterHeroIds,
            string stratagemId)
        {
            if (transport == null) throw new ArgumentNullException("transport");
            if (codec == null) throw new ArgumentNullException("codec");
            this.transport = transport;
            this.codec = codec;
            this.protocolVersion = protocolVersion ?? "pvp-campaign-v1";
            this.mapHash = mapHash ?? "";
            this.playerName = string.IsNullOrEmpty(playerName) ? "客军军师" : playerName;
            this.rosterHeroIds = rosterHeroIds != null ? new List<string>(rosterHeroIds) : new List<string>();
            this.stratagemId = stratagemId ?? "camp_eight_mist";
            ReconnectGraceRemaining = ReconnectGraceSeconds;
            HandshakeError = "";
            LastRejectReason = "";
            ActiveMapId = "pvp_bowang";
        }

        public void ConnectAndHandshake(string endpoint)
        {
            lastEndpoint = endpoint ?? "";
            ConnectionLostPermanently = false;
            WaitingForReconnect = false;
            ReconnectGraceRemaining = ReconnectGraceSeconds;
            HandshakeAccepted = false;
            HandshakeError = "";
            transport.Connect(lastEndpoint);
            if (transport.IsConnected)
            {
                wasConnected = true;
                SendHandshake();
            }
        }

        public void SendCommand(CampaignCommand cmd)
        {
            if (cmd == null || !HandshakeAccepted || !transport.IsConnected) return;
            cmd.Side = CampaignSide.East;
            SendPacket(PvpPacketKind.Command, cmd);
        }

        public void SendEmote(int emoteId)
        {
            if (!HandshakeAccepted || !transport.IsConnected) return;
            SendPacket(PvpPacketKind.Emote, new PvpEmotePayload
            {
                EmoteId = emoteId,
                FromHost = false,
                SenderName = playerName
            });
        }

        public void Update(float deltaSeconds)
        {
            float dt = Math.Max(0f, deltaSeconds);
            clockSeconds += dt;

            pollBuffer.Clear();
            transport.Poll(pollBuffer);
            for (int i = 0; i < pollBuffer.Count; i++)
                HandlePacket(pollBuffer[i]);

            if (transport.IsConnected)
            {
                wasConnected = true;
                if (HandshakeAccepted)
                {
                    WaitingForReconnect = false;
                    heartbeatTimer += dt;
                    if (heartbeatTimer >= HeartbeatIntervalSeconds)
                    {
                        heartbeatTimer = 0f;
                        lastHeartbeatSentAt = clockSeconds;
                        SendPacket(PvpPacketKind.Heartbeat, clockSeconds.ToString("R"));
                    }
                }
            }
            else if (wasConnected && !ConnectionLostPermanently)
            {
                WaitingForReconnect = true;
                ReconnectGraceRemaining = Math.Max(0f, ReconnectGraceRemaining - dt);
                if (ReconnectGraceRemaining <= 0f)
                {
                    ConnectionLostPermanently = true;
                    WaitingForReconnect = false;
                }
            }
        }

        public bool TryReconnectOnce()
        {
            if (ConnectionLostPermanently) return false;
            transport.Connect(lastEndpoint);
            if (transport.IsConnected)
            {
                SendHandshake();
                return true;
            }
            return false;
        }

        public List<CampaignEventDto> DrainEvents()
        {
            var copy = new List<CampaignEventDto>(eventQueue);
            eventQueue.Clear();
            return copy;
        }

        public List<PvpEmotePayload> DrainEmotes()
        {
            var copy = new List<PvpEmotePayload>(emoteQueue);
            emoteQueue.Clear();
            return copy;
        }

        public string ConsumeRejectReason()
        {
            string reason = LastRejectReason;
            LastRejectReason = "";
            return reason;
        }

        private void SendHandshake()
        {
            SendPacket(PvpPacketKind.Handshake, new PvpHandshakePayload
            {
                ProtocolVersion = protocolVersion,
                MapHash = mapHash,
                PlayerName = playerName,
                RosterHeroIds = new List<string>(rosterHeroIds),
                StratagemId = stratagemId
            });
        }

        private void HandlePacket(PvpPacket pkt)
        {
            if (pkt == null) return;
            if (pkt.Kind == PvpPacketKind.HandshakeAck)
            {
                PvpHandshakeAckPayload ack = codec.Deserialize<PvpHandshakeAckPayload>(pkt.PayloadJson);
                if (ack != null && ack.Accepted)
                {
                    HandshakeAccepted = true;
                    HandshakeError = "";
                    WaitingForReconnect = false;
                    ReconnectGraceRemaining = ReconnectGraceSeconds;
                    if (!string.IsNullOrEmpty(ack.MapId)) ActiveMapId = ack.MapId;
                }
                else
                {
                    HandshakeAccepted = false;
                    HandshakeError = ack != null ? (ack.Reason ?? "握手被拒绝") : "握手响应无效";
                }
                return;
            }

            if (pkt.Kind == PvpPacketKind.Snapshot || pkt.Kind == PvpPacketKind.FullSync)
            {
                CampaignSnapshot snap = codec.Deserialize<CampaignSnapshot>(pkt.PayloadJson);
                if (snap != null) LatestSnapshot = snap;
                return;
            }

            if (pkt.Kind == PvpPacketKind.Events)
            {
                CampaignEventBatchPayload batch = codec.Deserialize<CampaignEventBatchPayload>(pkt.PayloadJson);
                if (batch != null && batch.Events != null)
                {
                    for (int i = 0; i < batch.Events.Count; i++)
                        eventQueue.Add(batch.Events[i]);
                    if (eventQueue.Count > 128) eventQueue.RemoveRange(0, eventQueue.Count - 128);
                }
                return;
            }

            if (pkt.Kind == PvpPacketKind.CommandReject)
            {
                PvpCommandResult res = codec.Deserialize<PvpCommandResult>(pkt.PayloadJson);
                if (res != null && !string.IsNullOrEmpty(res.Error))
                    LastRejectReason = res.Error;
                return;
            }

            if (pkt.Kind == PvpPacketKind.Heartbeat)
            {
                if (lastHeartbeatSentAt >= 0f)
                {
                    RttMilliseconds = Math.Max(0f, (clockSeconds - lastHeartbeatSentAt) * 1000f);
                    lastHeartbeatSentAt = -1f;
                }
                return;
            }

            if (pkt.Kind == PvpPacketKind.Emote)
            {
                PvpEmotePayload emote = codec.Deserialize<PvpEmotePayload>(pkt.PayloadJson);
                if (emote != null) emoteQueue.Add(emote);
            }
        }

        private void SendPacket<T>(PvpPacketKind kind, T payload)
        {
            sequence++;
            string json = payload is string ? (payload as string) : codec.Serialize(payload);
            transport.Send(new PvpPacket
            {
                Kind = kind,
                Sequence = sequence,
                PayloadJson = json
            });
        }
    }
}
