"""子项目 0.5：商业级音频重塑与母带管线。

功能：
1. 生成/母带处理 15 条三国多角色中文短语音（5 军师下令 + 10 招牌名将），写入 Resources/Audio/Voice/；
2. 物理多层 Foley 重塑全部 12 武器族 × 3 变体、12 位招牌武将大招音、清脆击杀、4 档铜钱上行音阶与连破/军令音效，写入 Resources/Audio/Sfx/；
3. 自动导入并母带化用户在 tools/audio_remaster_raw/bgm/ 投喂的 10 首新国风 BGM（支持 mp3/wav/ogg/flac，自动无缝循环淡接与响度归一），缺失时保留兜底曲目；
4. 输出统一 UnityGame/Assets/Resources/Audio/catalog.json（向后兼容全部原有 44 Cue 并扩展至 74 Cue）。
"""
from __future__ import annotations

import argparse
import asyncio
import json
import math
import subprocess
import tempfile
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "tools/audio_remaster_raw"
RAW_BGM = RAW_DIR / "bgm"
RAW_SFX = RAW_DIR / "sfx"
VOICE_CACHE = RAW_DIR / "voice_cache"
AUDIO_DIR = ROOT / "UnityGame/Assets/Resources/Audio"
MUSIC_DIR = AUDIO_DIR / "Music"
SFX_DIR = AUDIO_DIR / "Sfx"
VOICE_DIR = AUDIO_DIR / "Voice"
CATALOG_PATH = AUDIO_DIR / "catalog.json"

RATE = 44100  # 44.1kHz 商业标准，兼顾音质与移动/小游戏包体

# 15 条三国灵魂短语音定义：(cue_id, filename, voice_name, rate, pitch, text)
VOICE_LINES = [
    ("voice.stratagem.rolling_stone", "vo_stratagem_rolling_stone", "zh-CN-YunyangNeural", "+12%", "-4Hz", "滚石压阵！"),
    ("voice.stratagem.arrow_volley", "vo_stratagem_arrow_volley", "zh-CN-YunjianNeural", "+14%", "+2Hz", "万箭齐发！"),
    ("voice.stratagem.wuchao_fire", "vo_stratagem_wuchao_fire", "zh-CN-YunjianNeural", "+10%", "+0Hz", "火烧乌巢！"),
    ("voice.stratagem.east_wind", "vo_stratagem_east_wind", "zh-CN-YunyangNeural", "+8%", "+2Hz", "借东风，火攻！"),
    ("voice.stratagem.eight_trigrams", "vo_stratagem_eight_trigrams", "zh-CN-YunyangNeural", "+4%", "-6Hz", "布八阵图！"),
    ("voice.hero.guan_yu", "vo_hero_guan_yu", "zh-CN-YunjianNeural", "+4%", "-8Hz", "青龙偃月，斩！"),
    ("voice.hero.zhang_fei", "vo_hero_zhang_fei", "zh-CN-YunjianNeural", "+12%", "-10Hz", "燕人张翼德在此！"),
    ("voice.hero.zhuge_liang", "vo_hero_zhuge_liang", "zh-CN-YunyangNeural", "+2%", "-2Hz", "八阵已成，破敌！"),
    ("voice.hero.lv_bu", "vo_hero_lv_bu", "zh-CN-YunjianNeural", "+10%", "+4Hz", "谁敢与我一战！"),
    ("voice.hero.zhou_yu", "vo_hero_zhou_yu", "zh-CN-YunxiNeural", "+8%", "+0Hz", "谈笑间，灰飞烟灭！"),
    ("voice.hero.cao_cao", "vo_hero_cao_cao", "zh-CN-YunyangNeural", "+4%", "-8Hz", "宁教我负天下人！"),
    ("voice.hero.liu_bei", "vo_hero_liu_bei", "zh-CN-YunyangNeural", "+2%", "-4Hz", "仁德聚义，守我河山！"),
    ("voice.hero.sun_quan", "vo_hero_sun_quan", "zh-CN-YunxiNeural", "+10%", "-4Hz", "江东子弟，听令！"),
    ("voice.hero.gao_shun", "vo_hero_gao_shun", "zh-CN-YunjianNeural", "+6%", "-12Hz", "陷阵之志，有死无生！"),
    ("voice.hero.jia_xu", "vo_hero_jia_xu", "zh-CN-YunyangNeural", "-6%", "-12Hz", "乱武毒计，寸草不生！"),
]

# (cue_id, raw_stem_for_suno, unity_resource_stem, loop, gain)
BGM_SPECS = [
    ("music.menu", "music_menu", "mus_menu_an_shang_shan_he_v01", True, 0.72),
    ("music.prep", "music_prep", "mus_prep_v01", True, 0.66),
    ("music.battle.huangjin", "music_battle_huangjin", "mus_battle_huangjin_v01", True, 0.74),
    ("music.battle.hulao", "music_battle_hulao", "mus_battle_hulao_v01", True, 0.74),
    ("music.battle.guandu", "music_battle_guandu", "mus_battle_guandu_v01", True, 0.74),
    ("music.battle.chibi", "music_battle_chibi", "mus_battle_chibi_v01", True, 0.74),
    ("music.battle.finale", "music_battle_finale", "mus_battle_finale_v01", True, 0.76),
    ("music.boss", "music_boss", "mus_boss_lin_zhen_v01", True, 0.78),
    ("music.victory", "music_victory", "mus_result_victory_v01", False, 0.80),
    ("music.defeat", "music_defeat", "mus_result_defeat_v01", False, 0.76),
]


