using System;
using ChatSupportSystem.Application.Common;
using ChatSupportSystem.Application.Interfaces;
using ChatSupportSystem.Domain.Entities;
using Microsoft.Extensions.Options;


namespace ChatSupportSystem.Application.Services;

public class CapacityService : ICapacityService
{
    private readonly ChatSettings _settings;

    public CapacityService(IOptions<ChatSettings> options)
    {
        _settings = options.Value;
    }

    public int CalculateAgentCapacity(Agent agent)
    {
        if (!agent.IsOnShift())
            return 0;

        double multiplier = agent.SeniorityMultiplier;

        return (int)Math.Floor(_settings.MaxConcurrency * multiplier);
    }

    public int CalculateTeamCapacity(Team team)
    {
        return team.Agents.Sum(agent => CalculateAgentCapacity(agent));
    }

    public int CalculateQueueLimit(Team team)
    {
        var teamCapacity = CalculateTeamCapacity(team);

        return (int)Math.Floor(teamCapacity * _settings.QueueMultiplier);
    }

    public int GetAvailableAgentCapacity(Agent agent)
    {
        var max = CalculateAgentCapacity(agent);
        return Math.Max(0, max - agent.ActiveChats);
    }

    public int GetAvailableTeamCapacity(Team team)
    {
        return team.Agents.Sum(GetAvailableAgentCapacity);
    }
}
