using System;
using ChatSupportSystem.Application.Interfaces;
using ChatSupportSystem.Application.Storage;
using ChatSupportSystem.Domain.Entities;
using ChatSupportSystem.Domain.Enums;

namespace ChatSupportSystem.Application.Services;

public class AssignmentService : IAssignmentService
{
    private readonly IQueueService _queueService;
    private readonly ICapacityService _capacityService;
    private readonly InMemoryStore _store;

    public AssignmentService(
        IQueueService queueService,
        ICapacityService capacityService,
        InMemoryStore store)
    {
        _queueService = queueService;
        _capacityService = capacityService;
        _store = store;
    }

    public void AssignChats()
    {
        var pending = _queueService.GetPendingCount();
        for (var i = 0; i < pending; i++)
        {
            var session = _queueService.Dequeue();
            if (session is null)
            {
                return;
            }

            if (!_store.Sessions.TryGetValue(session.Id, out var currentSession))
            {
                continue;
            }

            if (currentSession.Status != SessionStatus.Queued)
            {
                continue;
            }

            var team = _store.GetTeamByName(currentSession.TeamName);
            if (team is null)
            {
                currentSession.Status = SessionStatus.Refused;
                continue;
            }

            var nextAgent = SelectBestAgent(team);
            if (nextAgent is null)
            {
                _queueService.Requeue(currentSession);
                continue;
            }

            currentSession.AssignedAgentId = nextAgent.Id;
            currentSession.Status = SessionStatus.Assigned;
            nextAgent.ActiveChats++;
        }
    }

    private Agent? SelectBestAgent(Team team)
    {
        return team.Agents
            .Where(agent => _capacityService.GetAvailableAgentCapacity(agent) > 0)
            .OrderBy(agent => GetPriority(agent.Seniority))
            .ThenBy(agent => GetLoadRatio(agent))
            .ThenBy(agent => agent.ActiveChats)
            .ThenBy(agent => agent.Name)
            .FirstOrDefault();
    }

    private double GetLoadRatio(Agent agent)
    {
        var capacity = _capacityService.CalculateAgentCapacity(agent);
        if (capacity <= 0)
        {
            return double.MaxValue;
        }

        return agent.ActiveChats / (double)capacity;
    }

    private static int GetPriority(SeniorityLevel seniority)
    {
        return seniority switch
        {
            SeniorityLevel.Junior => 1,
            SeniorityLevel.Overflow => 1,
            SeniorityLevel.Mid => 2,
            SeniorityLevel.Senior => 3,
            SeniorityLevel.TeamLead => 4,
            _ => 5
        };
    }
}
