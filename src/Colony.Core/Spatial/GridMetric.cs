namespace Colony.Core.Spatial
{
    /// <summary>
    /// 格子距离的唯一入口。当前定义：曼哈顿距离（四邻域步数），格号 cell = y * width + x，不考虑地形阻挡、河流与坡度，没有道路与寻路。
    /// 所有「最近」判断（入库、出库、岗位匹配）都只通过这里取距离；以后换成真正的可通行路径距离，只改这一个函数。
    /// </summary>
    public static class GridMetric
    {
        public static int Distance(int width, int cellA, int cellB)
        {
            int ax = cellA % width;
            int ay = cellA / width;
            int bx = cellB % width;
            int by = cellB / width;
            int dx = ax > bx ? ax - bx : bx - ax;
            int dy = ay > by ? ay - by : by - ay;
            return dx + dy;
        }
    }
}
