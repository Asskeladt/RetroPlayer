#!/usr/bin/env python3
"""
RetroPlayer v3.0 — On-Demand AI Lyrics Worker (faster-whisper)
Usage: python ai_lyrics_worker.py <audio_path> <output_lrc_path> [model_size]
Install dependency once: pip install faster-whisper
"""
import sys
import os

def fmt_ts(sec: float) -> str:
    if sec < 0:
        sec = 0.0
    m = int(sec // 60)
    s = int(sec % 60)
    cs = int((sec - int(sec)) * 100)
    return f"[{m:02d}:{s:02d}.{cs:02d}]"

def main():
    if len(sys.argv) < 3:
        print("ERR: missing arguments", file=sys.stderr)
        sys.exit(2)

    audio_path = sys.argv[1]
    out_lrc = sys.argv[2]
    model_size = sys.argv[3] if len(sys.argv) > 3 else "base"

    try:
        from faster_whisper import WhisperModel
    except ImportError:
        print("ERR: faster-whisper not installed. Run: pip install faster-whisper", file=sys.stderr)
        sys.exit(3)

    if not os.path.exists(audio_path):
        print(f"ERR: file not found: {audio_path}", file=sys.stderr)
        sys.exit(4)

    model = WhisperModel(model_size, device="auto", compute_type="int8")
    segments, _ = model.transcribe(audio_path, vad_filter=True)

    lines = []
    for seg in segments:
        txt = (seg.text or "").strip()
        if txt:
            lines.append(f"{fmt_ts(seg.start)} {txt}")

    os.makedirs(os.path.dirname(os.path.abspath(out_lrc)), exist_ok=True)
    with open(out_lrc, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

    print(f"OK:{len(lines)}")

if __name__ == "__main__":
    main()
