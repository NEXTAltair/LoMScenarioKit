"""Synthetic fixtures only: never open an installed game."""
import json
from pathlib import Path
import struct
import sys
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch
import wave

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import preview_sound
from test_wwise_preview import synthetic_bank


class PreviewSoundTest(unittest.TestCase):
    def game(self, root, bank, event, media):
        game = root / "game"
        banks = game / "Mortal_Data/StreamingAssets/Audio/GeneratedSoundBanks/Windows"
        banks.mkdir(parents=True)
        first, second = synthetic_bank(banks / f"{bank}.bnk")
        files = "".join(f'<File Id="{ident}"/>' for ident in media)
        (banks / "SoundbanksInfo.xml").write_text(
            f'<SoundBanksInfo><SoundBanks><SoundBank><ShortName>{bank}</ShortName><IncludedEvents>'
            f'<Event Id="12" Name="{event}"><IncludedMemoryFiles>{files}</IncludedMemoryFiles></Event>'
            '</IncludedEvents></SoundBank></SoundBanks></SoundBanksInfo>', encoding="utf-8")
        return game

    def prepare(self, root, game, kind, event):
        with patch.object(preview_sound, "event_name", return_value=event):
            path = preview_sound.prepare(game, root / "cache", kind, "Hit_001")
        return path, json.loads(path.read_text(encoding="utf-8"))

    def test_pcm_media_becomes_a_wav_any_player_reads(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            game = self.game(root, "Env", "Env_Rain1", [7])
            path, listed = self.prepare(root, game, "env", "Env_Rain1")
            self.assertEqual(len(listed["choices"]), 1)
            with wave.open(str(path.parent / listed["choices"][0]["file"])) as audio:
                self.assertEqual((audio.getnchannels(), audio.getframerate(), audio.getsampwidth()), (1, 16000, 2))
                self.assertEqual(audio.readframes(9), b"\1\0\2\0")
            # A second request reuses the files without reading the game's collections.
            with patch.object(preview_sound, "event_name", side_effect=AssertionError):
                self.assertEqual(preview_sound.prepare(game, root / "cache", "env", "Hit_001"), path)

    def test_random_events_keep_every_branch_with_its_volume_and_pitch(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            game = self.game(root, "SFX", "Sound_Hit1", [7, 8])
            path, listed = self.prepare(root, game, "sound", "Sound_Hit1")
            self.assertEqual([c["weight"] for c in listed["choices"]], [1, 3])
            self.assertEqual([c["pitch"] for c in listed["choices"]], [[200, 200], [-100, -100]])
            self.assertEqual(listed["choices"][0]["volume"], [-3, -3])
            for choice in listed["choices"]:
                self.assertTrue((path.parent / choice["file"]).is_file())

    def test_rejects_unknown_formats_and_caches_inside_the_game(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            adpcm = b"RIFF" + struct.pack("<I", 40) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 2, 1, 8000, 4000, 1, 4) + b"data" + struct.pack("<I", 0)
            with self.assertRaisesRegex(ValueError, "Unsupported audio format"):
                preview_sound.convert(adpcm, root / "x", root)
            game = self.game(root, "SFX", "Sound_Hit1", [7])
            with self.assertRaisesRegex(ValueError, "outside"):
                preview_sound.prepare(game, game / "cache", "sound", "Hit_001")


if __name__ == "__main__":
    unittest.main()
