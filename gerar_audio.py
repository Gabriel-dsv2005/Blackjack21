import argparse
import io
import json
import sys
import urllib.request
import wave
from pathlib import Path

import numpy as np

SR = 44100
BASE_DIR = Path.cwd() / "assets_audio"
SFX_DIR = BASE_DIR / "sfx"
VOZES_DIR = BASE_DIR / "vozes"
MODELOS_DIR = BASE_DIR / "modelos"
DIALOGOS_JSON = VOZES_DIR / "dialogos_kai21.json"

MODEL_NAME = "pt_BR-faber-medium"
MODEL_BASE_URL = (
    "https://huggingface.co/rhasspy/piper-voices/resolve/main/"
    "pt/pt_BR/faber/medium"
)


def save_wav(path: Path, samples: np.ndarray, sr: int = SR) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    data = np.asarray(samples, dtype=np.float32)
    peak = float(np.max(np.abs(data))) if data.size else 0.0
    if peak > 0.96:
        data = data * (0.94 / peak)
    pcm = np.clip(data * 32767.0, -32768.0, 32767.0).astype(np.int16)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def env_fade(x: np.ndarray, fade_in_ms: float = 4.0, fade_out_ms: float = 12.0, sr: int = SR) -> np.ndarray:
    y = x.copy()
    fi = min(len(y), max(1, int(sr * fade_in_ms / 1000.0)))
    fo = min(len(y), max(1, int(sr * fade_out_ms / 1000.0)))
    y[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)
    y[-fo:] *= np.linspace(1.0, 0.0, fo, dtype=np.float32)
    return y


def normalize(x: np.ndarray, target: float = 0.85) -> np.ndarray:
    peak = float(np.max(np.abs(x))) if x.size else 0.0
    if peak < 1e-6:
        return x
    return x * (target / peak)


def simple_highpass(x: np.ndarray, alpha: float = 0.94) -> np.ndarray:
    y = np.zeros_like(x, dtype=np.float32)
    prev_x = 0.0
    prev_y = 0.0
    for i in range(len(x)):
        cur = float(x[i])
        val = alpha * (prev_y + cur - prev_x)
        y[i] = val
        prev_x = cur
        prev_y = val
    return y


def simple_bandnoise(n: int, rng: np.random.Generator, smooth: int = 8) -> np.ndarray:
    raw = rng.standard_normal(n).astype(np.float32)
    if smooth <= 1:
        return raw
    k = np.ones(smooth, dtype=np.float32) / smooth
    return np.convolve(raw, k, mode="same")


def chip_hit(rng: np.random.Generator, dur: float = 0.14, pitch_mul: float = 1.0) -> np.ndarray:
    t = np.linspace(0.0, dur, int(SR * dur), endpoint=False, dtype=np.float32)
    freqs = [2420.0, 3810.0, 5090.0, 6840.0]
    amps = [0.42, 0.34, 0.22, 0.15]
    out = np.zeros_like(t)
    for f, a in zip(freqs, amps):
        jit = 1.0 + rng.uniform(-0.02, 0.02)
        out += a * np.sin(2.0 * np.pi * f * pitch_mul * jit * t) * np.exp(-t * 36.0)
    # Transiente seco de ceramica/metal
    click_len = min(len(t), int(SR * 0.008))
    out[:click_len] += simple_bandnoise(click_len, rng, smooth=2) * np.linspace(0.65, 0.0, click_len)
    return out


