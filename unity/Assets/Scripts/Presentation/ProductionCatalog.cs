using System;
using System.Collections.Generic;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// A1：生产资产目录（Resources/ProductionCatalog.asset，由编辑器菜单 Weitian/Build Production Assets 生成）。
    /// 键 → Prefab。建筑键 = Core 建筑定义的键名（hut / wood_house / tile_house / woodshed）；施工阶段 stage1_WxH / stage2_WxH；
    /// 道路 road_single / road_end / road_straight / road_corner / road_t / road_cross；桥 bridge_single / bridge_end / bridge_mid。
    /// 只是显示模板：占地、合法性、施工进度都只来自 Core，这里没有任何玩法数值。
    /// </summary>
    public sealed class ProductionCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string key;
            public GameObject prefab;
        }

        public List<Entry> entries = new List<Entry>();

        private Dictionary<string, GameObject> _map;
        private static ProductionCatalog _loaded;
        private static bool _tried;

        public static ProductionCatalog Instance
        {
            get
            {
                if (!_tried) { _loaded = Resources.Load<ProductionCatalog>("ProductionCatalog"); _tried = true; }
                return _loaded;
            }
        }

        public GameObject Get(string key)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, GameObject>();
                foreach (Entry e in entries) if (e != null && e.prefab != null && !string.IsNullOrEmpty(e.key)) _map[e.key] = e.prefab;
            }
            GameObject g;
            return _map.TryGetValue(key, out g) ? g : null;
        }

        public int Count { get { return entries.Count; } }
    }
}
