using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Education;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Needs;
using Colony.Core.Population;
using Colony.Core.Spatial;
using Colony.Core.Workforce;
using Colony.IO;
using Xunit;

namespace Colony.Tests
{
    /// <summary>教育模型：参数、技能成长、教师资格与轮换、产能的机会成本、学生与学徒、诊断、确定性、存档校验。</summary>
    public class EducationModelTests
    {
        private static readonly Action<EducationParams> Easy = S6Fixture.Permissive;

        // ---------- 参数 ----------

        [Fact]
        public void Params_RegisteredPathsMatchTheFile_AndContentEqualsTheFrozenFixture()
        {
            string[] registered = EducationParamFile.RegisteredPaths();
            Assert.Equal(EducationParams.Count, registered.Length);
            var root = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(S6Fixture.EducationPath));
            List<string> leaves = EducationParamFile.LeafPaths(root);
            Assert.Equal(registered.Length, leaves.Count);
            foreach (string path in registered) Assert.Contains(path, leaves);
            Assert.Equal(File.ReadAllText(S6Fixture.EducationPath), File.ReadAllText(RepoPaths.Combine("content", "education.json")));
            S6Fixture.Education().Validate();
        }

        [Fact]
        public void Params_ValidateRejectsOutOfRangeValues()
        {
            Action<Action<EducationParams>>  bad = delegate (Action<EducationParams> tweak)
            {
                EducationParams p = S6Fixture.Education();
                tweak(p);
                Assert.Throws<ArgumentException>(() => p.Validate());
            };
            bad(p => p.PolicyEnabled = 2);
            bad(p => p.PolicyIntensity = 1001);
            bad(p => p.PolicyPriority = 0);
            bad(p => p.PolicyCapPermille = -1);
            bad(p => p.SkillCap = 0);
            bad(p => p.Threshold = 0);
            bad(p => p.GapFull = 0);
            bad(p => p.SeatsPerTeacher = 0);
            bad(p => p.MentorSlots = 9);
            bad(p => p.MaxLearnDistance = 201);
            bad(p => { p.SkillCap = 200; p.StudentMaxSkill = 300; });
            bad(p => p.V = new int[3]);
        }

        [Fact]
        public void Params_FingerprintChangesWithEveryField_AndApprenticeshipIsSlowerThanTeaching()
        {
            EducationParams baseline = S6Fixture.Education();
            ulong fingerprint = baseline.Fingerprint();
            Assert.Equal(fingerprint, S6Fixture.Education().Fingerprint());
            for (int i = 0; i < EducationParams.Count; i++)
            {
                EducationParams p = S6Fixture.Education();
                p.V[i] = p.V[i] + 1;
                Assert.NotEqual(fingerprint, p.Fingerprint());
            }
            Assert.True(baseline.ApprenticeProgress < baseline.TeachProgress, "学徒的进度应小于直接授课");
            Assert.True(baseline.WorkProgress < baseline.TeachProgress, "纯做工的进度应小于直接授课");
        }

        // ---------- 技能成长 ----------

