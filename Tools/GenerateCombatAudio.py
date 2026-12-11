"""Create compact mono game cues from the project's Epic Toon FX pack and an original ambient loop.

Uses only the Python standard library. Original pack files remain unchanged.
"""

from array import array
from pathlib import Path
import math
import struct
import uuid
import wave


ROOT = Path(__file__).resolve().parents[1] / "Assets"
SOURCE = ROOT / "Epic Toon FX" / "Sound"
OUTPUT = ROOT / "Resources" / "Audio"
SAMPLE_RATE = 22050
NAMESPACE = uuid.UUID("f9311d30-dcca-4b5c-9596-5cbb76db780f")


def guid(name):
    return uuid.uuid5(NAMESPACE, name).hex


def read_samples(path):
    content = path.read_bytes()
    offset, fmt, data = 12, None, None
    while offset + 8 <= len(content):
        name, size = struct.unpack_from("<4sI", content, offset)
        payload = content[offset + 8:offset + 8 + size]
        if name == b"fmt ":
            fmt = struct.unpack_from("<HHIIHH", payload)
        elif name == b"data":
            data = payload
        offset += 8 + size + size % 2
    if fmt is None or data is None:
        raise ValueError(f"No WAV audio found: {path}")
    kind, channels, rate, _, _, bits = fmt
    if kind == 3 and bits == 32:
        raw = array("f")
        raw.frombytes(data)
    elif kind == 1 and bits == 16:
        values = array("h")
        values.frombytes(data)
        raw = [sample / 32768 for sample in values]
    else:
        raise ValueError(f"Unsupported WAV sample format: {fmt}")
    mono = [sum(raw[i:i + channels]) / channels for i in range(0, len(raw), channels)]
    return mono, rate


def save(name, samples):
    values = array("h", [round(max(-1, min(1, value)) * 32767) for value in samples])
    target = OUTPUT / f"{name}.wav"
    with wave.open(str(target), "wb") as writer:
        writer.setparams((1, 2, SAMPLE_RATE, len(values), "NONE", "not compressed"))
        writer.writeframes(values.tobytes())
    metadata = target.with_suffix(".wav.meta")
    if not metadata.exists():
        metadata.write_text(
            f"fileFormatVersion: 2\nguid: {guid(name)}\nAudioImporter:\n"
            "  externalObjects: {}\n  serializedVersion: 7\n  defaultSettings:\n"
            "    serializedVersion: 2\n    loadType: 0\n    sampleRateSetting: 0\n"
            "    sampleRateOverride: 22050\n    compressionFormat: 1\n    quality: 0.7\n"
            "    conversionMode: 0\n    preloadAudioData: 1\n  platformSettingOverrides: {}\n"
            "  forceToMono: 1\n  normalize: 0\n  loadInBackground: 0\n  ambisonic: 0\n"
            "  3D: 0\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
        )


def cue(name, source_name, max_duration, peak):
    original, rate = read_samples(SOURCE / f"{source_name}.wav")
    frame_count = min(round(max_duration * SAMPLE_RATE), int(len(original) * SAMPLE_RATE / rate))
    samples = []
    for frame in range(frame_count):
        position = frame * rate / SAMPLE_RATE
        index = min(len(original) - 1, int(position))
        fraction = position - index
        value = original[index] * (1 - fraction) + original[min(index + 1, len(original) - 1)] * fraction
        envelope = min(1, frame / (SAMPLE_RATE * 0.004), (frame_count - frame - 1) / (SAMPLE_RATE * 0.025))
        samples.append(value * max(0, envelope))
    amplitude = max(abs(value) for value in samples) or 1
    save(name, [value * peak / amplitude for value in samples])


def music():
    duration = 24
    samples = [0.0] * (SAMPLE_RATE * duration)
    chord_roots = [130.8128, 174.6141, 195.9977, 146.8324]
    notes = [261.6256, 391.9954, 329.6276, 391.9954, 440.0, 391.9954, 293.6648, 261.6256]
    for frame in range(len(samples)):
        time = frame / SAMPLE_RATE
        chord_time = time % 6
        root = chord_roots[int(time / 6) % len(chord_roots)]
        chord_envelope = min(1, chord_time / 0.6, (6 - chord_time) / 0.8)
        pad = sum(math.sin(math.tau * root * harmonic * chord_time) * gain
                  for harmonic, gain in [(1, 0.17), (1.5, 0.09), (2, 0.04)]) * chord_envelope
        note_time = time % 1.5
        note = notes[int(time / 1.5) % len(notes)]
        note_envelope = min(1, note_time / 0.018) * math.exp(-note_time * 3)
        chime = (math.sin(math.tau * note * note_time)
                 + math.sin(math.tau * note * 2 * note_time) * 0.16) * note_envelope * 0.11
        fade = min(1, time / 0.15, (duration - time) / 0.35)
        samples[frame] = (pad + chime) * max(0, fade)
    save("ambient_journey", samples)


def main():
    OUTPUT.mkdir(exist_ok=True)
    folder_metadata = OUTPUT.with_suffix(".meta")
    if not folder_metadata.exists():
        folder_metadata.write_text(
            f"fileFormatVersion: 2\nguid: {guid('folder')}\nfolderAsset: yes\nDefaultImporter:\n"
            "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
        )
    cues = [
        ("ui_click", "etfx_pop_balloon", 0.08, 0.16),
        ("hit", "etfx_target_hit", 0.24, 0.2),
        ("skill", "etfx_shoot_lightning", 0.4, 0.26),
        ("dodge", "etfx_shoot_soul", 0.32, 0.23),
        ("interrupt", "etfx_stun01", 0.6, 0.28),
        ("boss_warning", "etfx_stun02", 0.55, 0.3),
        ("boss_impact", "etfx_explosion_storm", 0.55, 0.32),
        ("enemy_defeat", "etfx_explosion_poof", 0.3, 0.17),
        ("victory", "etfx_explosion_sparkle2", 1.0, 0.3),
    ]
    for name, source_name, seconds, peak in cues:
        cue(name, source_name, seconds, peak)
    music()
    print("Generated nine normalized cues and an original 24-second ambient loop at 22050 Hz mono.")


if __name__ == "__main__":
    main()
