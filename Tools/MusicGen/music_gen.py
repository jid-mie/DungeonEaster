"""
DungeonEater - bo tao nhac goc (procedural) cho game.

Chay:  python Tools/MusicGen/music_gen.py
Ket qua: Assets/Resources/Audio/Music/*.wav  va  Assets/Resources/Audio/Ambience/*.wav

Tat ca nhac duoc tong hop hoan toan bang code (numpy), khong dung sample cua ai,
nen la nhac goc 100% cua nhom, khong lo ban quyen.

Moi track duoc render roi "quan" phan duoi reverb ve dau bai de loop lien mach.
"""
import os
import wave
import numpy as np

SR = 22050
RNG = np.random.default_rng(7)
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_MUSIC = os.path.join(ROOT, "Assets", "Resources", "Audio", "Music")
OUT_AMB = os.path.join(ROOT, "Assets", "Resources", "Audio", "Ambience")

NOTE_NAMES = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(name):
    """'A4' -> 69, 'C#5' -> 73, 'Bb3' -> 58"""
    n = NOTE_NAMES[name[0]]
    i = 1
    while i < len(name) and name[i] in "#b":
        n += 1 if name[i] == "#" else -1
        i += 1
    octave = int(name[i:])
    return n + (octave + 1) * 12


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


# ----------------------------------------------------------------------------- envelopes

def adsr(n, a, d, s, r, sustain_len=None):
    """Envelope dai n mau. a,d,r tinh bang giay; s = muc sustain."""
    a_n = max(1, int(a * SR))
    d_n = max(1, int(d * SR))
    r_n = max(1, int(r * SR))
    env = np.full(n, s, dtype=np.float32)
    hold = n - r_n if sustain_len is None else min(n, int(sustain_len * SR))
    hold = max(hold, 1)
    k = min(a_n, n)
    env[:k] = np.linspace(0, 1, a_n, endpoint=False)[:k]
    if a_n < n:
        k2 = min(a_n + d_n, n)
        env[a_n:k2] = np.linspace(1, s, d_n, endpoint=False)[: k2 - a_n]
    if hold < n:
        start_level = env[hold - 1] if hold > 0 else s
        env[hold:] = start_level * np.linspace(1, 0, n - hold)
    return env


def exp_decay(n, tau):
    t = np.arange(n) / SR
    return np.exp(-t / tau).astype(np.float32)


# ----------------------------------------------------------------------------- instruments
# Moi nhac cu tra ve mang float32 (mono). Dung tong hop cong huong (additive) nen
# khong bi aliasing va "loc thong thap" chi la can bang bien do hai bac.

def additive(f, n, amps, vib_rate=0.0, vib_depth=0.0, detune_cents=0.0, phase_rand=True):
    t = np.arange(n, dtype=np.float32) / SR
    out = np.zeros(n, dtype=np.float32)
    fm = 1.0
    if vib_depth > 0:
        # vibrato vao dan sau 0.25s
        ramp = np.clip(t / 0.35, 0, 1)
        fm = 1.0 + vib_depth * ramp * np.sin(2 * np.pi * vib_rate * t)
    f0 = f * 2 ** (detune_cents / 1200.0)
    phase_base = 2 * np.pi * f0 * np.cumsum(np.full(n, 1.0 / SR, dtype=np.float32) * fm)
    nyq = SR / 2 - 200
    for k, a in enumerate(amps, start=1):
        if a == 0 or f0 * k >= nyq:
            continue
        ph = RNG.uniform(0, 2 * np.pi) if phase_rand else 0.0
        out += a * np.sin(k * phase_base + ph)
    return out


def saw_amps(nh, bright=1.0):
    return [(1.0 / k) * np.exp(-(k - 1) * (0.35 / bright)) for k in range(1, nh + 1)]


def square_amps(nh, bright=1.0):
    return [((1.0 / k) if k % 2 == 1 else 0.0) * np.exp(-(k - 1) * (0.25 / bright)) for k in range(1, nh + 1)]


def inst_strings(f, dur, vel):
    n = int((dur + 0.45) * SR)
    sig = np.zeros(n, dtype=np.float32)
    for dc in (-7, 0, 6):
        sig += additive(f, n, saw_amps(14, 0.9), vib_rate=5.2, vib_depth=0.004, detune_cents=dc)
    env = adsr(n, 0.18, 0.2, 0.85, 0.45)
    return sig * env * vel * 0.16


def inst_stacc_strings(f, dur, vel):
    n = int((dur + 0.15) * SR)
    sig = additive(f, n, saw_amps(12, 1.1)) + additive(f, n, saw_amps(12, 1.1), detune_cents=8)
    env = adsr(n, 0.01, 0.08, 0.45, 0.12)
    return sig * env * vel * 0.2


def inst_brass(f, dur, vel):
    n = int((dur + 0.3) * SR)
    t = np.arange(n) / SR
    # brass: hai bac sang dan theo envelope (gia lap filter mo)
    sig = np.zeros(n, dtype=np.float32)
    bright_env = np.clip(t / 0.12, 0, 1) * 0.8 + 0.2
    for k in range(1, 16):
        if f * k > SR / 2 - 200:
            break
        a = (1.0 / k) * np.exp(-(k - 1) * 0.28 / bright_env)
        sig += a * np.sin(2 * np.pi * f * k * t * (1 + 0.003 * np.sin(2 * np.pi * 5 * t)) + k)
    env = adsr(n, 0.05, 0.15, 0.8, 0.28)
    return sig * env * vel * 0.25


