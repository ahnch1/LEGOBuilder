#nullable enable
using System;
using System.Collections.Generic;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using LEGOBuilder.Core.Parts;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 저장 · 열기 · 확인 창 (M4, 임시 IMGUI). 모델은 앱 보관함(ModelStore: persistentDataPath/Models)에 "이름.json".
    /// 창이 떠 있는 동안은 화면 전체가 창 차지 (뒤의 3D 화면 · 단축키 막음). Esc = 닫기.
    /// PC 는 "폴더 열기"로 탐색기에서 파일을 넣고 빼면 됨 (안드로이드 공유/SAF 내보내기는 나중에).
    /// </summary>
    public sealed class FilePanel : MonoBehaviour
    {
        enum Dialog { None, Save, Open, Confirm }

        ModelStore store = null!;
        ModelEditor editor = null!;
        PartDb db = null!;
        Action<BrickModel> onOpened = _ => { };

        Dialog dialog;
        string nameField = "";
        string message = "";
        string? armed; // 두 번 눌러야 하는 동작 (덮어쓰기 · 삭제 · 저장 안 한 채 열기)
        IReadOnlyList<string> names = Array.Empty<string>();
        Vector2 scroll;
        string confirmText = "";
        Action? confirmYes;
        GUIStyle? label, title;
        float scale = 1f;

        public bool IsOpen => dialog != Dialog.None;

        /// <summary>창이 떠 있으면 화면 어디든 창 차지</summary>
        public bool Contains(Vector2 screenPos) => IsOpen;

        /// <summary>마지막 저장 · 열기 결과 (정보 줄)</summary>
        public string Status { get; private set; } = "";

        public void Init(ModelStore store, ModelEditor editor, PartDb db, Action<BrickModel> onOpened)
        {
            (this.store, this.editor, this.db, this.onOpened) = (store, editor, db, onOpened);
        }

        public void ShowSave()
        {
            Show(Dialog.Save);
            nameField = editor.Model.Name.Length > 0 ? editor.Model.Name : "새 모델";
        }

        public void ShowOpen() => Show(Dialog.Open);

        /// <summary>저장하지 않은 변경이 있으면 묻고, 없으면 바로 실행</summary>
        public void ConfirmIfDirty(string what, Action action)
        {
            if (!editor.IsDirty) { action(); return; }
            Show(Dialog.Confirm);
            confirmText = $"저장하지 않은 변경이 있습니다.\n{what} 하면 지금 모델의 변경이 사라집니다 (자동 저장도 새 모델로 바뀜).";
            confirmYes = action;
        }

        void Show(Dialog d)
        {
            dialog = d;
            message = "";
            armed = null;
            scroll = Vector2.zero;
            names = store.List();
        }

        void Close() => dialog = Dialog.None;

        void OnGUI()
        {
            if (!IsOpen || View.Ui.Hidden) return;
            scale = Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 120f, 1f, 4f) : 1f;
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = Color.white } };
            title ??= new GUIStyle(label) { fontSize = 16, fontStyle = FontStyle.Bold };
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var (sw, sh) = (Screen.width / scale, Screen.height / scale);
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) { Close(); Event.current.Use(); return; }

            GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(0f, 0f, 0f, 0.45f), 0, 0);
            var w = Mathf.Min(460f, sw - 20f);
            var h = Mathf.Min(dialog == Dialog.Open ? 420f : 220f, sh - 20f);
            var r = new Rect((sw - w) / 2f, (sh - h) / 2f, w, h);
            GUI.Box(r, GUIContent.none);
            GUI.Box(r, GUIContent.none); // 두 번 그려 덜 투명하게
            GUILayout.BeginArea(new Rect(r.x + 14f, r.y + 10f, r.width - 28f, r.height - 20f));
            switch (dialog)
            {
                case Dialog.Save: DrawSave(); break;
                case Dialog.Open: DrawOpen(); break;
                case Dialog.Confirm: DrawConfirm(); break;
            }
            GUILayout.EndArea();
        }

        void DrawSave()
        {
            GUILayout.Label("저장", title);
            GUILayout.Label("이름", label);
            GUI.SetNextControlName("name");
            var next = GUILayout.TextField(nameField, 80, GUILayout.Height(30f));
            if (next != nameField) { nameField = next; armed = null; }
            GUI.FocusControl("name");
            var enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            var safe = ModelStore.SafeName(nameField);
            var overwrite = store.Exists(safe) && !string.Equals(safe, ModelStore.SafeName(editor.Model.Name), StringComparison.Ordinal);
            if (overwrite && armed != "save") GUILayout.Label($"'{safe}' 이(가) 이미 있습니다. 한 번 더 누르면 덮어씁니다.", label);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(overwrite && armed == "save" ? "덮어쓰기" : "저장", GUILayout.Height(34f)) || enter)
            {
                if (overwrite && armed != "save") armed = "save";
                else Save(safe);
            }
            if (GUILayout.Button("취소", GUILayout.Height(34f))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Label(message, label);
        }

        void Save(string name)
        {
            try
            {
                editor.Model.Name = nameField.Trim().Length > 0 ? nameField.Trim() : name;
                store.Save(name, editor.Model);
                editor.MarkSaved();
                Status = $"저장함: {name}";
                Debug.Log($"모델 저장 {store.PathFor(name)}");
                Close();
            }
            catch (Exception e)
            {
                message = $"저장 실패: {e.Message}";
                Debug.LogError(e);
            }
        }

        void DrawOpen()
        {
            GUILayout.Label("열기", title);
            if (names.Count == 0) GUILayout.Label("저장된 모델이 없습니다.", label);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            foreach (var n in names)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(n, label, GUILayout.ExpandWidth(true));
                if (GUILayout.Button(armed == "open:" + n ? "정말 열기" : "열기", GUILayout.Width(80f), GUILayout.Height(28f))) Open(n);
                if (GUILayout.Button(armed == "del:" + n ? "정말 삭제" : "삭제", GUILayout.Width(80f), GUILayout.Height(28f))) Delete(n);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor &&
                GUILayout.Button("폴더 열기", GUILayout.Height(30f)))
            {
                System.IO.Directory.CreateDirectory(store.Folder);
                Application.OpenURL("file:///" + store.Folder.Replace('\\', '/'));
            }
            if (GUILayout.Button("닫기", GUILayout.Height(30f))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Label(message, label);
        }

        void Open(string name)
        {
            if (editor.IsDirty && armed != "open:" + name)
            {
                armed = "open:" + name;
                message = "저장하지 않은 변경이 있습니다. 한 번 더 누르면 엽니다.";
                return;
            }
            var model = store.Load(name, db);
            if (model == null) { message = $"'{name}' 을(를) 읽지 못함"; return; }
            foreach (var w in model.Warnings) Debug.LogWarning($"모델 {name}: {w}");
            onOpened(model);
            editor.MarkSaved();
            Status = model.Warnings.Count > 0 ? $"열음: {name} (경고 {model.Warnings.Count}개)" : $"열음: {name}";
            Close();
        }

        void Delete(string name)
        {
            if (armed != "del:" + name) { armed = "del:" + name; message = $"한 번 더 누르면 '{name}' 을(를) 지웁니다."; return; }
            store.Delete(name);
            names = store.List();
            armed = null;
            message = $"지움: {name}";
        }

        void DrawConfirm()
        {
            GUILayout.Label("확인", title);
            GUILayout.Label(confirmText, label);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("계속", GUILayout.Height(34f)))
            {
                Close();
                confirmYes?.Invoke();
            }
            if (GUILayout.Button("취소", GUILayout.Height(34f))) Close();
            GUILayout.EndHorizontal();
        }
    }
}
