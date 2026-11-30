using System;
using System.Collections.Generic;

namespace Colony.Core.Kernel
{
    /// <summary>
    /// 视图容器：各系统在 Attach 时注册自己的只读视图对象，表现层按类型取用。
    /// 这里只是一个按类型查找的字典，模拟逻辑从不读取它。
    /// </summary>
    public abstract class ViewHub
    {
        private readonly Dictionary<Type, object> _views = new Dictionary<Type, object>();

        public void Register<T>(T view) where T : class
        {
            if (view == null) throw new ArgumentNullException("view");
            _views[typeof(T)] = view;
        }

        /// <summary>取得已注册的视图；未注册返回 null。</summary>
        public T Get<T>() where T : class
        {
            object view;
            if (_views.TryGetValue(typeof(T), out view)) return (T)view;
            return null;
        }
    }

    /// <summary>玩家可知的信息。表现层（包括 Unity）只应该读取它。它可以与真相不同（认知差）。</summary>
    public sealed class PlayerView : ViewHub
    {
        private readonly SimContext _context;

        internal PlayerView(SimContext context)
        {
            _context = context;
        }

        public long Tick { get { return _context.Tick; } }
        public GameTime Time { get { return _context.Time; } }
    }

    /// <summary>真相。仅用于调试、测试和无头批量模拟；发布版本的表现层不得使用。</summary>
    public sealed class OracleView : ViewHub
    {
        private readonly SimContext _context;
        private readonly Func<ulong> _stateHash;

        internal OracleView(SimContext context, Func<ulong> stateHash)
        {
            _context = context;
            _stateHash = stateHash;
        }

        public long Tick { get { return _context.Tick; } }
        public GameTime Time { get { return _context.Time; } }
        public ulong StateHash { get { return _stateHash(); } }
    }
}