def inst_choir(f, dur, vel):
    """Hop xuong 'aah': additive voi formant ~ 700Hz & 1150Hz."""
    n = int((dur + 0.7) * SR)
    out = np.zeros(n, dtype=np.float32)
    formants = [(730, 90), (1090, 110), (2440, 160)]
    fg = [1.0, 0.55, 0.25]
    for voice_dc in (-9, -2, 5, 11):
        amps = []
        for k in range(1, 30):
            fk = f * k
            g = 0.03
            for (fc, bw), gain in zip(formants, fg):
                g += gain * np.exp(-((fk - fc) / (bw * 2.2)) ** 2)
            amps.append(g / np.sqrt(k))
        out += additive(f, n, amps, vib_rate=4.6 + RNG.uniform(-0.4, 0.4), vib_depth=0.006, detune_cents=voice_dc)
    env = adsr(n, 0.35, 0.3, 0.9, 0.7)
    return out * env * vel * 0.09


def inst_pad(f, dur, vel):
    n = int((dur + 0.8) * SR)
    sig = additive(f, n, [1, 0.35, 0.15, 0.08, 0.04], detune_cents=-5) + additive(f, n, [1, 0.3, 0.12, 0.05], detune_cents=5)
    env = adsr(n, 0.6, 0.4, 0.8, 0.8)
    return sig * env * vel * 0.16


def inst_harp(f, dur, vel):
    n = int((min(dur, 1.2) + 1.2) * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n, dtype=np.float32)
    for k in range(1, 10):
        if f * k > SR / 2 - 200:
            break
        sig += (0.9 ** k / k) * np.sin(2 * np.pi * f * k * t) * np.exp(-t * (1.6 + 0.9 * k))
    att = np.clip(t / 0.004, 0, 1)
    return sig * att * vel * 0.4


def inst_pizz(f, dur, vel):
    n = int(0.5 * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n, dtype=np.float32)
    for k in range(1, 8):
        sig += (1.0 / k) * np.sin(2 * np.pi * f * k * t) * np.exp(-t * (7 + 3 * k))
    return sig * np.clip(t / 0.003, 0, 1) * vel * 0.45


def inst_piano(f, dur, vel):
    n = int((min(dur, 2.0) + 1.0) * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n, dtype=np.float32)
    for k in range(1, 12):
        fk = f * k * (1 + 0.0004 * k * k)  # inharmonic nhe nhu piano
        if fk > SR / 2 - 200:
            break
        sig += (1.0 / k ** 1.3) * np.sin(2 * np.pi * fk * t) * np.exp(-t * (0.9 + 0.6 * k))
    rel = np.ones(n, dtype=np.float32)
    off = int(dur * SR)
    if off < n:
        rel[off:] = np.exp(-np.arange(n - off) / (0.12 * SR))
    return sig * rel * np.clip(t / 0.003, 0, 1) * vel * 0.42


def inst_flute(f, dur, vel):
    n = int((dur + 0.2) * SR)
    sig = additive(f, n, [1, 0.25, 0.08, 0.03], vib_rate=5.4, vib_depth=0.007)
    breath = RNG.normal(0, 1, n).astype(np.float32)
    breath = np.convolve(breath, np.ones(6) / 6, mode="same") * 0.04
    env = adsr(n, 0.06, 0.1, 0.85, 0.15)
    return (sig + breath) * env * vel * 0.3


def inst_accordion(f, dur, vel):
    n = int((dur + 0.1) * SR)
    sig = additive(f, n, square_amps(11, 0.8), detune_cents=-6) + additive(f, n, square_amps(11, 0.8), detune_cents=6)
    env = adsr(n, 0.02, 0.05, 0.85, 0.07)
    return sig * env * vel * 0.17


def inst_bell(f, dur, vel):
    n = int(2.6 * SR)
    t = np.arange(n) / SR
    mod = np.sin(2 * np.pi * f * 3.5 * t) * 2.2 * np.exp(-t * 2.5)
    sig = np.sin(2 * np.pi * f * t + mod) * np.exp(-t * 1.4)
    sig += 0.3 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-t * 3)
    return sig.astype(np.float32) * vel * 0.26


def inst_bass(f, dur, vel):
    n = int((dur + 0.08) * SR)
    sig = additive(f, n, [1, 0.5, 0.3, 0.18, 0.1, 0.06])
    env = adsr(n, 0.008, 0.12, 0.7, 0.06)
    return sig * env * vel * 0.45


def inst_synthbass(f, dur, vel):
    n = int((dur + 0.05) * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n, dtype=np.float32)
    bright = np.exp(-t * 9) * 0.8 + 0.2
    for k in range(1, 12):
        sig += (1.0 / k) * np.exp(-(k - 1) * 0.4 / bright) * np.sin(2 * np.pi * f * k * t)
    env = adsr(n, 0.004, 0.08, 0.75, 0.04)
    return sig * env * vel * 0.38


def inst_lead(f, dur, vel):
    """Lead hero: saw + vibrato, hoi 'synth-orchestra'."""
    n = int((dur + 0.25) * SR)
    sig = additive(f, n, saw_amps(12, 0.8), vib_rate=5.6, vib_depth=0.006) * 0.7
    sig += additive(f * 2, n, [0.25, 0.08])
    env = adsr(n, 0.03, 0.12, 0.8, 0.22)
    return sig * env * vel * 0.24


# ----------------------------------------------------------------------------- drums

def noise(n):
    return RNG.normal(0, 1, n).astype(np.float32)


def hp(sig, k=1):
    """high-pass rat don gian: tru di trung binh truot."""
    w = np.ones(k * 8) / (k * 8)
    return sig - np.convolve(sig, w, mode="same")


def lp(sig, k):
    w = np.ones(k) / k
    return np.convolve(sig, w, mode="same")


def drum_kick(vel):
    n = int(0.45 * SR)
    t = np.arange(n) / SR
    f = 50 + 110 * np.exp(-t * 28)
    ph = 2 * np.pi * np.cumsum(f) / SR
    sig = np.sin(ph) * np.exp(-t * 7.5)
    click = noise(n) * np.exp(-t * 300) * 0.3
    return (sig + click).astype(np.float32) * vel * 0.9


