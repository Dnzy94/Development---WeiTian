using System;
using System.IO;

namespace Colony.Tests
{
    internal static class RepoPaths
    {
        /// <summary>从测试程序目录向上查找，直到找到 Colony.slnx。</summary>
        public static string Root()
        {
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Colony.slnx"))) return dir.FullName;
                dir = dir.Parent;
            }
            throw new InvalidOperationException("找不到仓库根目录（Colony.slnx）");
        }

        public static string Combine(params string[] parts)
        {
            string path = Root();
            for (int i = 0; i < parts.Length; i++) path = Path.Combine(path, parts[i]);
            return path;
        }
    }
}
