// LoMScenarioKit modifications: Copyright (C) 2026 NEXTAltair, 2026-12-31.
// GPL-3.0-only with the repository game-linking exception; upstream portions retain MIT.
//! ゲームの会話枠と選択肢の描画。数値はゲームの StoryCore シーン (1920x1080 の Canvas) の
//! RectTransform と Text の設定をそのまま使う。
use eframe::egui::{
    self, text::LayoutJob, Align, Color32, FontFamily, FontId, Galley, Pos2, Rect, TextFormat, Vec2,
};
use serde_json::Value;
use std::{path::Path, sync::Arc};

/// Unity の行送りは文字サイズではなくフォントの行高が基準。思源宋体・Noto Serif の値。
const LINE_HEIGHT: f32 = 1.437;

/// ゲーム内の文字の種類。抽出した素材庫の `fonts` のキーと同じ。
#[derive(Clone, Copy)]
pub enum Face {
    /// 台詞と選択肢。
    Text,
    /// 話者の名前。
    Name,
    /// 名前の上の称号。
    Title,
}
impl Face {
    const ALL: [Self; 3] = [Self::Text, Self::Name, Self::Title];
    fn key(self) -> &'static str {
        match self {
            Self::Text => "text",
            Self::Name => "name",
            Self::Title => "title",
        }
    }
    fn family(self) -> FontFamily {
        FontFamily::Name(format!("game-{}", self.key()).into())
    }
}

fn read_font(library: &Path, path: &Path) -> Option<egui::FontData> {
    let path = lom_core::package::resolve_confined_file(library, path).ok()?;
    let bytes = std::fs::read(path).ok()?;
    // egui は解析できないフォントでパニックするので、形式を先に確かめる。
    matches!(
        bytes.get(..4),
        Some([0, 1, 0, 0]) | Some(b"OTTO") | Some(b"ttcf") | Some(b"true")
    )
    .then(|| egui::FontData::from_owned(bytes))
}

/// 抽出したゲームのフォントを egui に登録する。登録は次のフレームから有効になる。
/// 表示言語の切り替えで egui のフォント定義は作り直されるため、毎フレーム確認する。
pub fn load_fonts(ctx: &egui::Context, library: &Path, mapping: &Value) {
    let mut definitions = ctx.fonts(|fonts| fonts.definitions().clone());
    let mut changed = false;
    for face in Face::ALL {
        let wanted = mapping["fonts"][face.key()].as_str().map(|path| {
            let path = library.join(path);
            (format!("game-{}:{}", face.key(), path.display()), path)
        });
        let bound = definitions
            .families
            .get(&face.family())
            .and_then(|chain| chain.first());
        if bound == wanted.as_ref().map(|(id, _)| id) {
            continue;
        }
        // 素材庫を切り替えたら、前の素材庫のフォントは使わない。
        changed |= definitions.families.remove(&face.family()).is_some();
        let Some((id, path)) = wanted else {
            continue;
        };
        if !definitions.font_data.contains_key(&id) {
            let Some(data) = read_font(library, &path) else {
                continue;
            };
            definitions.font_data.insert(id.clone(), Arc::new(data));
        }
        // ゲームのフォントに無い文字は、エディターのフォントで補う。
        let mut chain = vec![id];
        chain.extend(
            definitions
                .families
                .get(&FontFamily::Proportional)
                .into_iter()
                .flatten()
                .cloned(),
        );
        definitions.families.insert(face.family(), chain);
        changed = true;
    }
    if changed {
        ctx.set_fonts(definitions);
        ctx.request_repaint();
    }
}

