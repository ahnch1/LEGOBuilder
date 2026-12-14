#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Export;
using LEGOBuilder.Core.Geometry;
using LEGOBuilder.Core.LDraw;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 가져오기 · 내보내기 창 (M8, 임시 IMGUI). 교환 폴더 (Windows: 문서\LEGOBuilder, 그 밖: persistentDataPath/Exchange) 에서
    ///   LDraw (.ldr · .mpd) 가져오기 (목록에서 고름), LDraw · glTF (.gltf) · STL 로 내보내기.
    /// 저장하지 않은 변경이 있으면 가져오기는 두 번 눌러야 함. Esc = 닫기.
    /// </summary>
    public sealed class ExchangePanel : MonoBehaviour
    {
        ModelEditor editor = null!;
        PartDb db = null!;
        MeshLibrary? meshes;
        Action<BrickModel> onOpened = _ => { };

        bool open;
        string message = "";
        string? armed;
        IReadOnlyList<string> files = Array.Empty<string>();
        Vector2 scroll;
        GUIStyle? label, title;
        float scale = 1f;

        public bool IsOpen => open;
        public bool Contains(Vector2 screenPos) => open;
        public string Status { get; private set; } = "";

        public static string Folder =>
            Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LEGOBuilder")
                : Path.Combine(Application.persistentDataPath, "Exchange");

        public void Init(ModelEditor editor, PartDb db, MeshLibrary? meshes, Action<BrickModel> onOpened) =>
            (this.editor, this.db, this.meshes, this.onOpened) = (editor, db, meshes, onOpened);

        public void Show()
        {
            open = true;
            message = "";
            armed = null;
            Refresh();
        }

        void Refresh()
        {
            files = Directory.Exists(Folder)
                ? Directory.GetFiles(Folder).Where(f => f.EndsWith(".ldr", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".mpd", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()
                : new List<string>();
        }

        /// <summary>내보내기 (명령줄 -lbExport 도 씀). kind = ldr · gltf · stl. 반환 = 파일 경로</summary>
        public string Export(string kind, string? path = null)
        {
            var model = editor.Model;
            var name = ModelStore.SafeName(model.Name.Length > 0 ? model.Name : "model");
            path ??= Path.Combine(Folder, $"{name}.{kind}");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var warnings = new List<string>();
            switch (kind)
            {
                case "ldr":
                    File.WriteAllText(path, LDrawModelFile.Export(model, editor.Spec, warnings));
                    break;
                case "gltf":
                    File.WriteAllText(path, ModelExport.ToGltf(ModelExport.Collect(model, editor.Spec, meshes, true, warnings), name));
                    break;
                case "stl":
                    File.WriteAllBytes(path, ModelExport.ToStl(ModelExport.Collect(model, editor.Spec, meshes, false, warnings), name));
                    break;
                default: throw new ArgumentException(kind);
            }
            foreach (var w in warnings.Distinct()) Debug.LogWarning($"내보내기: {w}");
            Debug.Log($"내보냄 {path}");
            Status = $"내보냄: {Path.GetFileName(path)}{(warnings.Count > 0 ? $" ({warnings[0]})" : "")}";
            return path;
        }

        /// <summary>LDraw 파일 가져오기 (명령줄 -lbImport 도 씀)</summary>
        public BrickModel Import(string path)
        {
            var model = LDrawModelFile.Import(File.ReadAllText(path), db, Path.GetFileNameWithoutExtension(path));
            foreach (var w in model.Warnings) Debug.LogWarning($"가져오기 {Path.GetFileName(path)}: {w}");
            Debug.Log($"가져옴 {path}: 블록 {model.Bricks.Count}개");
            onOpened(model);
            Status = $"가져옴: {Path.GetFileName(path)} 블록 {model.Bricks.Count}개{(model.Warnings.Count > 0 ? $" (경고 {model.Warnings.Count}개)" : "")}";
            return model;
        }

        void OnGUI()
        {
            if (!open || View.Ui.Hidden) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = Color.white } };
            title ??= new GUIStyle(label) { fontSize = 16, fontStyle = FontStyle.Bold };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var (sw, sh) = (Screen.width / scale, Screen.height / scale);
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { open = false; Event.current.Use(); return; }

            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.45f), 0, 0);
            var w = Mathf.Min(500f, sw - 20f);
            var h = Mathf.Min(460f, sh - 20f);
            var r = new Rect((sw - w) / 2f, (sh - h) / 2f, w, h);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none);
            GUILayout.BeginArea(new Rect(r.x + 14f, r.y + 10f, r.width - 28f, r.height - 20f));
            GUILayout.Label("가져오기 · 내보내기", title);
            GUILayout.Label($"폴더: {Folder}", label);

            GUILayout.Label("내보내기 (지금 모델)", label);
            GUILayout.BeginHorizontal();
            foreach (var (kind, text) in new[] { ("ldr", "LDraw .ldr"), ("gltf", "glTF"), ("stl", "STL (3D 프린트)") })
                if (GUILayout.Button(text, GUILayout.Height(32f))) Try(() => { Export(kind); message = Status; Refresh(); });
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("가져오기 (LDraw .ldr · .mpd, 관절 부품 · 모르는 부품은 빠짐)", label);
            if (files.Count == 0) GUILayout.Label("폴더에 .ldr · .mpd 파일이 없습니다.", label);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            foreach (var f in files)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(f, label, GUILayout.ExpandWidth(true));
                if (GUILayout.Button(armed == f ? "정말 열기" : "가져오기", GUILayout.Width(90f), GUILayout.Height(28f)))
                {
                    if (editor.IsDirty && armed != f) { armed = f; message = "저장하지 않은 변경이 있습니다. 한 번 더 누르면 가져옵니다."; }
                    else Try(() => { Import(Path.Combine(Folder, f)); open = false; });
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor && GUILayout.Button("폴더 열기", GUILayout.Height(30f)))
            {
                Directory.CreateDirectory(Folder);
                Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
            }
            if (GUILayout.Button("새로 고침", GUILayout.Height(30f))) Refresh();
            if (GUILayout.Button("닫기", GUILayout.Height(30f))) open = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(message, label);
            GUILayout.EndArea();
        }

        void Try(Action action)
        {
            try { action(); }
            catch (Exception e) { message = $"실패: {e.Message}"; Debug.LogError(e); }
        }
    }
}
