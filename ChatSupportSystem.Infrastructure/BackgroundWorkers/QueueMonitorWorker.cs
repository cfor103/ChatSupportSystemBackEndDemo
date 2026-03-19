using System;
using ChatSupportSystem.Application.Common;
using ChatSupportSystem.Domain.Enums;
using ChatSupportSystem.Application.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ChatSupportSystem.Infrastructure.BackgroundWorkers;

public class QueueMonitorWorker : BackgroundService
{
    private readonly InMemoryStore _store;
    private readonly ChatSettings _settings;

    public QueueMonitorWorker(InMemoryStore store, IOptions<ChatSettings> options)
    {
        _store = store;
        _settings = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.UtcNow;

            foreach (var session in _store.Sessions.Values)
            {
                if ((now - session.LastPollAt).TotalSeconds > _settings.PollTimeoutSeconds
                    && session.Status is SessionStatus.Queued or SessionStatus.Assigned or SessionStatus.Active)
                {
                    if (session.AssignedAgentId.HasValue)
                    {
                        var team = _store.GetTeamByName(session.TeamName);
                        var agent = team?.Agents.FirstOrDefault(a => a.Id == session.AssignedAgentId.Value);
                        if (agent is not null && agent.ActiveChats > 0)
                        {
                            agent.ActiveChats--;
                        }
                    }

                    session.Status = SessionStatus.Inactive;
                }
            } 

            await Task.Delay(_settings.PollingIntervalMs, stoppingToken);
        }
    }
}
