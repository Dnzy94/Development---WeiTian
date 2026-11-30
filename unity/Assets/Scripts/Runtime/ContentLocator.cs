using System.IO;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 找到 Core 的内容目录（content/*.json）。编辑器里直接用仓库根目录的 content/；独立构建时用 StreamingAssets/content
    /// （构建前由编辑器脚本复制进去）。只是找路径，不读取、不修改任何参数。
    /// </summary>
    public static class ContentLocator
    {
        public static string Find()
        {
            string[] candidates =
            {
                Path.Combine(Application.streamingAssetsPath, "content"),
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"))
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(Path.Combine(candidates[i], "sim.json"))) return candidates[i];
            }
            throw new DirectoryNotFoundException("找不到 content 目录（需要 sim.json）: " + string.Join(" | ", candidates));
        }
    }
}