/// 1920x1080 の Canvas をプレビューの枠へ写す。
pub struct Stage<'a> {
    pub painter: &'a egui::Painter,
    pub screen: Rect,
}
impl Stage<'_> {
    pub fn scale(&self) -> f32 {
        self.screen.width() / 1920.0
    }
    pub fn pos(&self, x: f32, y: f32) -> Pos2 {
        self.screen.min + Vec2::new(x, y) * self.scale()
    }
    pub fn rect(&self, x: f32, y: f32, w: f32, h: f32) -> Rect {
        Rect::from_min_size(self.pos(x, y), Vec2::new(w, h) * self.scale())
    }
    /// Unity の文字サイズ (em) を egui の文字サイズにした `FontId`。
    fn font(&self, face: Face, size: f32) -> FontId {
        let family = face.family();
        let loaded = self
            .painter
            .ctx()
            .fonts(|fonts| fonts.definitions().families.contains_key(&family));
        let family = if loaded {
            family
        } else {
            FontFamily::Proportional
        };
        let em = self.painter.ctx().fonts_mut(|fonts| {
            fonts
                .layout_no_wrap(
                    "漢".into(),
                    FontId::new(100.0, family.clone()),
                    Color32::WHITE,
                )
                .size()
                .x
        }) / 100.0;
        let size = size * self.scale() / if em > 0.0 { em } else { 1.0 };
        // egui のフォントアトラスは 1px 未満の文字を扱わない。
        FontId::new(size.max(1.0), family)
    }
    #[allow(clippy::too_many_arguments)]
    pub fn galley(
        &self,
        text: &str,
        face: Face,
        size: f32,
        line_spacing: f32,
        width: f32,
        halign: Align,
        color: Color32,
    ) -> Arc<Galley> {
        let mut format = TextFormat::simple(self.font(face, size), color);
        format.line_height = Some(size * line_spacing * LINE_HEIGHT * self.scale());
        let mut job = LayoutJob::single_section(text.to_owned(), format);
        job.wrap.max_width = width * self.scale();
        job.halign = halign;
        self.painter.layout_job(job)
    }
    /// Unity の Outline (四方へのずらし描き)。
    fn outlined(&self, painter: &egui::Painter, pos: Pos2, galley: Arc<Galley>) {
        let shade = Color32::from_black_alpha(127);
        for (x, y) in [(2.5, 1.0), (2.5, -1.0), (-2.5, 1.0), (-2.5, -1.0)] {
            painter.galley_with_override_text_color(
                pos + Vec2::new(x, y) * self.scale(),
                galley.clone(),
                shade,
            );
        }
        painter.galley(pos, galley, Color32::WHITE);
    }
}

pub struct Dialog<'a> {
    pub mode: &'a str,
    pub text: &'a str,
    pub name: &'a str,
    pub title: &'a str,
}

