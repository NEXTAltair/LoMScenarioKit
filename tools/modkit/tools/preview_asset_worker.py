#!/usr/bin/env python3
"""Packaged, read-only preview extractor. JSON lines are consumed by the Rust UI.

Uses the existing confirmed StoryCharacterConfig/StoryCharacterData and
AddressableCollectionData layout in _probe_assets, and its exact Sprite lookup.
Does not load game assemblies, start the game, or write into its installation.
"""
import argparse
from functools import lru_cache
import hashlib
import json
from pathlib import Path
import sys


# Marks a task target as a story picture; character ids are always strings.
PICTURE = object()


def emit(event, **fields):
    print(json.dumps(dict(event=event, **fields), ensure_ascii=False), flush=True)


def write_json(path, value):
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding="utf-8")
    temporary.replace(path)


def token(value):
    # Filenames never come from game strings (including slashes / Windows names).
    return hashlib.sha256(value.encode("utf-8")).hexdigest()


UI_SPRITES = {
    # Confirmed Image references in level2's Character/Think/NarrativeSayDialog
    # and OptionMenuDialog. Names, unlike Unity path IDs, survive repacking.
    "dialog_frame": "back_dialog_1",
    "choice_normal": "875x87_option_normal",
    "choice_hover": "875x87_option_selected2",
    "dialog_next": "dialog_next_1_0",
}

# Frames behind ShowPicture (the book) and ShowItemPicture in StoryMainUI.
FRAME_SPRITES = {"picture_frame": "pic_book_1", "item_frame": "back_item_1"}


def full_sprite_image(sprite):
    """UnityPy drops the transparent margin trimmed from a sprite. The game lays
    portraits out by the untrimmed rect, so put the margin back."""
    from PIL import Image

    image = sprite.image
    rect = getattr(sprite, "m_Rect", None)
    if rect is None:
        return image
    size = (round(rect.width), round(rect.height))
    if image.size == size:
        return image
    offset = sprite.m_RD.textureRectOffset
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    # Unity offsets are measured from the bottom left.
    canvas.paste(image.convert("RGBA"), (round(offset.x), size[1] - round(offset.y) - image.height))
    return canvas


def extract_ui(data, output, max_size, table=UI_SPRITES):
    import UnityPy
    from PIL import Image

    mapping, failures = {}, []
    sprites = {name: [] for name in table.values()}
    try:
        environment = UnityPy.load(str(data / "sharedassets2.assets"))
        for obj in environment.objects:
            if obj.type.name == "Sprite":
                name = obj.peek_name()
                if name in sprites:
                    sprites[name].append(obj)
    except Exception as error:
        return mapping, [{"address": "dialog_ui", "error": str(error)}]
    for key, name in table.items():
        try:
            if len(sprites[name]) != 1:
                raise ValueError(f"对话界面图片必须唯一：{name}（找到 {len(sprites[name])} 张）")
            image = sprites[name][0].read().image
            image.thumbnail((max_size, max_size), Image.Resampling.LANCZOS)
            relative = "assets/ui/" + token(name) + ".png"
            path = output / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            temporary = path.with_suffix(".tmp")
            image.save(temporary, format="PNG")
            temporary.replace(path)
            mapping[key] = relative
        except Exception as error:
            failures.append({"address": name, "error": str(error)})
    return mapping, failures


# Unity の Font の名前。会話の本文・話者名・称号で使う (level2 の SayDialog を確認)。
UI_FONTS = {
    "text": "SourceHanSerifTC-Bold",
    "name": "DFT_S5",
    "title": "DFXingShuStd-W5",
}
UI_FONT_FILES = ("globalgamemanagers.assets", "sharedassets0.assets")
# 日本語化 MOD はゲームの文字をこのフォントへ差し替える。
JP_MOD_FONT = "BepInEx/plugins/LOM_JP/active/LOM_JP_FontPatch/Fonts/NotoSerifJP-Medium.otf"


