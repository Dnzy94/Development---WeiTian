using System.IO;
using UnityEditor;
using UnityEngine;

namespace Weitian.Unity.Editor
{
    /// <summary>
    /// 014：Quaternius MegaKit（CC0）的导入设置与材质生成（只在编辑器里用，不进构建）。
    /// - 贴图：最大 1024，法线贴图按法线导入；
    /// - 模型：开启 Read/Write（运行时按区块合并网格要读顶点），不导入相机、灯光、动画；
    /// - 菜单 Weitian/Build MegaKit Materials：为每个 MI_* 材质名生成一个 Standard 材质（带贴图、开启 GPU 实例化），放在 Resources/MedievalMats。
    /// 材质名对应 FBX 里的材质名；运行时按名字替换（窗玻璃换成聚落级燃料驱动的暖光材质）。
    /// </summary>
    public sealed class MegaKitPostprocessor : AssetPostprocessor
    {
        private const string Root = "Assets/ThirdParty/QuaterniusMedievalVillage";

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith("Assets/ThirdParty/KenneyGameIcons"))
            {
                TextureImporter ic = (TextureImporter)assetImporter;
                ic.textureType = TextureImporterType.Default;
                ic.mipmapEnabled = false;
                ic.alphaIsTransparency = true;
                ic.npotScale = TextureImporterNPOTScale.None;
                ic.maxTextureSize = 128;
                ic.filterMode = FilterMode.Bilinear;
                ic.textureCompression = TextureImporterCompression.Uncompressed;
                return;
            }
            if (!assetPath.StartsWith(Root + "/Textures")) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            bool normal = assetPath.Contains("_Normal");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Repeat;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            ModelImporter mi = (ModelImporter)assetImporter;
            mi.isReadable = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
        }
    }

    public static class MegaKitTools
    {
        private const string Root = "Assets/ThirdParty/QuaterniusMedievalVillage";
        private const string MatDir = Root + "/Resources/MedievalMats";

        [MenuItem("Weitian/Build MegaKit Materials")]
        public static void BuildMaterials()
        {
            Directory.CreateDirectory(MatDir);
            AssetDatabase.Refresh();
            // 导入设置由后处理器写入；若素材先于这个脚本导入过，这里强制按新设置重新导入
            AssetDatabase.ImportAsset(Root, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive);
            Shader std = Shader.Find("Standard");
            // 名字 → (基础色贴图, 法线贴图, 颜色, 光滑度)
            Make(std, "MI_Plaster", "Plaster", Color.white, 0.12f);
            Make(std, "MI_WoodTrim", "WoodTrim", Color.white, 0.15f);
            Make(std, "MI_WoodTrim_Wear", "WoodTrim", Color.white, 0.15f);
            Make(std, "MI_RockTrim", "RockTrim", Color.white, 0.1f);
            Make(std, "MI_Brick", "Brick", Color.white, 0.1f);
            Make(std, "MI_UnevenBrick", "UnevenBrick", Color.white, 0.1f);
            Make(std, "MI_RoundTiles", "RoundTiles", Color.white, 0.18f);
            Make(std, "MI_RedBrick", null, new Color(0.55f, 0.28f, 0.22f), 0.1f);
            Make(std, "MI_MetalOrnaments", null, new Color(0.16f, 0.15f, 0.15f), 0.35f);
            Make(std, "MI_WindowGlass", null, new Color(0.16f, 0.14f, 0.12f), 0.5f);
            Make(std, "MI_Vine", null, new Color(0.25f, 0.4f, 0.2f), 0.1f);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Weitian: MegaKit 材质已生成于 " + MatDir);
        }

        private static void Make(Shader std, string name, string tex, Color color, float gloss)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(std);
            m.shader = std;
            m.color = color;
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", name == "MI_MetalOrnaments" ? 0.4f : 0f);
            m.enableInstancing = true;
            if (tex != null)
            {
                Texture2D b = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/T_" + tex + "_BaseColor.png");
                Texture2D n = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/T_" + tex + "_Normal.png");
                m.SetTexture("_MainTex", b);
                if (n != null)
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (created) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        }
    }
}