def get_ffmpeg() -> str:
    import imageio_ffmpeg
    return imageio_ffmpeg.get_ffmpeg_exe()


def decode_to_float(path: Path, stereo: bool) -> np.ndarray:
    channels = "2" if stereo else "1"
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
        tmp_path = Path(tmp.name)
    try:
        cmd = [
            get_ffmpeg(), "-y", "-v", "error", "-i", str(path),
            "-ar", str(RATE), "-ac", channels, "-c:a", "pcm_s16le", str(tmp_path),
        ]
        subprocess.run(cmd, check=True)
        sr, data = wavfile.read(tmp_path)
        assert sr == RATE
        return data.astype(np.float32) / 32768.0
    finally:
        if tmp_path.exists():
            tmp_path.unlink()


def write_wav(path: Path, samples: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    clipped = np.clip(samples, -0.98, 0.98)
    pcm = (clipped * 32767.0).astype(np.int16)
    wavfile.write(path, RATE, pcm)


def normalize_rms(x: np.ndarray, target_db: float, peak_ceiling: float = 0.89) -> np.ndarray:
    if x.size == 0:
        return x
    rms = float(np.sqrt(np.mean(x ** 2)))
    if rms < 1e-6:
        return x
    target_rms = 10.0 ** (target_db / 20.0)
    y = x * (target_rms / rms)
    peak = float(np.max(np.abs(y)))
    if peak > peak_ceiling:
        y = y * (peak_ceiling / peak)
    return y.astype(np.float32)


def bandpass(x: np.ndarray, low: float, high: float, order: int = 3) -> np.ndarray:
    nyq = RATE * 0.5
    sos = signal.butter(order, [max(20.0, low) / nyq, min(nyq - 200.0, high) / nyq], btype="band", output="sos")
    return signal.sosfilt(sos, x).astype(np.float32)


def lowpass(x: np.ndarray, cutoff: float, order: int = 3) -> np.ndarray:
    nyq = RATE * 0.5
    sos = signal.butter(order, min(nyq - 200.0, cutoff) / nyq, btype="low", output="sos")
    return signal.sosfilt(sos, x).astype(np.float32)


def highpass(x: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    nyq = RATE * 0.5
    sos = signal.butter(order, max(20.0, cutoff) / nyq, btype="high", output="sos")
    return signal.sosfilt(sos, x).astype(np.float32)


def short_room_reverb(x: np.ndarray, wet: float = 0.14, tail_ms: float = 95.0) -> np.ndarray:
    """短促干脆的战场空间反射，不拖泥带水、不糊高频。"""
    n_ir = int(RATE * tail_ms / 1000.0)
    rng = np.random.default_rng(1214)
    t = np.linspace(0.0, 1.0, n_ir, dtype=np.float32)
    ir = rng.standard_normal(n_ir).astype(np.float32) * np.exp(-6.5 * t)
    ir[0] = 1.0
    ir = bandpass(ir, 280.0, 5200.0, order=2)
    ir /= max(1e-5, float(np.sqrt(np.sum(ir ** 2))))
    conv = signal.fftconvolve(x, ir, mode="full")[: len(x) + int(RATE * 0.05)]
    base = np.pad(x, (0, len(conv) - len(x)))
    return (base * (1.0 - wet) + conv * wet).astype(np.float32)


def apply_fade(x: np.ndarray, fade_in_ms: float = 3.0, fade_out_ms: float = 12.0) -> np.ndarray:
    y = x.copy()
    fi = min(len(y) // 4, int(RATE * fade_in_ms / 1000.0))
    fo = min(len(y) // 3, int(RATE * fade_out_ms / 1000.0))
    if fi > 1:
        y[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    if fo > 1:
        y[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)
    return y


def trim_silence(x: np.ndarray, thresh: float = 0.012, pad_ms: float = 18.0) -> np.ndarray:
    mag = np.abs(x) if x.ndim == 1 else np.max(np.abs(x), axis=1)
    idx = np.where(mag > thresh)[0]
    if idx.size == 0:
        return x
    pad = int(RATE * pad_ms / 1000.0)
    start = max(0, int(idx[0]) - pad)
    end = min(len(x), int(idx[-1]) + pad)
    return x[start:end]


# ==============================================================================
# 1. 15 条三国灵魂短语音生成与母带处理
# ==============================================================================
async def fetch_voice_lines() -> None:
    import edge_tts
    VOICE_CACHE.mkdir(parents=True, exist_ok=True)
    for _, fname, voice, rate, pitch, text in VOICE_LINES:
        mp3_path = VOICE_CACHE / f"{fname}.mp3"
        if mp3_path.exists() and mp3_path.stat().st_size > 1000:
            continue
        comm = edge_tts.Communicate(text=text, voice=voice, rate=rate, pitch=pitch)
        await comm.save(str(mp3_path))
        print(f"TTS generated: {fname} ({text})", flush=True)


def master_voice_lines() -> None:
    VOICE_DIR.mkdir(parents=True, exist_ok=True)
    for _, fname, _, _, _, _ in VOICE_LINES:
        # 优先支持用户在 tools/audio_remaster_raw/voice_custom/ 手动覆写真人录音
        custom = find_raw(RAW_DIR / "voice_custom", fname)
        src = custom if custom is not None else (VOICE_CACHE / f"{fname}.mp3")
        if not src.exists():
            raise FileNotFoundError(f"缺少语音源: {src}")
        wav = decode_to_float(src, stereo=False)
        wav = trim_silence(wav, thresh=0.015, pad_ms=22.0)
        wav = highpass(wav, 95.0)
        # 2.5kHz 临场激励增强古战场穿透力
        presence = bandpass(wav, 2000.0, 4600.0, order=2)
        wav = wav + presence * 0.28
        # 软压缩器
        wav = np.tanh(wav * 1.45) / np.tanh(1.45)
        wav = short_room_reverb(wav, wet=0.11, tail_ms=85.0)
        wav = apply_fade(wav, 4.0, 28.0)
        wav = normalize_rms(wav, target_db=-12.5, peak_ceiling=0.90)
        write_wav(VOICE_DIR / f"{fname}.wav", wav)


# ==============================================================================
# 2. 物理多层 Foley 打击拟音引擎（12 武器族 + 铜钱 + 击杀 + 连破 + 军令 + 11 招牌大招）
# ==============================================================================
def t_vec(dur: float) -> np.ndarray:
    return np.linspace(0.0, dur, max(32, int(RATE * dur)), endpoint=False, dtype=np.float32)


def noise(n: int, seed: int) -> np.ndarray:
    return np.random.default_rng(seed).standard_normal(n).astype(np.float32)


def sweep_sine(dur: float, f0: float, f1: float, exp_decay: float = 8.0) -> np.ndarray:
    t = t_vec(dur)
    k = math.log(max(1.0, f1) / max(1.0, f0)) / max(1e-4, dur)
    phase = 2.0 * math.pi * f0 * (np.exp(k * t) - 1.0) / (k if abs(k) > 1e-4 else 1.0)
    return (np.sin(phase) * np.exp(-exp_decay * t)).astype(np.float32)


def metallic_ring(dur: float, base_hz: float, seed: int, decay: float = 16.0) -> np.ndarray:
    t = t_vec(dur)
    ratios = [1.0, 1.47, 2.09, 2.86, 3.71, 4.92]
    rng = np.random.default_rng(seed)
    out = np.zeros_like(t)
    for i, r in enumerate(ratios):
        jitter = 1.0 + float(rng.uniform(-0.025, 0.025))
        amp = 1.0 / (1.0 + i * 0.65)
        out += amp * np.sin(2.0 * math.pi * base_hz * r * jitter * t) * np.exp(-(decay + i * 5.0) * t)
    return out.astype(np.float32)


def war_drum(dur: float, pitch_hz: float = 88.0, punch: float = 1.0, seed: int = 1) -> np.ndarray:
    t = t_vec(dur)
    body = sweep_sine(dur, pitch_hz * 1.9, pitch_hz * 0.58, exp_decay=6.5) * 0.9
    sub = np.sin(2.0 * math.pi * pitch_hz * 0.55 * t) * np.exp(-4.8 * t) * 0.6
    slap = bandpass(noise(len(t), seed), 350.0, 2600.0) * np.exp(-42.0 * t) * 0.55 * punch
    return np.tanh((body + sub + slap) * 1.35).astype(np.float32)


def pentatonic_bell(dur: float, freq: float, seed: int, decay: float = 9.0) -> np.ndarray:
    t = t_vec(dur)
    out = np.zeros_like(t)
    for i, (r, a) in enumerate([(1.0, 1.0), (2.0, 0.42), (3.01, 0.22), (4.18, 0.12)]):
        out += a * np.sin(2.0 * math.pi * freq * r * t) * np.exp(-(decay + i * 3.5) * t)
    click = bandpass(noise(len(t), seed), 2400.0, 7200.0) * np.exp(-90.0 * t) * 0.25
    return (out + click).astype(np.float32)


def overlay(base: np.ndarray, part: np.ndarray, delay_s: float = 0.0, gain: float = 1.0) -> np.ndarray:
    start = int(delay_s * RATE)
    need = start + len(part)
    if need > len(base):
        base = np.pad(base, (0, need - len(base)))
    base[start : start + len(part)] += part * gain
    return base


def synth_sfx(kind: str, variant: int) -> np.ndarray:
    seed = (abs(hash((kind, variant))) % 100000) + 17
    vshift = 1.0 + (variant - 1) * 0.045

    if kind == "ui.click":
        y = pentatonic_bell(0.085, 880.0 * vshift, seed, decay=34.0) * 0.7
        y = overlay(y, bandpass(noise(int(RATE * 0.04), seed + 1), 1600.0, 4800.0) * np.exp(-80.0 * t_vec(0.04)), 0.0, 0.35)
        return normalize_rms(apply_fade(y, 1.5, 10.0), -16.0, 0.72)

    if kind == "ui.reject":
        y = war_drum(0.16, 130.0 * vshift, 0.6, seed) * 0.55
        y = overlay(y, pentatonic_bell(0.14, 240.0 * vshift, seed + 2, decay=18.0), 0.02, 0.45)
        return normalize_rms(apply_fade(y, 2.0, 18.0), -15.0, 0.75)

    if kind == "action.recruit":
        y = war_drum(0.28, 96.0 * vshift, 0.9, seed)
        y = overlay(y, pentatonic_bell(0.24, 523.25 * vshift, seed + 3, decay=11.0), 0.02, 0.55)
        y = overlay(y, pentatonic_bell(0.26, 659.25 * vshift, seed + 4, decay=10.0), 0.08, 0.55)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.14, 90.0), 2.0, 22.0), -13.5, 0.85)

    if kind == "action.upgrade":
        y = np.zeros(int(RATE * 0.46), dtype=np.float32)
        for i, hz in enumerate([523.25, 659.25, 783.99, 1046.5]):
            y = overlay(y, pentatonic_bell(0.28, hz * vshift, seed + i, decay=9.5), i * 0.055, 0.52 + i * 0.08)
        y = overlay(y, metallic_ring(0.24, 1320.0 * vshift, seed + 9, decay=14.0), 0.16, 0.35)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.18, 120.0), 2.0, 35.0), -13.0, 0.88)

    if kind == "attack.melee":
        dur = 0.20
        t = t_vec(dur)
        whoosh = bandpass(noise(len(t), seed), 900.0 * vshift, 4400.0 * vshift) * np.sin(math.pi * t / dur) ** 1.4 * np.exp(-9.0 * t)
        blade = metallic_ring(0.14, 1750.0 * vshift, seed + 1, decay=26.0)
        thump = sweep_sine(0.09, 220.0, 75.0, exp_decay=28.0)
        y = overlay(whoosh * 0.9, blade, 0.025, 0.65)
        y = overlay(y, thump, 0.02, 0.55)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.08, 60.0), 2.0, 15.0), -14.0, 0.85)

    if kind == "attack.bow":
        dur = 0.17
        t = t_vec(dur)
        twang = sweep_sine(0.08, 340.0 * vshift, 145.0 * vshift, exp_decay=24.0) * 0.75
        zip_air = bandpass(noise(len(t), seed), 2600.0 * vshift, 7800.0) * np.exp(-16.0 * t) * 0.95
        snap = highpass(noise(int(RATE * 0.02), seed + 2), 3200.0) * np.exp(-120.0 * t_vec(0.02)) * 0.7
        y = overlay(zip_air, twang, 0.0, 0.8)
        y = overlay(y, snap, 0.0, 0.7)
        return normalize_rms(apply_fade(y, 1.0, 14.0), -14.5, 0.82)

    if kind == "attack.fire":
        dur = 0.28
        t = t_vec(dur)
        boom = sweep_sine(0.16, 170.0 * vshift, 52.0, exp_decay=12.0) * 0.85
        flame = bandpass(noise(len(t), seed), 320.0, 3200.0) * (t / 0.03).clip(0.0, 1.0) * np.exp(-7.5 * t)
        rng = np.random.default_rng(seed + 5)
        crackles = np.zeros_like(t)
        for _ in range(12):
            pos = int(rng.uniform(0.02, 0.22) * RATE)
            if pos + 80 < len(crackles):
                crackles[pos : pos + 80] += rng.uniform(0.4, 1.0) * bandpass(noise(80, seed + pos), 2800.0, 7500.0)
        y = overlay(flame * 0.9 + crackles * 0.5, boom, 0.0, 1.0)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.10, 75.0), 2.0, 24.0), -13.5, 0.86)

    if kind == "attack.control":
        y = war_drum(0.28, 102.0 * vshift, 1.0, seed)
        gust = bandpass(noise(int(RATE * 0.26), seed + 3), 500.0, 2400.0) * np.exp(-8.5 * t_vec(0.26))
        y = overlay(y, gust, 0.015, 0.65)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.14, 90.0), 2.0, 22.0), -13.5, 0.86)

    if kind == "attack.tactic":
        y = pentatonic_bell(0.24, 659.25 * vshift, seed, decay=13.0) * 0.7
        y = overlay(y, pentatonic_bell(0.22, 987.77 * vshift, seed + 1, decay=14.0), 0.035, 0.55)
        shimmer = bandpass(noise(int(RATE * 0.18), seed + 2), 3000.0, 8200.0) * np.exp(-15.0 * t_vec(0.18))
        y = overlay(y, shimmer, 0.01, 0.32)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.16, 100.0), 2.0, 22.0), -14.5, 0.82)

    if kind == "attack.support":
        y = pentatonic_bell(0.28, 523.25 * vshift, seed, decay=9.5) * 0.75
        y = overlay(y, pentatonic_bell(0.28, 783.99 * vshift, seed + 1, decay=10.5), 0.04, 0.6)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.18, 110.0), 3.0, 26.0), -15.0, 0.80)

    if kind == "attack.heavy_axe":
        # 沉重巨斧破盾：厚重劈风 + 低频锤击 + 铁甲碎裂
        dur = 0.28
        t = t_vec(dur)
        whoosh = bandpass(noise(len(t), seed), 320.0, 1900.0) * np.exp(-9.0 * t)
        heavy = war_drum(0.24, 74.0 * vshift, 1.3, seed + 1)
        shatter = metallic_ring(0.20, 1180.0 * vshift, seed + 2, decay=18.0)
        y = overlay(whoosh * 0.7, heavy, 0.025, 0.95)
        y = overlay(y, shatter, 0.03, 0.80)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.13, 95.0), 2.0, 22.0), -12.8, 0.90)

    if kind == "attack.twin_blade":
        # 高速双兵连斩：双次清脆金属锐击
        slash1 = overlay(
            bandpass(noise(int(RATE * 0.10), seed), 1800.0, 6600.0) * np.exp(-22.0 * t_vec(0.10)),
            metallic_ring(0.10, 2350.0 * vshift, seed + 1, decay=30.0), 0.01, 0.75
        )
        slash2 = overlay(
            bandpass(noise(int(RATE * 0.11), seed + 2), 2100.0, 7400.0) * np.exp(-20.0 * t_vec(0.11)),
            metallic_ring(0.11, 2780.0 * vshift, seed + 3, decay=28.0), 0.01, 0.80
        )
        y = overlay(np.zeros(int(RATE * 0.20), dtype=np.float32), slash1, 0.0, 0.9)
        y = overlay(y, slash2, 0.068, 1.0)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.09, 65.0), 1.5, 16.0), -13.5, 0.86)

    if kind == "attack.heavy_crossbow":
        # 先登重弩：重机括弹崩 + 高速破甲金属啸
        latch = highpass(noise(int(RATE * 0.03), seed), 2200.0) * np.exp(-95.0 * t_vec(0.03))
        bolt = sweep_sine(0.16, 1850.0 * vshift, 460.0 * vshift, exp_decay=15.0)
        air = bandpass(noise(int(RATE * 0.18), seed + 1), 2400.0, 8200.0) * np.exp(-14.0 * t_vec(0.18))
        punch = war_drum(0.12, 115.0 * vshift, 0.85, seed + 2)
        y = overlay(air * 0.8, latch, 0.0, 0.95)
        y = overlay(y, bolt, 0.008, 0.60)
        y = overlay(y, punch, 0.005, 0.70)
        return normalize_rms(apply_fade(y, 1.0, 16.0), -13.2, 0.88)

    if kind == "attack.poison":
        # 贾诩毒瘴：酸性腐蚀嘶鸣 + 幽暗冒泡
        dur = 0.34
        t = t_vec(dur)
        hiss = bandpass(noise(len(t), seed), 1800.0, 6200.0) * (1.0 - np.exp(-30.0 * t)) * np.exp(-5.5 * t)
        lfo = 0.55 + 0.45 * np.sin(2.0 * math.pi * (14.0 * vshift) * t)
        dark = sweep_sine(dur, 290.0 * vshift, 140.0 * vshift, exp_decay=6.0) * lfo
        y = hiss * 0.85 + dark * 0.55
        return normalize_rms(apply_fade(short_room_reverb(y, 0.15, 100.0), 4.0, 28.0), -13.8, 0.84)

    if kind == "attack.phalanx":
        # 陷阵盾墙/严阵：重盾砸地闷震 + 铠甲锁阵金属共鸣
        y = war_drum(0.32, 68.0 * vshift, 1.4, seed)
        shield = metallic_ring(0.28, 420.0 * vshift, seed + 1, decay=11.0)
        clang = metallic_ring(0.16, 1520.0 * vshift, seed + 2, decay=20.0)
        y = overlay(y, shield, 0.01, 0.75)
        y = overlay(y, clang, 0.015, 0.55)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.16, 110.0), 2.0, 26.0), -12.5, 0.90)

    if kind == "attack.command":
        # 君主/谋士金石号令：五声短琶音 + 虎符清鸣
        y = np.zeros(int(RATE * 0.28), dtype=np.float32)
        notes = [587.33, 783.99, 880.0]
        for i, hz in enumerate(notes):
            y = overlay(y, pentatonic_bell(0.20, hz * vshift, seed + i, decay=12.0), i * 0.036, 0.65)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.16, 95.0), 2.0, 24.0), -14.0, 0.84)

    if kind == "combat.hit":
        # 极干脆命中瞬态（<0.095s 不糊声）
        t = t_vec(0.09)
        crack = bandpass(noise(len(t), seed), 1400.0 * vshift, 5800.0) * np.exp(-46.0 * t)
        punch = sweep_sine(0.07, 260.0 * vshift, 82.0, exp_decay=38.0)
        y = overlay(crack * 0.78, punch, 0.0, 0.85)
        return normalize_rms(apply_fade(y, 1.0, 10.0), -14.8, 0.80)

    if kind == "enemy.defeat":
        # 爽快清脆击倒爆裂
        t = t_vec(0.15)
        pop = sweep_sine(0.11, 420.0 * vshift, 110.0, exp_decay=22.0)
        crisp = bandpass(noise(len(t), seed), 2200.0, 7600.0) * np.exp(-28.0 * t)
        spark = pentatonic_bell(0.12, 1174.66 * vshift, seed + 1, decay=26.0)
        y = overlay(crisp * 0.75, pop, 0.0, 0.80)
        y = overlay(y, spark, 0.0, 0.40)
        return normalize_rms(apply_fade(y, 1.0, 14.0), -13.5, 0.86)

    if kind == "reward.gold":
        # 4 档清脆古铜钱五声上行音阶（C6, D6, E6, G6）
        scale_hz = [1046.50, 1174.66, 1318.51, 1567.98]
        hz = scale_hz[(variant - 1) % len(scale_hz)]
        y = pentatonic_bell(0.16, hz, seed, decay=22.0) * 0.72
        y = overlay(y, metallic_ring(0.12, hz * 1.98, seed + 1, decay=30.0), 0.022, 0.45)
        return normalize_rms(apply_fade(y, 1.0, 16.0), -15.5, 0.78)

    if kind.startswith("burst."):
        tier_map = {"burst.5": (1.0, 523.25), "burst.15": (1.15, 659.25), "burst.30": (1.32, 783.99), "burst.50": (1.52, 1046.50)}
        scale, hz = tier_map[kind]
        y = war_drum(0.36, 86.0 * scale, 1.25, seed)
        y = overlay(y, pentatonic_bell(0.34, hz, seed + 1, decay=8.5), 0.02, 0.72)
        y = overlay(y, metallic_ring(0.30, hz * 1.5, seed + 2, decay=11.0), 0.04, 0.48)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.20, 130.0), 2.0, 32.0), -11.5, 0.92)

    if kind == "stratagem.cast":
        # 军师下令：震撼朱印重砸 + 大锣爆响 + 破阵冲击
        y = war_drum(0.55, 62.0, 1.6, seed)
        gong = metallic_ring(0.65, 290.0, seed + 1, decay=4.8)
        blast = bandpass(noise(int(RATE * 0.42), seed + 2), 260.0, 3600.0) * np.exp(-6.5 * t_vec(0.42))
        y = overlay(y, gong, 0.015, 0.90)
        y = overlay(y, blast, 0.02, 0.75)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.22, 160.0), 2.0, 45.0), -10.5, 0.94)

    if kind == "faction.combo":
        y = war_drum(0.34, 82.0, 1.15, seed)
        for i, hz in enumerate([440.0, 587.33, 880.0]):
            y = overlay(y, pentatonic_bell(0.28, hz, seed + i, decay=9.5), i * 0.045, 0.58)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.18, 120.0), 2.0, 30.0), -12.0, 0.90)

    if kind in ("castle.leak", "boss.warning", "boss.phase", "wave.start"):
        if kind == "castle.leak":
            y = war_drum(0.36, 58.0, 1.3, seed)
            y = overlay(y, sweep_sine(0.30, 320.0, 110.0, exp_decay=8.0), 0.01, 0.7)
        elif kind == "wave.start":
            y = war_drum(0.32, 92.0, 1.0, seed)
            y = overlay(y, war_drum(0.30, 108.0, 1.1, seed + 1), 0.16, 0.95)
        else:
            # Boss 预警/二阶段：威慑低铜号 + 重战鼓 + 大锣
            y = war_drum(0.48, 66.0, 1.4, seed)
            horn = sweep_sine(0.45, 196.0 if kind == "boss.warning" else 246.94, 174.61 if kind == "boss.warning" else 220.0, exp_decay=3.5)
            y = overlay(y, np.tanh(horn * 2.2), 0.03, 0.65)
            y = overlay(y, metallic_ring(0.48, 310.0, seed + 2, decay=6.5), 0.02, 0.65)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.18, 130.0), 2.0, 35.0), -11.8, 0.92)

    if kind.startswith("skill.") or kind.startswith("identity."):
        hero = kind.split(".", 1)[1]
        if hero in ("gao_shun",):
            return synth_sfx("attack.phalanx", variant)
        if hero in ("jia_xu",):
            return synth_sfx("attack.poison", variant)
        if hero in ("dian_wei", "sun_ce"):
            return synth_sfx("attack.twin_blade", variant)
        if hero in ("ju_yi", "huang_zhong"):
            return synth_sfx("attack.heavy_crossbow", variant)
        if hero in ("lv_bu", "zhang_fei"):
            return synth_sfx("attack.heavy_axe", variant)
        if hero in ("zhou_yu",):
            return synth_sfx("attack.fire", variant)
        if hero in ("zhuge_liang",):
            return synth_sfx("attack.control", variant)
        return synth_sfx("attack.command", variant)

    if kind.startswith("field."):
        # 轻盈战场开波环境远景（低音大鼓远震 + 极轻风声）
        t = t_vec(0.85)
        wind = bandpass(noise(len(t), seed), 260.0, 1100.0) * np.sin(math.pi * t / 0.85) * 0.45
        drum = war_drum(0.45, 76.0, 0.7, seed + 1) * 0.55
        y = overlay(wind, drum, 0.05, 0.65)
        return normalize_rms(apply_fade(short_room_reverb(y, 0.25, 160.0), 25.0, 80.0), -20.0, 0.45)

    return synth_sfx("combat.hit", variant)