def drum_snare(vel):
    n = int(0.3 * SR)
    t = np.arange(n) / SR
    tone = np.sin(2 * np.pi * 185 * t) * np.exp(-t * 22)
    nz = hp(noise(n)) * np.exp(-t * 15)
    return (tone * 0.5 + nz * 0.55).astype(np.float32) * vel * 0.55


def drum_hat(vel, open_=False):
    n = int((0.35 if open_ else 0.08) * SR)
    t = np.arange(n) / SR
    nz = hp(hp(noise(n)))
    return (nz * np.exp(-t * (9 if open_ else 55))).astype(np.float32) * vel * 0.22


def drum_taiko(vel):
    n = int(1.1 * SR)
    t = np.arange(n) / SR
    f = 62 + 40 * np.exp(-t * 14)
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-t * 3.6) + 0.35 * np.sin(ph * 1.6) * np.exp(-t * 6)
    slap = lp(noise(n), 4) * np.exp(-t * 60) * 0.6
    return (body + slap).astype(np.float32) * vel * 0.95


def drum_timpani(f, vel):
    n = int(1.6 * SR)
    t = np.arange(n) / SR
    sig = np.sin(2 * np.pi * f * t) * np.exp(-t * 1.8) + 0.4 * np.sin(2 * np.pi * f * 1.5 * t) * np.exp(-t * 3)
    sig += lp(noise(n), 6) * np.exp(-t * 30) * 0.4
    return sig.astype(np.float32) * vel * 0.55


def drum_tamb(vel):
    n = int(0.15 * SR)
    t = np.arange(n) / SR
    nz = hp(hp(noise(n))) * np.exp(-t * 30)
    jingle = np.sin(2 * np.pi * 5200 * t) * np.exp(-t * 40) * 0.2
    return (nz + jingle).astype(np.float32) * vel * 0.18


def drum_cymbal(vel):
    n = int(2.2 * SR)
    t = np.arange(n) / SR
    nz = hp(hp(noise(n))) * np.exp(-t * 1.6)
    return nz.astype(np.float32) * vel * 0.18


def drum_tom(vel, f=90):
    n = int(0.7 * SR)
    t = np.arange(n) / SR
    ff = f + 50 * np.exp(-t * 18)
    ph = 2 * np.pi * np.cumsum(ff) / SR
    return (np.sin(ph) * np.exp(-t * 5)).astype(np.float32) * vel * 0.7


INSTRUMENTS = {
    "strings": inst_strings, "stacc": inst_stacc_strings, "brass": inst_brass, "choir": inst_choir,
    "pad": inst_pad, "harp": inst_harp, "pizz": inst_pizz, "piano": inst_piano, "flute": inst_flute,
    "accordion": inst_accordion, "bell": inst_bell, "bass": inst_bass, "synthbass": inst_synthbass,
    "lead": inst_lead,
}

# pan: -1 trai .. +1 phai
PAN = {"strings": -0.3, "stacc": 0.25, "brass": 0.2, "choir": 0.0, "pad": 0.0, "harp": -0.35, "pizz": 0.3,
       "piano": -0.15, "flute": 0.25, "accordion": 0.15, "bell": 0.4, "bass": 0.0, "synthbass": 0.0,
       "lead": 0.05, "drums": 0.0}


# ----------------------------------------------------------------------------- sequencer

class Song:
    def __init__(self, bpm, bars, beats_per_bar=4):
        self.bpm = bpm
        self.beat = 60.0 / bpm
        self.bpb = beats_per_bar
        self.length = bars * beats_per_bar * self.beat
        n = int(self.length * SR)
        self.n = n
        self.tracks = {}

    def _buf(self, name):
        if name not in self.tracks:
            # du cho phan duoi (tail) roi se quan ve dau
            self.tracks[name] = np.zeros(self.n + int(4 * SR), dtype=np.float32)
        return self.tracks[name]

    def add(self, inst, beat, dur_beats, note, vel=0.8, humanize=0.006):
        if isinstance(note, str):
            note = midi(note)
        sig = INSTRUMENTS[inst](hz(note), dur_beats * self.beat, vel)
        self._place(inst, beat, sig, humanize)

    def chord(self, inst, beat, dur_beats, notes, vel=0.7):
        for i, nt in enumerate(notes):
            self.add(inst, beat + i * 0.004, dur_beats, nt, vel)

    def drum(self, fn, beat, *args, humanize=0.004):
        self._place("drums", beat, fn(*args), humanize)

    def _place(self, track, beat, sig, humanize=0.0):
        buf = self._buf(track)
        start = int((beat * self.beat + RNG.uniform(-humanize, humanize)) * SR)
        start = max(0, start)
        end = min(len(buf), start + len(sig))
        buf[start:end] += sig[: end - start]

    def render(self, reverb_mix, sends, master=0.9, reverb_time=2.2):
        L = np.zeros(self.n + int(4 * SR), dtype=np.float32)
        R = np.zeros_like(L)
        wetL = np.zeros_like(L)
        wetR = np.zeros_like(L)
        for name, buf in self.tracks.items():
            p = PAN.get(name, 0.0)
            gl = np.sqrt((1 - p) / 2)
            gr = np.sqrt((1 + p) / 2)
            L += buf * gl
            R += buf * gr
            s = sends.get(name, 0.3)
            wetL += buf * gl * s
            wetR += buf * gr * s
        rl, rr = reverb(wetL, wetR, reverb_time)
        L = L + rl * reverb_mix
        R = R + rr * reverb_mix
        return finalize(L, R, self.n, master)


