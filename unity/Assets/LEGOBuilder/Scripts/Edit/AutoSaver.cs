#nullable enable
using System;
using LEGOBuilder.Core.Editing;
using LEGOBuilder.Core.Model;
using UnityEngine;

namespace LEGOBuilder.App.Edit
{
    /// <summary>
    /// 자동 저장 (M4): 모델이 바뀌고 Delay 초 동안 더 바뀌지 않으면 보관함의 _autosave.json 에 씀.
    /// 앱이 뒤로 가거나(안드로이드) 끝날 때도 바로 씀. 다음 실행 때 ViewerApp 이 이것부터 엶 → 작업 이어서.
    /// </summary>
    public sealed class AutoSaver : MonoBehaviour
    {
        const float Delay = 2f;

        ModelStore store = null!;
        ModelEditor editor = null!;
        int seenVersion;
        float changedAt;
        bool pending;

        public void Init(ModelStore store, ModelEditor editor)
        {
            (this.store, this.editor) = (store, editor);
            seenVersion = editor.Version;
        }

        void Update()
        {
            if (editor == null) return;
            if (editor.Version != seenVersion)
            {
                seenVersion = editor.Version;
                changedAt = Time.unscaledTime;
                pending = true;
            }
            if (pending && Time.unscaledTime - changedAt >= Delay) SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        void OnApplicationQuit() => SaveNow();

        void SaveNow()
        {
            if (!pending || editor == null) return;
            pending = false;
            try { store.Autosave(editor.Model); }
            catch (Exception e) { Debug.LogWarning($"자동 저장 실패: {e.Message}"); }
        }
    }
}
