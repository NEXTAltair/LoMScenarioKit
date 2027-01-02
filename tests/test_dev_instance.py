# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
"""確認用フォルダの作成・削除が普段用を壊さないことと、起動後にセーブが戻ることを検証する。"""
import importlib.util
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

spec = importlib.util.spec_from_file_location("dev_instance", Path(__file__).resolve().parents[1] / "tools/dev_instance.py")
dev_instance = importlib.util.module_from_spec(spec)
spec.loader.exec_module(dev_instance)
POWERSHELL = shutil.which("powershell.exe")


@unittest.skipUnless(POWERSHELL, "Windows / WSL の PowerShell が必要")
class DevInstanceTests(unittest.TestCase):
    def setUp(self):
        temp = subprocess.run([POWERSHELL, "-NoProfile", "-Command", "[IO.Path]::GetTempPath()"],
                              check=True, stdout=subprocess.PIPE, text=True).stdout.strip()
        if dev_instance.os.name != "nt":
            temp = subprocess.run(["wslpath", "-u", temp], check=True, stdout=subprocess.PIPE, text=True).stdout.strip()
        tmp = tempfile.TemporaryDirectory(prefix="lomdev-test-", dir=temp)
        self.addCleanup(tmp.cleanup)
        self.game = Path(tmp.name) / "game with spaces"
        self.save = Path(tmp.name) / "save data"
        self.dev = self.game / "LoMDev"
        for path, text in [(self.game / "Mortal.exe", "x"),
                           (self.game / "BepInEx/core/BepInEx.Unity.Mono.Preloader.dll", "core"),
                           (self.game / "BepInEx/plugins/LOM_JP/jp.dll", "jp"),
                           (self.game / "BepInEx/plugins/Other/other.dll", "other"),
                           (self.game / "BepInEx/cache/lom.jp.updater/runtime/selected.txt", "1"),
                           (self.game / "BepInEx/config/BepInEx.cfg", "cfg"),
                           (self.save / "slot/Save.dat", "normal")]:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text)
        dev_instance.setup(self.game)

    def launch(self, body, *extra):
        fake = self.game / "fake.cmd"
        fake.write_text("@echo off\r\n" + body, newline="")
        w = dev_instance.windows_path
        return subprocess.run([POWERSHELL, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", w(self.dev / "launch.ps1"),
                               "-SaveDir", w(self.save), "-Exe", w(fake), "-ProcessName", "lomdev-no-such-process",
                               "-SettleSeconds", "0", *extra], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)

    def play(self):
        w = dev_instance.windows_path
        return (f'echo test> "{w(self.save)}\\slot\\Save.dat"\r\necho new> "{w(self.save)}\\slot\\New.dat"\r\n'
                f'echo %*> "{w(self.dev)}\\BepInEx\\LogOutput.log"\r\n')

    def assert_normal_save(self):
        self.assertEqual((self.save / "slot/Save.dat").read_text(), "normal")
        self.assertFalse((self.save / "slot/New.dat").exists())
        self.assertFalse((self.dev / "save-backup/in-progress.txt").exists())

    def test_setup_shares_only_jp_mod_and_remove_keeps_it(self):
        dev_instance.setup(self.game)  # 再実行できる
        self.assertEqual((self.dev / "BepInEx/plugins/LOM_JP/jp.dll").read_text(), "jp")
        self.assertFalse((self.dev / "BepInEx/plugins/Other").exists())
        dev_instance.remove(self.game)
        self.assertFalse(self.dev.exists())
        for rel in ["core/BepInEx.Unity.Mono.Preloader.dll", "plugins/LOM_JP/jp.dll", "cache/lom.jp.updater/runtime/selected.txt"]:
            self.assertTrue((self.game / "BepInEx" / rel).is_file(), rel)

    def test_dev_save_is_separate_and_continues(self):
        mtime = (self.save / "slot/Save.dat").stat().st_mtime
        result = self.launch(self.play())
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assert_normal_save()
        self.assertAlmostEqual((self.save / "slot/Save.dat").stat().st_mtime, mtime, delta=0.01)
        self.assertTrue((self.dev / "saves/slot/New.dat").is_file())
        self.assertIn("LoMDev\\BepInEx\\core\\BepInEx.Unity.Mono.Preloader.dll", (self.dev / "BepInEx/LogOutput.log").read_text())
        # 2回目は前回の確認用のセーブから始まる。
        w = dev_instance.windows_path
        result = self.launch(f'copy "{w(self.save)}\\slot\\New.dat" "{w(self.save)}\\slot\\Second.dat"\r\n' + self.play())
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assert_normal_save()
        self.assertTrue((self.dev / "saves/slot/Second.dat").is_file())
        self.assertFalse((self.dev / "saves-previous/slot/Second.dat").exists())
        with self.assertRaises(RuntimeError):
            dev_instance.remove(self.game)
        dev_instance.remove(self.game, delete_saves=True)
        self.assertFalse(self.dev.exists())

    def test_launch_reports_when_dev_mods_were_not_loaded(self):
        self.assertEqual(self.launch("exit /b 0\r\n").returncode, 1)
        self.assert_normal_save()

    def interrupted(self, dev_in_place, leftover):
        """普段のセーブを脇に置いたまま止まった状態を作り、次回の起動で戻す。"""
        (self.dev / "save-backup").mkdir()
        (self.dev / "save-backup/in-progress.txt").write_text("x")
        self.save.rename(self.save.with_name(self.save.name + ".lomdev-normal"))
        target = self.save if dev_in_place else self.save.with_name(self.save.name + ".lomdev-test")
        if dev_in_place or leftover:
            (target / "slot").mkdir(parents=True)
            (target / "slot/Save.dat").write_text("dev")
        with self.assertRaises(RuntimeError):
            dev_instance.remove(self.game)
        result = self.launch("", "-RestoreOnly")
        self.assertEqual(result.returncode, 0, result.stdout)
        self.assert_normal_save()
        if dev_in_place or leftover:
            self.assertEqual((self.dev / "saves/slot/Save.dat").read_text(), "dev")
        else:
            self.assertFalse((self.dev / "saves").exists())

    def test_interrupted_while_playing(self):
        self.interrupted(True, False)

    def test_interrupted_before_dev_save_was_placed(self):
        self.interrupted(False, False)

    def test_interrupted_while_restoring(self):
        self.interrupted(False, True)

    def test_half_deleted_leftover_does_not_replace_dev_save(self):
        (self.dev / "save-backup").mkdir()
        (self.dev / "save-backup/in-progress.txt").write_text("x")
        trash = self.save.with_name(self.save.name + ".lomdev-trash")
        for folder, text in [(self.dev / "saves", "complete"), (trash, "partial")]:
            (folder / "slot").mkdir(parents=True)
            (folder / "slot/Save.dat").write_text(text)
        self.assertEqual(self.launch("", "-RestoreOnly").returncode, 0)
        self.assert_normal_save()
        self.assertEqual((self.dev / "saves/slot/Save.dat").read_text(), "complete")
        self.assertFalse(trash.exists())

    def test_interrupted_before_switching_keeps_normal_save(self):
        (self.dev / "save-backup").mkdir()
        (self.dev / "save-backup/in-progress.txt").write_text("x")
        self.assertEqual(self.launch("", "-RestoreOnly").returncode, 0)
        self.assert_normal_save()
        self.assertFalse((self.dev / "saves").exists())


if __name__ == "__main__":
    unittest.main()