def reverb(L, R, t60):
    """Reverb bang tich chap FFT voi impulse noise giam dan theo ham mu (stereo)."""
    n_ir = int(min(t60, 3.5) * SR)
    t = np.arange(n_ir) / SR
    decay = np.exp(-6.9 * t / t60)
    irl = noise(n_ir) * decay
    irr = noise(n_ir) * decay
    # lam toi phan duoi (am cao tat nhanh hon)
    irl = lp(irl, 3)
    irr = lp(irr, 3)
    pre = int(0.02 * SR)
    irl[:pre] = 0
    irr[:pre] = 0
    irl /= np.sqrt(np.sum(irl ** 2)) + 1e-9
    irr /= np.sqrt(np.sum(irr ** 2)) + 1e-9
    size = 1
    while size < len(L) + n_ir:
        size *= 2
    outl = np.fft.irfft(np.fft.rfft(L, size) * np.fft.rfft(irl, size), size)[: len(L)]
    outr = np.fft.irfft(np.fft.rfft(R, size) * np.fft.rfft(irr, size), size)[: len(R)]
    return outl.astype(np.float32) * 0.6, outr.astype(np.float32) * 0.6


def finalize(L, R, n, master, loop=True):
    if loop:
        tail = len(L) - n
        L2 = L[:n].copy()
        R2 = R[:n].copy()
        L2[:tail] += L[n:]
        R2[:tail] += R[n:]
        L, R = L2, R2
    # soft clip + chuan hoa
    peak = max(np.max(np.abs(L)), np.max(np.abs(R)), 1e-6)
    L = L / peak * 1.25
    R = R / peak * 1.25
    L = np.tanh(L) * master
    R = np.tanh(R) * master
    return np.stack([L, R], axis=1)


def write_wav(path, stereo):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(stereo, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"  -> {os.path.relpath(path, ROOT)}  ({len(stereo) / SR:.1f}s)")


# ----------------------------------------------------------------------------- helpers

def triad(root, quality="m", octave=3, inv=0):
    r = midi(root + str(octave))
    iv = {"M": [0, 4, 7], "m": [0, 3, 7], "sus": [0, 5, 7], "dim": [0, 3, 6], "M7": [0, 4, 7, 11], "m7": [0, 3, 7, 10], "7": [0, 4, 7, 10]}[quality]
    notes = [r + i for i in iv]
    for _ in range(inv):
        notes = notes[1:] + [notes[0] + 12]
    return notes


def melody(song, inst, start_beat, seq, vel=0.8):
    """seq: list (note|None, beats). None = nghi."""
    b = start_beat
    for nt, d in seq:
        if nt is not None:
            song.add(inst, b, d * 0.95, nt, vel)
        b += d
    return b


# ============================================================================= TRACKS

def track_title():
    """Title: D minor, hung trang - taiko, choir, brass hero theme."""
    s = Song(84, 16)
    prog = [("D", "m"), ("Bb", "M"), ("F", "M"), ("C", "M"), ("D", "m"), ("Bb", "M"), ("G", "m"), ("A", "M")]
    bass_notes = ["D2", "Bb1", "F2", "C2", "D2", "Bb1", "G1", "A1"]
    for bar in range(16):
        root, q = prog[bar % 8]
        b = bar * 4
        s.chord("strings", b, 4, triad(root, q, 3, inv=1 if root in ("Bb", "C", "A") else 0), 0.7)
        s.add("bass", b, 2, bass_notes[bar % 8], 0.85)
        s.add("bass", b + 2.5, 1.5, midi(bass_notes[bar % 8]) + 12 if bar % 2 else bass_notes[bar % 8], 0.7)
        # ostinato strings staccato 8 not
        tri = triad(root, q, 4)
        for i in range(8):
            s.add("stacc", b + i * 0.5, 0.4, tri[[0, 1, 2, 1, 0, 2, 1, 2][i]], 0.45 + (0.15 if i % 2 == 0 else 0))
        # trong tran
        s.drum(drum_taiko, b, 0.9)
        s.drum(drum_taiko, b + 1.5, 0.55)
        s.drum(drum_taiko, b + 2, 0.75)
        if bar % 2 == 1:
            s.drum(drum_taiko, b + 3, 0.6)
            s.drum(drum_taiko, b + 3.5, 0.7)
        s.drum(drum_timpani, b, hz(midi(bass_notes[bar % 8]) + 12), 0.6)
        if bar >= 8:
            s.chord("choir", b, 4, triad(root, q, 4), 0.75)
        if bar % 4 == 0:
            s.drum(drum_cymbal, b, 0.8 if bar else 0.5)
    # hero theme (brass) - phan A (bar 0-7) va B (bar 8-15) an mot quang tam cao
    themeA = [("D4", 1.5), ("A4", 0.5), ("A4", 2), ("Bb4", 1), ("A4", 0.5), ("G4", 0.5), ("F4", 2),
              ("F4", 1.5), ("G4", 0.5), ("A4", 1), ("C5", 1), ("G4", 3), (None, 1),
              ("D4", 1.5), ("A4", 0.5), ("A4", 2), ("Bb4", 1), ("C5", 0.5), ("D5", 0.5), ("Bb4", 2),
              ("G4", 1.5), ("A4", 0.5), ("Bb4", 1), ("G4", 1), ("A4", 4)]
    melody(s, "brass", 0, themeA, 0.75)
    themeB = [(n if n is None else midi(n) + 12 if n not in ("C5", "D5") else midi(n), d) for n, d in themeA]
    melody(s, "lead", 32, themeB, 0.6)
    melody(s, "brass", 32, themeA, 0.85)
    return s.render(0.55, {"choir": 0.7, "strings": 0.5, "brass": 0.45, "drums": 0.3, "stacc": 0.25, "lead": 0.5}, reverb_time=2.8)


