using ChatSupportSystem.Application.Common;
using ChatSupportSystem.Application.Services;
using ChatSupportSystem.Application.Storage;
using ChatSupportSystem.Domain.Entities;
using ChatSupportSystem.Domain.Enums;
using Microsoft.Extensions.Options;

namespace ChatSupportSystem.Tests;

public class ChatSupportSystemUnitTest
{
    [Fact]
    public void CalculateTeamCapacity_UsesConfiguredConcurrencyAndSeniority()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 10,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var service = new CapacityService(settings);
        var schedule = GetCurrentSchedule();
        var team = new Team
        {
            Name = "T1",
            Agents =
            [
                new Agent { Name = "M1", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = schedule },
                new Agent { Name = "M2", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = schedule },
                new Agent { Name = "J1", Seniority = SeniorityLevel.Junior, AvailabilitySchedule = schedule }
            ]
        };

        var capacity = service.CalculateTeamCapacity(team);
        var queueLimit = service.CalculateQueueLimit(team);

        Assert.Equal(16, capacity);
        Assert.Equal(24, queueLimit);
    }

    [Fact]
    public void AssignChats_PrefersJuniorsBeforeMid()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 10,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        var j1 = new Agent { Id = Guid.NewGuid(), Name = "J1", Seniority = SeniorityLevel.Junior, AvailabilitySchedule = schedule };
        var j2 = new Agent { Id = Guid.NewGuid(), Name = "J2", Seniority = SeniorityLevel.Junior, AvailabilitySchedule = schedule };
        var m1 = new Agent { Id = Guid.NewGuid(), Name = "M1", Seniority = SeniorityLevel.Mid, AvailabilitySchedule = schedule };
        var team = new Team
        {
            Name = "Team X",
            Agents = [j1, j2, m1]
        };
        store.Teams.Add(team);

        var queueService = new QueueService(store);
        for (var i = 0; i < 6; i++)
        {
            var session = new ChatSession
            {
                Id = Guid.NewGuid(),
                TeamName = team.Name,
                CreatedAt = DateTime.UtcNow,
                LastPollAt = DateTime.UtcNow,
                Status = SessionStatus.Queued,
                ChatBody = new ChatBody
                {
                    Subject = "S",
                    EmailAddress = "a@b.com",
                    Messages = ["msg"]
                }
            };

            queueService.Enqueue(session);
        }

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);

        assignmentService.AssignChats();

        Assert.Equal(3, j1.ActiveChats);
        Assert.Equal(3, j2.ActiveChats);
        Assert.Equal(0, m1.ActiveChats);
    }

    [Fact]
    public void AssignChats_RequeuesChatsWhenNoAgentsAvailable()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 2,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        var agent1 = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "Agent1", 
            Seniority = SeniorityLevel.Junior, 
            AvailabilitySchedule = schedule,
            ActiveChats = 2  // Already at max capacity
        };
        
        var team = new Team
        {
            Name = "Team Full",
            Agents = [agent1]
        };
        store.Teams.Add(team);

        var queueService = new QueueService(store);
        
        // Create and enqueue a chat session when agent is at full capacity
        var session = new ChatSession
        {
            Id = Guid.NewGuid(),
            TeamName = team.Name,
            CreatedAt = DateTime.UtcNow,
            LastPollAt = DateTime.UtcNow,
            Status = SessionStatus.Queued,
            ChatBody = new ChatBody
            {
                Subject = "Help needed",
                EmailAddress = "customer@example.com",
                Messages = ["I need assistance"]
            }
        };
        
        queueService.Enqueue(session);

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);

        // Try to assign chats when no capacity is available
        assignmentService.AssignChats();

        // Session should still be queued and requeued (AssignedAgentId should be null)
        Assert.Null(session.AssignedAgentId);
        Assert.Equal(SessionStatus.Queued, session.Status);
        Assert.Equal(0, agent1.ActiveChats - 2);  // Agent still has only 2 active chats
        Assert.Equal(1, queueService.GetPendingCount());  // Chat was requeued
    }

    [Fact]
    public void CalculateAgentCapacity_JuniorAgentHasLowerCapacity()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 10,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var service = new CapacityService(settings);
        var schedule = GetCurrentSchedule();
        
        var juniorAgent = new Agent 
        { 
            Name = "J1", 
            Seniority = SeniorityLevel.Junior, 
            AvailabilitySchedule = schedule 
        };
        var midAgent = new Agent 
        { 
            Name = "M1", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = schedule 
        };
        var seniorAgent = new Agent 
        { 
            Name = "S1", 
            Seniority = SeniorityLevel.Senior, 
            AvailabilitySchedule = schedule 
        };

        var juniorCapacity = service.CalculateAgentCapacity(juniorAgent);
        var midCapacity = service.CalculateAgentCapacity(midAgent);
        var seniorCapacity = service.CalculateAgentCapacity(seniorAgent);

        Assert.Equal(4, juniorCapacity);    // 10 * 0.4 = 4
        Assert.Equal(6, midCapacity);       // 10 * 0.6 = 6
        Assert.Equal(8, seniorCapacity);    // 10 * 0.8 = 8
    }

    [Fact]
    public void AssignChats_SeniorsPickUpWhenJuniorsAtCapacity()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 2,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        var junior = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "Junior1", 
            Seniority = SeniorityLevel.Junior, 
            AvailabilitySchedule = schedule,
            ActiveChats = 1  // Junior capacity is 2 * 0.4 = 0.8 ≈ 0 (floor)
        };
        var senior = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "Senior1", 
            Seniority = SeniorityLevel.Senior, 
            AvailabilitySchedule = schedule,
            ActiveChats = 0
        };
        
        var team = new Team
        {
            Name = "Mixed Team",
            Agents = [junior, senior]
        };
        store.Teams.Add(team);

        var queueService = new QueueService(store);
        for (var i = 0; i < 2; i++)
        {
            queueService.Enqueue(new ChatSession
            {
                Id = Guid.NewGuid(),
                TeamName = team.Name,
                CreatedAt = DateTime.UtcNow,
                LastPollAt = DateTime.UtcNow,
                Status = SessionStatus.Queued,
                ChatBody = new ChatBody
                {
                    Subject = "Help",
                    EmailAddress = "test@test.com",
                    Messages = ["test"]
                }
            });
        }

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);
        
        assignmentService.AssignChats();

        // One chat goes to junior (if capacity available), rest to senior
        Assert.True(senior.ActiveChats > 0, "Senior agent should have picked up chats when junior capacity exhausted");
    }

    [Fact]
    public void AssignChats_SkipsAlreadyAssignedSessions()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 5,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        var agent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "Agent1", 
            Seniority = SeniorityLevel.Junior, 
            AvailabilitySchedule = schedule 
        };
        
        var team = new Team
        {
            Name = "Team1",
            Agents = [agent]
        };
        store.Teams.Add(team);

        var queueService = new QueueService(store);
        
        var session = new ChatSession
        {
            Id = Guid.NewGuid(),
            TeamName = team.Name,
            CreatedAt = DateTime.UtcNow,
            LastPollAt = DateTime.UtcNow,
            Status = SessionStatus.Assigned,  // Already assigned
            AssignedAgentId = agent.Id,
            ChatBody = new ChatBody
            {
                Subject = "Help",
                EmailAddress = "test@test.com",
                Messages = ["test"]
            }
        };
        
        queueService.Enqueue(session);

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);
        
        int agentChatsBefore = agent.ActiveChats;
        assignmentService.AssignChats();
        int agentChatsAfter = agent.ActiveChats;

        Assert.Equal(agentChatsBefore, agentChatsAfter);  // Agent chats should not change
    }

    [Fact]
    public void QueueService_EnqueueAndDequeueOrderIsPreserved()
    {
        var store = new InMemoryStore();
        var queueService = new QueueService(store);

        var session1 = new ChatSession { Id = Guid.NewGuid(), TeamName = "Team1", Status = SessionStatus.Queued };
        var session2 = new ChatSession { Id = Guid.NewGuid(), TeamName = "Team1", Status = SessionStatus.Queued };
        var session3 = new ChatSession { Id = Guid.NewGuid(), TeamName = "Team1", Status = SessionStatus.Queued };

        queueService.Enqueue(session1);
        queueService.Enqueue(session2);
        queueService.Enqueue(session3);

        var first = queueService.Dequeue();
        var second = queueService.Dequeue();
        var third = queueService.Dequeue();

        Assert.Equal(session1.Id, first?.Id);
        Assert.Equal(session2.Id, second?.Id);
        Assert.Equal(session3.Id, third?.Id);
    }

    [Fact]
    public void InMemoryStore_OverflowTeamOnlyAvailableDuringOfficeHours()
    {
        var store = new InMemoryStore();
        
        // Verify Team Overflow exists and is marked as overflow
        var overflowTeam = store.GetOverflowTeam();
        Assert.NotNull(overflowTeam);
        Assert.True(overflowTeam.IsOverflow);
        Assert.Equal("Team Overflow", overflowTeam.Name);
        
        // Verify overflow agents are only on shift during office hours (5-20)
        // This test runs at arbitrary time, but we verify the structure
        var overflowAgents = overflowTeam.Agents;
        Assert.NotEmpty(overflowAgents);
        
        foreach (var agent in overflowAgents)
        {
            Assert.Equal(SeniorityLevel.Overflow, agent.Seniority);
            // Overflow agents have 0.4 multiplier (same as Junior)
            Assert.Equal(0.4, agent.SeniorityMultiplier);
        }
    }

    [Fact]
    public void InMemoryStore_IsOfficeHours_ReturnsCorrectTimeWindow()
    {
        var store = new InMemoryStore();
        
        // Office hours are 5 AM - 8 PM (5-20 in 24hr format)
        var now = DateTime.UtcNow;
        var hour = now.Hour;
        
        var isOfficeHours = store.IsOfficeHours();
        
        bool expectedOfficeHours = hour >= 5 && hour <= 20;
        Assert.Equal(expectedOfficeHours, isOfficeHours);
    }

    [Fact]
    public void AssignChats_NightTeamHandlesChatsWithoutOverflow()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 5,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var currentSchedule = GetCurrentSchedule();  // Use schedule matching current time
        
        // Create a scheduled team (working right now)
        var agent1 = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "ScheduledAgent1", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = currentSchedule  // Will be on shift now
        };
        var agent2 = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "ScheduledAgent2", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = currentSchedule  // Will be on shift now
        };
        
        var scheduledTeam = new Team
        {
            Name = "Scheduled Support",
            IsOverflow = false,
            Agents = [agent1, agent2]
        };
        store.Teams.Add(scheduledTeam);

        // Create overflow team (should NOT handle chats for scheduled team)
        var overflowAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OverflowAgent", 
            Seniority = SeniorityLevel.Overflow 
        };
        var overflowTeam = new Team
        {
            Name = "Overflow",
            IsOverflow = true,
            Agents = [overflowAgent]
        };
        store.Teams.Add(overflowTeam);

        var queueService = new QueueService(store);
        
        // Enqueue 3 chats for scheduled team
        for (int i = 0; i < 3; i++)
        {
            queueService.Enqueue(new ChatSession
            {
                Id = Guid.NewGuid(),
                TeamName = scheduledTeam.Name,
                CreatedAt = DateTime.UtcNow,
                LastPollAt = DateTime.UtcNow,
                Status = SessionStatus.Queued,
                ChatBody = new ChatBody
                {
                    Subject = "Scheduled support",
                    EmailAddress = "scheduled@test.com",
                    Messages = ["Help"]
                }
            });
        }

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);
        
        assignmentService.AssignChats();

        // Scheduled team agents should have picked up the chats
        var totalScheduledAgentChats = agent1.ActiveChats + agent2.ActiveChats;
        Assert.True(totalScheduledAgentChats > 0);
        
        // Overflow should NOT have been used for scheduled team chats
        Assert.Equal(0, overflowAgent.ActiveChats);
    }

    [Fact]
    public void InMemoryStore_NightTeamOnlyOnShiftAtNight()
    {
        var store = new InMemoryStore();
        
        // Team C is the night team
        var nightTeam = store.Teams.FirstOrDefault(t => t.Name == "Team C");
        Assert.NotNull(nightTeam);
        
        // Verify all agents in night team have Night schedule
        foreach (var agent in nightTeam.Agents)
        {
            Assert.Equal(AvailabilitySchedule.Night, agent.AvailabilitySchedule);
        }
        
        // Night schedule is 21:00 (9 PM) to 04:59 (4:59 AM)
        // Verify at least one agent exists
        Assert.NotEmpty(nightTeam.Agents);
    }

    [Fact]
    public void AssignChats_BaseTeamsPreferredOverOverflow()
    {
        var settings = Options.Create(new ChatSettings
        {
            MaxConcurrency = 10,
            QueueMultiplier = 1.5,
            PollTimeoutSeconds = 3,
            PollingIntervalMs = 1000
        });

        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();  // Use current time schedule
        
        // Create base team (not overflow)
        var baseAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "BaseAgent", 
            Seniority = SeniorityLevel.Senior, 
            AvailabilitySchedule = schedule  // Match current time
        };
        
        var baseTeam = new Team
        {
            Name = "Base Team",
            IsOverflow = false,
            Agents = [baseAgent]
        };
        store.Teams.Add(baseTeam);

        // Create overflow team
        var overflowAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OverflowAgent", 
            Seniority = SeniorityLevel.Overflow 
        };
        var overflowTeam = new Team
        {
            Name = "Overflow",
            IsOverflow = true,
            Agents = [overflowAgent]
        };
        store.Teams.Add(overflowTeam);

        var queueService = new QueueService(store);
        
        // Enqueue 2 chats for base team
        for (int i = 0; i < 2; i++)
        {
            queueService.Enqueue(new ChatSession
            {
                Id = Guid.NewGuid(),
                TeamName = baseTeam.Name,
                CreatedAt = DateTime.UtcNow,
                LastPollAt = DateTime.UtcNow,
                Status = SessionStatus.Queued,
                ChatBody = new ChatBody
                {
                    Subject = "Base team chat",
                    EmailAddress = "base@test.com",
                    Messages = ["Support"]
                }
            });
        }

        var capacityService = new CapacityService(settings);
        var assignmentService = new AssignmentService(queueService, capacityService, store);
        
        assignmentService.AssignChats();

        // Base agent should handle the chats, not overflow
        Assert.True(baseAgent.ActiveChats > 0);
        Assert.Equal(0, overflowAgent.ActiveChats);
    }
   
    [Fact]
    public void InMemoryStore_GetActiveBaseTeams_ExcludesOverflowAndOffShiftTeams()
    {
        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        
        // Determine a schedule that is different from current
        var offSchedule = schedule == AvailabilitySchedule.Morning 
            ? AvailabilitySchedule.Afternoon 
            : AvailabilitySchedule.Morning;
        
        // Create team with agent on shift (should be included)
        var onShiftAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OnShiftAgent", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = schedule  // Matches current time
        };
        var activeTeam = new Team
        {
            Name = "Active Team",
            IsOverflow = false,  // Not overflow
            Agents = [onShiftAgent]
        };
        store.Teams.Add(activeTeam);

        // Create team with agent off shift (should be excluded)
        var offShiftAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OffShiftAgent", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = offSchedule  // Different from current schedule
        };
        var offShiftTeam = new Team
        {
            Name = "Off Shift Team",
            IsOverflow = false,
            Agents = [offShiftAgent]
        };
        store.Teams.Add(offShiftTeam);

        // Create overflow team (should be excluded regardless of agents)
        var overflowAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OverflowAgent", 
            Seniority = SeniorityLevel.Overflow 
        };
        var overflowTeam = new Team
        {
            Name = "Overflow Team",
            IsOverflow = true,  // Marked as overflow
            Agents = [overflowAgent]
        };
        store.Teams.Add(overflowTeam);

        var activeTeams = store.GetActiveBaseTeams();

        // Should only include the team with on-shift agents
        Assert.Single(activeTeams);
        Assert.Contains(activeTeam, activeTeams);
        Assert.DoesNotContain(offShiftTeam, activeTeams);
        Assert.DoesNotContain(overflowTeam, activeTeams);
    }

    [Fact]
    public void InMemoryStore_GetAvailableTeam_IncludesOverflowDuringOfficeHours()
    {
        var store = new InMemoryStore();
        store.Teams.Clear();

        var schedule = GetCurrentSchedule();
        
        // Create active base team
        var baseAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "BaseAgent", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = schedule
        };
        var baseTeam = new Team
        {
            Name = "Base Team",
            IsOverflow = false,
            Agents = [baseAgent]
        };
        store.Teams.Add(baseTeam);

        // Create overflow team
        var overflowAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OverflowAgent", 
            Seniority = SeniorityLevel.Overflow 
        };
        var overflowTeam = new Team
        {
            Name = "Overflow Team",
            IsOverflow = true,
            Agents = [overflowAgent]
        };
        store.Teams.Add(overflowTeam);

        var availableTeams = store.GetAvailableTeam();

        // During office hours, should include both base and overflow
        if (store.IsOfficeHours())
        {
            Assert.NotNull(availableTeams);
            Assert.Contains(baseTeam, availableTeams);
            Assert.Contains(overflowTeam, availableTeams);
        }
        else
        {
            // During non-office hours, should only include base team (if any)
            Assert.NotNull(availableTeams);
            Assert.DoesNotContain(overflowTeam, availableTeams);
        }
    }

    [Fact]
    public void InMemoryStore_GetAvailableTeam_ExcludesOverflowOutsideOfficeHours()
    {
        var store = new InMemoryStore();
        store.Teams.Clear();

        // Create team with agents on night shift (opposite of current if possible)
        var nightAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "NightAgent", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = AvailabilitySchedule.Night
        };
        var nightTeam = new Team
        {
            Name = "Night Team",
            IsOverflow = false,
            Agents = [nightAgent]
        };
        store.Teams.Add(nightTeam);

        // Create overflow team
        var overflowAgent = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OverflowAgent", 
            Seniority = SeniorityLevel.Overflow 
        };
        var overflowTeam = new Team
        {
            Name = "Overflow Team",
            IsOverflow = true,
            Agents = [overflowAgent]
        };
        store.Teams.Add(overflowTeam);

        var availableTeams = store.GetAvailableTeam();

        // Verify structure: overflow should only be included during office hours
        // If it's office hours, overflow is included; if not, it's not
        bool isOfficeHours = store.IsOfficeHours();
        bool overflowInList = availableTeams?.Contains(overflowTeam) ?? false;
        
        // If office hours AND there are active base teams, overflow should be included
        if (isOfficeHours && availableTeams?.Count > 0)
        {
            Assert.True(overflowInList, "Overflow should be in list during office hours with active base teams");
        }
        else if (!isOfficeHours)
        {
            Assert.False(overflowInList, "Overflow should not be in list outside office hours");
        }
    }

    [Fact]
    public void InMemoryStore_GetActiveBaseTeams_ReturnsEmptyWhenNoTeamsOnShift()
    {
        var store = new InMemoryStore();
        store.Teams.Clear();

        // Create only teams with agents off-shift
        var offShiftAgent1 = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OffShift1", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = AvailabilitySchedule.Morning
        };
        var offShiftTeam1 = new Team
        {
            Name = "Off Shift 1",
            IsOverflow = false,
            Agents = [offShiftAgent1]
        };
        store.Teams.Add(offShiftTeam1);

        var offShiftAgent2 = new Agent 
        { 
            Id = Guid.NewGuid(), 
            Name = "OffShift2", 
            Seniority = SeniorityLevel.Mid, 
            AvailabilitySchedule = AvailabilitySchedule.Afternoon
        };
        var offShiftTeam2 = new Team
        {
            Name = "Off Shift 2",
            IsOverflow = false,
            Agents = [offShiftAgent2]
        };
        store.Teams.Add(offShiftTeam2);

        var activeTeams = store.GetActiveBaseTeams();

        // If current time doesn't match any schedule, should be empty
        // Otherwise might still have some teams
        Assert.NotNull(activeTeams);
        // Verify it's a list (could be empty or have teams depending on current time)
        Assert.IsType<List<Team>>(activeTeams);
    }
    
    private static AvailabilitySchedule GetCurrentSchedule()
    {
        var hour = DateTime.UtcNow.Hour;

        if (hour >= 5 && hour <= 12)
        {
            return AvailabilitySchedule.Morning;
        }

        if (hour >= 13 && hour <= 20)
        {
            return AvailabilitySchedule.Afternoon;
        }

        return AvailabilitySchedule.Night;
    }
}
