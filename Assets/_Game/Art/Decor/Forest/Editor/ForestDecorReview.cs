using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BorrowedGround.Art.Editor
{
    /// <summary>核验森林装饰的导入设置，并在独立预览场景中检查落点。</summary>
    [InitializeOnLoad]
    public sealed class ForestDecorReview : EditorWindow
    {
        private const string ROOT = "Assets/_Game/Art/Decor/Forest/"; // 装饰资源目录
        private const string DOCS = ROOT + "Documentation~/"; // 交付物目录
        private const string REPORT = DOCS + "unity_import_report.txt"; // 导入核验记录
        private const string GRASS =
            "Assets/_Game/Art/Tiles/Forest/Ground/Textures/ground_grass.png"; // 预览草地
        private const string TITLE = "Borrowed Ground | Forest Decor"; // 预览窗口标题
        private const int PPU = 256; // 每单位像素数
        private const int ASSET_COUNT = 19; // 交付素材数量
        private const int WIDTH = 1120; // 截图窗口宽度
        private const int HEIGHT = 740; // 截图窗口高度
        private const int RENDER_WIDTH = 1360; // 预览渲染宽度
        private const int RENDER_HEIGHT = 820; // 预览渲染高度
        private const int GRID_RADIUS = 5; // 格线范围
        private const float CAMERA_PITCH = 40f; // 正交相机俯角
        private const float CAMERA_DISTANCE = 12f; // 相机距离
        private const float CAMERA_SIZE = 2.6f; // 正交相机半高
        private const float CAMERA_NEAR = 0.01f; // 预览相机近裁剪面
        private const float CAMERA_FAR = 50f; // 预览相机远裁剪面
        private const float FLOOR_Y = -0.018f; // 地面高度
        private const float SHADOW_Y = -0.012f; // 预览投影高度
        private const float GRID_Y = -0.004f; // 格线高度
        private const float DECAL_Y = 0.004f; // 地面小件高度
        private const double CAPTURE_DELAY = 2.0; // 等待窗口完成布局的秒数
        private static readonly (string Name, int X, int Z)[] _standing =
        {
            ("tree_oak_01", -2, 2), ("tree_dead_01", 1, 2), ("rock_boulder_01", 3, 2),
            ("wood_stump_01", -3, 0), ("bush_shrub_01", -1, 0), ("wood_log_01", 2, 0),
            ("collect_berry_01", -2, -2), ("collect_sapling_01", 0, -2)
        }; // 摆件落在预览网格的整数交点
        private static readonly (string Name, float X, float Z)[] _decals =
        {
            ("scatter_flower_01", -2.95f, -1.6f), ("scatter_flower_02", -0.8f, -2.2f),
            ("scatter_fern_01", -2.8f, 1.9f), ("scatter_fern_02", 2.1f, 1.5f),
            ("scatter_mushroom_01", -2.25f, 0.65f), ("scatter_mushroom_02", 0.8f, -1.8f),
            ("scatter_pebbles_01", 3.0f, -1.04f), ("scatter_pebbles_02", 2.4f, -2.55f),
            ("scatter_leaves_01", -1.45f, -1.3f), ("scatter_leaves_02", 0.68f, 0.55f),
            ("collect_twigs_01", 1.8f, -2.25f)
        }; // 地面小件在贴近摆件处成组展示
        private PreviewRenderUtility _preview; // 独立渲染场景
        private Material _groundMaterial; // 预览地面材质
        private Material _gridMaterial; // 预览格线材质
        private Mesh _gridMesh; // 预览格线网格
        private GameObject _grid; // 格线显示对象
        private Texture2D _beauty; // 地面搭配预览
        private Texture2D _withGrid; // 格线对齐预览
        private UnityEditor.Editor _textureInspector; // Unity 原生贴图导入面板
        private Vector2 _settingsScroll; // 导入面板滚动位置
        private double _captureAt; // 截图目标时间
        private int _captureStep; // 截图阶段
        private bool _settings; // 显示导入设置
        private bool _showGrid = true; // 显示格线

        static ForestDecorReview()
        {
            EditorApplication.delayCall += AutoReview;
        }

        /// <summary>批量重导入并打开预览窗口。</summary>
        [MenuItem("Tools/Borrowed Ground/Review Forest Decor")]
        public static void OpenReview()
        {
            ValidateAssets();
            var window = GetWindow<ForestDecorReview>(true, TITLE, true);
            window.ReleasePreview();
            window.position = new Rect(24, 28, WIDTH, HEIGHT);
            window._settings = false;
            window._showGrid = true;
            window._captureStep = 1;
            window._captureAt = EditorApplication.timeSinceStartup + CAPTURE_DELAY;
            window.ShowUtility();
            window.Focus();
            window.Repaint();
        }

        private static void AutoReview()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += AutoReview;
                return;
            }

            if (Directory.GetFiles(ROOT, "decor_*.png")
                .Any(path => File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(REPORT)))
            {
                OpenReview();
            }
        }

        private void OnEnable()
        {
            EditorApplication.update += CaptureWhenReady;
        }

        private void OnDisable()
        {
            EditorApplication.update -= CaptureWhenReady;
            ReleasePreview();
            DestroyImmediate(_textureInspector);
        }

        private void ReleasePreview()
        {
            _preview?.Cleanup();
            _preview = null;
            DestroyImmediate(_groundMaterial);
            DestroyImmediate(_gridMaterial);
            DestroyImmediate(_gridMesh);
            DestroyImmediate(_beauty);
            DestroyImmediate(_withGrid);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField(TITLE, EditorStyles.boldLabel);
            if (_settings)
            {
                DrawSettings();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("40° orthographic · 1-unit grid · PPU 256");
            _showGrid = GUILayout.Toggle(_showGrid, "Ground grid", GUILayout.Width(135f));
            _settings = GUILayout.Button("Texture import settings", GUILayout.Width(160f));
            EditorGUILayout.EndHorizontal();

            if (_withGrid == null)
            {
                BuildPreview();
                _grid.SetActive(false);
                _beauty = RenderPreview();
                File.WriteAllBytes(DOCS + "forest_preview.png", _beauty.EncodeToPNG());
                _grid.SetActive(true);
                _withGrid = RenderPreview();
            }

            Rect rect = new Rect(8, 51, position.width - 16, position.height - 63);
            GUI.DrawTexture(rect, _showGrid ? _withGrid : _beauty, ScaleMode.ScaleToFit);
        }

        private void BuildPreview()
        {
            _preview = new PreviewRenderUtility();
            Camera camera = _preview.camera;
            camera.orthographic = true;
            camera.orthographicSize = CAMERA_SIZE;
            camera.nearClipPlane = CAMERA_NEAR;
            camera.farClipPlane = CAMERA_FAR;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.14f, 0.12f);
            Quaternion tilt = Quaternion.Euler(CAMERA_PITCH, 0f, 0f);
            camera.transform.SetPositionAndRotation(
                Vector3.up * 0.14f - tilt * Vector3.forward * CAMERA_DISTANCE, tilt);

            AddGround();
            AddGrid();
            foreach (var item in _standing)
            {
                Vector3 anchor = new Vector3(item.X, 0f, item.Z);
                Sprite sprite = LoadSprite(item.Name);
                AddSprite(sprite, anchor, Quaternion.identity, 2);
                AddSprite(sprite, new Vector3(item.X, SHADOW_Y, item.Z),
                    Quaternion.Euler(90f, 0f, -25f), -2, true);
            }

            foreach (var item in _decals)
            {
                AddSprite(LoadSprite(item.Name), new Vector3(item.X, DECAL_Y, item.Z),
                    Quaternion.Euler(90f, 0f, 0f), 1);
            }
        }

        private Texture2D RenderPreview()
        {
            _preview.BeginStaticPreview(new Rect(0f, 0f, RENDER_WIDTH, RENDER_HEIGHT));
            _preview.Render(true);
            return _preview.EndStaticPreview();
        }

        private static Sprite LoadSprite(string asset)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(ROOT + "decor_" + asset + ".png");
        }

        private void AddSprite(Sprite sprite, Vector3 position, Quaternion rotation, int order,
            bool shadow = false)
        {
            var item = new GameObject(sprite.name);
            item.transform.SetPositionAndRotation(position, rotation);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (shadow)
            {
                item.transform.localScale = new Vector3(0.92f, 0.48f, 1f);
                renderer.color = new Color(0.025f, 0.055f, 0.045f, 0.33f);
            }

            _preview.AddSingleGO(item);
        }

        private void AddGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "预览草地";
            ground.transform.SetPositionAndRotation(new Vector3(0f, FLOOR_Y, 0f),
                Quaternion.Euler(90f, 0f, 0f));
            ground.transform.localScale = new Vector3(10f, 10f, 1f);
            _groundMaterial = new Material(Shader.Find("Unlit/Texture"));
            _groundMaterial.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GRASS);
            ground.GetComponent<MeshRenderer>().sharedMaterial = _groundMaterial;
            _preview.AddSingleGO(ground);
        }

        private void AddGrid()
        {
            var points = new List<Vector3>();
            for (int i = -GRID_RADIUS; i <= GRID_RADIUS; i++)
            {
                points.Add(new Vector3(i, GRID_Y, -GRID_RADIUS));
                points.Add(new Vector3(i, GRID_Y, GRID_RADIUS));
                points.Add(new Vector3(-GRID_RADIUS, GRID_Y, i));
                points.Add(new Vector3(GRID_RADIUS, GRID_Y, i));
            }

            _gridMesh = new Mesh { name = "预览落点格线" };
            _gridMesh.SetVertices(points);
            _gridMesh.SetIndices(Enumerable.Range(0, points.Count).ToArray(),
                MeshTopology.Lines, 0);
            _gridMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
            _gridMaterial.SetInt("_ZWrite", 0);
            _gridMaterial.SetInt("_Cull", 0);
            _gridMaterial.color = new Color(0.55f, 0.68f, 0.50f, 1f);
            _grid = new GameObject("预览落点格线");
            _grid.AddComponent<MeshFilter>().sharedMesh = _gridMesh;
            _grid.AddComponent<MeshRenderer>().sharedMaterial = _gridMaterial;
            _preview.AddSingleGO(_grid);
        }

        private void DrawSettings()
        {
            if (GUILayout.Button("Back to the forest preview", GUILayout.Width(220f)))
            {
                _settings = false;
                return;
            }

            const string oak = "decor_tree_oak_01.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(ROOT + oak);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            EditorGUILayout.LabelField("资产", oak);
            EditorGUILayout.LabelField(
                $"原图 {width}×{height}  |  Pivot {settings.spritePivot}  |  "
                + $"压缩 {importer.textureCompression}");
            if (_textureInspector == null)
            {
                _textureInspector = UnityEditor.Editor.CreateEditor(importer);
            }

            _settingsScroll = EditorGUILayout.BeginScrollView(_settingsScroll);
            using (new EditorGUI.DisabledScope(true))
            {
                _textureInspector.OnInspectorGUI();
            }

            EditorGUILayout.EndScrollView();
        }

        private static void ValidateAssets()
        {
            var report = new StringBuilder();
            var messages = new List<string>();
            string[] paths = Directory.GetFiles(ROOT, "decor_*.png");
            Array.Sort(paths, StringComparer.Ordinal);
            report.AppendLine("Unity " + Application.unityVersion);
            report.AppendLine("UTC " + DateTime.UtcNow.ToString("O"));
            report.AppendLine("素材数 / Assets: " + paths.Length);
            int failed = paths.Length == ASSET_COUNT ? 0 : 1;

            void Record(string message, string stack, LogType type)
            {
                if (type == LogType.Warning || type == LogType.Error ||
                    type == LogType.Exception || type == LogType.Assert)
                {
                    messages.Add(type + " " + message);
                }
            }

            Application.logMessageReceived += Record;
            try
            {
                foreach (string path in paths)
                {
                    failed += ValidateOne(path.Replace('\\', '/'), report);
                }
            }
            finally
            {
                Application.logMessageReceived -= Record;
            }

            report.AppendLine("配置核验失败 / Failed checks: " + failed);
            report.AppendLine("重导入告警或错误 / Reimport warnings or errors: " + messages.Count);
            foreach (string message in messages)
            {
                report.AppendLine(message);
            }

            File.WriteAllText(REPORT, report.ToString());
            Debug.Log($"森林装饰核验完成：{paths.Length} 张，配置失败 {failed}，"
                + $"导入告警或错误 {messages.Count}。");
        }

        private static int ValidateOne(string path, StringBuilder report)
        {
            AssetDatabase.ImportAsset(path,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            bool scatter = path.Contains("decor_scatter_");
            bool collect = path.Contains("decor_collect_");
            int width = scatter ? 64 : collect ? 128 : 256;
            int height = scatter || collect ? width : 512;
            bool centered = scatter || path.Contains("collect_twigs_");
            Vector2 pivot = new Vector2(0.5f, centered ? 0.5f : 0f);
            bool valid = sprite != null && sprite.rect.size == new Vector2(width, height)
                && sourceWidth == width && sourceHeight == height
                && sprite.pivot == Vector2.Scale(pivot, sprite.rect.size)
                && sprite.pixelsPerUnit == PPU && importer.DoesSourceTextureHaveAlpha()
                && importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && settings.spriteMeshType == SpriteMeshType.FullRect
                && importer.mipmapEnabled && importer.alphaIsTransparency
                && importer.filterMode == FilterMode.Bilinear
                && importer.wrapMode == TextureWrapMode.Clamp
                && importer.textureCompression == TextureImporterCompression.Uncompressed;
            report.AppendLine($"{(valid ? "PASS" : "FAIL")} {Path.GetFileName(path)}"
                + $" | {sourceWidth}×{sourceHeight} | pivot {pivot} | {PPU} PPU");
            return valid ? 0 : 1;
        }

        private void CaptureWhenReady()
        {
            if (_captureStep == 0 || EditorApplication.timeSinceStartup < _captureAt)
            {
                return;
            }

            if (_withGrid == null || (_settings && _textureInspector == null))
            {
                Repaint();
                return;
            }

            string file = _settings ? "import_settings_screenshot.png"
                : "preview_window_screenshot.png";
            Rect area = position;
            int width = (int)area.width;
            int height = (int)area.height;
            Color[] pixels = UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(
                area.position, width, height);
            var capture = new Texture2D(width, height, TextureFormat.RGB24, false);
            capture.SetPixels(pixels);
            capture.Apply();
            File.WriteAllBytes(DOCS + file, capture.EncodeToPNG());
            DestroyImmediate(capture);
            _captureStep = _settings ? 0 : 2;
            _settings = true;
            _captureAt = EditorApplication.timeSinceStartup + CAPTURE_DELAY;
            Repaint();
        }
    }
}
