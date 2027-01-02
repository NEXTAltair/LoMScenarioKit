// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in LICENSE-GAME-EXCEPTION.txt.
// 撮影の方法は mohui666/lom_modkit (MIT, d653943) の EffectPreviewCapture.cs を元にしています。
// 元の表示は licenses/lom_modkit.txt。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using LoMScenarioAddon.Shared;
using Mortal.Story;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LoMScenarioAddon
{
    /// <summary>
    /// 設定 CaptureEffects: 本編の演出 (VFX) をゲーム自身に描かせて、透過 PNG のコマとして手元に保存する。
    /// 制作エディターのプレビューが読む。中身はゲームの著作物なので、配布するものには入れない。
    /// </summary>
    internal sealed class EffectCapture
    {
        private const int Width = 640, Height = 360, Fps = 15, CaptureLayer = 31;
        private const float Step = 1f / Fps;

        private readonly StoryEffectsController _controller;
        private readonly List<GameObject> _instances;
        private readonly string _folder;
        private readonly Dictionary<string, string> _done = new Dictionary<string, string>();
        private Camera _camera;
        private RenderTexture _target;
        private Texture2D _black, _white, _png;
        private bool _pending, _visible;
        private byte[] _frame;
        private double _score;
        private Exception _error;

        private static bool _running;

        private EffectCapture(StoryEffectsController controller)
        {
            _controller = controller;
            _instances = (List<GameObject>)AccessTools.Field(typeof(StoryEffectsController), "_nonUniqueInstances").GetValue(controller);
            _folder = Path.Combine(ReferenceFiles.Folder(Paths.BepInExRootPath), "effects");
        }

        /// <summary>会話の画面で呼ぶ (演出の一覧とカメラは、この画面にしか無い)。撮り終わるまで会話を進めないこと。</summary>
        internal static void Start(MonoBehaviour host)
        {
            if (!_running)
                host.StartCoroutine(WaitAndRun());
        }

        private static IEnumerator WaitAndRun()
        {
            _running = true;
            // 場面の読み込みと暗転が終わるまで待つ
            yield return new WaitForSeconds(3f);
            var controller = UnityEngine.Object.FindObjectOfType<StoryEffectsController>();
            if (controller == null)
            {
                Plugin.Log.LogError("effect capture: this screen has no effects");
                _running = false;
                yield break;
            }
            var capture = new EffectCapture(controller);
            try
            {
                capture.Prepare();
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"effect capture: {ex}");
                capture.Release();
                _running = false;
                yield break;
            }
            var names = capture.Names();
            var failed = new List<string>();
            Plugin.Log.LogInfo($"effect capture: {names.Count} effects to {capture._folder}");
            foreach (var name in names)
            {
                if (controller == null)
                {
                    Plugin.Log.LogError("effect capture: the screen was closed; capture again");
                    break;
                }
                var routine = capture.Capture(name);
                while (true)
                {
                    bool more;
                    try
                    {
                        more = routine.MoveNext();
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log.LogWarning($"effect capture: {name}: {ex.Message}");
                        failed.Add(name);
                        break;
                    }
                    if (!more)
                        break;
                    yield return routine.Current;
                }
            }
            capture.Release();
            _running = false;
            Plugin.Log.LogInfo($"effect capture: finished, {capture._done.Count} saved, {failed.Count} failed" +
                               (failed.Count > 0 ? $" ({string.Join(", ", failed.ToArray())})" : ""));
        }

        private List<string> Names()
        {
            var collection = AccessTools.Field(typeof(StoryEffectsController), "_data").GetValue(_controller);
            var list = (IEnumerable)AccessTools.Field(collection.GetType(), "_list").GetValue(collection);
            return list.Cast<StoryParticleData>().Where(d => d != null).Select(d => d.Key)
                .Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
        }

        private void Prepare()
        {
            var source = Resources.FindObjectsOfTypeAll<Camera>().FirstOrDefault(c => c.isActiveAndEnabled
                && c.gameObject.name == "StageCamera" && c.orthographic);
            if (source == null)
                throw new InvalidOperationException("StageCamera not found");
            var renderer = (int)AccessTools.Field(typeof(UniversalAdditionalCameraData), "m_RendererIndex")
                .GetValue(source.GetComponent<UniversalAdditionalCameraData>());

            _camera = new GameObject("lsa_effect_capture").AddComponent<Camera>();
            _camera.CopyFrom(source);
            _camera.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            _camera.enabled = false;
            _camera.aspect = (float)Width / Height;
            _camera.cullingMask = 1 << CaptureLayer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.allowMSAA = false;
            var data = _camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.SetRenderer(renderer);
            data.renderPostProcessing = false;
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            _camera.targetTexture = _target;
            _black = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            _white = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            _png = new Texture2D(Width, Height, TextureFormat.RGBA32, false, true);
            Directory.CreateDirectory(_folder);
            RenderPipelineManager.endFrameRendering += Render;
        }

        private void Release()
        {
            RenderPipelineManager.endFrameRendering -= Render;
            if (_camera != null)
            {
                _camera.targetTexture = null;
                UnityEngine.Object.Destroy(_camera.gameObject);
            }
            if (_target != null)
            {
                _target.Release();
                UnityEngine.Object.Destroy(_target);
            }
            foreach (var texture in new[] { _black, _white, _png })
                if (texture != null)
                    UnityEngine.Object.Destroy(texture);
        }

        private IEnumerator Capture(string name)
        {
            int before = _instances.Count;
            _controller.SetupEffect(name, 0f, 0f, 1f, 1f, 0, 1);
            if (_instances.Count != before + 1)
                throw new InvalidOperationException("the game did not create it");
            var root = _instances[before];
            try
            {
                var system = root.GetComponent<ParticleSystem>();
                if (system == null)
                    throw new InvalidOperationException("no particle system");
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = CaptureLayer;
                var particles = root.GetComponentsInChildren<ParticleSystem>(true);
                bool looping = false;
                float cycle = 0f, length = 0f;
                for (int i = 0; i < particles.Length; i++)
                {
                    particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    particles[i].useAutoRandomSeed = false;
                    particles[i].randomSeed = (uint)(17389 + i * 7919);
                    var main = particles[i].main;
                    if (!particles[i].gameObject.activeInHierarchy)
                        continue;
                    if (main.loop)
                    {
                        looping = true;
                        cycle = Mathf.Max(cycle, main.duration);
                    }
                    length = Mathf.Max(length, main.startDelay.constantMax + main.duration);
                }
                // 繰り返す演出は、出そろってからの2秒を撮る。一度きりの演出は、粒が消えるまで (長くても8秒)
                system.Simulate(looping ? Mathf.Clamp(cycle, 0.5f, 2f) : 0f, true, true, false);

                string folder = Path.Combine(_folder, SafeName(name));
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
                Directory.CreateDirectory(folder);
                int count = 0, best = 0, last = 0;
                double bestScore = 0;
                for (int frame = 0; frame < (looping ? 2 : 8) * Fps; frame++)
                {
                    if (frame > 0)
                        system.Simulate(Step, true, false, false);
                    system.Pause(true);
                    _pending = true;
                    while (_pending)
                        yield return null;
                    if (_error != null)
                        throw _error;
                    File.WriteAllBytes(Path.Combine(folder, frame.ToString("D4") + ".png"), _frame);
                    count++;
                    if (_visible)
                        last = count;
                    if (_score > bestScore)
                    {
                        bestScore = _score;
                        best = frame;
                    }
                    if (!looping && frame * Step > length && particles.All(p => p == null || p.particleCount == 0))
                        break;
                }
                if (last == 0)
                    throw new InvalidOperationException("nothing visible was drawn");
                if (!looping)
                    count = last; // 終わりの何も無いコマは使わない
                _done[name] = string.Format(CultureInfo.InvariantCulture,
                    "{{\"folder\":{0},\"frames\":{1},\"looping\":{2},\"still\":{3}}}",
                    Quote(SafeName(name)), count, looping ? "true" : "false", best);
                WriteIndex();
            }
            finally
            {
                _instances.Remove(root);
                if (root != null)
                {
                    root.SetActive(false);
                    UnityEngine.Object.Destroy(root);
                }
            }
        }

        /// <summary>黒と白の背景に1回ずつ描き、差から透け具合を求める。色は乗算済みのまま保存する。</summary>
        private void Render(ScriptableRenderContext context, Camera[] cameras)
        {
            if (!_pending)
                return;
            var previous = RenderTexture.active;
            _error = null;
            try
            {
                Draw(context, Color.black, _black);
                Draw(context, Color.white, _white);
                var black = _black.GetPixels();
                var white = _white.GetPixels();
                var pixels = new Color32[black.Length];
                double score = 0;
                _visible = false;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color b = black[i], w = white[i];
                    float alpha = 1f - Mathf.Clamp01((w.r - b.r + w.g - b.g + w.b - b.b) / 3f);
                    var pixel = new Color32(Byte(b.r), Byte(b.g), Byte(b.b), Byte(alpha));
                    pixels[i] = pixel;
                    int light = Math.Max(pixel.r, Math.Max(pixel.g, pixel.b)) + pixel.a;
                    score += light;
                    _visible |= light > 8;
                }
                _png.SetPixels32(pixels);
                _frame = _png.EncodeToPNG();
                _score = score;
            }
            catch (Exception ex)
            {
                _error = ex;
            }
            finally
            {
                RenderTexture.active = previous;
                _pending = false;
            }
        }

        private void Draw(ScriptableRenderContext context, Color background, Texture2D into)
        {
            _camera.backgroundColor = background;
            UniversalRenderPipeline.RenderSingleCamera(context, _camera);
            RenderTexture.active = _target;
            into.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
        }

        private static byte Byte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        /// <summary>目次。1件撮るごとに書き直すので、途中で閉じても撮れた分は使える。</summary>
        private void WriteIndex()
        {
            var position = _camera.transform.position;
            var json = new StringBuilder();
            json.AppendFormat(CultureInfo.InvariantCulture,
                "{{\"format\":1,\"fps\":{0},\"world_width\":{1},\"world_height\":{2},\"camera_x\":{3},\"camera_y\":{4},\"effects\":{{",
                Fps, _camera.orthographicSize * 2f * Width / Height, _camera.orthographicSize * 2f, position.x, position.y);
            json.Append(string.Join(",", _done.Select(p => Quote(p.Key) + ":" + p.Value).ToArray()));
            json.Append("}}");
            string path = Path.Combine(_folder, "index.json");
            File.WriteAllText(path + ".tmp", json.ToString(), new UTF8Encoding(false));
            if (File.Exists(path))
                File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        private static string SafeName(string name) =>
            new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_').ToArray());

        private static string Quote(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
