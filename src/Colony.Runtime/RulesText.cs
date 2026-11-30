using System;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Skills;
using Colony.Core.Workforce;
using Colony.Core.Workshop;
using Colony.IO;

namespace Colony.Runtime
{
    /// <summary>
    /// U6-B 4B：把 Core 规则写成事实性的说明文字。数值全部从 content 读取，不写死；只读 Player 层与参数，不读 Oracle。
    /// 这些文字只陈述规则，不断言"这就是现在的原因"。
    /// </summary>
    public sealed class RulesText
    {
        private readonly GameSession _session;
        private readonly EducationParams _education;
        private readonly FormalEducationParams _formal;
        private readonly WorkshopParams _workshop;

        public RulesText(GameSession session)
        {
            if (session == null) throw new ArgumentNullException("session");
            _session = session;
            _education = EducationParamFile.Read(Path.Combine(session.ContentDirectory, "education.json"));
            _formal = FormalEducationParamFile.Read(Path.Combine(session.ContentDirectory, "formal_education.json"));
            _workshop = WorkshopParamFile.Read(Path.Combine(session.ContentDirectory, "workshop.json"));
        }

        // ---------- 4B.1 教育 ----------

        /// <summary>Player 层的授课档位（EducationPlayerView.TeachingBand）："none" / "some" / "many"。</summary>
        public string TeachingNow
        {
            get
            {
                EducationPlayerView e = _session.Simulation.Player.Get<EducationPlayerView>();
                if (e == null) return "unknown";
                int b = e.TeachingBand;
                return b == EducationPlayerView.BandNone ? "none" : b == EducationPlayerView.BandSome ? "some" : "many";
            }
        }

        public bool NobodyTeaching
        {
            get { EducationPlayerView e = _session.Simulation.Player.Get<EducationPlayerView>(); return e != null && e.TeachingBand == EducationPlayerView.BandNone; }
        }

        /// <summary>授课规则说明（数值来自 education.json / formal_education.json）。</summary>
        public string TeachingRules
        {
            get
            {
                return "How teaching works: a teacher must be at least " + _education.TeacherMinYears + " years old, have skill " + _education.TeacherMinSkill
                    + " or more in the subject (" + _formal.TeacherMinSkill + " or more for qualification courses), and not be the only worker in their job."
                    + " Workers in jobs ranked above education in priority are not taken to teach.";
            }
        }

        // ---------- 009：教育成果（只读 Player 层）----------

        /// <summary>持有正式资格的居民人数（在世或已故，Player 层的资格获得日）。</summary>
        public int QualifiedResidents
        {
            get
            {
                Colony.Core.Observable.ObservableFactsPlayerView f = _session.Simulation.Player.Get<Colony.Core.Observable.ObservableFactsPlayerView>();
                SkillsPlayerView sk = _session.Simulation.Player.Get<SkillsPlayerView>();
                if (f == null || sk == null) return 0;
                int n = 0;
                for (int id = 1; id <= f.PersonSlots; id++) if (f.Exists(id) == 1 && sk.QualificationDay(id, 1) >= 0) n++;
                return n;
            }
        }

        /// <summary>聚落保存的书（SkillsPlayerView.BookCount）。</summary>
        public int Books { get { SkillsPlayerView sk = _session.Simulation.Player.Get<SkillsPlayerView>(); return sk == null ? 0 : sk.BookCount; } }

        /// <summary>教育设置的作用（按 Core 代码语义）。</summary>
        public const string EducationEffect = "Workers in protected jobs are never chosen as teachers. With fewer protected jobs, more workers can be chosen to teach.";

        // ---------- 4B.3 配方人数 ----------

        /// <summary>
        /// 某岗位的工坊配方里，所需人数大于该岗位当前目标人数的说明（事实：配方人数来自 workshop.json，目标来自玩家设置）。
        /// 没有这样的配方时返回空串。
        /// </summary>
        public string CrewShortfall(int job, int target)
        {
            string s = "";
            for (int r = 0; r < Craft.Count; r++)
            {
                if (_workshop.Job[r] != job || _workshop.Target[r] == 0) continue;   // 只说会自动排单的配方
                int need = _workshop.Workers[r];
                if (need <= target) continue;
                s += (s.Length > 0 ? " " : "") + RecipeLabel(r) + " needs " + need + " workers; job target is " + target + ".";
            }
            return s;
        }

        public static string RecipeLabel(int recipe)
        {
            switch (recipe)
            {
                case Craft.GatherTimber: return "Gather timber";
                case Craft.GatherFiber: return "Gather fiber";
                case Craft.QuarryStone: return "Quarry stone";
                case Craft.DigClay: return "Dig clay";
                case Craft.SawLumber: return "Saw lumber";
                case Craft.SpinCloth: return "Spin cloth";
                case Craft.BurnFuel: return "Burn fuel";
                case Craft.FireBrick: return "Fire brick";
                case Craft.MakeTool: return "Make tools";
                case Craft.SewClothing: return "Sew clothing";
                case Craft.PreserveFood: return "Preserve food";
                default: return "Recipe " + recipe;
            }
        }
    }
}