def track_village():
    """Lang: G major, am ap - harp, flute, pizz, pad."""
    s = Song(96, 16)
    prog = [("G", "M"), ("D", "M"), ("E", "m"), ("C", "M"), ("G", "M"), ("C", "M"), ("D", "M"), ("G", "M"),
            ("E", "m"), ("C", "M"), ("G", "M"), ("D", "M"), ("C", "M"), ("D", "M"), ("E", "m"), ("D", "M")]
    bass = ["G2", "F#2", "E2", "C2", "G2", "C2", "D2", "G2", "E2", "C2", "G2", "D2", "C2", "D2", "E2", "D2"]
    for bar in range(16):
        root, q = prog[bar]
        b = bar * 4
        tri = triad(root, q, 3)
        arp = [tri[0], tri[1], tri[2], tri[0] + 12, tri[2], tri[1], tri[2], tri[0] + 12]
        for i, nt in enumerate(arp):
            s.add("harp", b + i * 0.5, 0.5, nt, 0.5 if i % 2 else 0.65)
        s.add("pizz", b, 1, bass[bar], 0.8)
        s.add("pizz", b + 2, 1, midi(bass[bar]) + 7, 0.6)
        s.chord("pad", b, 4, triad(root, q, 4), 0.35)
        if bar >= 4:
            s.drum(drum_tamb, b + 1, 0.4)
            s.drum(drum_tamb, b + 3, 0.4)
            s.drum(drum_tom, b, 0.25, 110)
    mel1 = [("B4", 1), ("D5", 1), ("G5", 1.5), ("F#5", 0.5), ("E5", 1), ("D5", 1), ("A4", 2),
            ("B4", 1), ("G4", 1), ("E4", 1), ("G4", 1), ("A4", 3), (None, 1),
            ("B4", 1), ("D5", 1), ("G5", 1.5), ("A5", 0.5), ("G5", 1), ("E5", 1), ("C5", 2),
            ("D5", 1), ("C5", 0.5), ("B4", 0.5), ("A4", 1), ("B4", 1), ("G4", 4)]
    mel2 = [("E5", 1.5), ("D5", 0.5), ("B4", 1), ("G4", 1), ("C5", 1), ("E5", 1), ("G5", 2),
            ("D5", 1.5), ("C5", 0.5), ("B4", 1), ("D5", 1), ("A4", 4),
            ("C5", 1), ("E5", 1), ("G5", 1), ("E5", 1), ("D5", 1.5), ("E5", 0.5), ("F#5", 2),
            ("G5", 1), ("E5", 1), ("B4", 1), ("C5", 0.5), ("B4", 0.5), ("A4", 4)]
    melody(s, "flute", 0, mel1, 0.75)
    melody(s, "flute", 32, mel2, 0.75)
    melody(s, "bell", 32, [(n, d) for n, d in mel2[::3]], 0.25)
    return s.render(0.4, {"harp": 0.4, "flute": 0.45, "pad": 0.6, "pizz": 0.2, "bell": 0.6, "drums": 0.15}, reverb_time=2.0)


def track_restaurant():
    """Quan an: C major nhanh, vui nhon - accordion, pizz, piano offbeat."""
    s = Song(126, 16)
    prog = [("C", "M"), ("A", "m"), ("F", "M"), ("G", "M"), ("C", "M"), ("E", "m"), ("F", "M"), ("G", "7")] * 2
    bassr = ["C2", "A1", "F1", "G1", "C2", "E2", "F1", "G1"] * 2
    for bar in range(16):
        root, q = prog[bar]
        b = bar * 4
        # oom-pah
        for i in range(4):
            if i % 2 == 0:
                s.add("bass", b + i, 0.45, midi(bassr[bar]) + (0 if i == 0 else 7), 0.85)
            else:
                s.chord("piano", b + i, 0.4, triad(root, "M" if q == "7" else q, 4), 0.45)
            s.chord("piano", b + i + 0.5, 0.25, triad(root, "M" if q == "7" else q, 4), 0.28)
        s.drum(drum_kick, b, 0.6)
        s.drum(drum_kick, b + 2, 0.5)
        s.drum(drum_snare, b + 1, 0.45)
        s.drum(drum_snare, b + 3, 0.5)
        for i in range(8):
            s.drum(drum_hat, b + i * 0.5, 0.5 if i % 2 else 0.3)
        s.drum(drum_tamb, b + 1.5, 0.45)
        s.drum(drum_tamb, b + 3.5, 0.45)
    m = [("E5", 0.5), ("G5", 0.5), ("C6", 1), ("B5", 0.5), ("A5", 0.5), ("G5", 1),
         ("A5", 0.5), ("C6", 0.5), ("E6", 1), ("D6", 0.5), ("C6", 0.5), ("A5", 1),
         ("F5", 0.5), ("A5", 0.5), ("C6", 1), ("B5", 0.5), ("A5", 0.5), ("G5", 0.5), ("F5", 0.5),
         ("D5", 0.5), ("E5", 0.5), ("F5", 0.5), ("G5", 0.5), ("B5", 1), ("G5", 1)]
    m2 = [("C6", 1), ("G5", 0.5), ("E5", 0.5), ("C5", 1), ("E5", 0.5), ("G5", 0.5),
          ("B5", 1), ("G5", 0.5), ("E5", 0.5), ("B4", 1), ("D5", 0.5), ("E5", 0.5),
          ("F5", 0.5), ("E5", 0.5), ("D5", 0.5), ("C5", 0.5), ("A5", 1), ("F5", 1),
          ("G5", 0.5), ("A5", 0.5), ("G5", 0.5), ("F5", 0.5), ("E5", 0.5), ("D5", 0.5), ("G5", 1)]
    b = 0
    for phrase in (m, m2, m, m2):
        b = melody(s, "accordion", b, phrase, 0.65)
    melody(s, "flute", 32, m2 + m, 0.35)
    return s.render(0.25, {"accordion": 0.3, "piano": 0.3, "bass": 0.05, "drums": 0.12, "flute": 0.4}, reverb_time=1.4)


