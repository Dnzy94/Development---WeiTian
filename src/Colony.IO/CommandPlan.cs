using System;
using System.Collections.Generic;
using Colony.Core.Education;
using Colony.Core.Kernel;
using Colony.Core.Workforce;
using Colony.Core.Workshop;

namespace Colony.IO
{
    /// <summary>
    /// S10 命令计划（运行外壳，不是模拟状态）：在指定的游戏日执行现有玩家命令（31 SetQuota、32 SetPriority、33 WorkshopOrder、34 SetEducationPolicy）。
    /// - 命令通过 <see cref="Simulation.Enqueue"/> 进入正常处理路径，在该日第一个 tick 的开头执行（与玩家在当天开始时下令相同）；
    ///   因此会被记入模拟的命令日志，回放与 StateHash 语义不变。
    /// - 同一天的多条命令按加入计划的顺序执行（稳定排序：先按日，再按加入顺序）。
    /// - 计划是固定日程，不读取任何视图来"决定"命令；执行后只用拒绝计数核对每条命令的结果（日志用途）。
    /// 只能用强类型的方法加入这四种命令，没有 DSL、没有反射。
    /// </summary>
    public sealed class CommandPlan
    {
        private readonly List<PlannedCommand> _entries = new List<PlannedCommand>();

        public CommandPlan(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("命令计划需要名字");
            Name = name;
        }

        public string Name { get; private set; }
        public int Count { get { return _entries.Count; } }
        public PlannedCommand At(int index) { return _entries[index]; }

        public CommandPlan SetQuota(int day, int job, int quota) { return Add(day, new SetQuotaCommand(job, quota)); }
        public CommandPlan SetPriority(int day, int job, int priority) { return Add(day, new SetPriorityCommand(job, priority)); }
        public CommandPlan WorkshopOrder(int day, int recipe, int batches) { return Add(day, new WorkshopOrderCommand(recipe, batches)); }
        public CommandPlan SetEducationPolicy(int day, int enabled, int intensity, int priority, int capPermille)
        {
            return Add(day, new SetEducationPolicyCommand(enabled, intensity, priority, capPermille));
        }

        /// <summary>U4：暂停 / 恢复一个岗位的工作点（命令 52）。</summary>
        public CommandPlan SetWorksitePaused(int day, int job, bool paused) { return Add(day, new SetWorksitePausedCommand(job, paused)); }

        private CommandPlan Add(int day, ICommand command)
        {
            if (day < 0) throw new ArgumentOutOfRangeException("day");
            PlannedCommand entry = new PlannedCommand(day, _entries.Count, command);
            // 稳定插入：按日升序，同日保持加入顺序（不用 LINQ）
            int at = _entries.Count;
            while (at > 0 && _entries[at - 1].Day > day) at--;
            _entries.Insert(at, entry);
            return this;
        }
    }

    public sealed class PlannedCommand
    {
        internal PlannedCommand(int day, int sequence, ICommand command)
        {
            Day = day;
            Sequence = sequence;
            Command = command;
        }

        /// <summary>游戏日（0 起），命令在该日第一个 tick 的开头执行。</summary>
        public int Day { get; private set; }
        /// <summary>加入计划的序号（同日内的执行顺序）。</summary>
        public int Sequence { get; private set; }
        public ICommand Command { get; private set; }

        public string Describe()
        {
            SetQuotaCommand q = Command as SetQuotaCommand;
            if (q != null) return "SetQuota(job=" + q.JobId + ", quota=" + q.Quota + ")";
            SetPriorityCommand p = Command as SetPriorityCommand;
            if (p != null) return "SetPriority(job=" + p.JobId + ", priority=" + p.Priority + ")";
            WorkshopOrderCommand w = Command as WorkshopOrderCommand;
            if (w != null) return "WorkshopOrder(recipe=" + w.RecipeId + ", batches=" + w.Batches + ")";
            SetEducationPolicyCommand e = Command as SetEducationPolicyCommand;
            if (e != null) return "SetEducationPolicy(enabled=" + e.Enabled + ", intensity=" + e.Intensity + ", priority=" + e.Priority + ", cap=" + e.CapPermille + ")";
            SetWorksitePausedCommand ws = Command as SetWorksitePausedCommand;
            if (ws != null) return "SetWorksitePaused(job=" + ws.JobId + ", paused=" + ws.Paused + ")";
            return "Command(" + Command.TypeId + ")";
        }
    }

