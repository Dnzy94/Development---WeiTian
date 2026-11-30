using System;
using System.IO;
using Colony.Core.Agriculture;
using Colony.Core.Kernel;
using Colony.Core.Outcome;
using Colony.Core.Population;
using Colony.Core.Storage;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>
    /// 一局游戏（U0）：持有一个 Core 模拟（由 SettlementFactory 按内容目录与种子创建）、一个游戏时钟，以及调试摘要。
    /// 驱动方式只有两种：<see cref="Update"/>（按现实时间，由时钟换算成 tick 数）和 <see cref="StepTicks"/>（直接推进）。
    /// 两种方式最终都只调用 Simulation.Step()——Core 不知道速度、帧率或是否暂停过。
    /// 存读档使用现有 Core 存档格式（SaveFile），没有 Unity 专属格式。种子是实例字段，不进入任何静态状态。
    /// </summary>
    public sealed class GameSession
    {
        public const ulong DebugSeed = 12345UL;
        public const int MaxTicksPerFrame = 64;

        private readonly string _content;
        private readonly ulong _seed;
        private readonly int _ticksPerDay;
        private readonly SimulationClock _clock;
        private Simulation _sim;
        private Colony.Core.World.TerrainData _terrain;
        private long _snapshotTick = -1;
        private SessionSnapshot _snapshot;

        public GameSession(string contentDirectory, ulong seed) : this(contentDirectory, seed, StartPreset.Legacy)
        {
        }

        /// <summary>
        /// U5：带开局预设的新局（"easy" / "normal" / "hard"，或 "legacy" = content 原值）。
        /// 预设只决定开局配置；之后的一切都在 Core 状态里，存档时连同预设名一起保存（读档按存档里的预设重建同一套参数，状态来自存档）。
        /// </summary>
        public GameSession(string contentDirectory, ulong seed, string preset)
        {
            if (string.IsNullOrEmpty(contentDirectory)) throw new ArgumentException("需要内容目录");
            _content = contentDirectory;
            _seed = seed;
            _preset = StartPresetFile.Load(contentDirectory, preset);
            _ticksPerDay = Scenario.Standard().TicksPerDay;
            _sim = SettlementFactory.Create(_content, _seed, _ticksPerDay, true, _preset, out _terrain);
            PacingProfile pacing = ContentLoader.LoadPacing(Path.Combine(_content, "pacing.json"));
            long microsPerYear = (long)Math.Round(pacing.SecondsPerYear(PacingStage.Early) * 1000000.0);
            _clock = new SimulationClock(microsPerYear, _sim.Config.TicksPerYear, MaxTicksPerFrame);
        }

        public Simulation Simulation { get { return _sim; } }
        /// <summary>U1：这个模拟使用的地形（只读，种子的纯函数）。</summary>
        public Colony.Core.World.TerrainData Terrain { get { return _terrain; } }
        public string ContentDirectory { get { return _content; } }
        public SimulationClock Clock { get { return _clock; } }
        public ulong Seed { get { return _seed; } }
        public SimSpeed Speed { get { return _clock.Speed; } }

        /// <summary>设置速度。记住最近一个非暂停速度，用于"恢复"。</summary>
        public void SetSpeed(SimSpeed speed)
        {
            if (!SimSpeeds.IsValid(speed)) throw new ArgumentOutOfRangeException("speed");
            if (speed == SimSpeed.Paused && !_clock.IsPaused) _resume = _clock.Speed;
            if (speed != SimSpeed.Paused) _resume = speed;
            _clock.SetSpeed(speed);
        }

        /// <summary>暂停 ↔ 恢复（恢复到 ×1，或恢复到暂停前的速度）。</summary>
        public void TogglePause()
        {
            if (_clock.IsPaused) SetSpeed(_resume == SimSpeed.Paused ? SimSpeed.X1 : _resume);
            else SetSpeed(SimSpeed.Paused);
        }

        private SimSpeed _resume = SimSpeed.X1;

        /// <summary>经过 realMicros 现实微秒：由时钟决定推进几个 tick，然后逐个 Step。返回推进的 tick 数。</summary>
        public int Update(long realMicros)
        {
            int ticks = _clock.Advance(realMicros);
            for (int i = 0; i < ticks; i++) _sim.Step();
            return ticks;
        }

        /// <summary>直接推进 n 个 tick（测试与调试用，与 Update 走同一个 Step）。</summary>
        public void StepTicks(int n)
        {
            if (n < 0) throw new ArgumentOutOfRangeException("n");
            for (int i = 0; i < n; i++) _sim.Step();
        }

        public void StepDays(int days) { StepTicks(days * _ticksPerDay); }

        private StartPreset _preset;

        /// <summary>这局使用的开局预设名（"legacy" / "easy" / "normal" / "hard"）。</summary>
        public string PresetName { get { return _preset.Name; } }
        public StartPreset Preset { get { return _preset; } }

        // U5 存档封套：非 legacy 局在 Core 存档前加 "WTSP" + 版本 + 预设名，读档时据此重建同一套参数。legacy 局的存档与 U4 逐字节相同。
        private static readonly byte[] EnvelopeMagic = { (byte)'W', (byte)'T', (byte)'S', (byte)'P' };
        private const byte EnvelopeVersion = 1;

        public byte[] Save()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                if (!_preset.IsLegacy)
                {
                    ms.Write(EnvelopeMagic, 0, EnvelopeMagic.Length);
                    ms.WriteByte(EnvelopeVersion);
                    byte[] name = System.Text.Encoding.UTF8.GetBytes(_preset.Name);
                    if (name.Length > 64) throw new InvalidOperationException("预设名过长");
                    ms.WriteByte((byte)name.Length);
                    ms.Write(name, 0, name.Length);
                }
                SaveFile.Write(_sim, ms);
                return ms.ToArray();
            }
        }

        /// <summary>存档里记录的预设名；没有封套（U4 及以前、或 legacy 局）= "legacy"。</summary>
        public static string PresetOfSave(byte[] save, out int coreOffset)
        {
            coreOffset = 0;
            if (save == null || save.Length < 6) return StartPreset.Legacy;
            for (int i = 0; i < EnvelopeMagic.Length; i++) if (save[i] != EnvelopeMagic[i]) return StartPreset.Legacy;
            if (save[4] != EnvelopeVersion) throw new InvalidDataException("未知的存档封套版本: " + save[4]);
            int len = save[5];
            if (len < 1 || 6 + len > save.Length) throw new InvalidDataException("存档封套损坏");
            coreOffset = 6 + len;
            return System.Text.Encoding.UTF8.GetString(save, 6, len);
        }

        /// <summary>
        /// 读档：按存档里的预设（没有封套 = legacy）用同一内容与种子新建模拟，再读入存档（现有 Core 校验全部生效，含各系统参数指纹）。
        /// 人口、库存、岗位目标等全部来自存档本身，不按预设重新计算。时钟积累清零，速度不变。
        /// </summary>
        public void Load(byte[] save)
        {
            if (save == null) throw new ArgumentNullException("save");
            int offset;
            StartPreset preset = StartPresetFile.Load(_content, PresetOfSave(save, out offset));
            Colony.Core.World.TerrainData terrain;
            Simulation fresh = SettlementFactory.Create(_content, _seed, _ticksPerDay, true, preset, out terrain);
            using (MemoryStream ms = new MemoryStream(save, offset, save.Length - offset, false))
            {
                SaveFile.Read(fresh, ms);
            }
            _sim = fresh;
            _terrain = terrain;
            _preset = preset;
            _clock.Reset();
            _snapshotTick = -1;
        }

        public ulong StateHash() { return _sim.StateHash(); }

        public int TicksPerDay { get { return _ticksPerDay; } }

        /// <summary>
        /// U2 表现层的"当天进度"（千分比，0–999）：当天已过的 tick 加上时钟里尚未满一个 tick 的余数。
        /// 只给画面插值用（居民日常移动），Core 没有日内时间，这个值不进入模拟。暂停时不变。
        /// </summary>
        public int DayFractionPermille
        {
            get
            {
                long inDay = _sim.Tick % _ticksPerDay;
                int f = (int)((inDay * 1000 + _clock.PendingPermille) / _ticksPerDay);
                return f > 999 ? 999 : f;
            }
        }

        /// <summary>调试摘要：每个 tick 最多重算一次（状态哈希不是每帧都算）。只读 Oracle 视图，不改变模拟。</summary>
        public SessionSnapshot Snapshot()
        {
            if (_snapshotTick == _sim.Tick && _snapshot != null) { _snapshot.Speed = _clock.Speed; return _snapshot; }
            SessionSnapshot s = new SessionSnapshot();
            GameTime t = _sim.Time;
            s.Tick = _sim.Tick;
            s.Year = t.Year;
            s.Month = t.MonthOfYear;
            s.Day = t.DayOfMonth;
            s.DayOfYear = t.DayOfYear;
            s.DayOfGame = _sim.Tick / _ticksPerDay + 1;
            s.Speed = _clock.Speed;
            s.StateHash = _sim.StateHash();
            PopulationOracleView pop = _sim.Oracle.Get<PopulationOracleView>();
            s.Population = pop == null ? 0 : pop.AliveCount;
            StorageOracleView storage = _sim.Oracle.Get<StorageOracleView>();
            int kinds = storage == null ? 0 : ResourceKind.ExtendedCount;
            if (kinds > StorageParamFile.ResourceNameCount) kinds = StorageParamFile.ResourceNameCount;
            s.ResourceNames = new string[kinds];
            s.ResourceStocks = new long[kinds];
            for (int k = 0; k < kinds; k++)
            {
                s.ResourceNames[k] = StorageParamFile.ResourceName(k);
                s.ResourceStocks[k] = storage.Stock(k) / 1000;
            }
            _snapshot = s;
            _snapshotTick = _sim.Tick;
            return s;
        }
    }

    /// <summary>调试摘要（只读数据）。资源名称来自现有资源定义，不是硬编码列表。资源单位 = 内部千分单位 / 1000。</summary>
    public sealed class SessionSnapshot
    {
        public long Tick;
        public int Year;
        public int Month;
        public int Day;
        public int DayOfYear;
        public long DayOfGame;
        public SimSpeed Speed;
        public ulong StateHash;
        public int Population;
        public string[] ResourceNames = new string[0];
        public long[] ResourceStocks = new long[0];
    }
}
