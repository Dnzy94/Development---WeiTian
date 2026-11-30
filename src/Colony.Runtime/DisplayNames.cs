using System.Collections.Generic;

namespace Colony.Runtime
{
    /// <summary>
    /// 居民显示名（指令 010 阶段 2；ADR-0044 第六节）。
    /// - 名字是**显示标签，不是 Core 证实的事实**：Core 没有姓名；名字由（种子，居民编号）用固定哈希算出，
    ///   不进 Core 状态、不进 StateHash、不进存档；不得用于任何游戏逻辑。
    /// - 中文，不分性别（PM 决定）；姓 40 个、名用字 100 个，名 1–2 字；避开一份已知名人 / 敏感姓名表（命中就换一个）。
    /// - 同一聚落里可能重名（概率低），所以界面同时显示编号：王秀英（#12）。
    /// - 不用 System.Random，也不用 Core 的随机数，不会占用任何模拟随机序列。
    /// </summary>
    public static class DisplayNames
    {
        /// <summary>姓（40 个常见单姓）。</summary>
        public static readonly string[] Surnames =
        {
            "王", "李", "张", "刘", "陈", "杨", "黄", "赵", "吴", "周",
            "徐", "孙", "马", "朱", "胡", "郭", "何", "高", "林", "罗",
            "郑", "梁", "谢", "宋", "唐", "许", "韩", "冯", "邓", "曹",
            "彭", "曾", "肖", "田", "董", "袁", "潘", "于", "蒋", "蔡",
        };

        /// <summary>名用字（100 个常用字，偏田野、自然、品行；没有生僻字）。</summary>
        public static readonly string[] GivenChars =
        {
            "春", "秋", "冬", "禾", "苗", "稻", "麦", "穗", "丰", "收",
            "安", "宁", "康", "和", "顺", "福", "喜", "乐", "庆", "吉",
            "山", "石", "林", "松", "柏", "竹", "梅", "兰", "荷", "桃",
            "川", "河", "江", "湖", "泉", "溪", "波", "雨", "露", "霞",
            "明", "亮", "光", "晨", "阳", "晓", "星", "辉", "灿", "朗",
            "文", "德", "仁", "义", "礼", "信", "孝", "诚", "敬", "勤",
            "华", "英", "秀", "芳", "丽", "娟", "玉", "珍", "翠", "凤",
            "志", "强", "刚", "勇", "伟", "杰", "斌", "健", "力", "成",
            "金", "银", "铁", "宝", "财", "贵", "富", "满", "全", "有",
            "远", "长", "永", "久", "恒", "新", "青", "树", "根", "桥",
        };

        /// <summary>
        /// 不生成的全名（真实名人、历史人物、小说人物、政治人物中能由上面字表拼出的部分）。尽力而为的清单，不保证完整。
        /// </summary>
        public static readonly HashSet<string> Blocked = new HashSet<string>
        {
            "宋江", "韩信", "朱德", "曹仁", "李宁", "李强", "周强", "王勇", "王刚", "蔡明", "林青霞", "黄晓明", "王宝强",
            "王健林", "胡春华", "孙春兰", "唐国强", "刘德华", "周华健", "林志玲", "于和伟", "梁朝伟", "何和礼",
        };

        /// <summary>居民的显示名（纯函数）。</summary>
        public static string Name(ulong seed, int personId)
        {
            for (ulong salt = 0; ; salt++)
            {
                ulong h = Mix(seed ^ Mix(0x5EED0A3E00000000UL + (ulong)(uint)personId) ^ (salt * 0x9E3779B97F4A7C15UL));
                string s = Surnames[(int)(h % (ulong)Surnames.Length)];
                h = Mix(h);
                string g1 = GivenChars[(int)(h % (ulong)GivenChars.Length)];
                h = Mix(h);
                bool two = (h % 100UL) < 70UL;   // 七成两字名、三成单字名
                h = Mix(h);
                string name = s + g1 + (two ? GivenChars[(int)(h % (ulong)GivenChars.Length)] : "");
                if (!Blocked.Contains(name) || salt > 16) return name;
            }
        }

        /// <summary>界面用的标签："名字（#编号）"。</summary>
        public static string Label(ulong seed, int personId) { return Name(seed, personId) + "（#" + personId + "）"; }

        /// <summary>SplitMix64 的混合函数。</summary>
        private static ulong Mix(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