def generate_sfx(force: bool) -> None:
    rng = np.random.default_rng(2026)
    SFX_DIR.mkdir(parents=True, exist_ok=True)

    def make(name: str, fn) -> None:
        out = SFX_DIR / f"{name}.wav"
        if out.exists() and not force:
            print(f"SKIP SFX: {out.name}")
            return
        save_wav(out, env_fade(normalize(fn(), 0.86)), SR)
        print(f"SFX OK:   {out.name}")

    def sfx_ui_click():
        dur = 0.055
        t = np.linspace(0.0, dur, int(SR * dur), endpoint=False, dtype=np.float32)
        f = np.linspace(1400.0, 680.0, len(t))
        return np.sin(2.0 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 68.0)

    def sfx_robot_blip():
        dur = 0.11
        t = np.linspace(0.0, dur, int(SR * dur), endpoint=False, dtype=np.float32)
        half = len(t) // 2
        f = np.concatenate([np.full(half, 780.0), np.full(len(t) - half, 1140.0)])
        tone = np.sin(2.0 * np.pi * np.cumsum(f) / SR) + 0.25 * np.sin(4.0 * np.pi * np.cumsum(f) / SR)
        return tone * np.exp(-t * 19.0)

    def sfx_card_deal():
        dur = 0.145
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        noise = simple_highpass(simple_bandnoise(n, rng, smooth=3), 0.90)
        env = np.sin(np.pi * np.clip(t / dur, 0.0, 1.0)) ** 0.7 * np.exp(-t * 13.0)
        snap = np.sin(2.0 * np.pi * 240.0 * t) * np.exp(-t * 85.0) * 0.28
        return noise * env + snap

    def sfx_card_flip():
        dur = 0.12
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        noise = simple_highpass(simple_bandnoise(n, rng, smooth=2), 0.92)
        env = np.exp(-t * 28.0)
        flap = np.sin(2.0 * np.pi * np.linspace(420.0, 190.0, n).cumsum() / SR) * np.exp(-t * 46.0) * 0.45
        return noise * env * 0.8 + flap

    def sfx_card_discard():
        dur = 0.19
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        noise = simple_bandnoise(n, rng, smooth=7)
        thud = np.sin(2.0 * np.pi * 125.0 * t) * np.exp(-t * 32.0) * 0.45
        return noise * np.exp(-t * 16.0) * 0.75 + thud

    def sfx_shuffle():
        dur = 0.56
        out = np.zeros(int(SR * dur), dtype=np.float32)
        for i in range(15):
            start = int((0.02 + i * 0.029 + rng.uniform(-0.005, 0.005)) * SR)
            c = sfx_card_deal()[: int(SR * 0.065)] * rng.uniform(0.5, 1.0)
            end = min(len(out), start + len(c))
            if start >= 0 and end > start:
                out[start:end] += c[: end - start]
        return out

    def sfx_chip_clink():
        dur = 0.28
        out = np.zeros(int(SR * dur), dtype=np.float32)
        for offset, p, g in [(0.0, 1.0, 1.0), (0.048, 1.09, 0.65), (0.105, 0.94, 0.38)]:
            st = int(offset * SR)
            h = chip_hit(rng, 0.14, p) * g
            ed = min(len(out), st + len(h))
            out[st:ed] += h[: ed - st]
        return out

    def sfx_cash_win():
        dur = 1.05
        out = np.zeros(int(SR * dur), dtype=np.float32)
        # Cascata de moedas / fichas
        for i in range(9):
            st = int((i * 0.062 + rng.uniform(0.0, 0.014)) * SR)
            h = chip_hit(rng, 0.16, 0.95 + i * 0.055) * (0.85 - i * 0.04)
            ed = min(len(out), st + len(h))
            out[st:ed] += h[: ed - st]
        # Acorde brilhante de vitoria
        notes = [(0.0, 523.25), (0.09, 659.25), (0.18, 783.99), (0.28, 1046.50)]
        t_all = np.linspace(0.0, dur, len(out), endpoint=False, dtype=np.float32)
        for delay, freq in notes:
            mask = t_all >= delay
            td = t_all[mask] - delay
            out[mask] += (0.28 * np.sin(2.0 * np.pi * freq * td) + 0.10 * np.sin(4.0 * np.pi * freq * td)) * np.exp(-td * 4.5)
        return out

    def sfx_cash_loss():
        dur = 0.56
        out = np.zeros(int(SR * dur), dtype=np.float32)
        t = np.linspace(0.0, dur, len(out), endpoint=False, dtype=np.float32)
        f = np.linspace(290.0, 145.0, len(t))
        out += 0.55 * np.sin(2.0 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 4.8)
        out += 0.25 * chip_hit(rng, 0.22, 0.62)[: min(len(out), int(SR * 0.22))] if False else 0.0
        st = int(0.06 * SR)
        h = chip_hit(rng, 0.15, 0.68) * 0.55
        out[st : st + len(h)] += h
        return out

    def sfx_blackjack_fanfare():
        dur = 1.35
        out = np.zeros(int(SR * dur), dtype=np.float32)
        t_all = np.linspace(0.0, dur, len(out), endpoint=False, dtype=np.float32)
        chord = [(0.0, 523.25), (0.08, 659.25), (0.16, 783.99), (0.24, 987.77), (0.34, 1046.50)]
        for delay, freq in chord:
            mask = t_all >= delay
            td = t_all[mask] - delay
            sig = np.sin(2.0 * np.pi * freq * td) + 0.35 * np.sin(4.0 * np.pi * freq * td)
            out[mask] += 0.28 * sig * np.exp(-td * 3.0)
        for i in range(11):
            st = int((0.18 + i * 0.065) * SR)
            h = chip_hit(rng, 0.15, 1.0 + i * 0.04) * 0.55
            ed = min(len(out), st + len(h))
            out[st:ed] += h[: ed - st]
        return out

    def sfx_bust_buzz():
        dur = 0.44
        t = np.linspace(0.0, dur, int(SR * dur), endpoint=False, dtype=np.float32)
        f = np.linspace(220.0, 118.0, len(t))
        wave_sq = np.tanh(np.sin(2.0 * np.pi * np.cumsum(f) / SR) * 3.6)
        mod = 0.65 + 0.35 * np.sin(2.0 * np.pi * 24.0 * t)
        return wave_sq * mod * np.exp(-t * 4.2)

    def sfx_joker_kurama():
        dur = 0.72
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        roar = simple_bandnoise(n, rng, smooth=22) * np.sin(np.pi * t / dur) * 1.4
        sub = np.sin(2.0 * np.pi * np.linspace(68.0, 165.0, n).cumsum() / SR) * np.exp(-t * 2.2)
        return roar + 0.7 * np.tanh(sub * 2.2)

    def sfx_joker_orochimaru():
        dur = 0.65
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        hiss = simple_highpass(simple_bandnoise(n, rng, smooth=2), 0.94) * np.sin(np.pi * t / dur) ** 0.8
        sweep = np.sin(2.0 * np.pi * (np.linspace(980.0, 420.0, n) + 45.0 * np.sin(2.0 * np.pi * 14.0 * t)).cumsum() / SR)
        return hiss * 0.75 + sweep * np.exp(-t * 3.5) * 0.45

    def sfx_joker_gaara():
        dur = 0.68
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        sand = simple_bandnoise(n, rng, smooth=3) * np.sin(np.pi * t / dur) ** 0.7
        boom = np.sin(2.0 * np.pi * np.linspace(150.0, 52.0, n).cumsum() / SR) * np.exp(-t * 5.0)
        return sand * 0.7 + boom * 0.85

    def sfx_joker_itachi():
        dur = 0.78
        t = np.linspace(0.0, dur, int(SR * dur), endpoint=False, dtype=np.float32)
        vib = 1.0 + 0.015 * np.sin(2.0 * np.pi * 11.0 * t)
        bell = (
            0.55 * np.sin(2.0 * np.pi * 880.0 * vib * t)
            + 0.38 * np.sin(2.0 * np.pi * 1318.5 * vib * t)
            + 0.25 * np.sin(2.0 * np.pi * 2093.0 * t)
        )
        return bell * np.exp(-t * 3.8)

    def sfx_gaara_block():
        dur = 0.46
        n = int(SR * dur)
        t = np.linspace(0.0, dur, n, endpoint=False, dtype=np.float32)
        clang = chip_hit(rng, dur, 0.45) * 1.1
        sand = simple_bandnoise(n, rng, smooth=4) * np.exp(-t * 7.0) * 0.55
        return clang + sand

    make("ui_click", sfx_ui_click)
    make("robot_blip", sfx_robot_blip)
    make("card_deal", sfx_card_deal)
    make("card_flip", sfx_card_flip)
    make("card_discard", sfx_card_discard)
    make("shuffle", sfx_shuffle)
    make("chip_clink", sfx_chip_clink)
    make("cash_win", sfx_cash_win)
    make("cash_loss", sfx_cash_loss)
    make("blackjack_fanfare", sfx_blackjack_fanfare)
    make("bust_buzz", sfx_bust_buzz)
    make("joker_kurama", sfx_joker_kurama)
    make("joker_orochimaru", sfx_joker_orochimaru)
    make("joker_gaara", sfx_joker_gaara)
    make("joker_itachi", sfx_joker_itachi)
    make("gaara_block", sfx_gaara_block)


