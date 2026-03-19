using System;

namespace ChatSupportSystem.Application.Common;

public class ChatSettings
{
    public int MaxConcurrency { get; set; }
    public double QueueMultiplier { get; set; }
    public int PollTimeoutSeconds { get; set; }
    public int PollingIntervalMs { get; set; }
}
