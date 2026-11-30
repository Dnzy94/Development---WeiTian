using UnityEngine;

namespace Weitian.Unity
{
    /// <summary>可被点选的东西：地面（按点击位置换算成格子）、世界对象（WorldView.Objects 下标）、树（所在格子）。只是标记，不含任何规则。</summary>
    public sealed class WorldSelectable : MonoBehaviour
    {
        public enum Target { Ground, Object, Tree, Resident }

        public Target Kind;
        public int ObjectIndex = -1;
        public int Cell = -1;
        public int ResidentId = -1;

        public void SetGround() { Kind = Target.Ground; }
        public void SetObject(int index) { Kind = Target.Object; ObjectIndex = index; }
        public void SetTree(int cell) { Kind = Target.Tree; Cell = cell; }
        public void SetResident(int id) { Kind = Target.Resident; ResidentId = id; }
    }
}
