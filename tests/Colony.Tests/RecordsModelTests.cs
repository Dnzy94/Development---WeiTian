using System;
using System.Collections.Generic;
using System.IO;
using Colony.Core.Health;
using Colony.Core.Kernel;
using Colony.Core.Records;
using Xunit;

namespace Colony.Tests
{
    /// <summary>记录模型（不经 Simulation）：事件由人口、健康与环境的真实状态变化产生；记忆、家户故事、因果链都与事件记录自洽。</summary>
    public class RecordsModelTests
    {
        private static RecordsParams WithCaps(int memoryCap, int storyCap)
        {
            RecordsParams p = RecordsFixture.Params();
            p.MemoryCap = memoryCap;
            p.StoryCap = storyCap;
            return p;
        }

        private static long[] SeverityVector(RecordsRig rig)
        {
            int people = rig.Base.Pop.PersonCount;
            long[] v = new long[people * RecordsModel.DiseaseCount];
            for (int person = 1; person <= people; person++)
            {
                for (int d = 0; d < RecordsModel.DiseaseCount; d++) v[(person - 1) * RecordsModel.DiseaseCount + d] = rig.Base.Health.Severity(person, d);
            }
            return v;
        }

        private static List<int> EventsOnDay(EventLog log, int day, int type)
        {
            List<int> ids = new List<int>();
            for (int id = 1; id <= log.Count; id++)
            {
                if (log.DayOf(id) == day && log.TypeOf(id) == type) ids.Add(id);
            }
            return ids;
        }

        [Fact]
        public void OnsetAndRecoveryEvents_AppearExactlyWhenTheHealthStateChanges_InAscendingPersonOrder()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            int people = rig.Base.Pop.PersonCount;
            long[] previous = SeverityVector(rig);
            int onsets = 0;
            int recoveries = 0;
            for (int day = 1; day <= 120; day++)
            {
                rig.Step(RecordsRig.Calm());
                long[] now = SeverityVector(rig);
                int globalDay = 360 + day - 1;
                List<int> expectedOnsetPersons = new List<int>();
                List<int> expectedRecoveryPersons = new List<int>();
                for (int person = 1; person <= people; person++)
                {
                    for (int d = 0; d < RecordsModel.DiseaseCount; d++)
                    {
                        int slot = (person - 1) * RecordsModel.DiseaseCount + d;
                        if (previous[slot] == 0 && now[slot] > 0) expectedOnsetPersons.Add(person);
                        if (previous[slot] > 0 && now[slot] == 0) expectedRecoveryPersons.Add(person);
                    }
                }
                List<int> onsetIds = EventsOnDay(rig.Records.Log, globalDay, EventType.IllnessOnset);
                List<int> recoveryIds = EventsOnDay(rig.Records.Log, globalDay, EventType.Recovery);
                Assert.Equal(expectedOnsetPersons.Count, onsetIds.Count);
                Assert.Equal(expectedRecoveryPersons.Count, recoveryIds.Count);
                for (int i = 0; i < onsetIds.Count; i++)
                {
                    Assert.Equal(1, rig.Records.Log.ParticipantCount(onsetIds[i]));
                    Assert.Equal(expectedOnsetPersons[i], rig.Records.Log.ParticipantAt(onsetIds[i], 0));
                    Assert.Equal(rig.Base.Pop.HouseholdOf(expectedOnsetPersons[i]), rig.Records.Log.LocationOf(onsetIds[i]));
                }
                for (int i = 0; i < recoveryIds.Count; i++)
                {
                    Assert.Equal(expectedRecoveryPersons[i], rig.Records.Log.ParticipantAt(recoveryIds[i], 0));
                    int parent = rig.Records.Log.ParentOf(recoveryIds[i]);
                    Assert.True(parent > 0 && rig.Records.Log.TypeOf(parent) == EventType.IllnessOnset);
                    Assert.Equal(expectedRecoveryPersons[i], rig.Records.Log.ParticipantAt(parent, 0));
                    Assert.True(rig.Records.Log.DayOf(parent) < globalDay);
                }
                onsets += onsetIds.Count;
                recoveries += recoveryIds.Count;
                previous = now;
            }
            Assert.True(onsets > 0 && recoveries > 0, "测试前提：Harsh 世界在 120 天里应同时出现发病与痊愈");
            Assert.Equal(120, rig.Records.ProcessedDays);
        }

