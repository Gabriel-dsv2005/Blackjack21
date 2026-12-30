import wave
from pathlib import Path

import numpy as np

SR = 44100
LOOP_SEC = 48.0
TAIL_SEC = 4.0
TOTAL_SEC = LOOP_SEC + TAIL_SEC
OUT_PATH = Path.cwd() / "assets_audio" / "musica" / "01_suspense_mesa.wav"


def midi_to_hz(m: float) -> float:
    return 440.0 * (2.0 ** ((m - 69.0) / 12.0))


def add_note_pad(buf_l: np.ndarray, buf_r: np.ndarray, start_s: float, dur_s: float, midi: float, amp: float, pan: float = 0.0) -> None:
    st = int(start_s * SR)
    n = int(dur_s * SR)
    ed = min(len(buf_l), st + n)
    if ed <= st:
        return
    m = ed - st
    t = np.arange(m, dtype=np.float32) / float(SR)
    f = midi_to_hz(midi)

    # Leve desafinacao estereo para soar como pad analogico quente e tenso
    sig_l = (
        0.58 * np.sin(2.0 * np.pi * (f * 0.9985) * t)
        + 0.25 * np.sin(2.0 * np.pi * (f * 2.001) * t)
        + 0.10 * np.sin(2.0 * np.pi * (f * 3.000) * t)
    )
    sig_r = (
        0.58 * np.sin(2.0 * np.pi * (f * 1.0015) * t)
        + 0.25 * np.sin(2.0 * np.pi * (f * 1.999) * t)
        + 0.10 * np.sin(2.0 * np.pi * (f * 3.002) * t)
    )

    atk = min(m, int(1.6 * SR))
    rel = min(m, int(2.2 * SR))
    env = np.ones(m, dtype=np.float32)
    env[:atk] = np.sin(np.linspace(0.0, np.pi * 0.5, atk)) ** 1.5
    env[-rel:] *= np.cos(np.linspace(0.0, np.pi * 0.5, rel)) ** 1.5

    # Respiracao lenta
    lfo = 0.80 + 0.20 * np.sin(2.0 * np.pi * 0.11 * t + midi)
    gl = amp * (0.5 * (1.0 - pan))
    gr = amp * (0.5 * (1.0 + pan))
    buf_l[st:ed] += sig_l * env * lfo * gl
    buf_r[st:ed] += sig_r * env * lfo * gr


def add_dark_key(buf_l: np.ndarray, buf_r: np.ndarray, start_s: float, dur_s: float, midi: float, amp: float, pan: float = 0.0) -> None:
    st = int(start_s * SR)
    n = int(dur_s * SR)
    ed = min(len(buf_l), st + n)
    if ed <= st:
        return
    m = ed - st
    t = np.arange(m, dtype=np.float32) / float(SR)
    f = midi_to_hz(midi)

    # Timbre tipo Rhodes sombrio / vibrafone distante
    bell = np.sin(2.0 * np.pi * (f * 4.0) * t) * np.exp(-t * 9.5) * 0.16
    body = (
        0.72 * np.sin(2.0 * np.pi * f * t)
        + 0.22 * np.sin(2.0 * np.pi * (f * 2.0) * t) * np.exp(-t * 2.4)
        + bell
    )
    trem = 0.90 + 0.10 * np.sin(2.0 * np.pi * 3.2 * t)
    atk = min(m, int(0.018 * SR))
    env = np.exp(-t * 1.15)
    env[:atk] *= np.linspace(0.0, 1.0, atk)

    sig = body * env * trem * amp
    gl = np.sqrt(0.5 * (1.0 - pan))
    gr = np.sqrt(0.5 * (1.0 + pan))
    buf_l[st:ed] += sig * gl
    buf_r[st:ed] += sig * gr


def add_heartbeat(buf_l: np.ndarray, buf_r: np.ndarray, start_s: float, amp: float) -> None:
    for offset, pitch, g in [(0.0, 1.0, 1.0), (0.29, 0.88, 0.62)]:
        st = int((start_s + offset) * SR)
        m = int(0.32 * SR)
        ed = min(len(buf_l), st + m)
        if ed <= st:
            continue
        t = np.arange(ed - st, dtype=np.float32) / float(SR)
        freq = (66.0 * pitch) * np.exp(-t * 6.5) + 31.0
        sig = np.tanh(np.sin(2.0 * np.pi * np.cumsum(freq) / SR) * 1.7) * np.exp(-t * 10.5)
        atk = min(len(sig), int(0.012 * SR))
        sig[:atk] *= np.linspace(0.0, 1.0, atk)
        buf_l[st:ed] += sig * amp * g
        buf_r[st:ed] += sig * amp * g