def extract_fonts(game, output):
    mapping, failures = {}, []

    def save(key, name, data):
        suffix = ".otf" if data[:4] == b"OTTO" else ".ttf"
        relative = "assets/fonts/" + token(name) + suffix
        path = output / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        temporary = path.with_suffix(".tmp")
        temporary.write_bytes(data)
        temporary.replace(path)
        mapping[key] = relative

    try:
        replacement = game / JP_MOD_FONT
        if replacement.is_file():
            data = replacement.read_bytes()
            for key in UI_FONTS:
                save(key, replacement.name, data)
            return mapping, failures
        import UnityPy

        for filename in UI_FONT_FILES:
            environment = UnityPy.load(str(game / "Mortal_Data" / filename))
            for obj in environment.objects:
                if obj.type.name != "Font":
                    continue
                font = obj.read()
                for key, name in UI_FONTS.items():
                    if font.m_Name == name and font.m_FontData:
                        save(key, name, bytes(value & 0xFF for value in font.m_FontData))
        missing = [name for key, name in UI_FONTS.items() if key not in mapping]
        if missing:
            raise ValueError("ゲームのフォントが見つかりません: " + ", ".join(missing))
    except Exception as error:
        failures.append({"address": "dialog_fonts", "error": str(error)})
    return mapping, failures


def extract(game, output, max_size):
    import UnityPy
    from PIL import Image
    import _probe_assets as probe

    game = game.resolve(strict=True)
    output = output.resolve(strict=True)
    if output == game or game in output.parents:
        raise ValueError("请选择游戏文件夹之外的素材缓存目录")
    if any(output.iterdir()):
        raise ValueError("提取目录必须为空，已有素材不会被覆盖")
    data = game / "Mortal_Data"
    catalog = data / "StreamingAssets/aa/catalog.json"
    bundles = Path(probe.bundle_directory(data))
    probe.SA2 = str(data / "sharedassets2.assets")
    if not catalog.is_file() or not bundles.is_dir() or not Path(probe.SA2).is_file():
        raise ValueError("游戏目录不完整：请选择包含 Mortal_Data 的《活侠传》安装文件夹")
    emit("progress", message="正在读取人物、表情和背景目录", done=0, total=0)
    addresses = probe.parse_catalog(str(catalog))
    characters, views = probe.load_sa2()
    if not characters or not views:
        raise ValueError("没有读到人物或背景目录，当前游戏资源结构可能已改变；请更新提取工具")

    # A single address is exported once; character aliases share its PNG.
    tasks = {}
    mapping = {"characters": {}, "views": {}, "pictures": {}}
    failures = []
    for cid, character in characters.items():
        portraits = dict(character["portraits"])
        first = next((emotion for emotion, addr in portraits.items() if addr == character["first"]), "first")
        portraits.setdefault(first, character["first"])
        mapping["characters"][cid] = {"name": character["name"], "first": first, "portraits": {}}
        for emotion, address in portraits.items():
            rel = "assets/portraits/" + token(address) + ".png"
            tasks.setdefault(address, (rel, []))[1].append((cid, emotion))
    for key, view in views.items():
        address = view["address"]
        rel = "assets/views/" + token(address) + ".png"
        tasks.setdefault(address, (rel, []))[1].append((None, key))
    # ShowPicture and its siblings load the Addressables key "pic_<key>".
    for address in sorted(addresses):
        if address.startswith("pic_") and len(address) > len("pic_"):
            rel = "assets/pictures/" + token(address) + ".png"
            tasks.setdefault(address, (rel, []))[1].append((PICTURE, address[len("pic_"):]))

    @lru_cache(maxsize=2)
    def load_bundle(name):
        path = (bundles / name).resolve(strict=True)
        if bundles.resolve() not in path.parents:
            raise ValueError("素材包路径超出游戏资源目录")
        return UnityPy.load(str(path))

    succeeded = 0
    for done, (address, (relative, targets)) in enumerate(tasks.items(), 1):
        try:
            bundle = addresses.get(address)
            if not bundle:
                raise ValueError("游戏资源目录中没有对应的素材包")
            environment = load_bundle(bundle)
            internal = addresses.asset_paths.get(address, address)
            image = full_sprite_image(probe.resolve_sprite(environment, internal).read())
            image.thumbnail((max_size, max_size), Image.Resampling.LANCZOS)
            path = output / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            temporary = path.with_suffix(".tmp")
            image.save(temporary, format="PNG")
            temporary.replace(path)
            for cid, key in targets:
                if cid is PICTURE:
                    mapping["pictures"][key] = relative
                elif cid is None:
                    mapping["views"][key] = relative
                else:
                    mapping["characters"][cid]["portraits"][key] = relative
            succeeded += 1
        except Exception as error:
            failures.append({"address": address, "error": str(error)})
        if done == 1 or done % 10 == 0 or done == len(tasks):
            emit("progress", message="正在导出立绘、表情、背景和插图", done=done, total=len(tasks), failed=len(failures))
    load_bundle.cache_clear()

    # Missing fallback portraits must remain visible as failures, never map to
    # a different character or a nonexistent image.
    unavailable = []
    for cid, character in list(mapping["characters"].items()):
        if character["first"] not in character["portraits"]:
            unavailable.append(cid)
            del mapping["characters"][cid]
    for name, color in [("black", "black"), ("white", "white")]:
        path = output / f"assets/views/{name}.png"
        path.parent.mkdir(parents=True, exist_ok=True)
        Image.new("RGB", (1920, 1080), color).save(path)
        mapping["views"][name] = f"assets/views/{name}.png"
    if not succeeded:
        details = list(dict.fromkeys(failure["error"] for failure in failures))[:3]
        raise ValueError("未能导出任何游戏图片，原素材库保持不变。具体原因：" + "；".join(details))
    # Optional UI images never prevent usable portraits/backgrounds publishing.
    emit("progress", message="正在导出对话界面图片", done=0, total=len(UI_SPRITES))
    mapping["ui"], ui_failures = extract_ui(data, output, max_size)
    failures.extend(ui_failures)
    succeeded += len(mapping["ui"])
    mapping["frames"], frame_failures = extract_ui(data, output, max_size, FRAME_SPRITES)
    failures.extend(frame_failures)
    mapping["fonts"], font_failures = extract_fonts(game, output)
    failures.extend(font_failures)
    report = {"exported": succeeded, "failed": len(failures), "failures": failures,
              "resource_platform": bundles.name,
              "unavailable_characters": unavailable,
              "characters": len(mapping["characters"]), "views": len(mapping["views"]),
              "ui_images": len(mapping["ui"]),
              "pictures": len(mapping["pictures"]),
              "game_tested": False}
    write_json(output / "preview_map.json", mapping)
    write_json(output / "extract_report.json", report)
    emit("result", **report)
    return report