def find_raw(folder: Path, stem: str) -> Path | None:
    if not folder.exists():
        return None
    for ext in (".wav", ".mp3", ".ogg", ".flac", ".m4a"):
        p = folder / f"{stem}{ext}"
        if p.exists():
            return p
    return None


def make_fallback_prep_bgm() -> np.ndarray:
    """若用户尚未投喂 Suno music_prep 原曲，生成一个沉静古风五声留白循环兜底（可随时一键替换）。"""
    dur = 18.0
    t = t_vec(dur)
    left = np.zeros_like(t)
    right = np.zeros_like(t)
    # 宫商角徵羽 D 小调古琴留白琶音
    notes = [(0.5, 293.66), (2.2, 329.63), (4.0, 440.0), (6.5, 392.0), (9.0, 329.63),
             (11.2, 293.66), (13.5, 220.0), (15.5, 261.63)]
    for i, (at, hz) in enumerate(notes):
        tone = pentatonic_bell(2.6, hz, 300 + i, decay=2.2) * 0.45
        tone = lowpass(tone, 1800.0)
        pan_l = 0.65 if i % 2 == 0 else 0.45
        pan_r = 1.0 - pan_l
        left = overlay(left, tone, at, pan_l)[: len(t)]
        right = overlay(right, tone, at, pan_r)[: len(t)]
    drone = (np.sin(2.0 * math.pi * 110.0 * t) * 0.14 + np.sin(2.0 * math.pi * 164.81 * t) * 0.08).astype(np.float32)
    stereo = np.stack([left + drone, right + drone], axis=-1)
    return normalize_rms(stereo, target_db=-19.0, peak_ceiling=0.72)