def track_dungeon():
    """Dungeon: A minor/phrygian toi, nhip ostinato bass, chuong xa, hop xuong tram."""
    s = Song(76, 16)
    roots = ["A1", "A1", "F1", "E1", "A1", "Bb1", "G1", "E1"] * 2
    chords = [("A", "m"), ("A", "m"), ("F", "M"), ("E", "M"), ("A", "m"), ("Bb", "M"), ("G", "m"), ("E", "M")] * 2
    for bar in range(16):
        b = bar * 4
        r = midi(roots[bar])
        # ostinato bass 16th-ish xung nhip "tim dap"
        pattern = [0, 0, 12, 0, 0, 7, 0, 12]
        for i, iv in enumerate(pattern):
            s.add("synthbass", b + i * 0.5, 0.35, r + iv + 12, 0.55 if i % 4 == 0 else 0.35)
        root, q = chords[bar]
        s.chord("strings", b, 4, triad(root, q, 3), 0.45)
        if bar >= 4:
            s.chord("choir", b, 4, triad(root, q, 3), 0.55)
        s.drum(drum_tom, b, 0.55, 70)
        s.drum(drum_tom, b + 2.5, 0.35, 64)
        if bar % 2 == 1:
            s.drum(drum_taiko, b + 3, 0.45)
            s.drum(drum_taiko, b + 3.5, 0.55)
        if bar >= 8:
            for i in range(4):
                s.drum(drum_hat, b + i + 0.5, 0.25)
    bells = [("E5", 2), ("F5", 1), ("E5", 1), ("C5", 4), ("B4", 2), ("C5", 1), ("D5", 1), ("E5", 4),
             ("A5", 2), ("G5", 1), ("F5", 1), ("E5", 4), ("D5", 2), ("C5", 1), ("B4", 1), ("E5", 4)]
    melody(s, "bell", 0, bells, 0.4)
    lead = [("A4", 3), ("C5", 1), ("B4", 2), ("G#4", 2), ("A4", 3), ("E4", 1), ("F4", 4),
            ("D5", 3), ("C5", 1), ("Bb4", 2), ("A4", 2), ("G4", 3), ("Bb4", 1), ("G#4", 4)]
    melody(s, "strings", 32, [(midi(n) + 12 if n else None, d) for n, d in lead], 0.55)
    return s.render(0.6, {"bell": 0.8, "choir": 0.7, "strings": 0.55, "synthbass": 0.12, "drums": 0.35}, reverb_time=3.2)


def track_boss():
    """Boss: E minor 152 BPM - trong don, brass stab, choir, string ostinato."""
    s = Song(152, 24)
    prog = [("E", "m"), ("C", "M"), ("D", "M"), ("B", "M")] * 6
    bassn = ["E2", "C2", "D2", "B1"] * 6
    for bar in range(24):
        root, q = prog[bar]
        b = bar * 4
        r = midi(bassn[bar])
        for i in range(8):
            s.add("synthbass", b + i * 0.5, 0.4, r + (12 if i in (3, 7) else 0), 0.75 if i % 2 == 0 else 0.55)
        tri = triad(root, q, 4)
        for i in range(16):
            s.add("stacc", b + i * 0.25, 0.22, tri[[0, 1, 2, 1][i % 4]] + (12 if i >= 8 and bar % 2 else 0), 0.35 + (0.2 if i % 4 == 0 else 0))
        # drum
        s.drum(drum_kick, b, 0.9)
        s.drum(drum_kick, b + 1.5, 0.6)
        s.drum(drum_kick, b + 2, 0.85)
        s.drum(drum_snare, b + 1, 0.75)
        s.drum(drum_snare, b + 3, 0.8)
        if bar % 4 == 3:
            for i in range(4):
                s.drum(drum_snare, b + 3 + i * 0.25, 0.35 + i * 0.12)
        for i in range(8):
            s.drum(drum_hat, b + i * 0.5, 0.45)
        s.drum(drum_taiko, b, 0.7)
        if bar % 4 == 0:
            s.drum(drum_cymbal, b, 0.9)
            s.chord("brass", b, 1, triad(root, q, 3), 0.9)
            s.chord("brass", b + 1.5, 0.5, triad(root, q, 3), 0.8)
        if bar >= 8:
            s.chord("choir", b, 4, triad(root, q, 4), 0.8)
            s.chord("strings", b, 4, triad(root, q, 3, inv=1), 0.55)
    theme = [("E5", 1.5), ("F#5", 0.5), ("G5", 1), ("B5", 1), ("A5", 1.5), ("G5", 0.5), ("E5", 2),
             ("F#5", 1.5), ("G5", 0.5), ("A5", 1), ("F#5", 1), ("D#5", 3), (None, 1)] * 2
    melody(s, "brass", 32, [(n if n is None else midi(n) - 12, d) for n, d in theme], 0.85)
    melody(s, "lead", 64, theme, 0.7)
    melody(s, "brass", 64, [(n if n is None else midi(n) - 12, d) for n, d in theme], 0.9)
    return s.render(0.35, {"choir": 0.6, "strings": 0.4, "brass": 0.35, "drums": 0.15, "stacc": 0.1, "synthbass": 0.05, "lead": 0.4}, reverb_time=2.2)


