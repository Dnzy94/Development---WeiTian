using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Weitian.Unity.Editor
{
    /// <summary>编辑器工具（U0）：生成并保存 U0 场景、构建前把仓库 content/ 复制到 StreamingAssets/content。</summary>
    public sealed class WeitianEditorTools : IPreprocessBuildWithReport
    {
        private const string ScenePath = "Assets/Scenes/U0.unity";

        public int callbackOrder { get { return 0; } }

        [MenuItem("Weitian/Create U0 Scene")]
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("Weitian: 已保存 " + ScenePath + " 并加入构建场景（Runtime 在 Play 时由 WeitianBootstrap 自动搭建）");
        }

        [MenuItem("Weitian/Copy Content To StreamingAssets")]
        public static void CopyContent()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"));
            string target = Path.Combine(Application.dataPath, "StreamingAssets", "content");
            Directory.CreateDirectory(target);
            foreach (string file in Directory.GetFiles(source, "*.json")) File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            AssetDatabase.Refresh();
            Debug.Log("Weitian: content 已复制到 " + target);
        }

        public void OnPreprocessBuild(BuildReport report) { CopyContent(); }

        /// <summary>
        /// 占位世界用的材质：放在 Resources 里，保证 Standard 着色器被打进构建（运行时创建的物体没有场景引用，
        /// 否则独立构建里会显示成洋红色）。已存在时不改动。
        /// </summary>
        [MenuItem("Weitian/Ensure Placeholder Material")]
        public static void EnsurePlaceholderMaterial()
        {
            const string path = "Assets/Resources/WeitianPlaceholder.mat";
            Directory.CreateDirectory("Assets/Resources");
            if (!File.Exists(path))
            {
                Material material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
                AssetDatabase.SaveAssets();
                Debug.Log("Weitian: 已生成 " + path);
            }
            // U8：窗户暖光用的不受光照材质（保证 Unlit/Color 着色器被打进构建）
            const string unlit = "Assets/Resources/WeitianUnlit.mat";
            if (!File.Exists(unlit))
            {
                AssetDatabase.CreateAsset(new Material(Shader.Find("Unlit/Color")), unlit);
                AssetDatabase.SaveAssets();
                Debug.Log("Weitian: 已生成 " + unlit);
            }
            // U8：视觉配置（Provisional）。缺文件时按代码默认值写出一份可编辑的 JSON
            const string visual = "Assets/Resources/WeitianVisual.json";
            if (!File.Exists(visual))
            {
                File.WriteAllText(visual, JsonUtility.ToJson(VisualConfig.Defaults(), true));
                AssetDatabase.ImportAsset(visual);
                Debug.Log("Weitian: 已生成 " + visual);
            }
        }

        /// <summary>U8：用代码里的默认值覆盖写出 WeitianVisual.json（调参时用）。</summary>
        [MenuItem("Weitian/Write Visual Config Defaults")]
        public static void WriteVisualDefaults()
        {
            const string visual = "Assets/Resources/WeitianVisual.json";
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText(visual, JsonUtility.ToJson(VisualConfig.Defaults(), true));
            AssetDatabase.ImportAsset(visual);
            Debug.Log("Weitian: 已写出 " + visual);
        }

        /// <summary>
        /// U4：Editor Play Mode 自检。用图形界面（非 batchmode）启动编辑器：
        /// Unity.exe -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.PlayModeSelfTest -weitianSelfTest -weitianSelfTestLog &lt;log&gt;
        /// 打开场景、进入 Play Mode；RuntimeSelfTest 跑完后用 EditorApplication.Exit 退出编辑器（退出码 = 结果）。
        /// </summary>
        public static void PlayModeSelfTest()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            EnsurePlaceholderMaterial();
            CopyContent();
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>命令行构建：Unity -batchmode -quit -projectPath unity -executeMethod Weitian.Unity.Editor.WeitianEditorTools.BuildWindows</summary>
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            EnsurePlaceholderMaterial();
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows", "Weitian.exe"));
            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new[] { ScenePath };
            options.locationPathName = output;
            options.target = BuildTarget.StandaloneWindows64;
            options.options = BuildOptions.None;
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("Weitian build: " + report.summary.result + " -> " + output);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
