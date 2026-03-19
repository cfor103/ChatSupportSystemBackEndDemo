using System;
using ChatSupportSystem.Domain.Enums;

namespace ChatSupportSystem.Domain.Entities;

public class ChatSession
{
    public Guid Id { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime LastPollAt { get; set; }
    public SessionStatus Status { get; set; }
    public Guid? AssignedAgentId { get; set; }
    public ChatBody? ChatBody { get; set; }
}
