using System;
using Colony.Core.Agriculture;
using Colony.Core.Storage;

namespace Colony.Core.Observable
{
    /// <summary>
    /// 指令 010 阶段 3（ADR-0044 第七节，PM 批准）：资源的累计流入 / 流出（整单位），供承载力提示使用。
    /// - 读的是 ResourceModel 已有的累计值 _produced / _consumed：它们本来就在存档里、本来就进 StateHash，这里**不新增任何状态**。
    /// - 只读，不改模拟；只注册到 Player。只返回 int、参数只用 int（与其他 Player 视图同一约定）。
    /// - 口径：流入 = 一切入库（收获、交易、远征带回、工坊产出）；流出 = 一切出库（吃掉、腐败、作原料、交易）。
    ///   所以界面必须写"流入 / 流出"，不能写成"收获 / 吃掉"。从开局累计，不含开局库存。
    /// 作为独立的类，不改动既有 Player 视图（它们有成员白名单测试）。
    /// </summary>
    public sealed class ResourceFlowPlayerView
    {
        private readonly StorageSystem _storage;

        public ResourceFlowPlayerView(StorageSystem storage)
        {
            if (storage == null) throw new ArgumentNullException("storage");
            _storage = storage;
        }

        /// <summary>开局以来的累计流入（整单位）；资源编号无效或尚未初始化时为 -1。</summary>
        public int InTotal(int kind) { ResourceModel r = _storage.Resources; return r == null || kind < 0 || kind >= ResourceKind.Count ? -1 : Clamp(r.Produced(kind) / 1000); }

        /// <summary>开局以来的累计流出（整单位）。</summary>
        public int OutTotal(int kind) { ResourceModel r = _storage.Resources; return r == null || kind < 0 || kind >= ResourceKind.Count ? -1 : Clamp(r.Consumed(kind) / 1000); }

        private static int Clamp(long v) { return v > int.MaxValue ? int.MaxValue : (int)v; }
    }
}
