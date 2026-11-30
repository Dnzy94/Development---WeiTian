using System.Collections.Generic;
using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>
    /// 表现层材质工具（U1 起只剩这个职责；U0 的占位地面与方块已由 WorldRenderer 取代）。
    /// 材质来自 Resources/WeitianPlaceholder（保证 Standard 着色器被打进构建），按颜色缓存。
    /// </summary>
    public static class PlaceholderWorld
    {
        private static Material _base;
        private static readonly Dictionary<Color32, Material> _cache = new Dictionary<Color32, Material>();

        public static Material Base()
        {
            if (_base == null) _base = Resources.Load<Material>("WeitianPlaceholder");
            if (_base == null) _base = new Material(Shader.Find("Standard"));
            return _base;
        }

        public static Material Colored(Color color)
        {
            Color32 key = color;
            Material m;
            if (_cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Base());
            m.color = color;
            _cache[key] = m;
            return m;
        }

        /// <summary>创建一个基本几何体：位置（底面中心）、尺寸（米）、颜色；collider = false 时去掉碰撞体（不可被点选）。</summary>
        public static GameObject Block(PrimitiveType type, Transform parent, Vector3 baseCenter, Vector3 size, Color color, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            float h = type == PrimitiveType.Capsule || type == PrimitiveType.Cylinder ? size.y * 0.5f : size.y;
            go.transform.localScale = new Vector3(size.x, h, size.z);
            go.transform.position = baseCenter + new Vector3(0f, size.y * 0.5f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = Colored(color);
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
