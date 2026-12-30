using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public enum PvpAiTier
    {
        Novice = 0,
        Standard = 1,
        Master = 2
    }

    public enum PvpPacketKind
    {
        Handshake = 1,
        HandshakeAck = 2,
        Command = 3,
        CommandReject = 4,
        Snapshot = 5,
        Events = 6,
        Heartbeat = 7,
        FullSync = 8,
        Emote = 9
    }

    public enum PvpMatchWinner
    {
        Draw = 0,
        Host = 1,
        Client = 2
    }

    [Serializable]
    public sealed class PvpCommandResult
    {
        public bool Ok;
        public string Error;

        public static PvpCommandResult Success()
        {
            return new PvpCommandResult { Ok = true, Error = "" };
        }

        public static PvpCommandResult Fail(string error)
        {
            return new PvpCommandResult { Ok = false, Error = string.IsNullOrEmpty(error) ? "非法指令" : error };
        }
    }

    [Serializable]
    public sealed class PvpRoomInfo
    {
        public string RoomName;
        public string HostName;
        public string MapId;
        public string ProtocolVersion;
        public string MapHash;
        public string Endpoint;
        public int Port;
    }

    [Serializable]
    public sealed class PvpHandshakePayload
    {
        public string ProtocolVersion;
        public string MapHash;
        public string PlayerName;
        public List<string> RosterHeroIds;
        public string StratagemId;
    }

    [Serializable]
    public sealed class PvpHandshakeAckPayload
    {
        public bool Accepted;
        public string Reason;
        public string ProtocolVersion;
        public string MapHash;
        public string MapId;
    }

    [Serializable]
    public sealed class PvpEmotePayload
    {
        public int EmoteId;
        public bool FromHost;
        public string SenderName;
    }

    [Serializable]
    public sealed class PvpPacket
    {
        public PvpPacketKind Kind;
        public int Sequence;
        public string PayloadJson;
    }

    public interface IPvpJsonCodec
    {
        string Serialize<T>(T value);
        T Deserialize<T>(string json);
    }

    public interface IPvpTransport
    {
        bool IsHost { get; }
        bool IsConnected { get; }
        void StartHost(PvpRoomInfo roomInfo);
        void StartDiscovery(Action<PvpRoomInfo> onRoomFound);
        void StopDiscovery();
        void Connect(string endpoint);
        void Send(PvpPacket packet);
        void Poll(List<PvpPacket> received);
        void Disconnect();
    }
}
