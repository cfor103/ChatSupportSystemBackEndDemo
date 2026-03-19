using System;
using ChatSupportSystem.Domain.Entities;

namespace ChatSupportSystem.Application.Interfaces;

public interface ICapacityService
{
    int CalculateAgentCapacity(Agent agent);
    int CalculateTeamCapacity(Team team);
    int CalculateQueueLimit(Team team);
    int GetAvailableAgentCapacity(Agent agent);
    int GetAvailableTeamCapacity(Team team);
}
