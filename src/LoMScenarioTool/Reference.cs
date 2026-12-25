// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LoMScenarioAddon.Shared;

namespace LoMScenarioTool
{
    /// <summary>
    /// ゲームから手元に書き出した公式データ (プラグインの設定 ExportReference)。
    /// あれば、差し込みの目印の行と公式の名前まで確かめられる。無くても検査はできる。
    /// </summary>
    internal sealed class Reference
    {
        private readonly string _dir;
        private readonly Dictionary<string, HashSet<string>> _names = new Dictionary<string, HashSet<string>>();
        private readonly Dictionary<string, string> _notes = new Dictionary<string, string>();

        private Reference(string dir)
        {
            _dir = dir;
            foreach (var path in new[] { ReferenceFiles.NamesFile, ReferenceFiles.DuelNamesFile }.Select(f => Path.Combine(dir, f)).Where(File.Exists))
                foreach (var row in Csv.Parse(File.ReadAllText(path, Encoding.UTF8)).Where(r => r.Count >= 2))
                {
                    Names(row[0]).Add(row[1]);
                    if (row.Count >= 4)
                        _notes[row[0] + "/" + row[1]] = row[3];
                }
            string stories = Path.Combine(dir, ReferenceFiles.StoryFolder);
            if (Directory.Exists(stories))
                Names("story").UnionWith(Directory.GetFiles(stories, "*.lua").Select(Path.GetFileNameWithoutExtension));
        }

        /// <summary>書き出したデータを読む。そのフォルダに無ければ null。</summary>
        public static Reference Load(string dir)
        {
            return dir != null && (File.Exists(Path.Combine(dir, ReferenceFiles.NamesFile)) || File.Exists(Path.Combine(dir, ReferenceFiles.DuelNamesFile))) ? new Reference(dir) : null;
        }

        /// <summary>この種類の一覧を持っているか。持っていなければ、名前が無くても間違いとは言えない。</summary>
        public bool Knows(string kind) => _names.ContainsKey(kind);

        public bool Has(string kind, string name) => _names.TryGetValue(kind, out var names) && names.Contains(name);

        /// <summary>公式の開発項目と集団戦の技能の中身。覚え書きの欄に、scenario.json と同じ書き方で入っている。無ければ null。</summary>
        public Dictionary<string, object> Detail(string kind, string name)
        {
            return _notes.TryGetValue(kind + "/" + name, out var note) && note.StartsWith("{", StringComparison.Ordinal) ? MiniJson.Parse(note) as Dictionary<string, object> : null;
        }

        /// <summary>公式シナリオの本文。無ければ null。</summary>
        public string Story(string name)
        {
            return Has("story", name) ? File.ReadAllText(Path.Combine(Path.Combine(_dir, ReferenceFiles.StoryFolder), name + ".lua"), Encoding.UTF8) : null;
        }

        /// <summary>公式シナリオのどれかに、このキーの台詞があるか。</summary>
        public bool HasLine(string key)
        {
            if (_lines == null)
                _lines = new HashSet<string>(_names["story"].SelectMany(name => LineCall.Matches(Story(name)).Cast<Match>().Select(m => m.Groups[1].Value)), StringComparer.Ordinal);
            return _lines.Contains(key);
        }

        private static readonly Regex LineCall = new Regex(@"\bGetStoryText\s*\(\s*[""']([^""'\n]+)[""']");
        private HashSet<string> _lines;

        private HashSet<string> Names(string kind)
        {
            if (!_names.TryGetValue(kind, out var names))
                _names[kind] = names = new HashSet<string>(StringComparer.Ordinal);
            return names;
        }
    }
}