def track_prologue():
    """Mo dau / cutscene: A minor, piano + strings cam xuc, dang dan."""
    s = Song(70, 16)
    prog = [("A", "m"), ("F", "M"), ("C", "M"), ("G", "M"), ("A", "m"), ("F", "M"), ("D", "m"), ("E", "M")] * 2
    for bar in range(16):
        root, q = prog[bar]
        b = bar * 4
        tri = triad(root, q, 3)
        arp = [tri[0] - 12, tri[2] - 12, tri[0], tri[1], tri[2], tri[1], tri[0], tri[2] - 12]
        for i, nt in enumerate(arp):
            s.add("piano", b + i * 0.5, 0.6, nt, 0.5 if i else 0.65)
        s.chord("strings", b, 4, triad(root, q, 4), 0.35 if bar < 8 else 0.6)
        if bar >= 8:
            s.add("bass", b, 4, tri[0] - 12, 0.5)
            if bar % 2 == 0:
                s.drum(drum_timpani, b, hz(tri[0]), 0.45)
        if bar == 8:
            s.drum(drum_cymbal, b, 0.5)
    mel = [("E5", 2), ("C5", 1), ("D5", 1), ("E5", 2), ("G5", 2), ("E5", 3), ("D5", 1), ("C5", 2), ("B4", 2),
           ("C5", 2), ("A4", 1), ("B4", 1), ("C5", 2), ("E5", 2), ("D5", 2), ("C5", 1), ("B4", 1), ("B4", 4)]
    melody(s, "piano", 0, mel, 0.6)
    melody(s, "strings", 32, [(midi(n) + 0, d) for n, d in mel], 0.6)
    melody(s, "flute", 32, [(midi(n) + 12, d) for n, d in mel], 0.3)
    return s.render(0.55, {"piano": 0.45, "strings": 0.6, "flute": 0.6, "bass": 0.2, "drums": 0.4}, reverb_time=3.0)


# ----------------------------------------------------------------------------- jingles (khong loop)

def jingle(song_fn):
    s = song_fn()
    return s


def jingle_victory():
    s = Song(132, 3)
    s.n = int(5.2 * SR)
    melody(s, "brass", 0, [("C5", 0.33), ("C5", 0.33), ("C5", 0.34), ("C5", 1), ("Ab4", 1), ("Bb4", 1), ("C5", 0.67), ("Bb4", 0.33), ("C5", 3)], 0.9)
    s.chord("strings", 3, 1, triad("Ab", "M", 3), 0.7)
    s.chord("strings", 4, 1, triad("Bb", "M", 3), 0.7)
    s.chord("strings", 5, 4, triad("C", "M", 3), 0.8)
    s.chord("choir", 5, 4, triad("C", "M", 4), 0.7)
    s.drum(drum_timpani, 0, hz(midi("C3")), 0.7)
    s.drum(drum_timpani, 5, hz(midi("C3")), 0.9)
    s.drum(drum_cymbal, 5, 0.9)
    return render_oneshot(s, 0.45)


def jingle_defeat():
    s = Song(70, 2)
    s.n = int(6 * SR)
    melody(s, "strings", 0, [("E4", 1), ("D4", 1), ("C4", 1), ("B3", 3)], 0.7)
    s.chord("pad", 0, 6, [midi("A2"), midi("E3"), midi("C4")], 0.5)
    s.chord("choir", 3, 3, [midi("E3"), midi("G#3"), midi("B3")], 0.5)
    s.drum(drum_tom, 0, 0.5, 60)
    s.drum(drum_tom, 3, 0.6, 55)
    return render_oneshot(s, 0.6)


def jingle_boss_intro():
    s = Song(100, 2)
    s.n = int(4.5 * SR)
    s.drum(drum_taiko, 0, 1.0)
    s.drum(drum_taiko, 0.02, 0.8)
    s.drum(drum_cymbal, 0, 1.0)
    s.drum(drum_timpani, 0, hz(midi("E2")), 1.0)
    s.chord("brass", 0, 2.5, [midi("E2"), midi("B2"), midi("E3"), midi("G3")], 1.0)
    s.chord("choir", 0.5, 5, [midi("E3"), midi("G3"), midi("B3"), midi("E4")], 0.9)
    for i in range(6):
        s.drum(drum_taiko, 4 + i * 0.25, 0.4 + i * 0.1)
    return render_oneshot(s, 0.6)


def jingle_level_up():
    s = Song(140, 2)
    s.n = int(2.5 * SR)
    melody(s, "bell", 0, [("C5", 0.25), ("E5", 0.25), ("G5", 0.25), ("C6", 1.25)], 0.8)
    melody(s, "harp", 0, [("C4", 0.25), ("E4", 0.25), ("G4", 0.25), ("C5", 1.25)], 0.7)
    s.chord("pad", 0.75, 2, triad("C", "M", 4), 0.5)
    return render_oneshot(s, 0.5)


