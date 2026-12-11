# Gameplay audio

The nine short effect files are derived from the Epic Toon FX sound pack already imported into this project. They are normalized, trimmed and downsampled to 22,050 Hz mono to keep repeated combat sounds quiet and compact. Original pack files remain unchanged.

`ambient_journey.wav` is an original synthesized 24-second ambient loop created for this project. Its chord and note envelopes taper to silence at the loop boundary.

Regenerate the clips with `python Tools/GenerateCombatAudio.py` from the project root. The generator preserves existing Unity metadata and uses only the Python standard library. Runtime playback and independent saved channel preferences are implemented in `AudioManager`.
