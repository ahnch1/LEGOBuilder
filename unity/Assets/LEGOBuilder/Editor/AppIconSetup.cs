using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace LEGOBuilder.App.EditorTools
{
    /// <summary>
    /// 앱 아이콘 (doc/logo.png 에서 만든 Assets/LEGOBuilder/Icons/*.png) → Player 설정.
    /// 기본 · Windows = app_icon, Android = 적응형 3층 (배경 크림 · 전경 타일 · 단색 = 테마 아이콘용 블록 실루엣). Unity 6.7 은 적응형만 (둥근 · 예전 아이콘 종류 없음).
    /// 메뉴 LEGOBuilder › Setup › Apply App Icons, 또는 명령줄 -executeMethod LEGOBuilder.App.EditorTools.AppIconSetup.Apply
    /// </summary>
    public static class AppIconSetup
    {
        const string Dir = "Assets/LEGOBuilder/Icons/";

        [MenuItem("LEGOBuilder/Setup/Apply App Icons")]
        public static void Apply()
        {
            var app = Load("app_icon");
            var background = Load("android_background");
            var foreground = Load("android_foreground");
            var monochrome = Load("android_monochrome");

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { app }, IconKind.Any);
            var standalone = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Any);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, standalone.Select(_ => app).ToArray(), IconKind.Any);

            SetAndroid(AndroidPlatformIconKind.Adaptive, icon => icon.SetTextures(background, foreground, monochrome));

            AssetDatabase.SaveAssets();
            Debug.Log("ICONS applied: default · Windows · Android adaptive");
        }

        static void SetAndroid(PlatformIconKind kind, System.Action<PlatformIcon> set)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons) set(icon);
            if (icons.Length > 0) Debug.Log($"ICONS Android {kind}: {icons.Length} sizes, layers {icons[0].minLayerCount}~{icons[0].maxLayerCount}, {icons[0].width}px");
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        /// <summary>아이콘 그림: 압축 없음 · 밉맵 없음 · 1024</summary>
        static Texture2D Load(string name)
        {
            var path = Dir + name + ".png";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) throw new System.IO.FileNotFoundException("아이콘 그림 없음", path);
            return tex;
        }
    }
}