    public enum CommandStatus
    {
        Accepted = 0,
        Rejected = 1,
        /// <summary>聚落在该日之前已灭绝，运行停止，命令没有执行（明确记录，不静默丢弃）。</summary>
        NotExecuted = 2
    }

    public sealed class CommandOutcome
    {
        public PlannedCommand Entry;
        public CommandStatus Status;
        /// <summary>拒绝原因（中文）；接受时为空字符串。</summary>
        public string Reason = "";
    }

    /// <summary>一次运行里命令计划的执行记录。</summary>
    public sealed class CommandPlanResult
    {
        public readonly List<CommandOutcome> Outcomes = new List<CommandOutcome>();

        public int Accepted { get { return CountOf(CommandStatus.Accepted); } }
        public int Rejected { get { return CountOf(CommandStatus.Rejected); } }
        public int NotExecuted { get { return CountOf(CommandStatus.NotExecuted); } }

        private int CountOf(CommandStatus status)
        {
            int n = 0;
            for (int i = 0; i < Outcomes.Count; i++) { if (Outcomes[i].Status == status) n++; }
            return n;
        }
    }

    /// <summary>
    /// 计划执行器（ScenarioRunner 内部使用）。在每个游戏日的第一个 tick 之前把当天的命令放进模拟；
    /// Step 之后用各系统的拒绝计数核对：按命令处理路径的同一套合法性规则逐条判定接受/拒绝及原因，
    /// 判定的拒绝数必须与系统计数完全一致，否则抛异常（不允许静默丢弃或误判）。
    /// </summary>
    internal sealed class CommandPlanExecutor
    {
        private readonly CommandPlan _plan;
        private readonly Simulation _sim;
        private readonly int _queueCap;
        private readonly int _maxBatches;
        private readonly CommandPlanResult _result = new CommandPlanResult();
        private int _next;

        private readonly WorkforceOracleView _workforce;
        private readonly WorkshopOracleView _workshop;
        private readonly WorkshopPlayerView _workshopPlayer;
        private readonly EducationOracleView _education;

        private List<CommandOutcome> _today;
        private int _wfBefore, _wsBefore, _edBefore;

        public CommandPlanExecutor(CommandPlan plan, Simulation sim, int queueCap, int maxBatchesPerOrder)
        {
            _plan = plan;
            _sim = sim;
            _queueCap = queueCap;
            _maxBatches = maxBatchesPerOrder;
            _workforce = sim.Oracle.Get<WorkforceOracleView>();
            _workshop = sim.Oracle.Get<WorkshopOracleView>();
            _workshopPlayer = sim.Player.Get<WorkshopPlayerView>();
            _education = sim.Oracle.Get<EducationOracleView>();
            if (plan.Count > 0 && (_workforce == null || _workshop == null || _workshopPlayer == null || _education == null))
                throw new InvalidOperationException("命令计划需要劳动力、工坊与教育系统");
        }

        public CommandPlanResult Result { get { return _result; } }

        /// <summary>在 sim.Step() 之前调用：如果这是某日的第一个 tick，把该日（及此前遗漏的，不应发生）全部命令放进模拟。</summary>
        public void BeforeStep()
        {
            _today = null;
            if (_next >= _plan.Count) return;
            int ticksPerDay = _sim.Config.TicksPerDay;
            if (_sim.Tick % ticksPerDay != 0) return;
            int day = (int)(_sim.Tick / ticksPerDay);
            if (_plan.At(_next).Day < day) throw new InvalidOperationException("命令计划的日期早于运行开始: 第 " + _plan.At(_next).Day + " 天");
            if (_plan.At(_next).Day != day) return;

            _today = new List<CommandOutcome>();
            _wfBefore = _workforce.Rejected;
            _wsBefore = _workshop.Rejected;
            _edBefore = _education.Rejected;
            int queue = _workshopPlayer.QueueLength;
            while (_next < _plan.Count && _plan.At(_next).Day == day)
            {
                PlannedCommand entry = _plan.At(_next++);
                CommandOutcome o = new CommandOutcome();
                o.Entry = entry;
                o.Reason = Judge(entry.Command, ref queue);
                o.Status = o.Reason.Length == 0 ? CommandStatus.Accepted : CommandStatus.Rejected;
                _today.Add(o);
                _sim.Enqueue(entry.Command);
            }
        }

