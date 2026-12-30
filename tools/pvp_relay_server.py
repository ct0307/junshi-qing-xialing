"""零依赖 Python 3 跨网 6 位房间码中继服务（配套 RelayPvpTransport.cs）。

协议约定（纯 TCP 文本首行握手 + 透明转发 4 字节小端长度头二进制 PvpPacket 帧）：
  1. 房主建房：发送 "CREATE|<code_or_AUTO>|<protocol>|<maphash>\\n"
     回复 "OK|<ROOM_CODE>\\n"；待客机加入后向双方同时推送 "PAIRED|<ROOM_CODE>\\n" 并切入二进制帧透传。
  2. 客机加房：发送 "JOIN|<ROOM_CODE>\\n"
     成功则向双方推送 "PAIRED|<ROOM_CODE>\\n" 并切入透传；失败回复 "ERR|<中文原因>\\n"。
  3. 断线重连：发送 "REJOIN|<ROOM_CODE>|<HOST|CLIENT>\\n"
     成功回复 "PAIRED|<ROOM_CODE>\\n" 并接管原房间席位继续透传。
"""
from __future__ import annotations

import argparse
import random
import socket
import struct
import threading
import time
from dataclasses import dataclass, field

CODE_ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
MAX_FRAME_BYTES = 256 * 1024
ROOM_TTL_SECONDS = 600.0


@dataclass
class RelayRoom:
    code: str
    protocol: str
    map_hash: str
    host_sock: socket.socket | None = None
    client_sock: socket.socket | None = None
    last_active: float = field(default_factory=time.monotonic)
    lock: threading.Lock = field(default_factory=threading.Lock)


class PvpRelayServer:
    def __init__(self, host: str = "0.0.0.0", port: int = 39430) -> None:
        self.host = host
        self.port = port
        self._rooms: dict[str, RelayRoom] = {}
        self._rooms_lock = threading.Lock()
        self._server_sock: socket.socket | None = None
        self._running = False
        self.bound_port = 0

    def start_background(self) -> int:
        sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        sock.bind((self.host, self.port))
        sock.listen(64)
        sock.settimeout(0.3)
        self._server_sock = sock
        self.bound_port = sock.getsockname()[1]
        self._running = True
        threading.Thread(target=self._accept_loop, daemon=True, name="PvpRelayAccept").start()
        return self.bound_port

    def stop(self) -> None:
        self._running = False
        sock = self._server_sock
        self._server_sock = None
        if sock is not None:
            try:
                sock.close()
            except OSError:
                pass
        with self._rooms_lock:
            rooms = list(self._rooms.values())
            self._rooms.clear()
        for room in rooms:
            for s in (room.host_sock, room.client_sock):
                if s is not None:
                    try:
                        s.close()
                    except OSError:
                        pass

    def _accept_loop(self) -> None:
        while self._running and self._server_sock is not None:
            try:
                conn, _ = self._server_sock.accept()
            except socket.timeout:
                self._gc_rooms()
                continue
            except OSError:
                break
            conn.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            threading.Thread(target=self._handle_conn, args=(conn,), daemon=True).start()

    def _gc_rooms(self) -> None:
        now = time.monotonic()
        with self._rooms_lock:
            expired = [k for k, v in self._rooms.items() if now - v.last_active > ROOM_TTL_SECONDS]
            for k in expired:
                del self._rooms[k]

    def _generate_code(self) -> str:
        for _ in range(64):
            code = "".join(random.choice(CODE_ALPHABET) for _ in range(6))
            if code not in self._rooms:
                return code
        raise RuntimeError("无法分配空闲 6 位房间码")

    def _handle_conn(self, conn: socket.socket) -> None:
        room: RelayRoom | None = None
        is_host = False
        try:
            conn.settimeout(5.0)
            line = self._read_line(conn)
            if not line:
                conn.close()
                return
            parts = line.split("|")
            op = parts[0].upper()

            if op == "CREATE":
                req_code = parts[1].strip().upper() if len(parts) > 1 else "AUTO"
                proto = parts[2] if len(parts) > 2 else ""
                mhash = parts[3] if len(parts) > 3 else ""
                with self._rooms_lock:
                    code = self._generate_code() if (not req_code or req_code == "AUTO" or len(req_code) != 6 or req_code in self._rooms) else req_code
                    room = RelayRoom(code=code, protocol=proto, map_hash=mhash, host_sock=conn)
                    self._rooms[code] = room
                is_host = True
                conn.sendall(f"OK|{room.code}\n".encode("utf-8"))
            elif op == "JOIN":
                code = parts[1].strip().upper() if len(parts) > 1 else ""
                with self._rooms_lock:
                    room = self._rooms.get(code)
                if room is None:
                    conn.sendall("ERR|房间码不存在或已过期\n".encode("utf-8"))
                    conn.close()
                    return
                with room.lock:
                    if room.host_sock is None:
                        conn.sendall("ERR|房主已离线\n".encode("utf-8"))
                        conn.close()
                        return
                    if room.client_sock is not None:
                        try:
                            room.client_sock.close()
                        except OSError:
                            pass
                    room.client_sock = conn
                    room.last_active = time.monotonic()
                    host_sock = room.host_sock
                is_host = False
                paired_msg = f"PAIRED|{room.code}\n".encode("utf-8")
                conn.sendall(paired_msg)
                try:
                    host_sock.sendall(paired_msg)
                except OSError:
                    pass
            elif op == "REJOIN":
                code = parts[1].strip().upper() if len(parts) > 1 else ""
                role = parts[2].strip().upper() if len(parts) > 2 else "CLIENT"
                with self._rooms_lock:
                    room = self._rooms.get(code)
                if room is None:
                    conn.sendall("ERR|房间已关闭，无法重连\n".encode("utf-8"))
                    conn.close()
                    return
                is_host = role == "HOST"
                with room.lock:
                    old = room.host_sock if is_host else room.client_sock
                    if old is not None and old is not conn:
                        try:
                            old.close()
                        except OSError:
                            pass
                    if is_host:
                        room.host_sock = conn
                        peer_sock = room.client_sock
                    else:
                        room.client_sock = conn
                        peer_sock = room.host_sock
                    room.last_active = time.monotonic()
                conn.sendall(f"PAIRED|{room.code}\n".encode("utf-8"))
                if peer_sock is not None:
                    try:
                        peer_sock.sendall(struct.pack("<IBI", 5, 0, 1))
                    except OSError:
                        pass
            else:
                conn.sendall("ERR|未知中继指令\n".encode("utf-8"))
                conn.close()
                return

            # 切入二进制长度头帧透传循环
            conn.settimeout(None)
            while self._running:
                hdr = self._read_exact(conn, 4)
                if not hdr:
                    break
                body_len = struct.unpack("<I", hdr)[0]
                if body_len < 5 or body_len > MAX_FRAME_BYTES:
                    break
                body = self._read_exact(conn, body_len)
                if not body:
                    break
                frame = hdr + body
                with room.lock:
                    room.last_active = time.monotonic()
                    peer = room.client_sock if is_host else room.host_sock
                if peer is not None:
                    try:
                        peer.sendall(frame)
                    except OSError:
                        pass
        except OSError:
            pass
        finally:
            if room is not None:
                notify_peer = None
                with room.lock:
                    if is_host and room.host_sock is conn:
                        room.host_sock = None
                        notify_peer = room.client_sock
                    elif not is_host and room.client_sock is conn:
                        room.client_sock = None
                        notify_peer = room.host_sock
                if notify_peer is not None:
                    try:
                        notify_peer.sendall(struct.pack("<IBI", 5, 0, 0))
                    except OSError:
                        pass
            try:
                conn.close()
            except OSError:
                pass

    @staticmethod
    def _read_line(conn: socket.socket) -> str:
        buf = bytearray()
        while len(buf) < 512:
            b = conn.recv(1)
            if not b:
                return ""
            if b == b"\n":
                return buf.decode("utf-8", errors="replace").strip()
            buf.extend(b)
        return ""

    @staticmethod
    def _read_exact(conn: socket.socket, count: int) -> bytes:
        chunks = bytearray()
        while len(chunks) < count:
            data = conn.recv(count - len(chunks))
            if not data:
                return b""
            chunks.extend(data)
        return bytes(chunks)