def add_tick(buf_l: np.ndarray, buf_r: np.ndarray, start_s: float, amp: float, pan: float, rng: np.random.Generator) -> None:
    st = int(start_s * SR)
    m = int(0.028 * SR)
    ed = min(len(buf_l), st + m)
    if ed <= st:
        return
    t = np.arange(ed - st, dtype=np.float32) / float(SR)
    noise = rng.standard_normal(ed - st).astype(np.float32)
    # Som curto tipo relogio abafado / ficha leve
    click = (0.55 * np.sin(2.0 * np.pi * 1650.0 * t) + 0.45 * noise) * np.exp(-t * 170.0)
    gl = amp * (0.5 * (1.0 - pan))
    gr = amp * (0.5 * (1.0 + pan))
    buf_l[st:ed] += click * gl
    buf_r[st:ed] += click * gr


def apply_stereo_delay_reverb(dry_l: np.ndarray, dry_r: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    wet_l = np.zeros_like(dry_l)
    wet_r = np.zeros_like(dry_r)
    taps = [
        (0.19, 0.24, True),
        (0.34, 0.20, False),
        (0.56, 0.16, True),
        (0.83, 0.13, False),
        (1.19, 0.09, True),
        (1.67, 0.06, False),
        (2.31, 0.04, True),
    ]
    for delay_s, gain, cross in taps:
        d = int(delay_s * SR)
        if d >= len(dry_l):
            continue
        if cross:
            wet_l[d:] += dry_r[:-d] * gain
            wet_r[d:] += dry_l[:-d] * gain
        else:
            wet_l[d:] += dry_l[:-d] * gain
            wet_r[d:] += dry_r[:-d] * gain
    return dry_l + wet_l * 0.65, dry_r + wet_r * 0.65


def main() -> None:
    rng = np.random.default_rng(2121)
    n_total = int(TOTAL_SEC * SR)
    n_loop = int(LOOP_SEC * SR)

    pad_l = np.zeros(n_total, dtype=np.float32)
    pad_r = np.zeros(n_total, dtype=np.float32)
    keys_l = np.zeros(n_total, dtype=np.float32)
    keys_r = np.zeros(n_total, dtype=np.float32)
    perc_l = np.zeros(n_total, dtype=np.float32)
    perc_r = np.zeros(n_total, dtype=np.float32)

    # Progressao noir em Do menor / Frigico (48s = 12 compassos de 4s)
    chords = [
        (0.0,  16.0, [36, 48, 51, 55, 62]),      # Cm(add9) - misterioso
        (16.0, 8.0,  [37, 49, 53, 55, 60]),      # Db(b5)/C - tensao frigia
        (24.0, 8.0,  [41, 48, 50, 56]),          # Fm6 - peso dramatico
        (32.0, 8.0,  [43, 47, 53, 56]),          # G7(b9) - suspense maximo
        (40.0, 8.0,  [36, 48, 51, 55, 58]),      # Cm7 - resolucao sombria
    ]
    for st, dur, notes in chords:
        for idx, midi in enumerate(notes):
            amp = 0.24 if idx == 0 else (0.14 if idx == 1 else 0.085)
            pan = -0.35 + (idx / max(1, len(notes) - 1)) * 0.70
            add_note_pad(pad_l, pad_r, st, dur + 0.9, midi, amp, pan=pan)

    # Sub-baixo suave com leve respiracao de suspense
    t_sub = np.arange(n_loop, dtype=np.float32) / float(SR)
    sub_env = 0.78 + 0.22 * np.sin(2.0 * np.pi * t_sub / 12.0)
    pad_l[:n_loop] += 0.16 * np.sin(2.0 * np.pi * midi_to_hz(24) * t_sub) * sub_env
    pad_r[:n_loop] += 0.16 * np.sin(2.0 * np.pi * midi_to_hz(24) * t_sub) * sub_env

    # Melodia esparsa sombria (como esperar a carta virada do dealer)
    motif = [
        (1.0,  4.2, 67, 0.22, -0.28),  # G4
        (3.5,  3.8, 63, 0.16,  0.22),  # Eb4
        (6.0,  4.6, 62, 0.18, -0.15),  # D4
        (9.0,  5.0, 60, 0.21,  0.10),  # C4
        (13.5, 4.0, 67, 0.18,  0.30),  # G4
        (16.5, 4.8, 68, 0.24, -0.32),  # Ab4 (tensao!)
        (19.5, 4.2, 67, 0.20,  0.25),  # G4
        (22.0, 3.6, 61, 0.17, -0.20),  # Db4
        (25.0, 4.5, 65, 0.20,  0.28),  # F4
        (28.0, 4.2, 68, 0.22, -0.24),  # Ab4
        (30.5, 3.8, 63, 0.18,  0.18),  # Eb4
        (33.0, 5.2, 71, 0.22, -0.35),  # B4 (dominante tenso!)
        (35.8, 4.4, 68, 0.20,  0.32),  # Ab4
        (38.0, 4.0, 67, 0.19, -0.12),  # G4
        (41.0, 5.0, 63, 0.20,  0.22),  # Eb4
        (43.5, 4.8, 62, 0.17, -0.25),  # D4
        (45.8, 4.5, 60, 0.19,  0.00),  # C4
    ]
    for st, dur, midi, amp, pan in motif:
        add_dark_key(keys_l, keys_r, st, dur, midi, amp, pan=pan)

    # Harmonia aguda cristalina distante
    high_accents = [(8.0, 74), (20.0, 73), (32.0, 74), (36.0, 75), (44.0, 72)]
    for st, midi in high_accents:
        add_dark_key(keys_l, keys_r, st, 4.0, midi, 0.085, pan=0.35 if int(st) % 8 == 0 else -0.35)

    # Pulso/batimento cardiaco discreto (intensifica no meio da faixa)
    for beat_t in np.arange(0.0, LOOP_SEC, 2.0):
        intensity = 0.20 if beat_t < 16.0 else (0.31 if beat_t < 40.0 else 0.22)
        add_heartbeat(perc_l, perc_r, float(beat_t), intensity)

    # Tique-taque leve de mesa/relogio a cada 1s (alterna L/R)
    for i, tick_t in enumerate(np.arange(0.5, LOOP_SEC, 1.0)):
        t_amp = 0.036 if (i % 2 == 0) else 0.024
        t_pan = -0.45 if (i % 2 == 0) else 0.45
        add_tick(perc_l, perc_r, float(tick_t), t_amp, t_pan, rng)

    # Reverb/delay estereo nas teclas e pads
    keys_wl, keys_wr = apply_stereo_delay_reverb(keys_l, keys_r)
    pad_wl, pad_wr = apply_stereo_delay_reverb(pad_l, pad_r)

    mix_l = pad_wl * 0.72 + keys_wl * 0.85 + perc_l * 0.80
    mix_r = pad_wr * 0.72 + keys_wr * 0.85 + perc_r * 0.80

    # Dobra a cauda de reverb (4s finais) sobre o comeco para loop 100% continuo
    tail_len = n_total - n_loop
    loop_l = mix_l[:n_loop].copy()
    loop_r = mix_r[:n_loop].copy()
    loop_l[:tail_len] += mix_l[n_loop:]
    loop_r[:tail_len] += mix_r[n_loop:]

    # Leve atmosfera de sala/vinil para dar calor
    air_l = np.convolve(rng.standard_normal(n_loop).astype(np.float32), np.ones(14) / 14.0, mode="same")
    air_r = np.convolve(rng.standard_normal(n_loop).astype(np.float32), np.ones(14) / 14.0, mode="same")
    loop_l += air_l * 0.008
    loop_r += air_r * 0.008

    # Saturacao suave e normalizacao (-1.5 dBFS)
    loop_l = np.tanh(loop_l * 1.15)
    loop_r = np.tanh(loop_r * 1.15)
    peak = max(float(np.max(np.abs(loop_l))), float(np.max(np.abs(loop_r))), 1e-6)
    gain = 0.84 / peak
    stereo = np.stack([loop_l * gain, loop_r * gain], axis=1)
    pcm = np.clip(stereo * 32767.0, -32768.0, 32767.0).astype(np.int16)

    OUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT_PATH), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

    mb = OUT_PATH.stat().st_size / (1024 * 1024)
    print(f"Musica de suspense gerada: {OUT_PATH} ({LOOP_SEC:.0f}s estereo, {mb:.2f} MB)")


if __name__ == "__main__":
    main()