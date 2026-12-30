using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace YanyiSandpan.Domain
{
    // Phase 4 跨网 6 位房间码中继传输层：零第三方框架，直接对接 tools/pvp_relay_server.py 或 LocalRelayHub。
    // 复用与 LanPvpTransport 相同的 [4B 长度][1B 类型][4B 序号][UTF-8 负载] 二进制帧；Kind=0 为中继对端上下线控制帧。
    public sealed class RelayPvpTransport : IPvpTransport, IDisposable
    {
        public const int DefaultRelayPort = 39430;
        private const int MaxFrameBytes = 256 * 1024;
        private const byte ControlKind = 0;

        public bool IsHost { get; private set; }
        public bool IsConnected { get { return socketAlive && peerPaired && !disposed; } }
        public string RelayServerEndpoint { get; private set; }
        public string RoomCode { get; private set; }
        public string LastError { get; private set; }

        private readonly object socketLock = new object();
        private readonly object sendLock = new object();
        private readonly object inboxLock = new object();
        private readonly Queue<PvpPacket> inbox = new Queue<PvpPacket>();

        private volatile bool disposed;
        private volatile bool socketAlive;
        private volatile bool peerPaired;
        private bool everPaired;

        private TcpClient client;
        private NetworkStream stream;

        public RelayPvpTransport(string relayServerEndpoint)
        {
            RelayServerEndpoint = string.IsNullOrEmpty(relayServerEndpoint)
                ? ("127.0.0.1:" + DefaultRelayPort)
                : relayServerEndpoint.Trim();
            RoomCode = "";
            LastError = "";
        }

        public void StartHost(PvpRoomInfo roomInfo)
        {
            if (disposed) return;
            CloseSocketOnly();
            IsHost = true;
            LastError = "";
            RoomCode = "";
            peerPaired = false;
            everPaired = false;

            TcpClient sock;
            NetworkStream net;
            if (!OpenRelaySocket(out sock, out net)) return;

            string proto = roomInfo != null ? Sanitize(roomInfo.ProtocolVersion) : "pvp-bowang-v1";
            string hash = roomInfo != null ? Sanitize(roomInfo.MapHash) : "";
            string cmd = "CREATE|AUTO|" + proto + "|" + hash + "\n";

            try
            {
                sock.ReceiveTimeout = 3500;
                WriteUtf8Line(net, cmd);
                string resp = ReadLine(net);
                if (string.IsNullOrEmpty(resp) || !resp.StartsWith("OK|", StringComparison.Ordinal))
                {
                    LastError = ParseRelayError(resp, "中继创建房间失败");
                    CloseRaw(sock);
                    return;
                }
                RoomCode = resp.Substring(3).Trim().ToUpperInvariant();
                sock.ReceiveTimeout = 0;

                lock (socketLock)
                {
                    client = sock;
                    stream = net;
                    socketAlive = true;
                }
                var t = new Thread(() => HostWaitAndReadLoop(sock, net)) { IsBackground = true, Name = "PvpRelayHost" };
                t.Start();
            }
            catch (Exception ex)
            {
                LastError = "中继建房异常：" + ex.Message;
                CloseRaw(sock);
            }
        }

        public void StartDiscovery(Action<PvpRoomInfo> onRoomFound) { }
        public void StopDiscovery() { }

        public void Connect(string roomCode)
        {
            if (disposed) return;
            CloseSocketOnly();
            IsHost = false;
            LastError = "";
            peerPaired = false;

            string code = (roomCode ?? "").Trim().ToUpperInvariant();
            if (code.Length != 6)
            {
                LastError = "请输入 6 位房间码";
                return;
            }
            RoomCode = code;

            TcpClient sock;
            NetworkStream net;
            if (!OpenRelaySocket(out sock, out net)) return;

            string cmd = everPaired
                ? ("REJOIN|" + code + "|CLIENT\n")
                : ("JOIN|" + code + "\n");
            try
            {
                sock.ReceiveTimeout = 3500;
                WriteUtf8Line(net, cmd);
                string resp = ReadLine(net);
                if (string.IsNullOrEmpty(resp) || !resp.StartsWith("PAIRED|", StringComparison.Ordinal))
                {
                    LastError = ParseRelayError(resp, "房间码无效或已过期");
                    CloseRaw(sock);
                    return;
                }
                sock.ReceiveTimeout = 0;
                lock (socketLock)
                {
                    client = sock;
                    stream = net;
                    socketAlive = true;
                    peerPaired = true;
                    everPaired = true;
                }
                var t = new Thread(() => BinaryReadLoop(sock, net)) { IsBackground = true, Name = "PvpRelayClient" };
                t.Start();
            }
            catch (Exception ex)
            {
                LastError = "加入中继房间失败：" + ex.Message;
                CloseRaw(sock);
            }
        }

        public void Send(PvpPacket packet)
        {
            if (disposed || !IsConnected || packet == null) return;
            byte[] frame = EncodeFrame(packet);
            lock (sendLock)
            {
                NetworkStream net;
                lock (socketLock) { net = stream; }
                if (net == null || !IsConnected) return;
                try
                {
                    net.Write(frame, 0, frame.Length);
                    net.Flush();
                }
                catch
                {
                    MarkSocketDropped(net);
                }
            }
        }

        public void Poll(List<PvpPacket> received)
        {
            if (received == null) return;
            lock (inboxLock)
            {
                while (inbox.Count > 0) received.Add(inbox.Dequeue());
            }
        }

        public void Disconnect()
        {
            CloseSocketOnly();
        }

        public void SimulateDropForTest()
        {
            CloseSocketOnly();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CloseSocketOnly();
        }

        private void HostWaitAndReadLoop(TcpClient sock, NetworkStream net)
        {
            try
            {
                string line = ReadLine(net);
                if (disposed || string.IsNullOrEmpty(line) || !line.StartsWith("PAIRED|", StringComparison.Ordinal))
                {
                    MarkSocketDropped(net);
                    CloseRaw(sock);
                    return;
                }
                peerPaired = true;
                everPaired = true;
                BinaryReadLoop(sock, net);
            }
            catch
            {
                MarkSocketDropped(net);
                CloseRaw(sock);
            }
        }

        private void BinaryReadLoop(TcpClient sock, NetworkStream net)
        {
            var lenBuf = new byte[4];
            try
            {
                while (!disposed)
                {
                    if (!ReadExact(net, lenBuf, 0, 4)) break;
                    int bodyLen = ReadInt32LE(lenBuf, 0);
                    if (bodyLen < 5 || bodyLen > MaxFrameBytes) break;
                    var body = new byte[bodyLen];
                    if (!ReadExact(net, body, 0, bodyLen)) break;

                    byte kind = body[0];
                    int seq = ReadInt32LE(body, 1);
                    if (kind == ControlKind)
                    {
                        peerPaired = seq != 0;
                        continue;
                    }
                    var pkt = new PvpPacket
                    {
                        Kind = (PvpPacketKind)kind,
                        Sequence = seq,
                        PayloadJson = bodyLen > 5 ? Encoding.UTF8.GetString(body, 5, bodyLen - 5) : ""
                    };
                    lock (inboxLock) { inbox.Enqueue(pkt); }
                }
            }
            catch
            {
            }
            finally
            {
                MarkSocketDropped(net);
                CloseRaw(sock);
            }
        }

        private bool OpenRelaySocket(out TcpClient sock, out NetworkStream net)
        {
            sock = null;
            net = null;
            string host;
            int port;
            if (!TryParseEndpoint(RelayServerEndpoint, DefaultRelayPort, out host, out port))
            {
                LastError = "中继服务器地址格式无效";
                return false;
            }
            try
            {
                var tcp = new TcpClient();
                IAsyncResult ar = tcp.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(2500, false))
                {
                    CloseRaw(tcp);
                    LastError = "连接中继服务器超时";
                    return false;
                }
                tcp.EndConnect(ar);
                tcp.NoDelay = true;
                sock = tcp;
                net = tcp.GetStream();
                return true;
            }
            catch (Exception ex)
            {
                LastError = "无法连接中继服务器：" + ex.Message;
                return false;
            }
        }

        private void CloseSocketOnly()
        {
            TcpClient old;
            lock (socketLock)
            {
                socketAlive = false;
                peerPaired = false;
                old = client;
                client = null;
                stream = null;
            }
            CloseRaw(old);
        }

        private void MarkSocketDropped(NetworkStream net)
        {
            lock (socketLock)
            {
                if (ReferenceEquals(stream, net))
                {
                    socketAlive = false;
                    peerPaired = false;
                    stream = null;
                    client = null;
                }
            }
        }

        internal static byte[] EncodeFrame(PvpPacket packet)
        {
            byte[] payload = string.IsNullOrEmpty(packet.PayloadJson) ? new byte[0] : Encoding.UTF8.GetBytes(packet.PayloadJson);
            int bodyLen = 1 + 4 + payload.Length;
            var frame = new byte[4 + bodyLen];
            WriteInt32LE(frame, 0, bodyLen);
            frame[4] = (byte)packet.Kind;
            WriteInt32LE(frame, 5, packet.Sequence);
            if (payload.Length > 0) Buffer.BlockCopy(payload, 0, frame, 9, payload.Length);
            return frame;
        }

        internal static byte[] EncodeControlFrame(bool peerOnline)
        {
            var frame = new byte[9];
            WriteInt32LE(frame, 0, 5);
            frame[4] = ControlKind;
            WriteInt32LE(frame, 5, peerOnline ? 1 : 0);
            return frame;
        }

        internal static void WriteUtf8Line(NetworkStream net, string line)
        {
            byte[] data = Encoding.UTF8.GetBytes(line);
            net.Write(data, 0, data.Length);
            net.Flush();
        }

        internal static string ReadLine(NetworkStream net)
        {
            var bytes = new List<byte>(64);
            while (bytes.Count < 512)
            {
                int b = net.ReadByte();
                if (b < 0) return "";
                if (b == '\n') return Encoding.UTF8.GetString(bytes.ToArray()).Trim();
                if (b != '\r') bytes.Add((byte)b);
            }
            return "";
        }

        internal static bool ReadExact(NetworkStream net, byte[] buf, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = net.Read(buf, offset + total, count - total);
                if (n <= 0) return false;
                total += n;
            }
            return true;
        }

        internal static void WriteInt32LE(byte[] buf, int offset, int v)
        {
            buf[offset] = (byte)(v & 0xFF);
            buf[offset + 1] = (byte)((v >> 8) & 0xFF);
            buf[offset + 2] = (byte)((v >> 16) & 0xFF);
            buf[offset + 3] = (byte)((v >> 24) & 0xFF);
        }

        internal static int ReadInt32LE(byte[] buf, int offset)
        {
            return buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24);
        }

        private static string ParseRelayError(string resp, string fallback)
        {
            if (!string.IsNullOrEmpty(resp) && resp.StartsWith("ERR|", StringComparison.Ordinal))
                return resp.Substring(4).Trim();
            return fallback;
        }

        private static void CloseRaw(TcpClient c)
        {
            if (c != null) { try { c.Close(); } catch { } }
        }

        private static string Sanitize(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Replace("|", " ").Replace("\r", "").Replace("\n", "");
        }

        private static bool TryParseEndpoint(string ep, int defaultPort, out string host, out int port)
        {
            host = "";
            port = defaultPort;
            if (string.IsNullOrEmpty(ep)) return false;
            string t = ep.Trim();
            int colon = t.LastIndexOf(':');
            if (colon > 0 && colon < t.Length - 1)
            {
                host = t.Substring(0, colon).Trim();
                return host.Length > 0 && int.TryParse(t.Substring(colon + 1).Trim(), out port) && port > 0 && port <= 65535;
            }
            host = t;
            return host.Length > 0;
        }
    }

    // 轻量纯 C# 同协议本机中继集线器（与 tools/pvp_relay_server.py 逐字节协议一致，用于单测与内网中继测试）。
    public sealed class LocalRelayHub : IDisposable
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private sealed class RoomSlot
        {
            public string Code;
            public TcpClient Host;
            public NetworkStream HostStream;
            public TcpClient Client;
            public NetworkStream ClientStream;
            public readonly object Lock = new object();
        }

        public int BoundPort { get; private set; }

        private readonly TcpListener listener;
        private readonly Dictionary<string, RoomSlot> rooms = new Dictionary<string, RoomSlot>(StringComparer.OrdinalIgnoreCase);
        private readonly object roomsLock = new object();
        private readonly Random rng = new Random();
        private volatile bool running = true;

        public LocalRelayHub(int port = 0)
        {
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Start();
            BoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(AcceptLoop) { IsBackground = true, Name = "LocalRelayHubAccept" }.Start();
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient conn = listener.AcceptTcpClient();
                    conn.NoDelay = true;
                    new Thread(() => HandleConn(conn)) { IsBackground = true }.Start();
                }
                catch
                {
                    if (!running) break;
                }
            }
        }

        private void HandleConn(TcpClient conn)
        {
            RoomSlot room = null;
            bool isHost = false;
            NetworkStream net = conn.GetStream();
            try
            {
                string line = RelayPvpTransport.ReadLine(net);
                if (string.IsNullOrEmpty(line)) { conn.Close(); return; }
                string[] parts = line.Split('|');
                string op = parts[0].ToUpperInvariant();

                if (op == "CREATE")
                {
                    isHost = true;
                    lock (roomsLock)
                    {
                        string code = GenerateCode();
                        room = new RoomSlot { Code = code, Host = conn, HostStream = net };
                        rooms[code] = room;
                    }
                    RelayPvpTransport.WriteUtf8Line(net, "OK|" + room.Code + "\n");
                }
                else if (op == "JOIN")
                {
                    string code = parts.Length > 1 ? parts[1].Trim().ToUpperInvariant() : "";
                    lock (roomsLock) { rooms.TryGetValue(code, out room); }
                    if (room == null)
                    {
                        RelayPvpTransport.WriteUtf8Line(net, "ERR|房间码不存在或已过期\n");
                        conn.Close();
                        return;
                    }
                    NetworkStream hostStream;
                    lock (room.Lock)
                    {
                        room.Client = conn;
                        room.ClientStream = net;
                        hostStream = room.HostStream;
                    }
                    RelayPvpTransport.WriteUtf8Line(net, "PAIRED|" + room.Code + "\n");
                    if (hostStream != null)
                    {
                        try { RelayPvpTransport.WriteUtf8Line(hostStream, "PAIRED|" + room.Code + "\n"); } catch { }
                    }
                }
                else if (op == "REJOIN")
                {
                    string code = parts.Length > 1 ? parts[1].Trim().ToUpperInvariant() : "";
                    isHost = parts.Length > 2 && parts[2].Trim().Equals("HOST", StringComparison.OrdinalIgnoreCase);
                    lock (roomsLock) { rooms.TryGetValue(code, out room); }
                    if (room == null)
                    {
                        RelayPvpTransport.WriteUtf8Line(net, "ERR|房间已关闭\n");
                        conn.Close();
                        return;
                    }
                    NetworkStream peerStream;
                    lock (room.Lock)
                    {
                        if (isHost) { room.Host = conn; room.HostStream = net; peerStream = room.ClientStream; }
                        else { room.Client = conn; room.ClientStream = net; peerStream = room.HostStream; }
                    }
                    RelayPvpTransport.WriteUtf8Line(net, "PAIRED|" + room.Code + "\n");
                    if (peerStream != null)
                    {
                        byte[] onlineCtrl = RelayPvpTransport.EncodeControlFrame(true);
                        try { peerStream.Write(onlineCtrl, 0, onlineCtrl.Length); peerStream.Flush(); } catch { }
                    }
                }
                else
                {
                    RelayPvpTransport.WriteUtf8Line(net, "ERR|未知指令\n");
                    conn.Close();
                    return;
                }

                var lenBuf = new byte[4];
                while (running)
                {
                    if (!RelayPvpTransport.ReadExact(net, lenBuf, 0, 4)) break;
                    int bodyLen = RelayPvpTransport.ReadInt32LE(lenBuf, 0);
                    if (bodyLen < 5 || bodyLen > 256 * 1024) break;
                    var frame = new byte[4 + bodyLen];
                    Buffer.BlockCopy(lenBuf, 0, frame, 0, 4);
                    if (!RelayPvpTransport.ReadExact(net, frame, 4, bodyLen)) break;

                    NetworkStream peer;
                    lock (room.Lock) { peer = isHost ? room.ClientStream : room.HostStream; }
                    if (peer != null)
                    {
                        try { peer.Write(frame, 0, frame.Length); peer.Flush(); } catch { }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (room != null)
                {
                    NetworkStream notifyPeer = null;
                    lock (room.Lock)
                    {
                        if (isHost && ReferenceEquals(room.Host, conn))
                        {
                            room.Host = null;
                            room.HostStream = null;
                            notifyPeer = room.ClientStream;
                        }
                        else if (!isHost && ReferenceEquals(room.Client, conn))
                        {
                            room.Client = null;
                            room.ClientStream = null;
                            notifyPeer = room.HostStream;
                        }
                    }
                    if (notifyPeer != null)
                    {
                        byte[] offlineCtrl = RelayPvpTransport.EncodeControlFrame(false);
                        try { notifyPeer.Write(offlineCtrl, 0, offlineCtrl.Length); notifyPeer.Flush(); } catch { }
                    }
                }
                try { conn.Close(); } catch { }
            }
        }

        private string GenerateCode()
        {
            var chars = new char[6];
            for (int attempt = 0; attempt < 64; attempt++)
            {
                for (int i = 0; i < 6; i++) chars[i] = Alphabet[rng.Next(Alphabet.Length)];
                string code = new string(chars);
                if (!rooms.ContainsKey(code)) return code;
            }
            return "BW2026";
        }

        public void Dispose()
        {
            running = false;
            try { listener.Stop(); } catch { }
            lock (roomsLock)
            {
                foreach (RoomSlot r in rooms.Values)
                {
                    try { if (r.Host != null) r.Host.Close(); } catch { }
                    try { if (r.Client != null) r.Client.Close(); } catch { }
                }
                rooms.Clear();
            }
        }
    }
}