def process_bgm_loop(samples: np.ndarray, loop: bool) -> np.ndarray:
    y = trim_silence(samples, thresh=0.008, pad_ms=60.0)
    if loop and len(y) > RATE * 6:
        xfade = int(RATE * 1.4)
        body = y[:-xfade].copy()
        tail = y[-xfade:]
        w = np.linspace(0.0, 1.0, xfade, dtype=np.float32)[:, None]
        body[:xfade] = body[:xfade] * w + tail * (1.0 - w)
        y = body
    else:
        y = apply_fade(y, 15.0, 120.0)
    return normalize_rms(y, target_db=-16.0, peak_ceiling=0.88)


def build_all(skip_tts: bool) -> None:
    MUSIC_DIR.mkdir(parents=True, exist_ok=True)
    SFX_DIR.mkdir(parents=True, exist_ok=True)
    VOICE_DIR.mkdir(parents=True, exist_ok=True)
    RAW_BGM.mkdir(parents=True, exist_ok=True)
    RAW_SFX.mkdir(parents=True, exist_ok=True)

    # 1. 语音
    if not skip_tts:
        asyncio.run(fetch_voice_lines())
    master_voice_lines()
    print(f"Mastered {len(VOICE_LINES)} voice cues -> {VOICE_DIR}")

    # 2. BGM（若用户已在 tools/audio_remaster_raw/bgm/ 投喂 Suno 曲目则母带覆盖；否则保留现有文件）
    bgm_replaced = 0
    for _, raw_stem, unity_stem, loop, _ in BGM_SPECS:
        raw = find_raw(RAW_BGM, raw_stem) or find_raw(RAW_BGM, unity_stem)
        dst = MUSIC_DIR / f"{unity_stem}.wav"
        if raw is not None:
            stereo = decode_to_float(raw, stereo=True)
            mastered = process_bgm_loop(stereo, loop)
            write_wav(dst, mastered)
            bgm_replaced += 1
            print(f"Mastered custom BGM: {raw.name} -> {dst.name}")
        elif not dst.exists():
            if raw_stem == "music_prep":
                write_wav(dst, make_fallback_prep_bgm())
                print(f"Generated fallback prep BGM -> {dst.name}")
            else:
                raise FileNotFoundError(f"缺少 BGM 文件且未投喂原曲: {dst}")
    print(f"BGM ready (custom Suno mastered: {bgm_replaced}/{len(BGM_SPECS)})")

    # 3. SFX（支持 tools/audio_remaster_raw/sfx/ 外部真实拟音优先覆盖，否则走物理多层 Foley）
    sfx_specs = [
        ("ui.click", "sfx_ui_click", 3, 0.80, 0.035, 50),
        ("ui.reject", "sfx_ui_reject", 2, 0.85, 0.12, 50),
        ("action.recruit", "sfx_action_recruit", 2, 0.90, 0.12, 65),
        ("action.upgrade", "sfx_action_upgrade", 2, 0.92, 0.12, 65),
        ("attack.melee", "sfx_attack_melee", 3, 0.72, 0.07, 30),
        ("attack.bow", "sfx_attack_bow", 3, 0.70, 0.07, 30),
        ("attack.fire", "sfx_attack_fire", 3, 0.75, 0.07, 30),
        ("attack.control", "sfx_attack_control", 3, 0.76, 0.07, 30),
        ("attack.tactic", "sfx_attack_tactic", 3, 0.72, 0.07, 30),
        ("attack.support", "sfx_attack_support", 3, 0.68, 0.07, 30),
        ("attack.heavy_axe", "sfx_attack_heavy_axe", 3, 0.80, 0.08, 32),
        ("attack.twin_blade", "sfx_attack_twin_blade", 3, 0.75, 0.07, 32),
        ("attack.heavy_crossbow", "sfx_attack_heavy_crossbow", 3, 0.78, 0.08, 32),
        ("attack.poison", "sfx_attack_poison", 3, 0.74, 0.09, 32),
        ("attack.phalanx", "sfx_attack_phalanx", 3, 0.82, 0.09, 34),
        ("attack.command", "sfx_attack_command", 3, 0.74, 0.08, 32),
        ("combat.hit", "sfx_combat_hit", 3, 0.60, 0.07, 28),
        ("enemy.defeat", "sfx_enemy_defeat", 3, 0.78, 0.10, 34),
        ("reward.gold", "sfx_reward_gold", 4, 0.64, 0.08, 35),
        ("castle.leak", "sfx_castle_leak", 2, 0.95, 0.12, 75),
        ("wave.start", "sfx_wave_start", 1, 0.90, 0.12, 65),
        ("boss.warning", "sfx_boss_warning", 1, 0.98, 0.12, 90),
        ("boss.phase", "sfx_boss_phase", 1, 0.98, 0.12, 90),
        ("identity.lv_bu", "sfx_identity_lv_bu", 1, 0.90, 0.12, 65),
        ("identity.zhang_fei", "sfx_identity_zhang_fei", 1, 0.90, 0.12, 65),
        ("identity.zhuge_liang", "sfx_identity_zhuge_liang", 1, 0.90, 0.12, 65),
        ("stratagem.cast", "sfx_stratagem_cast", 1, 1.00, 0.12, 85),
        ("faction.combo", "sfx_faction_combo", 1, 0.90, 0.12, 55),
        ("skill.lv_bu", "sfx_skill_lv_bu", 2, 0.88, 0.12, 42),
        ("skill.zhuge_liang", "sfx_skill_zhuge_liang", 2, 0.86, 0.12, 42),
        ("skill.zhou_yu", "sfx_skill_zhou_yu", 2, 0.86, 0.12, 42),
        ("skill.zhang_fei", "sfx_skill_zhang_fei", 2, 0.88, 0.12, 42),
        ("skill.huang_zhong", "sfx_skill_huang_zhong", 2, 0.86, 0.12, 42),
        ("skill.gao_shun", "sfx_skill_gao_shun", 2, 0.88, 0.12, 42),
        ("skill.jia_xu", "sfx_skill_jia_xu", 2, 0.85, 0.12, 42),
        ("skill.dian_wei", "sfx_skill_dian_wei", 2, 0.88, 0.12, 42),
        ("skill.sun_ce", "sfx_skill_sun_ce", 2, 0.88, 0.12, 42),
        ("skill.ju_yi", "sfx_skill_ju_yi", 2, 0.86, 0.12, 42),
        ("skill.liu_bei", "sfx_skill_liu_bei", 2, 0.84, 0.12, 42),
        ("skill.sun_quan", "sfx_skill_sun_quan", 2, 0.84, 0.12, 42),
        ("burst.5", "sfx_burst_5", 1, 0.88, 0.12, 50),
        ("burst.15", "sfx_burst_15", 1, 0.92, 0.12, 52),
        ("burst.30", "sfx_burst_30", 1, 0.96, 0.12, 54),
        ("burst.50", "sfx_burst_50", 1, 1.00, 0.12, 56),
        ("field.huangjin", "sfx_field_huangjin", 1, 0.22, 0.12, 10),
        ("field.hulao", "sfx_field_hulao", 1, 0.22, 0.12, 10),
        ("field.guandu", "sfx_field_guandu", 1, 0.22, 0.12, 10),
        ("field.chibi", "sfx_field_chibi", 1, 0.22, 0.12, 10),
        ("field.finale", "sfx_field_finale", 1, 0.22, 0.12, 10),
    ]

    cues = []
    for cue_id, _, unity_stem, loop, gain in BGM_SPECS:
        cues.append({
            "Id": cue_id,
            "Paths": [f"Audio/Music/{unity_stem}"],
            "Gain": gain,
            "Cooldown": 0.0,
            "Priority": 100 if not loop else 50,
            "Loop": loop,
        })

    sfx_count = 0
    for cue_id, stem, count, gain, cd, prio in sfx_specs:
        paths = []
        for idx in range(1, count + 1):
            name = f"{stem}_v{idx:02d}"
            raw = find_raw(RAW_SFX, name)
            dst = SFX_DIR / f"{name}.wav"
            if raw is not None:
                mono = normalize_rms(apply_fade(trim_silence(decode_to_float(raw, stereo=False)), 2.0, 18.0), -13.5)
                write_wav(dst, mono)
            else:
                write_wav(dst, synth_sfx(cue_id, idx))
            paths.append(f"Audio/Sfx/{name}")
            sfx_count += 1
        cues.append({
            "Id": cue_id,
            "Paths": paths,
            "Gain": gain,
            "Cooldown": cd,
            "Priority": prio,
            "Loop": False,
        })

    for cue_id, fname, _, _, _, _ in VOICE_LINES:
        cues.append({
            "Id": cue_id,
            "Paths": [f"Audio/Voice/{fname}"],
            "Gain": 0.96,
            "Cooldown": 0.35,
            "Priority": 88,
            "Loop": False,
        })

    doc = {"Version": 1, "Cues": cues}
    CATALOG_PATH.write_text(json.dumps(doc, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"Mastered {sfx_count} SFX files + {len(VOICE_LINES)} Voice files -> catalog.json ({len(cues)} cues)")


def main() -> None:
    parser = argparse.ArgumentParser(description="子项目 0.5 音频重塑与母带生成")
    parser.add_argument("--skip-tts", action="store_true", help="跳过联网生成 TTS（仅复用 voice_cache）")
    args = parser.parse_args()
    build_all(skip_tts=args.skip_tts)


if __name__ == "__main__":
    main()
