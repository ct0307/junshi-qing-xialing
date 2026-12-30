using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace YanyiSandpan.Domain
{
    // 纯 .NET System.Net.Sockets 局域网传输层（UDP 房间发现 + TCP 长度头帧长连接，零第三方框架）。
    public sealed class LanPvpTransport : IPvpTransport, IDisposable
    {
        public const int DefaultDiscoveryPort = 39421;
        public const int DefaultTcpPort = 39422;
        private const int MaxFrameBytes = 256 * 1024;
        private const string BeaconPrefix = "YANYI_PVP_V1|";

        public bool IsHost { get; private set; }
        public bool IsConnected { get { return connected && !disposed; } }
        public int BoundTcpPort { get; private set; }
        public string LocalAddress { get; private set; }
        public string LastError { get; private set; }

        private readonly int discoveryPort;
        private readonly int preferredTcpPort;
        private readonly object socketLock = new object();
        private readonly object sendLock = new object();
        private readonly object inboxLock = new object();
        private readonly object discoveryLock = new object();
        private readonly Queue<PvpPacket> inbox = new Queue<PvpPacket>();
        private readonly Queue<PvpRoomInfo> discoveredQueue = new Queue<PvpRoomInfo>();

        private volatile bool disposed;
        private volatile bool connected;
        private volatile bool hostRunning;
        private volatile bool discoveryRunning;

        private TcpListener tcpListener;
        private TcpClient activeClient;
        private NetworkStream activeStream;
        private UdpClient beaconUdp;
        private UdpClient discoveryUdp;
        private PvpRoomInfo hostedRoom;
        private Action<PvpRoomInfo> onRoomFoundCallback;

        public LanPvpTransport(int discoveryPort = DefaultDiscoveryPort, int preferredTcpPort = DefaultTcpPort)
        {
            this.discoveryPort = discoveryPort > 0 ? discoveryPort : DefaultDiscoveryPort;
            this.preferredTcpPort = preferredTcpPort >= 0 ? preferredTcpPort : DefaultTcpPort;
            LocalAddress = ResolveLocalIpv4();
            LastError = "";
        }

        public void StartHost(PvpRoomInfo roomInfo)
        {
            if (disposed) return;
            StopHostResources();
            CloseActiveClient();

            IsHost = true;
            LastError = "";
            hostedRoom = roomInfo ?? new PvpRoomInfo { RoomName = "博望演武房" };
            int bindPort = hostedRoom.Port > 0 ? hostedRoom.Port : preferredTcpPort;

            try
            {
                tcpListener = new TcpListener(IPAddress.Any, bindPort);
                tcpListener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                tcpListener.Start();
                BoundTcpPort = ((IPEndPoint)tcpListener.LocalEndpoint).Port;
                LocalAddress = ResolveLocalIpv4();
                hostedRoom.Port = BoundTcpPort;
                hostedRoom.Endpoint = LocalAddress + ":" + BoundTcpPort;
                hostRunning = true;

                var acceptThread = new Thread(HostAcceptLoop) { IsBackground = true, Name = "PvpLanAccept" };
                acceptThread.Start();

                var beaconThread = new Thread(HostBeaconLoop) { IsBackground = true, Name = "PvpLanBeacon" };
                beaconThread.Start();
            }
            catch (Exception ex)
            {
                LastError = "创建局域网房间失败：" + ex.Message;
                StopHostResources();
            }
        }

        public void StartDiscovery(Action<PvpRoomInfo> onRoomFound)
        {
            if (disposed) return;
            StopDiscovery();
            onRoomFoundCallback = onRoomFound;
            discoveryRunning = true;

            try
            {
                discoveryUdp = new UdpClient();
                discoveryUdp.ExclusiveAddressUse = false;
                discoveryUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                discoveryUdp.Client.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
                discoveryUdp.Client.ReceiveTimeout = 300;

                var listenThread = new Thread(DiscoveryListenLoop) { IsBackground = true, Name = "PvpLanDiscovery" };
                listenThread.Start();
            }
            catch (Exception ex)
            {
                LastError = "局域网扫描初始化失败（仍可使用手动 IP 直连）：" + ex.Message;
                StopDiscovery();
            }
        }

        public void StopDiscovery()
        {
            discoveryRunning = false;
            UdpClient udp = discoveryUdp;
            discoveryUdp = null;
            if (udp != null)
            {
                try { udp.Close(); } catch { }
            }
        }

        public void Connect(string endpoint)
        {
            if (disposed) return;
            StopHostResources();
            CloseActiveClient();

            IsHost = false;
            LastError = "";

            string host;
            int port;
            if (!TryParseEndpoint(endpoint, preferredTcpPort > 0 ? preferredTcpPort : DefaultTcpPort, out host, out port))
            {
                LastError = "房间地址格式无效，请输入 IP 或 IP:端口";
                return;
            }

            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult ar = client.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(2500, false))
                {
                    try { client.Close(); } catch { }
                    LastError = "连接房主超时，请核对局域网 IP 与端口";
                    return;
                }
                client.EndConnect(ar);
                AttachClientSocket(client);
            }
            catch (Exception ex)
            {
                if (client != null) { try { client.Close(); } catch { } }
                LastError = "连接房主失败：" + ex.Message;
            }
        }

        public void Send(PvpPacket packet)
        {
            if (disposed || !connected || packet == null) return;
            byte[] frame = EncodeFrame(packet);
            lock (sendLock)
            {
                NetworkStream stream;
                lock (socketLock) { stream = activeStream; }
                if (stream == null || !connected) return;
                try
                {
                    stream.Write(frame, 0, frame.Length);
                    stream.Flush();
                }
                catch
                {
                    MarkCurrentClientDropped(stream);
                }
            }
        }

        public void Poll(List<PvpPacket> received)
        {
            // 先在调用者主线程派发已发现的局域网房间，确保 Unity UI 回调线程安全。
            Action<PvpRoomInfo> cb = onRoomFoundCallback;
            if (cb != null)
            {
                List<PvpRoomInfo> foundBatch = null;
                lock (discoveryLock)
                {
                    if (discoveredQueue.Count > 0)
                    {
                        foundBatch = new List<PvpRoomInfo>(discoveredQueue.Count);
                        while (discoveredQueue.Count > 0) foundBatch.Add(discoveredQueue.Dequeue());
                    }
                }
                if (foundBatch != null)
                {
                    for (int i = 0; i < foundBatch.Count; i++) cb(foundBatch[i]);
                }
            }

            if (received == null) return;
            lock (inboxLock)
            {
                while (inbox.Count > 0) received.Add(inbox.Dequeue());
            }
        }

        public void Disconnect()
        {
            StopDiscovery();
            StopHostResources();
            CloseActiveClient();
        }

        // 仅用于自动化测试模拟网络闪断（保持房主监听存活，客机可重连）。
        public void SimulateDropForTest()
        {
            CloseActiveClient();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Disconnect();
        }

        public static string ResolveLocalIpv4()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                string fallback = null;
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = nic.GetIPProperties();
                    for (int j = 0; j < props.UnicastAddresses.Count; j++)
                    {
                        IPAddress addr = props.UnicastAddresses[j].Address;
                        if (addr.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr)) continue;
                        string ip = addr.ToString();
                        if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                            return ip;
                        if (fallback == null) fallback = ip;
                    }
                }
                if (!string.IsNullOrEmpty(fallback)) return fallback;
            }
            catch
            {
            }
            return "127.0.0.1";
        }

        private void HostAcceptLoop()
        {
            while (hostRunning && !disposed)
            {
                TcpListener listener = tcpListener;
                if (listener == null) break;
                try
                {
                    TcpClient incoming = listener.AcceptTcpClient();
                    if (!hostRunning || disposed)
                    {
                        try { incoming.Close(); } catch { }
                        break;
                    }
                    AttachClientSocket(incoming);
                }
                catch
                {
                    if (!hostRunning || disposed) break;
                    Thread.Sleep(50);
                }
            }
        }

        private void AttachClientSocket(TcpClient client)
        {
            client.NoDelay = true;
            NetworkStream stream = client.GetStream();
            TcpClient previous;
            lock (socketLock)
            {
                previous = activeClient;
                activeClient = client;
                activeStream = stream;
                connected = true;
            }
            if (previous != null && !ReferenceEquals(previous, client))
            {
                try { previous.Close(); } catch { }
            }

            var readThread = new Thread(() => ReadLoop(client, stream)) { IsBackground = true, Name = "PvpLanRead" };
            readThread.Start();
        }

        private void ReadLoop(TcpClient client, NetworkStream stream)
        {
            var lenBuf = new byte[4];
            try
            {
                while (!disposed)
                {
                    if (!ReadExact(stream, lenBuf, 0, 4)) break;
                    int bodyLen = ReadInt32LittleEndian(lenBuf, 0);
                    if (bodyLen < 5 || bodyLen > MaxFrameBytes) break;

                    var body = new byte[bodyLen];
                    if (!ReadExact(stream, body, 0, bodyLen)) break;

                    var packet = new PvpPacket
                    {
                        Kind = (PvpPacketKind)body[0],
                        Sequence = ReadInt32LittleEndian(body, 1),
                        PayloadJson = bodyLen > 5 ? Encoding.UTF8.GetString(body, 5, bodyLen - 5) : ""
                    };
                    lock (inboxLock) { inbox.Enqueue(packet); }
                }
            }
            catch
            {
            }
            finally
            {
                MarkCurrentClientDropped(stream);
                try { client.Close(); } catch { }
            }
        }

        private void MarkCurrentClientDropped(NetworkStream stream)
        {
            lock (socketLock)
            {
                if (ReferenceEquals(activeStream, stream))
                {
                    connected = false;
                    activeStream = null;
                    activeClient = null;
                }
            }
        }

        private void HostBeaconLoop()
        {
            try
            {
                beaconUdp = new UdpClient();
                beaconUdp.EnableBroadcast = true;
                var broadcastEp = new IPEndPoint(IPAddress.Broadcast, discoveryPort);
                var loopbackEp = new IPEndPoint(IPAddress.Loopback, discoveryPort);

                while (hostRunning && !disposed)
                {
                    PvpRoomInfo info = hostedRoom;
                    if (info != null && BoundTcpPort > 0)
                    {
                        string msg = BeaconPrefix
                            + SanitizeField(info.ProtocolVersion) + "|"
                            + SanitizeField(info.MapHash) + "|"
                            + BoundTcpPort + "|"
                            + SanitizeField(info.RoomName) + "|"
                            + SanitizeField(info.HostName);
                        byte[] bytes = Encoding.UTF8.GetBytes(msg);
                        try { beaconUdp.Send(bytes, bytes.Length, broadcastEp); } catch { }
                        try { beaconUdp.Send(bytes, bytes.Length, loopbackEp); } catch { }
                    }
                    for (int i = 0; i < 8 && hostRunning && !disposed; i++)
                        Thread.Sleep(100);
                }
            }
            catch
            {
            }
            finally
            {
                UdpClient udp = beaconUdp;
                beaconUdp = null;
                if (udp != null) { try { udp.Close(); } catch { } }
            }
        }

        private void DiscoveryListenLoop()
        {
            while (discoveryRunning && !disposed)
            {
                UdpClient udp = discoveryUdp;
                if (udp == null) break;
                try
                {
                    var remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = udp.Receive(ref remote);
                    if (data == null || data.Length == 0) continue;
                    string text = Encoding.UTF8.GetString(data);
                    if (!text.StartsWith(BeaconPrefix, StringComparison.Ordinal)) continue;
                    string[] parts = text.Substring(BeaconPrefix.Length).Split('|');
                    if (parts.Length < 5) continue;
                    int port;
                    if (!int.TryParse(parts[2], out port) || port <= 0) continue;

                    string ip = remote.Address != null ? remote.Address.ToString() : "127.0.0.1";
                    var room = new PvpRoomInfo
                    {
                        ProtocolVersion = parts[0],
                        MapHash = parts[1],
                        Port = port,
                        RoomName = parts[3],
                        HostName = parts[4],
                        MapId = "pvp_bowang",
                        Endpoint = ip + ":" + port
                    };
                    lock (discoveryLock)
                    {
                        if (discoveredQueue.Count < 32) discoveredQueue.Enqueue(room);
                    }
                }
                catch (SocketException)
                {
                    // ReceiveTimeout 正常轮询退出点
                }
                catch
                {
                    if (!discoveryRunning || disposed) break;
                }
            }
        }

        private void StopHostResources()
        {
            hostRunning = false;
            TcpListener listener = tcpListener;
            tcpListener = null;
            if (listener != null) { try { listener.Stop(); } catch { } }

            UdpClient udp = beaconUdp;
            beaconUdp = null;
            if (udp != null) { try { udp.Close(); } catch { } }
            BoundTcpPort = 0;
        }

        private void CloseActiveClient()
        {
            TcpClient client;
            lock (socketLock)
            {
                connected = false;
                client = activeClient;
                activeClient = null;
                activeStream = null;
            }
            if (client != null) { try { client.Close(); } catch { } }
        }

        private static byte[] EncodeFrame(PvpPacket packet)
        {
            byte[] payload = string.IsNullOrEmpty(packet.PayloadJson)
                ? new byte[0]
                : Encoding.UTF8.GetBytes(packet.PayloadJson);
            int bodyLen = 1 + 4 + payload.Length;
            var frame = new byte[4 + bodyLen];
            WriteInt32LittleEndian(frame, 0, bodyLen);
            frame[4] = (byte)packet.Kind;
            WriteInt32LittleEndian(frame, 5, packet.Sequence);
            if (payload.Length > 0)
                Buffer.BlockCopy(payload, 0, frame, 9, payload.Length);
            return frame;
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int offset, int count)
        {
            int readTotal = 0;
            while (readTotal < count)
            {
                int n = stream.Read(buffer, offset + readTotal, count - readTotal);
                if (n <= 0) return false;
                readTotal += n;
            }
            return true;
        }

        private static void WriteInt32LittleEndian(byte[] buf, int offset, int value)
        {
            buf[offset] = (byte)(value & 0xFF);
            buf[offset + 1] = (byte)((value >> 8) & 0xFF);
            buf[offset + 2] = (byte)((value >> 16) & 0xFF);
            buf[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static int ReadInt32LittleEndian(byte[] buf, int offset)
        {
            return buf[offset]
                | (buf[offset + 1] << 8)
                | (buf[offset + 2] << 16)
                | (buf[offset + 3] << 24);
        }

        private static bool TryParseEndpoint(string endpoint, int defaultPort, out string host, out int port)
        {
            host = "";
            port = defaultPort;
            if (string.IsNullOrEmpty(endpoint)) return false;
            string trimmed = endpoint.Trim();
            int colon = trimmed.LastIndexOf(':');
            if (colon > 0 && colon < trimmed.Length - 1)
            {
                host = trimmed.Substring(0, colon).Trim();
                if (!int.TryParse(trimmed.Substring(colon + 1).Trim(), out port) || port <= 0 || port > 65535)
                    return false;
                return host.Length > 0;
            }
            host = trimmed;
            return host.Length > 0;
        }

        private static string SanitizeField(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("|", " ").Replace("\r", "").Replace("\n", "");
        }
    }
}
