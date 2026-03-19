using ChatSupportSystem.Domain.Entities;
using ChatSupportSystem.Domain.Enums;
using ChatSupportSystem.Application.Utils;
using System;
using System.Collections.Concurrent;

namespace ChatSupportSystem.Application.Storage;

public class InMemoryStore
{
    public ConcurrentDictionary<Guid, ChatSession> Sessions { get; } = new();
    public List<Team> Teams { get; } = HelperCode.GetListOfAvailableTeams();

    public bool IsOfficeHours()
    {
        var hour = DateTime.UtcNow.Hour;
        return hour >= 5 && hour <= 20;
    }

    public List<Team> GetActiveBaseTeams()
    {
        return Teams
            .Where(team => !team.IsOverflow && team.Agents.Any(agent => agent.IsOnShift()))
            .ToList();
    }

    public Team? GetOverflowTeam()
    {
        return Teams.FirstOrDefault(team => team.IsOverflow);
    }

    public Team? GetTeamByName(string teamName)
    {
        return Teams.FirstOrDefault(team =>
            string.Equals(team.Name, teamName, StringComparison.OrdinalIgnoreCase));
    }

    public List<Team>? GetAvailableTeam()
    { 
        var activeTeams = GetActiveBaseTeams();

        if (activeTeams.Count > 0 && IsOfficeHours())
        {
            var overflowTeam = GetOverflowTeam();
            if (overflowTeam != null)
            {
                activeTeams.Add(overflowTeam);
            }
        }

        return activeTeams;
    } 
}
