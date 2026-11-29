"""Synthesises the game's sound effects and music bed.

The art pack ships no audio, so every sound here is generated from scratch. That keeps
the repository free of third-party licences and lets the whole set be tuned from one
file instead of hunting for clips.

Run from the repository root:

    python Tools/generate_audio.py

Writes mono 16-bit WAV files into Assets/Sounds/.
"""

import math
import os
import random
import struct
import wave

SFX_RATE = 44100
MUSIC_RATE = 22050
OUT_DIR = os.path.join("Assets", "Sounds")

random.seed(7)


# --------------------------------------------------------------------------- helpers

def fade_in_out(samples, fade_in=0.004, fade_out=0.02, rate=SFX_RATE):
    """Removes clicks at buffer edges, which are very audible on short percussive hits."""
    n = len(samples)
    a = min(int(fade_in * rate), n // 2)
    b = min(int(fade_out * rate), n // 2)
    for i in range(a):
        samples[i] *= i / a
    for i in range(b):
        samples[n - 1 - i] *= i / b
    return samples


def adsr(n, attack=0.005, decay=0.05, sustain=0.6, release=0.1, rate=SFX_RATE):
    a = max(1, int(attack * rate))
    d = max(1, int(decay * rate))
    r = max(1, int(release * rate))
    env = [0.0] * n
    for i in range(n):
        if i < a:
            env[i] = i / a
        elif i < a + d:
            env[i] = 1.0 + (sustain - 1.0) * ((i - a) / d)
        elif i < n - r:
            env[i] = sustain
        else:
            env[i] = sustain * max(0.0, (n - i) / r)
    return env


def osc(kind, freq, n, rate=SFX_RATE, phase=0.0, sweep_to=None):
    out = [0.0] * n
    ph = phase
    for i in range(n):
        f = freq if sweep_to is None else freq + (sweep_to - freq) * (i / max(1, n - 1))
        if kind == "sine":
            v = math.sin(2 * math.pi * ph)
        elif kind == "square":
            v = 1.0 if (ph % 1.0) < 0.5 else -1.0
        elif kind == "pulse":
            v = 1.0 if (ph % 1.0) < 0.25 else -1.0
        elif kind == "saw":
            v = 2.0 * (ph % 1.0) - 1.0
        else:  # triangle
            p = ph % 1.0
            v = 4.0 * abs(p - 0.5) - 1.0
        out[i] = v
        ph += f / rate
    return out


def noise(n, rate=SFX_RATE):
    return [random.uniform(-1.0, 1.0) for _ in range(n)]


def lowpass(samples, cutoff_hz, rate=SFX_RATE):
    alpha = 1.0 - math.exp(-2.0 * math.pi * cutoff_hz / rate)
    out = [0.0] * len(samples)
    prev = 0.0
    for i, s in enumerate(samples):
        prev += alpha * (s - prev)
        out[i] = prev
    return out


def highpass(samples, cutoff_hz, rate=SFX_RATE):
    low = lowpass(samples, cutoff_hz, rate)
    return [s - l for s, l in zip(samples, low)]


def mix_into(target, source, offset=0, gain=1.0):
    for i, s in enumerate(source):
        j = i + offset
        if 0 <= j < len(target):
            target[j] += s * gain
    return target


def tone(kind, freq, seconds, rate=SFX_RATE, gain=0.5, env=None, sweep_to=None):
    n = int(seconds * rate)
    wave_data = osc(kind, freq, n, rate, sweep_to=sweep_to)
    env = env if env is not None else adsr(n, rate=rate)
    return [w * e * gain for w, e in zip(wave_data, env)]


def normalize(samples, peak=0.89):
    top = max((abs(s) for s in samples), default=0.0)
    if top <= 0:
        return samples
    scale = peak / top
    return [s * scale for s in samples]


def write_wav(name, samples, rate):
    path = os.path.join(OUT_DIR, name)
    samples = normalize(fade_in_out(list(samples), rate=rate))
    with wave.open(path, "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(rate)
        handle.writeframes(
            struct.pack("<%dh" % len(samples), *(int(max(-1.0, min(1.0, s)) * 32767) for s in samples))
        )
    print(f"  {name:<24} {len(samples) / rate:5.2f}s  {os.path.getsize(path) // 1024:4d} KB")


# ------------------------------------------------------------------------ sound design

def metallic(freq, duration, gain=0.4, decay=0.6):
    """A struck-metal hit.

    Coins and slot mechanisms do not produce single tones - they ring with a set of
    inharmonic partials. These ratios are roughly those of a struck disc, which is why
    this reads as metal instead of a musical note.
    """
    n = int(duration * SFX_RATE)
    out = [0.0] * n
    for ratio, amplitude in ((1.0, 1.0), (2.76, 0.34), (5.40, 0.16), (8.93, 0.08)):
        partial = tone("sine", freq * ratio, duration, gain=gain * amplitude,
                       env=adsr(n, 0.0005, duration * 0.12, 0.04, duration * decay))
        mix_into(out, partial)
    return out


def coin_shower(count=20, duration=0.9, gain=0.85):
    """Coins landing on a pile: dense at first, thinning out as they settle."""
    total = int(duration * SFX_RATE)
    out = [0.0] * total
    for i in range(count):
        progress = (i / max(1, count - 1)) ** 1.7
        start = progress * duration * 0.85 + random.uniform(0.0, 0.05)
        freq = random.choice([2350.0, 2637.0, 2794.0, 3136.0, 3520.0, 3951.0])
        hit = metallic(freq, random.uniform(0.10, 0.26), gain * random.uniform(0.22, 0.55) * (1.0 - 0.25 * progress))
        mix_into(out, hit, int(start * SFX_RATE))
    return out


def sfx_button():
    """Soft mechanical click for UI buttons."""
    n = int(0.09 * SFX_RATE)
    body = tone("square", 880, 0.09, gain=0.30, sweep_to=420,
                env=adsr(n, 0.001, 0.02, 0.25, 0.05))
    snap = highpass(noise(n), 2200)
    snap = [s * adsr(n, 0.001, 0.01, 0.0, 0.02)[i] * 0.35 for i, s in enumerate(snap)]
    out = [0.0] * n
    mix_into(out, body)
    mix_into(out, snap)
    return out


def sfx_spin():
    """Lever pull: a metal clack, a body thud, then the motor winding up."""
    total = int(0.75 * SFX_RATE)
    out = [0.0] * total

    click = highpass(noise(int(0.04 * SFX_RATE)), 3000)
    click_env = adsr(len(click), 0.0005, 0.008, 0.0, 0.015)
    mix_into(out, [s * 0.55 * click_env[i] for i, s in enumerate(click)])

    mix_into(out, metallic(760, 0.22, 0.30), int(0.004 * SFX_RATE))

    thump = tone("sine", 150, 0.18, gain=0.5, sweep_to=80,
                 env=adsr(int(0.18 * SFX_RATE), 0.002, 0.04, 0.25, 0.1))
    mix_into(out, thump, int(0.005 * SFX_RATE))

    motor_n = int(0.52 * SFX_RATE)
    motor = lowpass(noise(motor_n), 900)
    motor = [s * 0.22 * (i / motor_n) ** 1.5 for i, s in enumerate(motor)]
    mix_into(out, motor, int(0.12 * SFX_RATE))

    sweep = tone("saw", 180, 0.55, gain=0.20, sweep_to=820,
                 env=adsr(int(0.55 * SFX_RATE), 0.15, 0.05, 0.7, 0.2))
    mix_into(out, sweep, int(0.10 * SFX_RATE))
    return out


def sfx_tick():
    """One symbol passing the window. Kept very short so fast spins blur into a roll."""
    n = int(0.035 * SFX_RATE)
    blip = tone("pulse", 1650, 0.035, gain=0.28, sweep_to=1150,
                env=adsr(n, 0.0008, 0.006, 0.10, 0.02))
    click = highpass(noise(n), 3500)
    click = [s * 0.25 * adsr(n, 0.0005, 0.004, 0.0, 0.01)[i] for i, s in enumerate(click)]
    out = [0.0] * n
    mix_into(out, blip)
    mix_into(out, click)
    return out


def sfx_stop():
    """A reel landing: transient clack, body thump, then the mechanism ringing."""
    n = int(0.26 * SFX_RATE)
    out = [0.0] * n

    clack = highpass(noise(int(0.03 * SFX_RATE)), 2500)
    clack_env = adsr(len(clack), 0.0005, 0.006, 0.0, 0.01)
    mix_into(out, [s * 0.5 * clack_env[i] for i, s in enumerate(clack)])

    thump = tone("sine", 200, 0.24, gain=0.8, sweep_to=72,
                 env=adsr(int(0.24 * SFX_RATE), 0.002, 0.06, 0.30, 0.14))
    mix_into(out, thump, int(0.004 * SFX_RATE))

    mix_into(out, metallic(1180, 0.18, 0.16), int(0.005 * SFX_RATE))
    return out


def arpeggio(notes, step, kind="pulse", gain=0.42, tail=0.28, rate=SFX_RATE):
    total = int((step * len(notes) + tail) * rate)
    out = [0.0] * total
    for i, freq in enumerate(notes):
        start = int(i * step * rate)
        dur = step + tail
        n = int(dur * rate)
        voice = tone(kind, freq, dur, gain=gain, env=adsr(n, 0.004, 0.04, 0.35, tail * 0.7))
        mix_into(out, voice, start)
        # a quiet octave above gives the chip arpeggio its sparkle
        sparkle = tone("square", freq * 2, dur, gain=gain * 0.22,
                       env=adsr(n, 0.004, 0.03, 0.18, tail * 0.6))
        mix_into(out, sparkle, start)
    return out


def sfx_win_small():
    out = arpeggio([659.25, 783.99, 987.77], 0.075)
    mix_into(out, coin_shower(5, 0.40, 0.55), int(0.09 * SFX_RATE))
    return out


def sfx_win_medium():
    out = arpeggio([659.25, 830.61, 987.77, 1318.51], 0.078)
    mix_into(out, coin_shower(10, 0.60, 0.65), int(0.14 * SFX_RATE))
    return out


def sfx_win_big():
    """Jackpot: fanfare, then a long coin shower over the top."""
    fanfare = arpeggio([523.25, 659.25, 783.99, 1046.50, 1318.51, 1567.98, 2093.00],
                       0.085, gain=0.46, tail=0.5)

    shower_start = int(0.42 * SFX_RATE)
    shower = coin_shower(26, 1.5, 0.85)
    total = max(len(fanfare), shower_start + len(shower))

    out = [0.0] * total
    mix_into(out, fanfare)
    mix_into(out, shower, shower_start)

    # A final major chord under the tail so the fanfare lands instead of just stopping.
    for freq in (523.25, 659.25, 783.99):
        chord = tone("pulse", freq, 0.55, gain=0.11,
                     env=adsr(int(0.55 * SFX_RATE), 0.01, 0.1, 0.4, 0.35))
        mix_into(out, chord, int(0.62 * SFX_RATE))

    return out


def sfx_collect():
    """Coins pouring onto the balance - the sound of the money actually arriving."""
    out = coin_shower(20, 0.85, 0.85)
    for i in range(3):
        ping = metallic(random.choice([2637.0, 3136.0]), 0.28, 0.32)
        mix_into(out, ping, int(i * 0.05 * SFX_RATE))
    return out


def sfx_gamble_win():
    return arpeggio([880.0, 1108.73, 1318.51, 1760.0], 0.07, gain=0.44)


def sfx_gamble_lose():
    out = arpeggio([440.0, 369.99, 311.13, 246.94], 0.085, kind="square", gain=0.40, tail=0.22)
    wobble = lowpass(noise(len(out)), 600)
    mix_into(out, [s * 0.10 for s in wobble], int(0.1 * SFX_RATE))
    return out


def build_music():
    """Eight bars of chiptune in A minor, mixed to loop cleanly at 120 BPM."""
    rate = MUSIC_RATE
    bpm = 120.0
    beat = 60.0 / bpm
    bar = beat * 4
    bars = 8
    total = int(bar * bars * rate)
    out = [0.0] * total

    # Am - F - C - G, twice
    progression = [
        (220.00, [220.00, 261.63, 329.63]),   # A3  A C E
        (174.61, [174.61, 220.00, 261.63]),   # F3  F A C
        (261.63, [261.63, 329.63, 392.00]),   # C4  C E G
        (196.00, [196.00, 246.94, 293.66]),   # G3  G B D
    ]

    for b in range(bars):
        root, chord = progression[b % 4]
        bar_start = int(b * bar * rate)

        # bass: root on 1 and 3, octave on the off-beats
        for k, (offset, mult) in enumerate([(0.0, 1.0), (1.5, 1.0), (2.0, 1.0), (3.5, 2.0)]):
            start = bar_start + int(offset * beat * rate)
            length = int(0.42 * rate)
            voice = tone("triangle", root * mult, 0.42, rate=rate, gain=0.5,
                         env=adsr(length, 0.004, 0.06, 0.45, 0.14, rate))
            mix_into(out, voice, start)

        # arpeggio: sixteenth notes over the chord
        for step in range(16):
            start = bar_start + int(step * (bar / 16) * rate)
            note = chord[step % 3] * 2
            length = int(0.13 * rate)
            voice = tone("pulse", note, 0.13, rate=rate, gain=0.17,
                         env=adsr(length, 0.002, 0.03, 0.3, 0.05, rate))
            mix_into(out, voice, start)

        # drums
        for beat_i in range(4):
            start = bar_start + int(beat_i * beat * rate)
            if beat_i in (0, 2):
                n = int(0.16 * rate)
                kick = tone("sine", 120, 0.16, rate=rate, gain=0.62, sweep_to=45,
                            env=adsr(n, 0.001, 0.05, 0.25, 0.08, rate))
                mix_into(out, kick, start)
            hat_start = start + int(0.5 * beat * rate)
            n = int(0.05 * rate)
            hat = highpass(noise(n, rate), 6000, rate)
            hat = [s * 0.10 * adsr(n, 0.001, 0.01, 0.0, 0.02, rate)[i] for i, s in enumerate(hat)]
            mix_into(out, hat, hat_start)
            n = int(0.03 * rate)
            hat2 = highpass(noise(n, rate), 6000, rate)
            hat2 = [s * 0.06 * adsr(n, 0.001, 0.008, 0.0, 0.015, rate)[i] for i, s in enumerate(hat2)]
            mix_into(out, hat2, start)

    # trim the tail so the loop point lands on the bar line
    out = out[:total]
    return out


# ------------------------------------------------------------------------------ main

def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    print(f"Writing audio to {OUT_DIR}")

    sfx = {
        "sfx_button.wav": sfx_button,
        "sfx_spin.wav": sfx_spin,
        "sfx_tick.wav": sfx_tick,
        "sfx_stop.wav": sfx_stop,
        "sfx_win_small.wav": sfx_win_small,
        "sfx_win_medium.wav": sfx_win_medium,
        "sfx_win_big.wav": sfx_win_big,
        "sfx_collect.wav": sfx_collect,
        "sfx_gamble_win.wav": sfx_gamble_win,
        "sfx_gamble_lose.wav": sfx_gamble_lose,
    }

    for name, builder in sfx.items():
        write_wav(name, builder(), SFX_RATE)

    write_wav("bgm_loop.wav", build_music(), MUSIC_RATE)


if __name__ == "__main__":
    main()
