using ChatSupportSystem.Domain.Entities;
using ChatSupportSystem.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChatSupportSystem.Application.Utils
{
    public static class HelperCode
    { 
        public static List<Team> GetListOfAvailableTeams()
        {
            return new List<Team>()
                {
                    new Team()
                    {
                        Name = "Team A",
                        IsOverflow = false,
                        Agents = new List<Agent>
                        {
                            new Agent {Id=Guid.NewGuid(), Name = "Alice", Seniority = SeniorityLevel.TeamLead, AvailabilitySchedule = AvailabilitySchedule.Morning   },
                            new Agent {Id=Guid.NewGuid(), Name = "Bob", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = AvailabilitySchedule.Morning   },
                            new Agent {Id=Guid.NewGuid(), Name = "Charlie", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = AvailabilitySchedule.Morning    },
                            new Agent {Id=Guid.NewGuid(), Name = "David", Seniority = SeniorityLevel.Junior, AvailabilitySchedule = AvailabilitySchedule.Morning    }
                        }
                    },
                    new Team()
                    {
                        Name = "Team B",
                        IsOverflow = false,
                        Agents = new List<Agent>
                        {
                            new Agent { Id=Guid.NewGuid(),Name = "Eve",   Seniority = SeniorityLevel.Senior, AvailabilitySchedule = AvailabilitySchedule.Afternoon  },
                            new Agent { Id=Guid.NewGuid(),Name = "Frank", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = AvailabilitySchedule.Afternoon  },
                            new Agent { Id=Guid.NewGuid(),Name = "Grace", Seniority = SeniorityLevel.Junior, AvailabilitySchedule = AvailabilitySchedule.Afternoon  },
                            new Agent { Id=Guid.NewGuid(),Name = "Hank",  Seniority = SeniorityLevel.Junior, AvailabilitySchedule = AvailabilitySchedule.Afternoon  }
                        }
                    },
                    new Team()
                    {
                        Name = "Team C",
                        IsOverflow = false,
                        Agents = new List<Agent>
                        {
                            new Agent { Id=Guid.NewGuid(),Name = "Ivy", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = AvailabilitySchedule.Night },
                            new Agent { Id=Guid.NewGuid(),Name = "Jack",Seniority = SeniorityLevel.Mid, AvailabilitySchedule = AvailabilitySchedule.Night }
                        }
                    },
                    new Team()
                    {
                        Name = "Team Overflow",
                        IsOverflow = true,
                        Agents = new List<Agent>
                        {
                            new Agent {Id=Guid.NewGuid(),Name = "Junior1", Seniority = SeniorityLevel.Overflow },
                            new Agent {Id=Guid.NewGuid(),Name = "Junior2", Seniority = SeniorityLevel.Overflow },
                            new Agent {Id=Guid.NewGuid(),Name = "Junior3", Seniority = SeniorityLevel.Overflow },
                            new Agent {Id=Guid.NewGuid(),Name = "Junior4", Seniority = SeniorityLevel.Overflow },
                            new Agent {Id=Guid.NewGuid(),Name = "Junior5", Seniority = SeniorityLevel.Overflow },
                            new Agent {Id=Guid.NewGuid(),Name = "Junior6", Seniority = SeniorityLevel.Overflow }
                        }
                    }
                };
        } 
    }
}