def run_self_test() -> None:
    srv = PvpRelayServer("127.0.0.1", 0)
    port = srv.start_background()
    try:
        host = socket.create_connection(("127.0.0.1", port), timeout=3)
        host.sendall(b"CREATE|AUTO|pvp-bowang-v1|0732d10352ad8573\n")
        resp = PvpRelayServer._read_line(host)
        assert resp.startswith("OK|") and len(resp.split("|")[1]) == 6, f"Bad CREATE resp: {resp}"
        code = resp.split("|")[1]

        bad = socket.create_connection(("127.0.0.1", port), timeout=3)
        bad.sendall(b"JOIN|ZZZZZZ\n")
        bad_resp = PvpRelayServer._read_line(bad)
        assert bad_resp.startswith("ERR|"), f"Expected ERR for invalid code, got {bad_resp}"
        bad.close()

        client = socket.create_connection(("127.0.0.1", port), timeout=3)
        client.sendall(f"JOIN|{code}\n".encode("utf-8"))
        c_pair = PvpRelayServer._read_line(client)
        h_pair = PvpRelayServer._read_line(host)
        assert c_pair == f"PAIRED|{code}" and h_pair == f"PAIRED|{code}", f"Pair mismatch: {c_pair} / {h_pair}"

        payload = b'{"Hello":"BowangRelay"}'
        frame = struct.pack("<IBI", 1 + 4 + len(payload), 3, 42) + payload
        client.sendall(frame)
        got_hdr = PvpRelayServer._read_exact(host, 4)
        got_len = struct.unpack("<I", got_hdr)[0]
        got_body = PvpRelayServer._read_exact(host, got_len)
        assert got_body[5:] == payload, "Relay binary payload mismatch"

        # 验证 REJOIN 断线重连透传
        client.close()
        client2 = socket.create_connection(("127.0.0.1", port), timeout=3)
        client2.sendall(f"REJOIN|{code}|CLIENT\n".encode("utf-8"))
        assert PvpRelayServer._read_line(client2) == f"PAIRED|{code}"
        host.sendall(frame)
        got_hdr2 = PvpRelayServer._read_exact(client2, 4)
        got_body2 = PvpRelayServer._read_exact(client2, struct.unpack("<I", got_hdr2)[0])
        assert got_body2[5:] == payload, "REJOIN forwarding failed"
        client2.close()
        host.close()
        print("PvP 跨网 6 位房间码中继服务自检通过：code=", code, "port=", port)
    finally:
        srv.stop()


def main() -> int:
    parser = argparse.ArgumentParser(description="《军师请下令》博望演武跨网 6 位房间码中继服务")
    parser.add_argument("--host", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=39430)
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()

    if args.self_test:
        run_self_test()
        return 0

    srv = PvpRelayServer(args.host, args.port)
    bound = srv.start_background()
    print(f"博望演武中继服务已启动：{args.host}:{bound}（按 Ctrl+C 退出）")
    try:
        while True:
            time.sleep(1.0)
    except KeyboardInterrupt:
        srv.stop()
        return 0


if __name__ == "__main__":
    raise SystemExit(main())
