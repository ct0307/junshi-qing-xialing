using System;
using System.Collections.Generic;

namespace YanyiSandpan.Domain
{
    public sealed class LoopbackPvpTransport : IPvpTransport
    {
        public sealed class Pair
        {
            public LoopbackPvpTransport Host;
            public LoopbackPvpTransport Client;
        }

        private readonly Queue<PvpPacket> inbox = new Queue<PvpPacket>();
        private LoopbackPvpTransport peer;
        private PvpRoomInfo hostedRoom;

        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }

        public static Pair CreatePair()
        {
            var host = new LoopbackPvpTransport { IsHost = true };
            var client = new LoopbackPvpTransport { IsHost = false };
            host.peer = client;
            client.peer = host;
            return new Pair { Host = host, Client = client };
        }

        public void StartHost(PvpRoomInfo roomInfo)
        {
            hostedRoom = roomInfo;
        }

        public void StartDiscovery(Action<PvpRoomInfo> onRoomFound)
        {
            if (peer != null && peer.hostedRoom != null && onRoomFound != null)
                onRoomFound(peer.hostedRoom);
        }

        public void StopDiscovery()
        {
        }

        public void Connect(string endpoint)
        {
            IsConnected = true;
            if (peer != null) peer.IsConnected = true;
        }

        public void Send(PvpPacket packet)
        {
            if (IsConnected && peer != null && packet != null)
                peer.inbox.Enqueue(packet);
        }

        public void Poll(List<PvpPacket> received)
        {
            if (received == null) return;
            while (inbox.Count > 0) received.Add(inbox.Dequeue());
        }

        public void Disconnect()
        {
            IsConnected = false;
            if (peer != null) peer.IsConnected = false;
        }
    }
}