def download_if_missing(url: str, dst: Path) -> None:
    if dst.exists() and dst.stat().st_size > 1000:
        return
    dst.parent.mkdir(parents=True, exist_ok=True)
    print(f"Baixando: {dst.name} ...")
    req = urllib.request.Request(url, headers={"User-Agent": "Blackjack21-AudioGen/1.0"})
    with urllib.request.urlopen(req, timeout=180) as resp, open(dst, "wb") as f:
        total = int(resp.headers.get("Content-Length", "0"))
        done = 0
        while True:
            chunk = resp.read(256 * 1024)
            if not chunk:
                break
            f.write(chunk)
            done += len(chunk)
            if total > 0:
                pct = done * 100.0 / total
                print(f"\r  {pct:5.1f}% ({done / (1024*1024):.1f} MB)", end="", flush=True)
    print("")


def robotize_voice(samples: np.ndarray, sr: int, mix: float) -> np.ndarray:
    x = simple_highpass(samples.astype(np.float32), alpha=0.95)
    if mix <= 0.001:
        return env_fade(normalize(x, 0.88), 6.0, 14.0, sr)

    t = np.arange(len(x), dtype=np.float32) / float(sr)
    # Ring modulation suave (~62 Hz) mantem a fala natural e clara com timbre metalico
    carrier = np.sin(2.0 * np.pi * 62.0 * t)
    y = (1.0 - mix) * x + mix * (x * carrier * 1.48)

    # Eco metalico curto (comb filter ~11.5 ms) para soar dentro de uma caixa CRT
    delay_n = max(1, int(sr * 0.0115))
    if len(y) > delay_n:
        comb = y.copy()
        comb[delay_n:] += y[:-delay_n] * (0.20 + 0.16 * mix)
        y = comb

    # Saturacao suave
    y = np.tanh(y * 1.25) / np.tanh(1.25)
    return env_fade(normalize(y, 0.88), 6.0, 16.0, sr)


