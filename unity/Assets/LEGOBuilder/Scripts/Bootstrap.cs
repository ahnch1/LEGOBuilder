using LEGOBuilder.Core;
using UnityEngine;

namespace LEGOBuilder.App // LEGOBuilder.Unity 로 하면 Unity.* 이름공간을 가림
{
    /// <summary>
    /// 시작 확인용 (M0): 씬이 비어 있어도 Core DLL 이 연결됐는지 로그로 알림.
    /// Unity 스크립트는 C# 9 (파일 범위 namespace · global using 불가)
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void OnStart() => Debug.Log($"{AppInfo.Title} 시작");
    }
}
