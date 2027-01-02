# Copyright (C) 2026 NEXTAltair
# GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
"""普段用の BepInEx に触れずに自作 MOD を試す、確認用フォルダ LoMDev を作る・消す。"""
import argparse
import os
from pathlib import Path
import shutil
import subprocess

DEV_DIR = "LoMDev"
LAUNCHER = "確認用で起動.bat"
# 日本語化 MOD は普段用の実体を共有する。cache は更新機能が plugins 側と対で使う。
LINKS = ["BepInEx/core", "BepInEx/plugins/LOM_JP", "BepInEx/cache/lom.jp.updater"]
CONFIGS = ["BepInEx.cfg", "lom.jp.rubyproto.cfg", "lom.jp.updatemenu.cfg",
           "lom.scenarioaddon.cfg", "lom.scenarioaddon.logging.cfg"]
BAT = ('@echo off\r\npowershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0LoMDev\\launch.ps1"\r\n'
       'if errorlevel 1 pause\r\n')


def windows_path(path):
    if os.name == "nt":
        return str(path)
    return subprocess.run(["wslpath", "-w", str(path)], check=True, stdout=subprocess.PIPE,
                          text=True).stdout.strip()


def is_link(path):
    # WSL ではジャンクションが symlink に見える。Windows の Python 3.12 未満には isjunction がない。
    if path.is_symlink():
        return True
    return os.name == "nt" and path.exists() and os.path.normcase(os.path.realpath(path)) != os.path.normcase(
        os.path.join(os.path.realpath(path.parent), path.name))


def make_link(link, target):
    link.parent.mkdir(parents=True, exist_ok=True)
    # リンク自身はまだないので、親フォルダを変換して名前を足す。
    cmd = "cmd.exe" if os.name == "nt" else "/mnt/c/Windows/System32/cmd.exe"
    subprocess.run([cmd, "/c", "mklink", "/J", windows_path(link.parent) + "\\" + link.name,
                    windows_path(target)], check=True, stdout=subprocess.DEVNULL, cwd=link.parent)


def setup(game):
    game = game.expanduser().resolve()
    for rel in ["Mortal.exe"] + LINKS:
        if not (game / rel).exists():
            raise RuntimeError(f"必要なファイルがありません: {game / rel}")
    dev = game / DEV_DIR
    for rel in LINKS:
        link = dev / rel
        if is_link(link):
            continue
        if link.exists():
            raise RuntimeError(f"リンクではないフォルダがあります: {link}")
        make_link(link, game / rel)
    config = dev / "BepInEx/config"
    config.mkdir(parents=True, exist_ok=True)
    (dev / "BepInEx/patchers").mkdir(exist_ok=True)
    for name in CONFIGS:
        source = game / "BepInEx/config" / name
        if source.is_file() and not (config / name).exists():
            shutil.copy2(source, config / name)
    shutil.copy2(Path(__file__).parent / "dev_instance/launch.ps1", dev / "launch.ps1")
    (game / LAUNCHER).write_bytes(BAT.encode("ascii"))
    print(f"作成: {dev}\n起動: {game / LAUNCHER}")


def remove(game, delete_saves=False):
    game = game.expanduser().resolve()
    dev = game / DEV_DIR
    if (dev / "save-backup/in-progress.txt").exists():
        raise RuntimeError(f"普段のセーブがまだ戻っていません。先に {LAUNCHER} を開いて戻してください")
    if (dev / "saves").exists() and not delete_saves:
        raise RuntimeError(f"確認用のセーブがあります。一緒に消す場合は --delete-saves を付けてください: {dev / 'saves'}")
    # 共有元を消さないよう、リンクだけを先に外す。外せなければここで止まる。
    for rel in LINKS:
        link = dev / rel
        if is_link(link):
            os.unlink(link) if link.is_symlink() else os.rmdir(link)
        if link.exists():
            raise RuntimeError(f"リンクを外せません: {link}")
    if dev.exists():
        shutil.rmtree(dev)
    (game / LAUNCHER).unlink(missing_ok=True)
    print(f"削除: {dev}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["setup", "remove"])
    parser.add_argument("--game-dir", default=os.environ.get("LOM_GAME_DIR"))
    parser.add_argument("--delete-saves", action="store_true", help="remove で確認用のセーブも消す")
    args = parser.parse_args()
    if not args.game_dir:
        parser.error("--game-dir または環境変数 LOM_GAME_DIR でゲームの場所を指定してください")
    try:
        if args.action == "setup":
            setup(Path(args.game_dir))
        else:
            remove(Path(args.game_dir), args.delete_saves)
    except (OSError, RuntimeError, subprocess.CalledProcessError) as ex:
        parser.exit(1, f"中止しました: {ex}\n")


if __name__ == "__main__":
    main()
