using System;
using ChatSupportSystem.Domain.Enums;

namespace ChatSupportSystem.Domain.Entities;

public class Agent
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public SeniorityLevel Seniority { get; set; }
    public int ActiveChats { get; set; }
    public AvailabilitySchedule AvailabilitySchedule { get; set; }

    public double SeniorityMultiplier =>
        Seniority switch
        {
            SeniorityLevel.Junior => 0.4,
            SeniorityLevel.Mid => 0.6,
            SeniorityLevel.Senior => 0.8,
            SeniorityLevel.TeamLead => 0.5,
            SeniorityLevel.Overflow => 0.4,
            _ => 0
        };

    public bool IsOnShift()
    {
        int hour = DateTime.UtcNow.Hour;

        if (Seniority == SeniorityLevel.Overflow)
        {
            // Overflow staff are callable during office hours only.
            return hour >= 5 && hour <= 20;
        }

        return AvailabilitySchedule switch
        {
            AvailabilitySchedule.Morning => hour >= 5 && hour <= 12,
            AvailabilitySchedule.Afternoon => hour >= 13 && hour <= 20,
            AvailabilitySchedule.Night => hour >= 21 || hour <= 4,
            _ => false
        };
    }
}