        [Fact]
        public void OpenOnsetTracking_MatchesTheHealthStateEveryDay()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            int people = rig.Base.Pop.PersonCount;
            for (int day = 1; day <= 60; day++)
            {
                rig.Step(RecordsRig.Calm());
                for (int person = 1; person <= people; person++)
                {
                    for (int d = 0; d < RecordsModel.DiseaseCount; d++)
                    {
                        int open = rig.Records.OpenOnset(person, d);
                        Assert.Equal(rig.Base.Health.Severity(person, d) > 0, open != 0);
                        if (open > 0)
                        {
                            Assert.Equal(EventType.IllnessOnset, rig.Records.Log.TypeOf(open));
                            Assert.True(rig.Records.Log.HasParticipant(open, person));
                        }
                    }
                }
            }
        }

        [Fact]
        public void Flood_IsRecordedOncePerFlood_AtTheThreshold_AndEveryoneRemembersItFirsthand()
        {
            RecordsParams p = RecordsFixture.Params();
            p.FloodSeverityCells = 10;
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.NoRisk(), p);
            int people = rig.Base.Pop.PersonCount;
            rig.Step(RecordsRig.Flood(9));
            Assert.Equal(0, rig.Records.Log.Count);
            Assert.Equal(0, rig.Records.OpenFlood);
            rig.Step(RecordsRig.Flood(10));
            Assert.Equal(1, rig.Records.Log.Count);
            int flood = rig.Records.OpenFlood;
            Assert.Equal(1, flood);
            Assert.Equal(EventType.Flood, rig.Records.Log.TypeOf(1));
            Assert.Equal(360 + 1, rig.Records.Log.DayOf(1));
            Assert.Equal(0, rig.Records.Log.ParentOf(1));
            Assert.Equal(0, rig.Records.Log.ParticipantCount(1));
            Assert.Equal(0, rig.Records.Log.LocationOf(1));
            Assert.Equal(10 * 1000 / RecordsRig.GridCells, rig.Records.Log.SeverityOf(1));
            rig.Step(RecordsRig.Flood(300));
            rig.Step(RecordsRig.Flood(10));
            Assert.Equal(1, rig.Records.Log.Count);
            rig.Step(RecordsRig.Flood(9));
            Assert.Equal(0, rig.Records.OpenFlood);
            rig.Step(RecordsRig.Flood(RecordsRig.GridCells));
            Assert.Equal(2, rig.Records.Log.Count);
            Assert.Equal(1000, rig.Records.Log.SeverityOf(2));
            for (int person = 1; person <= people; person++)
            {
                Assert.Equal(2, rig.Records.Memory.Count(person));
                Assert.Equal(1, rig.Records.Memory.EventAt(person, 0));
                Assert.Equal(MemorySource.Firsthand, rig.Records.Memory.SourceAt(person, 0));
                int conf = rig.Records.Memory.ConfidenceAt(person, 0);
                Assert.True(conf >= p.FirsthandConfMin && conf <= p.FirsthandConfMax);
                Assert.Equal(p.EmotionPermille[EventType.Flood], rig.Records.Memory.EmotionAt(person, 0));
                Assert.Equal(0, rig.Records.Memory.LocationAt(person, 0));
            }
        }

        [Fact]
        public void IntestinalIllnessDuringAFlood_IsLinkedToTheFlood_AndRecoveryToTheIllness()
        {
            HealthParams health = HealthFixture.NoRisk();
            health.IntestinalFloodRisk10k = 10000;
            RecordsParams p = RecordsFixture.Params();
            p.FloodSeverityCells = 5;
            RecordsRig rig = RecordsRig.Create(13UL, health, p);
            int people = rig.Base.Pop.PersonCount;
            rig.Step(RecordsRig.Flood(50));
            Assert.Equal(1, rig.Records.OpenFlood);
            int sick = 0;
            for (int person = 1; person <= people; person++)
            {
                if (rig.Base.Health.Severity(person, HealthModel.Intestinal) == 0) continue;
                sick++;
                int onset = rig.Records.OpenOnset(person, HealthModel.Intestinal);
                Assert.True(onset > 1);
                Assert.Equal(1, rig.Records.Log.ParentOf(onset));
            }
            Assert.True(sick > 0, "测试前提：洪水当天应有人患肠道病");
            for (int day = 0; day < 400 && rig.Base.Health.SickCount > 0; day++) rig.Step(RecordsRig.Calm());
            Assert.Equal(0, rig.Base.Health.SickCount);
            Chronicle chronicle = rig.Records.Chronicle;
            int[] buffer = new int[400];
            int recoveries = chronicle.Query(0, 100000, EventType.Recovery, buffer);
            Assert.Equal(sick, recoveries);
            for (int i = 0; i < recoveries; i++)
            {
                Assert.Equal(2, chronicle.Depth(buffer[i]));
                Assert.Equal(1, chronicle.Root(buffer[i]));
            }
            Assert.Equal(sick, chronicle.Children(1, new int[400]));
        }

        [Fact]
        public void OnlyIntestinalIllness_InsideAFlood_GetsAFloodParent()
        {
            HealthParams health = HealthFixture.NoRisk();
            health.RespiratoryBaseRisk10k = 10000;
            RecordsParams p = RecordsFixture.Params();
            p.FloodSeverityCells = 5;
            RecordsRig rig = RecordsRig.Create(13UL, health, p);
            rig.Step(RecordsRig.Flood(50));
            int found = 0;
            for (int person = 1; person <= rig.Base.Pop.PersonCount; person++)
            {
                int onset = rig.Records.OpenOnset(person, HealthModel.Respiratory);
                if (onset <= 0) continue;
                found++;
                Assert.Equal(0, rig.Records.Log.ParentOf(onset));
            }
            Assert.True(found > 0, "测试前提：应有人患呼吸道病");
        }

        [Fact]
        public void MemoryProvenance_FirsthandForParticipants_HeardOnlyThroughKinOrFriends_ValuesFollowTheParameters()
        {
            RecordsParams p = RecordsFixture.Params();
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), p);
            for (int day = 1; day <= 40; day++) rig.Step(day % 10 == 5 ? RecordsRig.Flood(200) : RecordsRig.Calm());
            EventLog log = rig.Records.Log;
            MemoryModel memory = rig.Records.Memory;
            int firsthand = 0;
            int heard = 0;
            int[] buffer = new int[64];
            for (int person = 1; person <= rig.Base.Pop.PersonCount; person++)
            {
                for (int k = 0; k < memory.Count(person); k++)
                {
                    int ev = memory.EventAt(person, k);
                    int type = log.TypeOf(ev);
                    int source = memory.SourceAt(person, k);
                    int conf = memory.ConfidenceAt(person, k);
                    if (source == MemorySource.Firsthand)
                    {
                        firsthand++;
                        Assert.True(type == EventType.Flood || log.HasParticipant(ev, person));
                        Assert.True(conf >= p.FirsthandConfMin && conf <= p.FirsthandConfMax);
                        Assert.Equal(p.EmotionPermille[type], memory.EmotionAt(person, k));
                        Assert.Equal(p.LossPermille[type] * log.SeverityOf(ev) / 1000, memory.LossAt(person, k));
                    }
                    else
                    {
                        Assert.Equal(MemorySource.Heard, source);
                        heard++;
                        Assert.Equal(EventType.IllnessOnset, type);
                        Assert.False(log.HasParticipant(ev, person));
                        Assert.True(conf >= p.HeardConfMin && conf <= p.HeardConfMax);
                        Assert.Equal(p.EmotionPermille[type] * p.HeardEmotionPermille / 1000, memory.EmotionAt(person, k));
                        Assert.Equal(0, memory.LossAt(person, k));
                        int teller = log.ParticipantAt(ev, 0);
                        bool related = false;
                        int n = rig.Records.Relations.Related(teller, RelationKind.Housemate, buffer);
                        for (int i = 0; i < n && i < buffer.Length; i++) if (buffer[i] == person) related = true;
                        n = rig.Records.Relations.Related(teller, RelationKind.Friend, buffer);
                        for (int i = 0; i < n && i < buffer.Length; i++) if (buffer[i] == person) related = true;
                        Assert.True(related, "听说的记忆必须来自亲属或朋友");
                    }
                    Assert.Equal(log.LocationOf(ev), memory.LocationAt(person, k));
                }
            }
            Assert.True(firsthand > 0 && heard > 0, "测试前提：应同时有亲历与听说的记忆");
        }

        [Fact]
        public void MemoryCap_HoldsOverALongRun_AndEveryReferenceStaysValid()
        {
            RecordsParams p = WithCaps(3, 2);
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), p);
            for (int day = 1; day <= 150; day++) rig.Step(day % 12 == 3 ? RecordsRig.Flood(100) : RecordsRig.Calm());
            Assert.True(rig.Records.Log.Count > 20, "测试前提：事件应足够多以触发替换");
            int full = 0;
            for (int person = 1; person <= rig.Base.Pop.PersonCount; person++)
            {
                int count = rig.Records.Memory.Count(person);
                Assert.True(count <= 3);
                if (count == 3) full++;
                for (int k = 0; k < count; k++)
                {
                    Assert.True(rig.Records.Log.Exists(rig.Records.Memory.EventAt(person, k)));
                    if (k > 0) Assert.True(rig.Records.Memory.EventAt(person, k - 1) < rig.Records.Memory.EventAt(person, k));
                }
            }
            Assert.True(full > 0, "测试前提：应有人的记忆已满");
            for (int h = 1; h <= rig.Base.Pop.HouseholdCount; h++) Assert.True(rig.Records.Stories.Count(h) <= 2);
        }

        [Fact]
        public void HouseholdStories_MatchTheMembersMemories_WhenNothingHasBeenEvicted()
        {
            RecordsParams p = WithCaps(RecordsParams.MaxMemoryCap, RecordsParams.MaxStoryCap);
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), p);
            for (int day = 1; day <= 30; day++) rig.Step(day == 7 ? RecordsRig.Flood(120) : RecordsRig.Calm());
            int checkedHouseholds = 0;
            int checkedStories = 0;
            for (int h = 1; h <= rig.Base.Pop.HouseholdCount; h++)
            {
                if (rig.Records.Stories.Count(h) >= RecordsParams.MaxStoryCap) continue;
                bool bounded = false;
                for (int i = 0; i < rig.Base.Pop.HouseholdMemberCount(h); i++)
                {
                    if (rig.Records.Memory.Count(rig.Base.Pop.HouseholdMemberAt(h, i)) >= RecordsParams.MaxMemoryCap) bounded = true;
                }
                if (bounded) continue;
                checkedHouseholds++;
                int memberRows = 0;
                for (int i = 0; i < rig.Base.Pop.HouseholdMemberCount(h); i++) memberRows += rig.Records.Memory.Count(rig.Base.Pop.HouseholdMemberAt(h, i));
                int storyMemberships = 0;
                for (int s = 0; s < rig.Records.Stories.Count(h); s++)
                {
                    int ev = rig.Records.Stories.EventAt(h, s);
                    int fh = 0;
                    int hd = 0;
                    int tr = 0;
                    int best = 0;
                    for (int i = 0; i < rig.Base.Pop.HouseholdMemberCount(h); i++)
                    {
                        int person = rig.Base.Pop.HouseholdMemberAt(h, i);
                        int at = rig.Records.Memory.Find(person, ev);
                        if (at < 0) continue;
                        int source = rig.Records.Memory.SourceAt(person, at);
                        if (source == MemorySource.Firsthand) fh++;
                        else if (source == MemorySource.Heard) hd++;
                        else tr++;
                        int salience = MemoryModel.Salience(rig.Records.Memory.EmotionAt(person, at), rig.Records.Memory.LossAt(person, at));
                        if (salience > best) best = salience;
                    }
                    Assert.Equal(fh, rig.Records.Stories.FirsthandAt(h, s));
                    Assert.Equal(hd, rig.Records.Stories.HeardAt(h, s));
                    Assert.Equal(tr, rig.Records.Stories.TraditionAt(h, s));
                    Assert.Equal(best, rig.Records.Stories.WeightAt(h, s));
                    int first = rig.Records.Stories.FirstPersonAt(h, s);
                    Assert.Equal(h, rig.Base.Pop.HouseholdOf(first));
                    Assert.True(rig.Records.Memory.Find(first, ev) >= 0);
                    storyMemberships += fh + hd + tr;
                }
                Assert.Equal(memberRows, storyMemberships);
                checkedStories += rig.Records.Stories.Count(h);
            }
            Assert.True(checkedHouseholds > 0 && checkedStories > 0, "测试前提：应有家户故事可核对");
        }

        [Fact]
        public void StoriesSurviveTheEvictionOfPersonalMemories()
        {
            RecordsParams p = WithCaps(1, RecordsParams.MaxStoryCap);
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.NoRisk(), p);
            rig.Step(RecordsRig.Flood(100));
            rig.Step(RecordsRig.Calm());
            rig.Step(RecordsRig.Flood(0));
            int person = 1;
            int household = rig.Base.Pop.HouseholdOf(person);
            Assert.Equal(1, rig.Records.Memory.Count(person));
            Assert.Equal(1, rig.Records.Stories.Count(household));
            int flood = rig.Records.Stories.EventAt(household, 0);
            Assert.Equal(EventType.Flood, rig.Records.Log.TypeOf(flood));
            int result = rig.Records.ApplyCommand(361, person, 2, RelationKind.Grievance, 900, flood);
            Assert.Equal(1, result);
            Assert.Equal(1, rig.Records.Memory.Count(person));
            Assert.True(rig.Records.Memory.Find(person, 2) >= 0);
            Assert.True(rig.Records.Memory.Find(person, flood) < 0, "上限为 1 时，更突出的新记忆应挤掉洪水的记忆");
            Assert.True(rig.Records.Stories.Find(household, flood) >= 0, "个人记忆被挤掉后，家户故事仍保留这件事");
            Assert.True(rig.Records.Stories.Find(household, 2) >= 0);
        }

        [Fact]
        public void Tradition_NothingCreatesItAutomatically()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 60; day++) rig.Step(day % 20 == 5 ? RecordsRig.Flood(200) : RecordsRig.Calm());
            Assert.True(rig.Records.Memory.TotalCount() > 0);
            for (int person = 1; person <= rig.Base.Pop.PersonCount; person++)
            {
                for (int k = 0; k < rig.Records.Memory.Count(person); k++) Assert.NotEqual(MemorySource.Tradition, rig.Records.Memory.SourceAt(person, k));
            }
            for (int h = 1; h <= rig.Base.Pop.HouseholdCount; h++)
            {
                for (int k = 0; k < rig.Records.Stories.Count(h); k++) Assert.Equal(0, rig.Records.Stories.TraditionAt(h, k));
            }
        }

        [Fact]
        public void Tradition_ExplicitInsertIsDeterministic_AndNeverOverridesADirectMemory()
        {
            RecordsParams p = RecordsFixture.Params();
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.NoRisk(), p);
            rig.Step(RecordsRig.Calm());
            Assert.Equal(1, rig.Records.ApplyCommand(360, 1, 2, RelationKind.Grievance, 800, 0));
            int ev = rig.Records.Log.Count;
            int outsider = rig.Base.Pop.PersonCount;
            Assert.True(outsider > 2);
            Assert.True(rig.Records.Memory.Find(outsider, ev) < 0);
            Assert.Equal(MemoryModel.Inserted, rig.Records.AddTradition(outsider, ev));
            int at = rig.Records.Memory.Find(outsider, ev);
            Assert.Equal(MemorySource.Tradition, rig.Records.Memory.SourceAt(outsider, at));
            int conf = rig.Records.Memory.ConfidenceAt(outsider, at);
            Assert.True(conf >= p.TraditionConfMin && conf <= p.TraditionConfMax);
            Assert.Equal(p.EmotionPermille[EventType.Grievance] * p.HeardEmotionPermille / 1000, rig.Records.Memory.EmotionAt(outsider, at));
            Assert.Equal(0, rig.Records.Memory.LossAt(outsider, at));
            Assert.Equal(rig.Records.Log.LocationOf(ev), rig.Records.Memory.LocationAt(outsider, at));
            int household = rig.Base.Pop.HouseholdOf(outsider);
            int story = rig.Records.Stories.Find(household, ev);
            Assert.True(story >= 0);
            Assert.Equal(1, rig.Records.Stories.TraditionAt(household, story));
            Assert.Equal(MemoryModel.Unchanged, rig.Records.AddTradition(outsider, ev));
            Assert.Equal(MemoryModel.Unchanged, rig.Records.AddTradition(1, ev));
            Assert.Equal(MemorySource.Firsthand, rig.Records.Memory.SourceAt(1, rig.Records.Memory.Find(1, ev)));
            Assert.Throws<ArgumentException>(() => rig.Records.AddTradition(outsider, rig.Records.Log.Count + 1));
        }

        [Fact]
        public void Commands_GrievanceCreatesAnEventWithParticipantsParentAndMemories()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.NoRisk(), RecordsFixture.Params());
            RecordsParams p = RecordsFixture.Params();
            rig.Step(RecordsRig.Flood(100));
            int flood = rig.Records.OpenFlood;
            Assert.Equal(1, flood);
            int a = 3;
            int b = rig.Base.Pop.PersonCount - 2;
            Assert.Equal(1, rig.Records.ApplyCommand(360, a, b, RelationKind.Grievance, 640, flood));
            int id = rig.Records.Log.Count;
            Assert.Equal(EventType.Grievance, rig.Records.Log.TypeOf(id));
            Assert.Equal(flood, rig.Records.Log.ParentOf(id));
            Assert.Equal(640, rig.Records.Log.SeverityOf(id));
            Assert.Equal(2, rig.Records.Log.ParticipantCount(id));
            Assert.Equal(a, rig.Records.Log.ParticipantAt(id, 0));
            Assert.Equal(b, rig.Records.Log.ParticipantAt(id, 1));
            Assert.Equal(rig.Base.Pop.HouseholdOf(a), rig.Records.Log.LocationOf(id));
            Assert.Equal(640, rig.Records.Relations.Strength(a, b, RelationKind.Grievance));
            Assert.Equal(0, rig.Records.Relations.Strength(b, a, RelationKind.Grievance));
            for (int k = 0; k < 2; k++)
            {
                int person = k == 0 ? a : b;
                int at = rig.Records.Memory.Find(person, id);
                Assert.True(at >= 0);
                Assert.Equal(MemorySource.Firsthand, rig.Records.Memory.SourceAt(person, at));
                Assert.Equal(p.EmotionPermille[EventType.Grievance], rig.Records.Memory.EmotionAt(person, at));
                Assert.Equal(p.LossPermille[EventType.Grievance] * 640 / 1000, rig.Records.Memory.LossAt(person, at));
            }
            int eventsBefore = rig.Records.Log.Count;
            Assert.Equal(0, rig.Records.ApplyCommand(360, a, b, RelationKind.Grievance, 640, 0));
            Assert.Equal(eventsBefore, rig.Records.Log.Count);
            Assert.Equal(1, rig.Records.ApplyCommand(360, a, b, RelationKind.Grievance, 0, 0));
            Assert.Equal(eventsBefore, rig.Records.Log.Count);
            Assert.Equal(1, rig.Records.ApplyCommand(360, a, b, RelationKind.Friend, 1000, 0));
            Assert.Equal(eventsBefore, rig.Records.Log.Count);
        }

        [Fact]
        public void Commands_InvalidOnesAreRejectedAndCounted_WithoutChangingState()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.NoRisk(), RecordsFixture.Params());
            rig.Step(RecordsRig.Calm());
            ulong before = rig.Records.Digest();
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 1, RelationKind.Grievance, 100, 0));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 2, RelationKind.Grievance, 100, 1));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 2, RelationKind.Friend, 100, 1));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 2, 9, 100, 0));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 2, RelationKind.Friend, 2000, 0));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 0, 2, RelationKind.Friend, 100, 0));
            Assert.Equal(-1, rig.Records.ApplyCommand(360, 1, 2, RelationKind.Friend, 100, -1));
            Assert.Equal(7, rig.Records.RejectedCommands);
            Assert.Equal(0, rig.Records.Log.Count);
            ulong after = rig.Records.Digest();
            Assert.NotEqual(before, after);
            rig.Records.ApplyCommand(360, 1, 1, RelationKind.Grievance, 100, 0);
            Assert.Equal(8, rig.Records.RejectedCommands);
        }

        [Fact]
        public void SameSeedSameRecords_DifferentSeedDifferentRecords()
        {
            RecordsRig a = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            RecordsRig b = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            RecordsRig c = RecordsRig.Create(14UL, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 60; day++)
            {
                HealthDayEnv env = day % 15 == 4 ? RecordsRig.Flood(80) : RecordsRig.Calm();
                a.Step(env);
                b.Step(env);
                c.Step(env);
            }
            Assert.Equal(a.Records.Digest(), b.Records.Digest());
            Assert.Equal(RecordsFixture.SerializeModel(a.Records, a.Base.Health), RecordsFixture.SerializeModel(b.Records, b.Base.Health));
            Assert.NotEqual(a.Records.Digest(), c.Records.Digest());
            Assert.True(a.Records.Log.Count > 0);
        }

        [Fact]
        public void Persistence_RoundTripIsByteIdentical_AndContinuesIdentically()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 50; day++) rig.Step(day % 20 == 6 ? RecordsRig.Flood(90) : RecordsRig.Calm());
            rig.Records.ApplyCommand(409, 2, 9, RelationKind.Grievance, 300, 0);
            byte[] bytes = RecordsFixture.SerializeModel(rig.Records, rig.Base.Health);

            RecordsModel restored = new RecordsModel(13UL, RecordsFixture.Params(), rig.Base.Pop);
            RecordsFixture.DeserializeModel(restored, rig.Base.Health, bytes);
            Assert.Equal(rig.Records.Digest(), restored.Digest());
            Assert.Equal(bytes, RecordsFixture.SerializeModel(restored, rig.Base.Health));
            Assert.Equal(rig.Records.Log.Count, restored.Log.Count);
            Assert.Equal(rig.Records.Relations.Count, restored.Relations.Count);
            Assert.Equal(rig.Records.Memory.TotalCount(), restored.Memory.TotalCount());
            Assert.Equal(rig.Records.Stories.TotalCount(), restored.Stories.TotalCount());
            Assert.Equal(rig.Records.RejectedCommands, restored.RejectedCommands);
            Assert.Equal(rig.Records.ProcessedDays, restored.ProcessedDays);
        }

        [Fact]
        public void CorruptedData_IsRejectedTransactionally_NothingIsHalfReplaced()
        {
            RecordsRig rig = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 50; day++) rig.Step(RecordsRig.Calm());
            Assert.True(rig.Records.Log.Count > 0, "测试前提：应已有事件");
            byte[] good = RecordsFixture.SerializeModel(rig.Records, rig.Base.Health);
            int people = rig.Base.Pop.PersonCount;
            int logStart = 12 + 4 * people * RecordsModel.DiseaseCount;
            int[][] cases = new int[][]
            {
                new int[] { 0, 99999999 },
                new int[] { 0, -5 },
                new int[] { 4, -1 },
                new int[] { 8, -1 },
                new int[] { 12, 99999999 },
                new int[] { 12, -2 },
                new int[] { logStart + 12 + 4, 9 },
                new int[] { logStart + 12 + 28, 3 }
            };
            for (int i = 0; i < cases.Length; i++)
            {
                byte[] bad = (byte[])good.Clone();
                int offset = cases[i][0];
                int value = cases[i][1];
                bad[offset] = (byte)value;
                bad[offset + 1] = (byte)(value >> 8);
                bad[offset + 2] = (byte)(value >> 16);
                bad[offset + 3] = (byte)(value >> 24);
                RecordsRig target = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
                for (int day = 1; day <= 50; day++) target.Step(RecordsRig.Calm());
                ulong before = target.Records.Digest();
                Assert.Throws<InvalidDataException>(() => RecordsFixture.DeserializeModel(target.Records, target.Base.Health, bad));
                Assert.True(before == target.Records.Digest(), "第 " + i + " 个损坏用例拒绝后记录模型被改动");
            }
        }

        [Fact]
        public void LoadingRecordsThatDisagreeWithTheHealthState_IsRejected()
        {
            RecordsRig source = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 50; day++) source.Step(RecordsRig.Calm());
            bool anyOpen = false;
            for (int person = 1; person <= source.Base.Pop.PersonCount; person++)
            {
                for (int d = 0; d < RecordsModel.DiseaseCount; d++) if (source.Records.OpenOnset(person, d) != 0) anyOpen = true;
            }
            Assert.True(anyOpen, "测试前提：第 50 天应有人在病中");
            byte[] bytes = RecordsFixture.SerializeModel(source.Records, source.Base.Health);

            RecordsRig healthyWorld = RecordsRig.Create(13UL, HealthFixture.Harsh(), RecordsFixture.Params());
            ulong before = healthyWorld.Records.Digest();
            Assert.Throws<InvalidDataException>(() => RecordsFixture.DeserializeModel(healthyWorld.Records, healthyWorld.Base.Health, bytes));
            Assert.Equal(before, healthyWorld.Records.Digest());
        }

        [Fact]
        public void LoadingRecordsFromAnotherSeed_IsRejected()
        {
            Colony.Core.Population.PopulationParams pop = PopulationFixture.Params();
            pop.CountMin = 40;
            pop.CountMax = 40;
            RecordsRig source = RecordsRig.Create(13UL, pop, HealthFixture.Harsh(), RecordsFixture.Params());
            for (int day = 1; day <= 40; day++) source.Step(RecordsRig.Calm());
            Assert.True(source.Records.Log.Count > 0, "测试前提：应已有事件");
            byte[] bytes = RecordsFixture.SerializeModel(source.Records, source.Base.Health);
            RecordsRig other = RecordsRig.Create(14UL, pop, HealthFixture.Harsh(), RecordsFixture.Params());
            ulong before = other.Records.Digest();
            Assert.Throws<InvalidDataException>(() => RecordsFixture.DeserializeModel(other.Records, null, bytes));
            Assert.Equal(before, other.Records.Digest());
        }
    }
}
