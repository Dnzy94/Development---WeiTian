using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 启动：任何场景加载后，如果还没有 Runtime，就搭建 Runtime + 世界渲染（U1）+ 点选 + 调试 HUD + 相机。
    /// 打开默认场景直接 Play 即可；菜单 Weitian > Create U0 Scene 保存一个场景用于构建。
    /// </summary>
    public static class WeitianBootstrap
    {
        /// <summary>
        /// 010 阶段 4：界面语言。命令行 -weitianLang en|zh 优先；否则带测试参数（自检、真点击、画面对照）时用英文，
        /// 让现有测试一律在英文下运行、断言不变；正常启动用中文。
        /// </summary>
        public static string StartLanguage()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-weitianLang") return args[i + 1] == "en" ? Colony.Runtime.UiText.English : Colony.Runtime.UiText.Chinese;
            if (RuntimeSelfTest.Requested() || GuiTestBridge.RequestedDir() != null || VisualCapture.RequestedDir() != null) return Colony.Runtime.UiText.English;
            return Colony.Runtime.UiText.Chinese;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindFirstObjectByType<RuntimeHost>() != null) return;
            Colony.Runtime.UiText.Language = StartLanguage();   // 010：构建默认中文；测试默认英文；-weitianLang en|zh 指定
            GameObject root = new GameObject("Weitian Runtime");
            root.AddComponent<RuntimeHost>();
            WorldRenderer renderer = root.AddComponent<WorldRenderer>();
            root.AddComponent<ResidentRenderer>();
            root.AddComponent<PlayerHud>();          // U3 玩家界面（SelectionController.Awake 要找到它，所以先加）
            root.AddComponent<SelectionController>();
            root.AddComponent<ConstructionController>(); // C2：建造（放置预览、修路、工地显示）
            root.AddComponent<DebugHud>();           // F3 调试层
            if (RuntimeSelfTest.Requested()) root.AddComponent<RuntimeSelfTest>();
            if (GuiTestBridge.RequestedDir() != null) root.AddComponent<GuiTestBridge>(); // U4 真实点击测试：只报告状态与按钮位置
            if (VisualCapture.RequestedDir() != null) root.AddComponent<VisualCapture>();   // U8 画面对照：截图与帧率（只用于测试）

            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camObject = new GameObject("Main Camera");
                camObject.tag = "MainCamera";
                cam = camObject.AddComponent<Camera>();
            }
            TopDownCamera rig = cam.GetComponent<TopDownCamera>();
            if (rig == null) rig = cam.gameObject.AddComponent<TopDownCamera>();
            root.AddComponent<CameraSetup>().Init(rig, renderer);
        }
    }

    /// <summary>世界搭好之后，把相机范围设为地图大小、焦点放在聚落中心（等 WorldRenderer.Start 之后的第一帧）。</summary>
    public sealed class CameraSetup : MonoBehaviour
    {
        private TopDownCamera _rig;
        private WorldRenderer _renderer;

        public void Init(TopDownCamera rig, WorldRenderer renderer) { _rig = rig; _renderer = renderer; }

        private void Update()
        {
            if (_renderer == null || _renderer.World == null) return;
            float size = _renderer.World.Width * _renderer.CellSize;
            _rig.Configure(Vector2.zero, new Vector2(size, _renderer.World.Height * _renderer.CellSize), _renderer.CellCenter(_renderer.World.CenterCell));
            // 015：相机范围、起始高度（「拉远」视角）与俯角都来自同一个显示格距换算
            _rig.SetScale(_renderer.MaxCameraHeight(), _renderer.FarViewHeight(), VisualConfig.Load().display);
            Destroy(this);
        }
    }
}