        [Fact]
        public void WorkGrowth_RaisesSkillsThroughWorkOnly_WhenEducationIsOff()
        {
            EduRig rig = EduRig.Create(5, p => p.PolicyEnabled = 0, null);
            long before = rig.TotalSkill();
            int[] snapshot = new int[rig.Pop.PersonCount * Job.Count];
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { for (int k = 0; k < Job.Count; k++) snapshot[(id - 1) * Job.Count + k] = rig.Pop.Skill(id, k); }
            rig.Days(150);
            long gained = rig.TotalSkill() - before;
            Assert.True(gained > 0, "在岗工人的技能应该涨");
            Assert.Equal(gained, rig.Edu.GainedBy(EducationModel.SourceWork));
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceTeach));
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceApprentice));
            Assert.Equal(0, rig.Edu.TeacherCount);
            Assert.Equal(0, rig.Edu.ApprenticeCount);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                for (int k = 0; k < Job.Count; k++) Assert.True(rig.Pop.Skill(id, k) >= snapshot[(id - 1) * Job.Count + k], "技能不会下降");
            }
        }

        [Fact]
        public void EveryDaysSkillGain_IsAccountedForBySourceAndPerson()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            long[] bySource = new long[4];
            for (int day = 0; day < 100; day++)
            {
                long before = rig.TotalSkill();
                rig.Base.Step(HealthRig.Calm);
                rig.Work.AdjustDay();
                long beforeStep = rig.TotalSkill();
                Assert.Equal(before, beforeStep);
                rig.Edu.StepDay();
                long delta = rig.TotalSkill() - beforeStep;
                long reported = 0;
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int gain = rig.Edu.LastGain(id);
                    reported += gain;
                    if (gain > 0)
                    {
                        Assert.InRange(rig.Edu.LastGainSource(id), 1, 3);
                        Assert.InRange(rig.Edu.LastGainSkill(id), 0, Job.Count - 1);
                        bySource[rig.Edu.LastGainSource(id)] += gain;
                    }
                    else Assert.Equal(0, rig.Edu.LastGainSource(id));
                }
                Assert.Equal(delta, reported);
            }
            // 每人一天里只记录最后一个来源，所以分来源的累计之和不小于按人记录的
            Assert.True(rig.Edu.GainedBy(1) + rig.Edu.GainedBy(2) + rig.Edu.GainedBy(3) >= bySource[1] + bySource[2] + bySource[3]);
            Assert.True(rig.Edu.GainedBy(1) + rig.Edu.GainedBy(2) + rig.Edu.GainedBy(3) > 0);
        }

        [Fact]
        public void Skills_StayBelowTheCap_AndGrowthStopsThere()
        {
            EduRig rig = EduRig.Create(5, p =>
            {
                Easy(p);
                p.SkillCap = 330;
                p.StudentMaxSkill = 320;
                p.WorkProgress = 400;
                p.TeachProgress = 400;
                p.ApprenticeProgress = 400;
                p.Threshold = 10;
            }, null);
            rig.Days(200);
            int top = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                for (int k = 0; k < Job.Count; k++) { if (rig.Pop.Skill(id, k) > top) top = rig.Pop.Skill(id, k); }
            }
            Assert.True(top <= 330, "技能不应超过上限（初始最高 300）: " + top);
            Assert.True(rig.Edu.GainedBy(EducationModel.SourceWork) > 0);
        }

        [Fact]
        public void MoreProgressPerDay_MeansAtLeastAsMuchGrowth_AndZeroProgressMeansNone()
        {
            long Gains(int work)
            {
                EduRig rig = EduRig.Create(5, p => { p.PolicyEnabled = 0; p.WorkProgress = work; }, null);
                rig.Days(100);
                return rig.Edu.GainedBy(EducationModel.SourceWork);
            }
            long none = Gains(0);
            long normal = Gains(12);
            long fast = Gains(24);
            Assert.Equal(0, none);
            Assert.True(normal > 0);
            Assert.True(fast >= normal);
        }

        [Fact]
        public void Interest_IsTheStrongestSkill_WithTiesSpreadByPersonId()
        {
            EduRig rig = EduRig.Create(5);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                int k = rig.Edu.Interest(id);
                Assert.InRange(k, 0, Job.Count - 1);
                for (int other = 0; other < Job.Count; other++) Assert.True(rig.Pop.Skill(id, k) >= rig.Pop.Skill(id, other));
                Assert.Equal(k, rig.Edu.Interest(id));
            }
        }

        // ---------- 政策 ----------

        [Fact]
        public void DisabledPolicy_StopsTeachingAndApprenticeship_ButNotWork()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyEnabled = 0; }, null);
            rig.Days(80);
            Assert.False(rig.Edu.Enabled);
            Assert.Equal(0, rig.Edu.TeacherDays);
            Assert.Equal(0, rig.Edu.LostCapacityPermille);
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceTeach));
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceApprentice));
            Assert.True(rig.Edu.GainedBy(EducationModel.SourceWork) > 0);
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                Assert.Equal(1000, rig.Edu.Capacity(id));
                Assert.Equal(EducationModel.TeacherDisabled, rig.Edu.TeacherReason(id));
            }
        }

        [Fact]
        public void PolicyChanges_TakeEffectTheNextDay_AndInvalidOnesAreRejected()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            rig.Days(40);
            Assert.True(rig.Edu.TeacherDays > 0, "测试前提：开着的时候应该有人授课");
            Assert.False(rig.Edu.SetPolicy(2, 400, 3, 150));
            Assert.False(rig.Edu.SetPolicy(1, 1001, 3, 150));
            Assert.False(rig.Edu.SetPolicy(1, 400, 0, 150));
            Assert.False(rig.Edu.SetPolicy(1, 400, 3, 1001));
            Assert.Equal(4, rig.Edu.Rejected);
            Assert.True(rig.Edu.SetPolicy(0, 400, 3, 150));
            rig.Day();
            Assert.Equal(0, rig.Edu.TeacherCount);
            Assert.Equal(0, rig.Edu.StudentCount);
            Assert.Equal(0, rig.Edu.ApprenticeCount);
            Assert.True(rig.Edu.SetPolicy(1, 400, 3, 1000));
            Assert.Equal(1000, rig.Edu.CapPermille);
            Assert.Equal(400, rig.Edu.Intensity);
            Assert.Equal(3, rig.Edu.Priority);
        }

        // ---------- 教师 ----------

        [Fact]
        public void Teaching_HappensAndRaisesStudentsSkills_WhenConditionsAreEasy()
        {
            for (ulong seed = 3; seed <= 7; seed += 2)
            {
                EduRig rig = EduRig.Create(seed, Easy, null);
                rig.Days(150);
                Assert.True(rig.Edu.TeacherDays > 0, "没有人授课: seed " + seed);
                Assert.True(rig.Edu.GainedBy(EducationModel.SourceTeach) > 0, "授课没有带来成长: seed " + seed);
            }
        }

        [Fact]
        public void Teachers_AreQualifiedWorkers_NeverTheLastWorkerOfAJob_AndWithinTheCap()
        {
            EduRig rig = EduRig.Create(5, p => { p.PolicyPriority = 2; p.PolicyCapPermille = 300; p.TeacherMinSkill = 100; p.MinGap = 20; }, null);
            int days = 0;
            int seen = 0;
            for (int day = 0; day < 150; day++)
            {
                rig.Day();
                days++;
                int workers = 0;
                int teachers = 0;
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    if (rig.Pop.JobOf(id) != Job.None && rig.Work.IsFit(id)) workers++;
                }
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int skill = rig.Edu.TeachingSkill(id);
                    if (skill == 0) { Assert.Equal(0, rig.Edu.TeachingShare(id)); continue; }
                    teachers++;
                    int job = rig.Pop.JobOf(id);
                    Assert.NotEqual(Job.None, job);
                    Assert.True(rig.Work.IsFit(id));
                    Assert.False(rig.Work.IsReserved(id));
                    Assert.True(rig.Work.Priority(job) >= rig.Edu.Priority, "优先级比教育更重要的岗位不该出教师");
                    Assert.True(rig.Pop.Skill(id, skill - 1) >= rig.Params.TeacherMinSkill);
                    Assert.True(rig.Pop.AgeDays(id) / 360 >= rig.Params.TeacherMinYears);
                    Assert.True(rig.Work.Filled(job) >= 2, "岗位里只剩一个人时不应抽调");
                    Assert.Equal(EducationModel.TeacherSelected, rig.Edu.TeacherReason(id));
                    Assert.Equal(rig.Edu.Intensity, rig.Edu.TeachingShare(id));
                }
                Assert.True(teachers <= (workers * rig.Edu.CapPermille + 999) / 1000, "授课人数超过上限");
                seen += teachers;
            }
            Assert.True(seen > 0, "测试前提：应该有人授课");
        }

        [Fact]
        public void ProtectedJobs_NeverProvideTeachers_AndTheReasonIsRecorded()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyPriority = 100; }, null);
            rig.Days(60);
            Assert.Equal(0, rig.Edu.TeacherDays);
            int protectedPeople = 0;
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                if (rig.Edu.TeacherReason(id) == EducationModel.TeacherPriorityProtected) protectedPeople++;
                Assert.Equal(0, rig.Edu.TeachingSkill(id));
            }
            Assert.True(protectedPeople > 0 || rig.Work.IdleWorkers >= rig.Pop.PersonCount);
        }

        [Fact]
        public void ZeroCapOrZeroIntensity_MeansNobodyTeaches()
        {
            foreach (int mode in new int[] { 0, 1 })
            {
                EduRig rig = EduRig.Create(5, p => { Easy(p); if (mode == 0) p.PolicyCapPermille = 0; else p.PolicyIntensity = 0; }, null);
                rig.Days(60);
                Assert.Equal(0, rig.Edu.TeacherDays);
                Assert.Equal(0, rig.Edu.TeacherCount);
            }
        }

        [Fact]
        public void Teaching_CostsRealProductiveCapacity_AndMoreIntensityCostsMore()
        {
            long Lost(int intensity, bool enabled)
            {
                EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyIntensity = intensity; p.PolicyEnabled = enabled ? 1 : 0; }, null);
                rig.Days(100);
                return rig.Edu.LostCapacityPermille;
            }
            Assert.Equal(0, Lost(800, false));
            long low = Lost(200, true);
            long high = Lost(800, true);
            Assert.True(low > 0, "授课必须有产能损失");
            Assert.True(high > low);
            EduRig check = EduRig.Create(5, p => { Easy(p); p.PolicyIntensity = 600; p.MentorPenaltyPermille = 0; }, null);
            for (int day = 0; day < 60; day++)
            {
                check.Day();
                for (int id = 1; id <= check.Pop.PersonCount; id++)
                {
                    Assert.Equal(1000 - check.Edu.TeachingShare(id), check.Edu.Capacity(id));
                    if (check.Edu.TeachingSkill(id) != 0) Assert.Equal(400, check.Edu.Capacity(id));
                }
            }
        }

        [Fact]
        public void MentoringCostsTheMentorCapacity_AndFullTimeTeachersLeaveTheCrew()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyIntensity = 1000; p.CrewMinPermille = 500; }, null);
            bool teacherSeen = false;
            for (int day = 0; day < 80; day++)
            {
                rig.Day();
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int expected = 1000 - rig.Edu.TeachingShare(id) - rig.Edu.MenteeCount(id) * rig.Params.MentorPenaltyPermille;
                    Assert.Equal(expected < 0 ? 0 : expected, rig.Edu.Capacity(id));
                    Assert.Equal(rig.Edu.Capacity(id) >= 500, rig.Edu.CanCrew(id));
                    if (rig.Edu.TeachingSkill(id) != 0) { teacherSeen = true; Assert.False(rig.Edu.CanCrew(id)); Assert.Equal(0, rig.Edu.Capacity(id)); }
                }
            }
            Assert.True(teacherSeen);
        }

        [Fact]
        public void WorkforceUtility_ChargesTheTeachingOpportunityCost()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            WorkforceModel plain = new WorkforceModel(S5Fixture.Workforce(), rig.Pop, rig.Base.Needs, rig.Base.Health, rig.Space, S51Fixture.Spatial().DistanceWeight);
            bool charged = false;
            for (int day = 0; day < 60; day++)
            {
                rig.Day();
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    for (int job = 1; job <= Job.Count; job++)
                    {
                        long cost = (long)rig.Params.CapacityWeight * (1000 - rig.Edu.Capacity(id)) / 1000;
                        Assert.Equal(plain.Utility(id, job) - cost, rig.Work.Utility(id, job));
                        if (cost > 0) charged = true;
                    }
                }
            }
            Assert.True(charged, "测试前提：应该出现过产能损失");
        }

        [Fact]
        public void Rotation_SpreadsTeachingAcrossSeveralWorkers()
        {
            EduRig rig = EduRig.Create(5, p =>
            {
                Easy(p);
                p.PolicyIntensity = 500;
                p.TeacherSkillWeight = 1;
                p.TeacherStaminaWeight = 0;
                p.TeacherHealthWeight = 0;
                p.TeacherDistanceWeight = 0;
                p.TeacherPriorityWeight = 0;
                p.TeacherLoadWeight = 20000;
            }, null);
            HashSet<int> everyone = new HashSet<int>();
            int widest = 0;
            for (int day = 0; day < 80; day++)
            {
                rig.Day();
                int today = 0;
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    if (rig.Edu.TeachingSkill(id) != 0) { today++; everyone.Add(id); }
                }
                if (today > widest) widest = today;
            }
            Assert.True(widest > 0);
            Assert.True(everyone.Count > widest, "授课应该轮换：出现过的教师比任何一天的教师都多 (" + everyone.Count + " vs " + widest + ")");
        }

        [Fact]
        public void TeacherChoice_FollowsDistanceAndPriorityWeights_AndRunnersUpScoreNoHigher()
        {
            EduRig near = EduRig.Create(5, p =>
            {
                Easy(p);
                p.TeacherSkillWeight = 0; p.TeacherStaminaWeight = 0; p.TeacherHealthWeight = 0; p.TeacherPriorityWeight = 0; p.TeacherLoadWeight = 0;
                p.TeacherDistanceWeight = 1000000;
            }, null);
            EduRig prio = EduRig.Create(5, p =>
            {
                Easy(p);
                p.TeacherSkillWeight = 0; p.TeacherStaminaWeight = 0; p.TeacherHealthWeight = 0; p.TeacherDistanceWeight = 0; p.TeacherLoadWeight = 0;
                p.TeacherPriorityWeight = 10000;
            }, null);
            int checkedNear = 0;
            int checkedPrio = 0;
            for (int day = 0; day < 60; day++)
            {
                near.Day();
                prio.Day();
                for (int i = 0; i < near.Edu.DecisionCount; i++)
                {
                    if (near.Edu.DecisionKind(i) != EducationModel.DecisionTeacher) continue;
                    int runner = near.Edu.DecisionRunnerUp(i);
                    Assert.True(near.Edu.DecisionScore(i) >= near.Edu.DecisionRunnerUpScore(i) || runner == 0);
                    if (runner == 0) continue;
                    int skill = near.Edu.DecisionSkill(i);
                    int mine = near.Space.Distance(near.Space.WorkplaceCell(near.Pop.JobOf(near.Edu.DecisionPerson(i))), near.Space.WorkplaceCell(skill + 1));
                    int theirs = near.Space.Distance(near.Space.WorkplaceCell(near.Pop.JobOf(runner)), near.Space.WorkplaceCell(skill + 1));
                    Assert.True(mine <= theirs, "距离权重主导时应选离授课地点近的人");
                    checkedNear++;
                }
                for (int i = 0; i < prio.Edu.DecisionCount; i++)
                {
                    if (prio.Edu.DecisionKind(i) != EducationModel.DecisionTeacher) continue;
                    int runner = prio.Edu.DecisionRunnerUp(i);
                    if (runner == 0) continue;
                    int mine = prio.Work.Priority(prio.Pop.JobOf(prio.Edu.DecisionPerson(i)));
                    int theirs = prio.Work.Priority(prio.Pop.JobOf(runner));
                    Assert.True(mine >= theirs, "优先级权重主导时应优先从不重要的岗位抽人");
                    checkedPrio++;
                }
            }
            Assert.True(checkedNear + checkedPrio > 0, "测试前提：应该出现过有候补的教师决定");
        }

        // ---------- 学生 ----------

        [Fact]
        public void Students_AreEligibleNearbyAndSeatedNearestFirst()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.SeatsPerTeacher = 1; p.StudentMinYears = 4; p.MaxLearnDistance = 200; }, null);
            int attendedDays = 0;
            int turnedAway = 0;
            for (int day = 0; day < 100; day++)
            {
                rig.Day();
                int[] taught = new int[Job.Count + 1];
                for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (rig.Edu.TeachingSkill(id) != 0) taught[rig.Edu.TeachingSkill(id)]++; }
                int[] seated = new int[Job.Count + 1];
                int[] farthestSeated = new int[Job.Count + 1];
                int[] nearestOut = new int[Job.Count + 1];
                for (int k = 0; k <= Job.Count; k++) nearestOut[k] = int.MaxValue;
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int home = rig.Space.HomeCell(rig.Pop.HouseholdOf(id));
                    int attending = rig.Edu.AttendingSkill(id);
                    if (attending != 0)
                    {
                        attendedDays++;
                        seated[attending]++;
                        Assert.Equal(Job.None, rig.Pop.JobOf(id));
                        Assert.False(rig.Work.IsReserved(id));
                        Assert.True(rig.Pop.AgeDays(id) / 360 >= rig.Params.StudentMinYears);
                        Assert.NotEqual(AgeBand.Elderly, rig.Base.Needs.Band(id));
                        Assert.Equal(attending, rig.Edu.TeachingSkill(rig.Edu.AttendingTeacher(id)));
                        Assert.Equal(attending - 1, rig.Edu.Interest(id));
                        int d = rig.Space.Distance(home, rig.Space.WorkplaceCell(attending));
                        Assert.True(d <= rig.Params.MaxLearnDistance);
                        if (d > farthestSeated[attending]) farthestSeated[attending] = d;
                    }
                    else if (rig.Edu.LearnerReason(id) == EducationModel.LearnerNoSeat)
                    {
                        turnedAway++;
                        int k = rig.Edu.Interest(id) + 1;
                        int d = rig.Space.Distance(home, rig.Space.WorkplaceCell(k));
                        if (d < nearestOut[k]) nearestOut[k] = d;
                    }
                }
                for (int k = 1; k <= Job.Count; k++)
                {
                    Assert.True(seated[k] <= taught[k] * rig.Params.SeatsPerTeacher, "座位不够却坐了更多人");
                    if (nearestOut[k] != int.MaxValue) Assert.True(farthestSeated[k] <= nearestOut[k], "没座位的人比有座位的人更近");
                }
            }
            Assert.True(attendedDays > 0, "测试前提：应该有学生听课");
        }

        [Fact]
        public void Students_TooFarFromTheClassroom_DoNotAttendOrApprentice()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.MaxLearnDistance = 0; }, null);
            rig.Days(80);
            Assert.Equal(0, rig.Edu.StudentCount);
            Assert.Equal(0, rig.Edu.ApprenticeCount);
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceTeach));
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceApprentice));
            bool recorded = false;
            for (int id = 1; id <= rig.Pop.PersonCount; id++) { if (rig.Edu.LearnerReason(id) == EducationModel.LearnerTooFar) recorded = true; }
            Assert.True(recorded);
        }

        // ---------- 学徒 ----------

        [Fact]
        public void Apprentices_WorkAlongsideMentorsInTheSameJob_AndLearnLessThanFromTeaching()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyCapPermille = 0; p.ApprenticeMinYears = 6; }, null);
            bool seen = false;
            for (int day = 0; day < 150; day++)
            {
                rig.Day();
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int mentor = rig.Edu.MentorOf(id);
                    if (mentor == 0) { Assert.Equal(0, rig.Edu.ApprenticeSkill(id)); continue; }
                    seen = true;
                    int skill = rig.Edu.ApprenticeSkill(id);
                    Assert.Equal(skill, rig.Pop.JobOf(mentor));
                    Assert.True(rig.Work.IsFit(mentor));
                    Assert.Equal(Job.None, rig.Pop.JobOf(id));
                    Assert.True(rig.Edu.MenteeCount(mentor) <= rig.Params.MentorSlots);
                    Assert.True(rig.Pop.Skill(mentor, skill - 1) - rig.Pop.Skill(id, skill - 1) >= rig.Params.MinGap);
                    Assert.Equal(skill - 1, rig.Edu.Interest(id));
                }
            }
            Assert.True(seen, "测试前提：应该出现过学徒");
            Assert.True(rig.Edu.GainedBy(EducationModel.SourceApprentice) > 0);
            Assert.Equal(0, rig.Edu.GainedBy(EducationModel.SourceTeach));
        }

        [Fact]
        public void LearningSources_AreIndependent()
        {
            EduRig noTeach = EduRig.Create(5, p => { Easy(p); p.TeachProgress = 0; }, null);
            EduRig noApprentice = EduRig.Create(5, p => { Easy(p); p.ApprenticeProgress = 0; }, null);
            noTeach.Days(150);
            noApprentice.Days(150);
            Assert.Equal(0, noTeach.Edu.GainedBy(EducationModel.SourceTeach));
            Assert.Equal(0, noApprentice.Edu.GainedBy(EducationModel.SourceApprentice));
            Assert.True(noTeach.Edu.GainedBy(EducationModel.SourceWork) > 0);
            Assert.True(noApprentice.Edu.GainedBy(EducationModel.SourceWork) > 0);
        }

        [Fact]
        public void ApprenticeOutput_IsReducedAndOnlyCountsWhileTheyWorkWithAMentor()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyCapPermille = 0; p.ApprenticeMinYears = 6; }, null);
            bool counted = false;
            for (int day = 0; day < 150; day++)
            {
                rig.Day();
                for (int job = 1; job <= Job.Count; job++)
                {
                    int expected = 0;
                    for (int id = 1; id <= rig.Pop.PersonCount; id++)
                    {
                        int mentor = rig.Edu.MentorOf(id);
                        if (mentor == 0 || rig.Edu.ApprenticeSkill(id) != job) continue;
                        if (rig.Work.IsHealthy(id) && rig.Pop.JobOf(mentor) == job && rig.Work.IsFit(mentor)) expected += rig.Params.ApprenticeEfficiencyPermille;
                    }
                    Assert.Equal(expected, rig.Edu.ApprenticeWorkPermille(job));
                    if (expected > 0) counted = true;
                }
            }
            Assert.True(counted);
            Assert.True(rig.Params.ApprenticeEfficiencyPermille < 1000);
        }

        [Fact]
        public void ExistingApprenticeships_AreKeptWhileTheyRemainValid()
        {
            EduRig rig = EduRig.Create(5, p => { Easy(p); p.PolicyCapPermille = 0; p.ApprenticeMinYears = 6; }, null);
            int[] previousMentor = new int[rig.Pop.PersonCount + 1];
            int[] previousSkill = new int[rig.Pop.PersonCount + 1];
            int kept = 0;
            for (int day = 0; day < 120; day++)
            {
                rig.Day();
                for (int id = 1; id <= rig.Pop.PersonCount; id++)
                {
                    int before = previousMentor[id];
                    int k = previousSkill[id] - 1;
                    if (before != 0)
                    {
                        // 关系的全部条件今天依然成立：师傅还在同一岗位且适合劳动、技能差够、学徒仍然没有岗位、身体能行、没被留作照料、离得近、目标没变
                        bool valid = rig.Pop.JobOf(before) == k + 1 && rig.Work.IsFit(before)
                            && rig.Pop.Skill(before, k) - rig.Pop.Skill(id, k) >= rig.Params.MinGap
                            && rig.Pop.JobOf(id) == Job.None && rig.Work.IsHealthy(id) && !rig.Work.IsReserved(id)
                            && rig.Base.Needs.Band(id) != AgeBand.Elderly && rig.Edu.Interest(id) == k
                            && rig.Pop.Skill(id, k) < rig.Params.StudentMaxSkill
                            && rig.Space.Distance(rig.Space.HomeCell(rig.Pop.HouseholdOf(id)), rig.Space.WorkplaceCell(k + 1)) <= rig.Params.MaxLearnDistance;
                        if (valid)
                        {
                            Assert.Equal(before, rig.Edu.MentorOf(id));
                            kept++;
                        }
                    }
                    previousMentor[id] = rig.Edu.MentorOf(id);
                    previousSkill[id] = rig.Edu.ApprenticeSkill(id);
                }
            }
            Assert.True(kept > 0, "师徒关系应当持续多天而不是每天重配");
        }

        // ---------- 诊断 ----------

        [Fact]
        public void Decisions_ExplainWhoTeachesWhoLearnsAndWhyOthersDidNot()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            int teachers = 0;
            int students = 0;
            for (int day = 0; day < 100; day++)
            {
                rig.Day();
                for (int i = 0; i < rig.Edu.DecisionCount; i++)
                {
                    int person = rig.Edu.DecisionPerson(i);
                    int skill = rig.Edu.DecisionSkill(i);
                    switch (rig.Edu.DecisionKind(i))
                    {
                        case EducationModel.DecisionTeacher:
                            teachers++;
                            Assert.Equal(skill + 1, rig.Edu.TeachingSkill(person));
                            Assert.Equal(EducationModel.TeacherSelected, rig.Edu.TeacherReason(person));
                            Assert.True(rig.Edu.DecisionExtra(i) >= 1, "教师决定要记下有多少学生要上课");
                            Assert.Equal(rig.Space.Distance(rig.Space.WorkplaceCell(rig.Pop.JobOf(person)), rig.Space.WorkplaceCell(skill + 1)), rig.Edu.DecisionDistance(i));
                            int runner = rig.Edu.DecisionRunnerUp(i);
                            if (runner != 0) Assert.NotEqual(EducationModel.TeacherNone, rig.Edu.TeacherReason(runner));
                            break;
                        case EducationModel.DecisionStudent:
                            students++;
                            Assert.Equal(skill + 1, rig.Edu.AttendingSkill(person));
                            Assert.Equal(rig.Edu.AttendingTeacher(person), rig.Edu.DecisionOther(i));
                            Assert.Equal(EducationModel.LearnerAttending, rig.Edu.LearnerReason(person));
                            break;
                        case EducationModel.DecisionStudentOut:
                            Assert.Equal(0, rig.Edu.AttendingSkill(person));
                            Assert.InRange(rig.Edu.DecisionExtra(i), EducationModel.LearnerNoTeacher, EducationModel.LearnerTooFar);
                            break;
                        case EducationModel.DecisionApprentice:
                            Assert.Equal(skill + 1, rig.Edu.ApprenticeSkill(person));
                            Assert.Equal(rig.Edu.MentorOf(person), rig.Edu.DecisionOther(i));
                            break;
                        case EducationModel.DecisionApprenticeOut:
                            Assert.Equal(0, rig.Edu.MentorOf(person));
                            Assert.True(rig.Edu.DecisionExtra(i) == EducationModel.LearnerNoMentor || rig.Edu.DecisionExtra(i) == EducationModel.LearnerTooFar);
                            break;
                        default:
                            Assert.Fail("未知的决定类型");
                            break;
                    }
                }
            }
            Assert.True(teachers > 0 && students > 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Edu.DecisionKind(rig.Edu.DecisionCount));
            Assert.Throws<ArgumentOutOfRangeException>(() => rig.Edu.Capacity(0));
        }

        // ---------- 确定性与存档 ----------

        [Fact]
        public void SameSeedSameDigest_DifferentSeedsDiffer()
        {
            EduRig a = EduRig.Create(5, Easy, null);
            EduRig b = EduRig.Create(5, Easy, null);
            EduRig c = EduRig.Create(6, Easy, null);
            for (int day = 0; day < 80; day++)
            {
                a.Day();
                b.Day();
                c.Day();
                Assert.Equal(a.Edu.Digest(), b.Edu.Digest());
            }
            Assert.NotEqual(a.Edu.Digest(), c.Edu.Digest());
            Assert.Equal(a.TotalSkill(), b.TotalSkill());
        }

        [Fact]
        public void SaveLoad_RoundTripsAllState_AndDerivedStateIsRebuilt()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            rig.Days(70);
            byte[] bytes = S6Fixture.Save(rig.Edu);
            EducationModel copy = new EducationModel(rig.Params, rig.Pop, rig.Base.Needs, rig.Work, rig.Space);
            S6Fixture.Load(copy, bytes);
            Assert.Equal(rig.Edu.Digest(), copy.Digest());
            Assert.Equal(bytes, S6Fixture.Save(copy));
            for (int id = 1; id <= rig.Pop.PersonCount; id++)
            {
                Assert.Equal(rig.Edu.Capacity(id), copy.Capacity(id));
                Assert.Equal(rig.Edu.MenteeCount(id), copy.MenteeCount(id));
            }
            for (int job = 1; job <= Job.Count; job++) Assert.Equal(rig.Edu.ApprenticeWorkPermille(job), copy.ApprenticeWorkPermille(job));
        }

        [Fact]
        public void CorruptedEducationData_IsRejected_AndTheModelIsLeftUntouched()
        {
            EduRig rig = EduRig.Create(5, Easy, null);
            byte[] good = S6Fixture.Save(rig.Edu);
            int header = 7 * 4 + 5 * 8;
            int person = header + 4 * Job.Count;   // 第 1 个人：teachSkill 位置
            int unit = rig.Params.Threshold * 1000;
            int[][] cases = new int[][]
            {
                new int[] { 0, 999 },                 // 人数与人口不一致
                new int[] { 4, 2 },                   // 是否开启
                new int[] { 8, 1001 },                // 授课强度
                new int[] { 12, 0 },                  // 教育优先级
                new int[] { 16, 1001 },               // 上限
                new int[] { 20, -1 },                 // 处理天数
                new int[] { header, unit },           // 技能进度不小于一点的门槛
                new int[] { person, 99 },             // 授课技能
                new int[] { person + 4, 5000 },       // 授课占用
                new int[] { person + 8, -1 },         // 授课负荷
                new int[] { person + 12, 1 },         // 师傅是自己
                new int[] { person + 16, 3 },         // 学徒技能与没有师傅不一致
                new int[] { person + 20, 99 }         // 听课技能
            };
            ulong before = rig.Edu.Digest();
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                int at = cases[i][0];
                int value = cases[i][1];
                bad[at] = (byte)value;
                bad[at + 1] = (byte)(value >> 8);
                bad[at + 2] = (byte)(value >> 16);
                bad[at + 3] = (byte)(value >> 24);
                Assert.Throws<InvalidDataException>(() => S6Fixture.Load(rig.Edu, bad));
                Assert.True(before == rig.Edu.Digest(), "第 " + i + " 个损坏用例拒绝后教育状态被改动");
            }
            byte[] truncated = new byte[good.Length - 3];
            Array.Copy(good, truncated, truncated.Length);
            Assert.ThrowsAny<Exception>(() => S6Fixture.Load(rig.Edu, truncated));
            Assert.True(before == rig.Edu.Digest());
        }
    }
}
