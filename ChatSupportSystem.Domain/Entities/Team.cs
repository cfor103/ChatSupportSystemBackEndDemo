using System;

namespace ChatSupportSystem.Domain.Entities;

public class Team
{
    public string Name { get; set; } = string.Empty;
    public List<Agent> Agents { get; set; } = new();
    public bool IsOverflow { get; set; }
}