        /// <summary>在 sim.Step() 之后调用：核对拒绝计数并记录结果。</summary>
        public void AfterStep()
        {
            if (_today == null) return;
            int wf = 0, ws = 0, ed = 0;
            for (int i = 0; i < _today.Count; i++)
            {
                if (_today[i].Status != CommandStatus.Rejected) continue;
                int type = _today[i].Entry.Command.TypeId;
                if (type == SetQuotaCommand.Id || type == SetPriorityCommand.Id || type == SetWorksitePausedCommand.Id) wf++;
                else if (type == WorkshopOrderCommand.Id) ws++;
                else ed++;
            }
            if (_workforce.Rejected - _wfBefore != wf || _workshop.Rejected - _wsBefore != ws || _education.Rejected - _edBefore != ed)
                throw new InvalidOperationException("命令结果核对失败：判定的拒绝数与系统拒绝计数不一致（第 " + _today[0].Entry.Day + " 天）");
            _result.Outcomes.AddRange(_today);
            _today = null;
        }

        /// <summary>运行结束（时限或灭绝）后调用：没执行的命令记为 NotExecuted。</summary>
        public void Finish()
        {
            while (_next < _plan.Count)
            {
                CommandOutcome o = new CommandOutcome();
                o.Entry = _plan.At(_next++);
                o.Status = CommandStatus.NotExecuted;
                o.Reason = "运行在该日之前结束（时限或灭绝）";
                _result.Outcomes.Add(o);
            }
        }

        /// <summary>与命令处理路径相同的合法性规则（WorkforceModel.SetQuota/SetPriority、WorkshopModel.Enqueue、EducationModel.SetPolicy）。返回空串表示接受。</summary>
        private string Judge(ICommand command, ref int queue)
        {
            SetQuotaCommand q = command as SetQuotaCommand;
            if (q != null)
            {
                if (!Job.IsValid(q.JobId)) return "岗位编号非法";
                if (q.Quota < 0 || q.Quota > WorkforceParams.MaxQuota) return "配额超出 0 到 " + WorkforceParams.MaxQuota;
                return "";
            }
            SetPriorityCommand p = command as SetPriorityCommand;
            if (p != null)
            {
                if (!Job.IsValid(p.JobId)) return "岗位编号非法";
                if (p.Priority < 1 || p.Priority > WorkforceParams.MaxPriority) return "优先级超出 1 到 " + WorkforceParams.MaxPriority;
                return "";
            }
            WorkshopOrderCommand w = command as WorkshopOrderCommand;
            if (w != null)
            {
                if (!Craft.IsValid(w.RecipeId)) return "配方编号非法";
                if (w.Batches < 1 || w.Batches > _maxBatches) return "批数超出 1 到 " + _maxBatches;
                if (queue >= _queueCap) return "工坊队列已满（" + _queueCap + "）";
                queue++;
                return "";
            }
            SetEducationPolicyCommand e = command as SetEducationPolicyCommand;
            if (e != null)
            {
                if ((e.Enabled != 0 && e.Enabled != 1) || e.Intensity < 0 || e.Intensity > 1000 || e.Priority < 1 || e.Priority > WorkforceParams.MaxPriority || e.CapPermille < 0 || e.CapPermille > 1000)
                    return "教育政策参数非法";
                return "";
            }
            SetWorksitePausedCommand ws = command as SetWorksitePausedCommand;
            if (ws != null)
            {
                if (!_workforce.WorksiteControl) throw new InvalidOperationException("这个模拟没有接入工作点暂停（U4）");
                if (!Job.IsValid(ws.JobId) || (ws.Paused != 0 && ws.Paused != 1)) return "工作点暂停参数非法";
                return "";
            }
            throw new InvalidOperationException("命令计划只支持 31–34 与 52 号命令");
        }
    }
}