def render_oneshot(s, mix):
    L = np.zeros(s.n + int(4 * SR), dtype=np.float32)
    R = np.zeros_like(L)
    for name, buf in s.tracks.items():
        p = PAN.get(name, 0.0)
        L[: len(buf)] += buf[: len(L)] * np.sqrt((1 - p) / 2)
        R[: len(buf)] += buf[: len(R)] * np.sqrt((1 + p) / 2)
    rl, rr = reverb(L, R, 2.5)
    L = L + rl * mix
    R = R + rr * mix
    out = finalize(L, R, len(L), 0.9, loop=False)
    # cat phan im lang cuoi
    energy = np.abs(out).max(axis=1)
    last = np.nonzero(energy > 0.003)[0]
    end = (last[-1] + int(0.1 * SR)) if len(last) else len(out)
    out = out[:end]
    fade = min(int(0.3 * SR), len(out))
    out[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return out


# ----------------------------------------------------------------------------- ambience

def amb_dungeon():
    n = int(24 * SR)
    t = np.arange(n) / SR
    wind = lp(noise(n), 40) * (0.6 + 0.4 * np.sin(2 * np.pi * t / 8.0)) * 3.0
    rumble = lp(noise(n), 200) * 6.0
    L = wind + rumble
    R = np.roll(wind, int(0.3 * SR)) + rumble
    # giot nuoc
    for _ in range(14):
        pos = RNG.integers(0, n - SR)
        f0 = RNG.uniform(900, 1800)
        k = int(0.18 * SR)
        tt = np.arange(k) / SR
        drip = np.sin(2 * np.pi * (f0 + 1400 * np.exp(-tt * 40)) * tt) * np.exp(-tt * 28) * 0.35
        p = RNG.uniform(-0.8, 0.8)
        L[pos:pos + k] += drip * np.sqrt((1 - p) / 2)
        R[pos:pos + k] += drip * np.sqrt((1 + p) / 2)
    rl, rr = reverb(L.astype(np.float32), R.astype(np.float32), 3.0)
    L = L + rl * 0.7
    R = R + rr * 0.7
    return seamless(L, R, 0.55)


def amb_village():
    n = int(24 * SR)
    t = np.arange(n) / SR
    breeze = lp(noise(n), 25) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 9.0) ** 2) * 1.6
    L = breeze.copy()
    R = np.roll(breeze, int(0.4 * SR))
    # chim hot: chuoi chirp FM
    for _ in range(22):
        pos = RNG.integers(0, n - 2 * SR)
        p = RNG.uniform(-0.9, 0.9)
        base = RNG.uniform(2600, 4200)
        notes = RNG.integers(2, 6)
        off = 0
        for _ in range(notes):
            k = int(RNG.uniform(0.05, 0.12) * SR)
            tt = np.arange(k) / SR
            sweep = base * (1 + RNG.uniform(-0.25, 0.35) * tt / tt[-1])
            ph = 2 * np.pi * np.cumsum(sweep) / SR
            env = np.sin(np.pi * tt / tt[-1]) ** 2
            chirp = np.sin(ph + 0.8 * np.sin(2 * np.pi * 38 * tt)) * env * 0.18
            a = pos + off
            L[a:a + k] += chirp * np.sqrt((1 - p) / 2)
            R[a:a + k] += chirp * np.sqrt((1 + p) / 2)
            off += k + int(RNG.uniform(0.02, 0.09) * SR)
    rl, rr = reverb(L.astype(np.float32), R.astype(np.float32), 1.5)
    L = L + rl * 0.3
    R = R + rr * 0.3
    return seamless(L, R, 0.45)


def amb_restaurant():
    """Tieng xi xao quan an: nhieu giong noi mo (formant noise) + tieng chen bat."""
    n = int(20 * SR)
    t = np.arange(n) / SR
    L = np.zeros(n, dtype=np.float32)
    R = np.zeros(n, dtype=np.float32)
    for v in range(10):
        nz = noise(n)
        voice = lp(nz, 3) - lp(nz, 14)  # band ~ giong noi
        mod = np.clip(np.sin(2 * np.pi * RNG.uniform(1.5, 3.5) * t + RNG.uniform(0, 6)), 0, 1) ** 2
        slow = 0.5 + 0.5 * np.sin(2 * np.pi * RNG.uniform(0.05, 0.15) * t + RNG.uniform(0, 6))
        sig = voice * mod * slow * 0.6
        p = RNG.uniform(-0.8, 0.8)
        L += sig * np.sqrt((1 - p) / 2)
        R += sig * np.sqrt((1 + p) / 2)
    for _ in range(16):
        pos = RNG.integers(0, n - SR)
        k = int(0.4 * SR)
        tt = np.arange(k) / SR
        f0 = RNG.uniform(1800, 3200)
        clink = (np.sin(2 * np.pi * f0 * tt) + 0.6 * np.sin(2 * np.pi * f0 * 2.7 * tt)) * np.exp(-tt * 18) * 0.22
        p = RNG.uniform(-0.8, 0.8)
        L[pos:pos + k] += clink * np.sqrt((1 - p) / 2)
        R[pos:pos + k] += clink * np.sqrt((1 + p) / 2)
    rl, rr = reverb(L, R, 1.2)
    return seamless(L + rl * 0.4, R + rr * 0.4, 0.4)


def seamless(L, R, level):
    """Crossfade dau-cuoi de loop khong bi 'tach'."""
    xf = int(2 * SR)
    n = len(L) - xf
    fade_in = np.linspace(0, 1, xf)
    L2 = L[:n].copy()
    R2 = R[:n].copy()
    L2[:xf] = L[:xf] * fade_in + L[n:] * (1 - fade_in)
    R2[:xf] = R[:xf] * fade_in + R[n:] * (1 - fade_in)
    peak = max(np.max(np.abs(L2)), np.max(np.abs(R2)), 1e-6)
    return np.stack([L2 / peak * level, R2 / peak * level], axis=1)


# ============================================================================= MAIN

if __name__ == "__main__":
    jobs = [
        (OUT_MUSIC, "bgm_title", track_title),
        (OUT_MUSIC, "bgm_village", track_village),
        (OUT_MUSIC, "bgm_restaurant", track_restaurant),
        (OUT_MUSIC, "bgm_dungeon", track_dungeon),
        (OUT_MUSIC, "bgm_boss", track_boss),
        (OUT_MUSIC, "bgm_prologue", track_prologue),
        (OUT_MUSIC, "jingle_victory", jingle_victory),
        (OUT_MUSIC, "jingle_defeat", jingle_defeat),
        (OUT_MUSIC, "jingle_boss_intro", jingle_boss_intro),
        (OUT_MUSIC, "jingle_level_up", jingle_level_up),
        (OUT_AMB, "amb_dungeon", amb_dungeon),
        (OUT_AMB, "amb_village", amb_village),
        (OUT_AMB, "amb_restaurant", amb_restaurant),
    ]
    import sys
    only = set(sys.argv[1:])
    for folder, name, fn in jobs:
        if only and name not in only:
            continue
        print(f"[render] {name}")
        write_wav(os.path.join(folder, name + ".wav"), fn())
    print("Xong.")