/// 台詞。`center` は画面中央の語り、ほかは下の会話枠。
pub fn dialog(
    stage: &Stage,
    dialog: &Dialog,
    frame: Option<&egui::TextureHandle>,
    next: Option<&egui::TextureHandle>,
) {
    let painter = stage.painter;
    let uv = Rect::from_min_max(Pos2::ZERO, Pos2::new(1.0, 1.0));
    if dialog.mode == "center" {
        let galley = stage.galley(
            dialog.text,
            Face::Text,
            45.0,
            0.8,
            1920.0,
            Align::Center,
            Color32::WHITE,
        );
        let pos = stage.screen.center() - Vec2::new(0.0, galley.size().y / 2.0);
        painter.galley_with_override_text_color(
            pos + Vec2::splat(2.0 * stage.scale()),
            galley.clone(),
            Color32::from_black_alpha(200),
        );
        stage.outlined(painter, pos, galley);
        return;
    }
    // 会話枠は画面下中央の 1536x252。
    const LEFT: f32 = 192.0;
    const TOP: f32 = 828.0;
    let panel = stage.rect(LEFT, TOP, 1536.0, 252.0);
    match frame {
        Some(frame) => {
            painter.image(frame.id(), panel, uv, Color32::WHITE);
        }
        None => {
            painter.rect_filled(panel, 5.0, Color32::from_black_alpha(195));
        }
    }
    if matches!(dialog.mode, "character" | "think") {
        let name = stage.galley(
            dialog.name,
            Face::Name,
            60.0,
            1.0,
            f32::INFINITY,
            Align::LEFT,
            Color32::WHITE,
        );
        let right = stage.pos(LEFT + 361.6, TOP + 28.3);
        painter.galley(right - Vec2::new(name.size().x, 0.0), name, Color32::WHITE);
        if !dialog.title.is_empty() {
            let title = stage.galley(
                dialog.title,
                Face::Title,
                40.0,
                1.0,
                f32::INFINITY,
                Align::LEFT,
                Color32::from_rgb(209, 206, 206),
            );
            let pos = stage.pos(LEFT + 351.4, TOP - 13.7) - Vec2::new(title.size().x, 0.0);
            painter.galley_with_override_text_color(
                pos + Vec2::splat(2.0 * stage.scale()),
                title.clone(),
                Color32::from_black_alpha(127),
            );
            painter.galley(pos, title, Color32::WHITE);
        }
    }
    // Unity の Best Fit: 28 で収まらなければ 20 まで縮める。
    let body = stage.rect(LEFT + 400.0, TOP + 46.0, 1050.0, 200.0);
    let mut size = 28.0;
    let galley = loop {
        let galley = stage.galley(
            dialog.text,
            Face::Text,
            size,
            1.1,
            1050.0,
            Align::LEFT,
            Color32::WHITE,
        );
        if size <= 20.0 || galley.size().y <= body.height() {
            break galley;
        }
        size -= 1.0;
    };
    stage.outlined(
        &painter.with_clip_rect(body.expand(3.0).intersect(painter.clip_rect())),
        body.min,
        galley,
    );
    if let Some(next) = next {
        painter.image(
            next.id(),
            Rect::from_center_size(
                stage.pos(LEFT + 1450.0, TOP + 221.0),
                Vec2::new(39.0, 36.0) * stage.scale(),
            ),
            uv,
            Color32::WHITE,
        );
    }
}

/// 選択肢の背後の暗幕と見出し。
pub fn choice_backdrop(stage: &Stage, header: &str) {
    stage
        .painter
        .rect_filled(stage.screen, 0.0, Color32::from_black_alpha(128));
    for (y, color) in [
        (77.6, Color32::from_rgba_unmultiplied(27, 26, 24, 204)),
        (89.7, Color32::from_rgb(229, 215, 196)),
    ] {
        let galley = stage.galley(header, Face::Text, 50.0, 1.0, 1310.0, Align::LEFT, color);
        stage
            .painter
            .galley(stage.pos(483.5, y), galley, Color32::WHITE);
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn switching_libraries_rebinds_the_game_fonts() {
        let font = include_bytes!("../assets/fonts/NotoSansCJK-Regular.ttc");
        let (a, b) = (tempfile::tempdir().unwrap(), tempfile::tempdir().unwrap());
        for root in [&a, &b] {
            std::fs::write(root.path().join("font.ttf"), font).unwrap();
        }
        let mapping = serde_json::json!({"fonts":{"text":"font.ttf"}});
        let none = serde_json::json!({});
        let ctx = egui::Context::default();
        let bound = |library: &Path, mapping: &Value| {
            let _ = ctx.run(Default::default(), |ctx| load_fonts(ctx, library, mapping));
            let _ = ctx.run(Default::default(), |_| {});
            ctx.fonts(|fonts| {
                let chain = fonts.definitions().families.get(&Face::Text.family())?;
                chain.first().cloned()
            })
        };
        let first = bound(a.path(), &mapping).unwrap();
        assert_ne!(bound(b.path(), &mapping).unwrap(), first);
        assert_eq!(bound(a.path(), &mapping).unwrap(), first);
        assert_eq!(bound(a.path(), &none), None);
    }
}