def generate_voices(force: bool, robot_mix: float) -> None:
    if not DIALOGOS_JSON.exists():
        print(f"ERRO: {DIALOGOS_JSON} nao encontrado.")
        return

    try:
        from piper_tts import PiperVoice, SynthesisConfig
    except ImportError:
        try:
            from piper import PiperVoice, SynthesisConfig
        except ImportError:
            try:
                from piper import PiperVoice
                SynthesisConfig = None
            except ImportError:
                print("\n[AVISO] piper-tts nao esta instalado neste Python.")
                print("Para gerar a voz robotica, rode:")
                print("  pip install piper-tts numpy")
                print("Depois execute: python gerar_audio.py --voice-only")
                return

    onnx_path = MODELOS_DIR / f"{MODEL_NAME}.onnx"
    json_path = MODELOS_DIR / f"{MODEL_NAME}.onnx.json"
    download_if_missing(f"{MODEL_BASE_URL}/{MODEL_NAME}.onnx", onnx_path)
    download_if_missing(f"{MODEL_BASE_URL}/{MODEL_NAME}.onnx.json", json_path)

    print(f"Carregando modelo ONNX: {onnx_path.name} ...")
    voice = PiperVoice.load(str(onnx_path))

    syn_cfg = None
    if SynthesisConfig is not None:
        syn_cfg = SynthesisConfig(length_scale=0.95, noise_scale=0.52, noise_w_scale=0.62)

    lines_map = json.loads(DIALOGOS_JSON.read_text(encoding="utf-8"))
    total = sum(len(v) for v in lines_map.values())
    done = 0

    for category, texts in lines_map.items():
        for idx, text in enumerate(texts):
            done += 1
            out = VOZES_DIR / f"{category}_{idx}.wav"
            if out.exists() and not force:
                continue

            buf = io.BytesIO()
            with wave.open(buf, "wb") as wf:
                if syn_cfg is not None:
                    try:
                        voice.synthesize_wav(text, wf, syn_config=syn_cfg)
                    except TypeError:
                        voice.synthesize_wav(text, wf)
                else:
                    voice.synthesize_wav(text, wf)

            buf.seek(0)
            with wave.open(buf, "rb") as rf:
                sr = rf.getframerate()
                raw = np.frombuffer(rf.readframes(rf.getnframes()), dtype=np.int16).astype(np.float32) / 32768.0

            robot = robotize_voice(raw, sr, robot_mix)
            save_wav(out, robot, sr)
            print(f"VOZ ({done}/{total}): {out.name}")

    print("Geracao de vozes concluida!")


def main() -> None:
    ap = argparse.ArgumentParser(description="Gera SFX procedurais e voz robotica (Piper ONNX) para Blackjack21.")
    ap.add_argument("--sfx-only", action="store_true", help="Gera apenas os efeitos sonoros (.wav).")
    ap.add_argument("--voice-only", action="store_true", help="Gera apenas as vozes roboticas (.wav).")
    ap.add_argument("--force", action="store_true", help="Sobrescreve arquivos .wav ja existentes.")
    ap.add_argument("--robot-mix", type=float, default=0.28, help="Intensidade do efeito robotico (0.0 a 0.65).")
    args = ap.parse_args()

    if not args.voice_only:
        generate_sfx(args.force)
    if not args.sfx_only:
        generate_voices(args.force, max(0.0, min(0.65, args.robot_mix)))


if __name__ == "__main__":
    main()