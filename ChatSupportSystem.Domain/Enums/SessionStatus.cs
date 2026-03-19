using System;

namespace ChatSupportSystem.Domain.Enums;

public enum SessionStatus
{
    Queued,
    Assigned,
    Active,
    Inactive,
    Refused
}