def main():
    parser = argparse.ArgumentParser(description="从自己的游戏安装中提取编辑器预览图片")
    parser.add_argument("--self-check", action="store_true", help="只检查提取组件依赖，不读取游戏")
    parser.add_argument("--game-dir", type=Path)
    parser.add_argument("--output-dir", type=Path)
    parser.add_argument("--max-size", default=1024, type=int)
    parser.add_argument("--music-name", help="Prepare one named BGM instead of exporting images")
    parser.add_argument("--sound-name", help="Prepare one named sound effect or ambience")
    parser.add_argument("--sound-kind", choices=["sound", "env"], default="sound")
    args = parser.parse_args()
    if args.self_check:
        import UnityPy
        import _probe_assets
        from UnityPy.export import SpriteHelper, Texture2DConverter
        from PIL import Image
        from io import BytesIO
        from preview_music import decoder_files
        import preview_sound
        if not all(path.is_file() for path in decoder_files()):
            raise RuntimeError("Music decoder or codebook is missing")
        Image.new("RGBA", (2, 2)).save(BytesIO(), format="PNG")
        emit("self-check", unitypy=UnityPy.__version__, pillow=Image.__version__,
             sprite_decoder_ready=callable(SpriteHelper.get_image_from_sprite), game_accessed=False)
        return 0
    if args.game_dir is None or args.output_dir is None:
        parser.error("请选择游戏目录和素材缓存目录")
    if not 128 <= args.max_size <= 1600:
        parser.error("图片尺寸必须在 128 到 1600 之间")
    try:
        if args.sound_name is not None:
            from preview_sound import prepare as prepare_sound
            path = prepare_sound(args.game_dir, args.output_dir, args.sound_kind, args.sound_name)
            emit("result", path=str(path))
        elif args.music_name is not None:
            from preview_music import prepare
            emit("result", path=str(prepare(args.game_dir, args.output_dir, args.music_name)))
        else:
            extract(args.game_dir, args.output_dir, args.max_size)
    except Exception as error:
        emit("error", message=str(error))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
