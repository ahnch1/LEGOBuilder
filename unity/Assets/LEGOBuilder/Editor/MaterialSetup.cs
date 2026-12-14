using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

namespace LEGOBuilder.App.EditorTools
{
    /// <summary>
    /// 블록 재질 만들기: Resources/Materials/Brick_Opaque · Brick_Transparent (URP Lit, GPU 인스턴싱 켬).
    /// 재질 에셋이 있어야 빌드에서 인스턴싱 · 반투명 셰이더 변형이 지워지지 않는다 (Graphics 설정: 쓰지 않는 변형 제거).
    /// 메뉴 LEGOBuilder › Setup › Create Brick Materials, 또는 -executeMethod LEGOBuilder.App.EditorTools.MaterialSetup.CreateAll
    /// </summary>
    public static class MaterialSetup
    {
        const string Folder = "Assets/LEGOBuilder/Resources/Materials";

        [MenuItem("LEGOBuilder/Setup/Create Brick Materials")]
        public static void CreateAll()
        {
            Directory.CreateDirectory(Folder);
            Save(Create(false), "Brick_Opaque");
            Save(Create(true), "Brick_Transparent");
            AssetDatabase.SaveAssets();
            Debug.Log("SETUP brick materials created");
        }

        static Material Create(bool transparent)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit) { enableInstancing = true };
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.6f);   // ABS 플라스틱 광택
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);     // Transparent
                m.SetFloat("_Blend", 0f);       // Alpha
                m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
            }
            BaseShaderGUI.SetupMaterialBlendMode(m);
            return m;
        }

        static void Save(Material m, string name)
        {
            var path = $"{Folder}/{name}.mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) { EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old); }
            else AssetDatabase.CreateAsset(m, path);
        }
    }
}
