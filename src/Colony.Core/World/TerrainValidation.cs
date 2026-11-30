using System.Collections.Generic;

namespace Colony.Core.World
{
    public struct TerrainCheck
    {
        public readonly string Name;
        public readonly bool Passed;
        public readonly string Note;

        public TerrainCheck(string name, bool passed, string note)
        {
            Name = name;
            Passed = passed;
            Note = note;
        }
    }

    /// <summary>
    /// 地形结构校验。检查项的名字与 tools/m1_ref.py 的 validate_terrain 完全一致（测试按名字逐项对照）。
    /// </summary>
    public static class TerrainValidation
    {
        public const string CheckRiverWidth = "每行河道宽度 == river_width";
        public const string CheckRiverConnected = "河道只有一个连通分量（无断河、无孤立河段）";
        public const string CheckRiverThrough = "河道从北缘贯通到南缘";
        public const string CheckBedDescends = "河床逐行严格降低（总体向下游降低）";
        public const string CheckFloodplainExists = "河漫滩存在（>= 50 格）";
        public const string CheckAllClasses = "五类地貌都出现";
        public const string CheckRiverAdjacentFloodplain = "每个河道格都紧邻河漫滩";
        public const string CheckFloodplainRises = "河漫滩由河向外抬升";
        public const string CheckThresholdAboveBankfull = "首个会被淹的水位 >= bankfull_mm";

        private const int MinFloodplainCells = 50;

        public static List<TerrainCheck> Run(TerrainData t, int bankfullMm)
        {
            List<TerrainCheck> results = new List<TerrainCheck>();
            int w = t.Width;
            int h = t.Height;
            int cells = w * h;

            // 河道格列表
            List<int> riverCells = new List<int>();
            for (int c = 0; c < cells; c++)
            {
                if (t.River[c]) riverCells.Add(c);
            }

            // 1 每行河道宽度
            bool widthOk = true;
            for (int y = 0; y < h; y++)
            {
                int count = 0;
                for (int x = 0; x < w; x++)
                {
                    if (t.River[y * w + x]) count++;
                }
                if (count != t.RiverWidth) widthOk = false;
            }
            results.Add(new TerrainCheck(CheckRiverWidth, widthOk, ""));

            // 2 河道 4 连通且只有一个连通分量
            int reached = 0;
            bool[] seen = new bool[cells];
            if (riverCells.Count > 0)
            {
                Stack<int> stack = new Stack<int>();
                stack.Push(riverCells[0]);
                seen[riverCells[0]] = true;
                reached = 1;
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    int cx = c % w;
                    int cy = c / w;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = cx;
                        int ny = cy;
                        if (dir == 0) ny = cy - 1;
                        else if (dir == 1) nx = cx + 1;
                        else if (dir == 2) ny = cy + 1;
                        else nx = cx - 1;
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                        int n = ny * w + nx;
                        if (t.River[n] && !seen[n])
                        {
                            seen[n] = true;
                            reached++;
                            stack.Push(n);
                        }
                    }
                }
            }
            results.Add(new TerrainCheck(CheckRiverConnected, reached == riverCells.Count,
                reached + "/" + riverCells.Count + " 个河道格连通"));

            // 3 上下游贯通
            bool topReached = false;
            bool bottomReached = false;
            bool hasTop = false;
            bool hasBottom = false;
            for (int i = 0; i < riverCells.Count; i++)
            {
                int c = riverCells[i];
                if (c / w == 0)
                {
                    hasTop = true;
                    if (seen[c]) topReached = true;
                }
                if (c / w == h - 1)
                {
                    hasBottom = true;
                    if (seen[c]) bottomReached = true;
                }
            }
            results.Add(new TerrainCheck(CheckRiverThrough, hasTop && hasBottom && topReached && bottomReached, ""));

            // 4 河床逐行严格降低
            bool bedOk = true;
            for (int y = 0; y < h - 1; y++)
            {
                if (!(t.Bed[y + 1] < t.Bed[y])) bedOk = false;
            }
            results.Add(new TerrainCheck(CheckBedDescends, bedOk, "总落差 " + (t.Bed[0] - t.Bed[h - 1]) + " mm"));

            // 5 河漫滩存在
            int floodplainCells = 0;
            int[] classCounts = new int[TerrainClass.Count];
            for (int c = 0; c < cells; c++)
            {
                classCounts[t.Cls[c]]++;
                if (t.Cls[c] == TerrainClass.Floodplain) floodplainCells++;
            }
            results.Add(new TerrainCheck(CheckFloodplainExists, floodplainCells >= MinFloodplainCells, floodplainCells + " 格"));

            // 6 五类地貌齐全
            bool allClasses = true;
            for (int i = 0; i < TerrainClass.Count; i++)
            {
                if (classCounts[i] <= 0) allClasses = false;
            }
            results.Add(new TerrainCheck(CheckAllClasses, allClasses, ""));

            // 7 每个河道格至少有一个 4 邻格是河漫滩
            int adjacent = 0;
            for (int i = 0; i < riverCells.Count; i++)
            {
                int c = riverCells[i];
                int cx = c % w;
                int cy = c / w;
                bool any = false;
                if (cy > 0 && t.Cls[(cy - 1) * w + cx] == TerrainClass.Floodplain) any = true;
                if (cx < w - 1 && t.Cls[cy * w + cx + 1] == TerrainClass.Floodplain) any = true;
                if (cy < h - 1 && t.Cls[(cy + 1) * w + cx] == TerrainClass.Floodplain) any = true;
                if (cx > 0 && t.Cls[cy * w + cx - 1] == TerrainClass.Floodplain) any = true;
                if (any) adjacent++;
            }
            results.Add(new TerrainCheck(CheckRiverAdjacentFloodplain, adjacent == riverCells.Count,
                adjacent + "/" + riverCells.Count));

            // 8 河漫滩由河向外抬升：每行内，取 (距河道, 相对高程) 字典序最小与最大的两格，最小者的高程不得高于最大者
            bool rises = true;
            for (int y = 0; y < h; y++)
            {
                int count = 0;
                int minD = 0;
                int minRel = 0;
                int maxD = 0;
                int maxRel = 0;
                for (int x = 0; x < w; x++)
                {
                    int c = y * w + x;
                    if (t.Cls[c] != TerrainClass.Floodplain) continue;
                    int d = t.Dlat[c];
                    int r = t.Rel[c];
                    if (count == 0)
                    {
                        minD = d;
                        minRel = r;
                        maxD = d;
                        maxRel = r;
                    }
                    else
                    {
                        if (d < minD || (d == minD && r < minRel))
                        {
                            minD = d;
                            minRel = r;
                        }
                        if (d > maxD || (d == maxD && r > maxRel))
                        {
                            maxD = d;
                            maxRel = r;
                        }
                    }
                    count++;
                }
                if (count >= 2 && minRel > maxRel) rises = false;
            }
            results.Add(new TerrainCheck(CheckFloodplainRises, rises, ""));

            // 9 首个会被淹的水位不低于满槽水位
            results.Add(new TerrainCheck(CheckThresholdAboveBankfull, t.FloodThreshold >= bankfullMm,
                t.FloodThreshold + " mm（bankfull " + bankfullMm + " mm）"));

            return results;
        }
    }
}
