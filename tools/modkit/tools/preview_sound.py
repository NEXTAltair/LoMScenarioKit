# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the repository game-linking exception.
"""Read a named sound effect or ambience from the game's Wwise banks into a cache."""
import hashlib
import json
import os
from pathlib import Path
import struct
import subprocess
import tempfile
import wave

from preview_music import bank_event, decoder_files, event_name, read_wem
from wwise_preview import random_choices

# kind -> (collection in sharedassets2, event prefix, bank)
KINDS = {"sound": ("_SoundDataCollection", "Sound_", "SFX"),
         "env": ("_EnvSoundDataCollection", "Env_", "Env")}


def chunks(wem):
    if wem[:4] != b"RIFF" or wem[8:12] != b"WAVE":
        raise ValueError("Unsupported audio media")
    found, at = {}, 12
    while at + 8 <= len(wem):
        tag, size = struct.unpack_from("<4sI", wem, at)
        if at + 8 + size > len(wem):
            raise ValueError("Truncated audio media")
        found[tag] = wem[at + 8:at + 8 + size]
        at += 8 + size + (size & 1)
    return found


def convert(wem, target, scratch):
    """Write the WEM as target.wav (PCM) or target.ogg (Vorbis); returns (path, sample rate)."""
    found = chunks(wem)
    if len(found.get(b"fmt ", b"")) < 16 or b"data" not in found:
        raise ValueError("Unsupported audio media")
    codec, channels, rate, _, _, bits = struct.unpack_from("<HHIIHH", found[b"fmt "])
    if codec == 0xFFFF:  # Wwise Vorbis
        decoder, codebook = decoder_files()
        if not decoder.is_file() or not codebook.is_file():
            raise ValueError("Music decoder is missing; rebuild or reinstall the preview helper")
        source, result = scratch / "track.wem", scratch / "track.ogg"
        source.write_bytes(wem)
        converted = subprocess.run([str(decoder), str(source), "--pcb", str(codebook), "-o", str(result)],
                                   stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60,
                                   creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        if converted.returncode or not result.is_file() or result.stat().st_size < 4:
            raise ValueError("Audio conversion failed: " + converted.stdout.decode(errors="replace")[-2000:])
        target = target.with_suffix(".ogg")
    elif codec in (1, 0xFFFE) and bits == 16:  # PCM; neither ww2ogg nor FFmpeg reads Wwise's header.
        result = scratch / "track.wav"
        with wave.open(str(result), "wb") as output:
            output.setnchannels(channels)
            output.setsampwidth(2)
            output.setframerate(rate)
            output.writeframes(found[b"data"])
        target = target.with_suffix(".wav")
    else:
        raise ValueError(f"Unsupported audio format: {codec:#x}")
    result.replace(target)
    return target, rate


def adjustments(choice):
    """[low, high] volume (dB) and pitch (cents); the editor draws one per play."""
    totals = {0: [0.0, 0.0], 2: [0.0, 0.0]}
    for _, values, ranges in choice["parameters"]:
        for key, total in totals.items():
            low, high = ranges.get(key, (0.0, 0.0))
            total[0] += values.get(key, 0.0) + low
            total[1] += values.get(key, 0.0) + high
    return totals[0], totals[2]


def prepare(game, cache, kind, name):
    """Returns the path of a JSON list of the files one play of `name` picks from."""
    if kind not in KINDS:
        raise ValueError(f"Unknown sound kind: {kind}")
    collection, prefix, bank_name = KINDS[kind]
    game = game.resolve(strict=True)
    cache = cache.resolve()
    if cache == game or game in cache.parents:
        raise ValueError("Music cache must be outside the game installation")
    data = game / "Mortal_Data"
    folder = data / "StreamingAssets/Audio/GeneratedSoundBanks/Windows"
    bank, xml = folder / (bank_name + ".bnk"), folder / "SoundbanksInfo.xml"
    inputs = [bank, xml, *decoder_files(), *sorted(data.glob("*.assets"))]
    stamp = [(str(path.resolve()), path.stat().st_size, path.stat().st_mtime_ns)
             for path in inputs if path.is_file()]
    key = hashlib.sha256(repr((kind, name, stamp)).encode()).hexdigest()
    cache.mkdir(parents=True, exist_ok=True)
    manifest = cache / (key + ".json")
    try:
        listed = json.loads(manifest.read_text(encoding="utf-8"))
        if all((cache / choice["file"]).is_file() for choice in listed["choices"]):
            return manifest
    except (OSError, ValueError, KeyError, TypeError):
        pass
    event = event_name(data, collection, prefix, name)
    event_id, media = bank_event(xml, bank_name, event)
    if len(media) == 1:
        choices = [{"media_id": next(iter(media)), "weight": 1, "parameters": []}]
    else:
        # A random container plays one branch, not a mix of every listed file.
        choices = random_choices(bank, event_id, media)
    listed, files = [], {}
    with tempfile.TemporaryDirectory(prefix="sound-", dir=cache) as scratch:
        for choice in choices:
            media_id = choice["media_id"]
            if media_id not in files:
                target = cache / f"{key}-{media_id}"
                path, rate = convert(read_wem(bank, media_id), target, Path(scratch))
                files[media_id] = path.name, rate
            volume, pitch = adjustments(choice)
            file, rate = files[media_id]
            listed.append({"file": file, "rate": rate, "weight": choice["weight"],
                           "volume": volume, "pitch": pitch})
        temporary = Path(scratch) / "choices.json"
        temporary.write_text(json.dumps({"event": event, "choices": listed}), encoding="utf-8")
        temporary.replace(manifest)
    return manifest
