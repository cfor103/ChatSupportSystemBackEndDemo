using System;
using ChatSupportSystem.Application;
using ChatSupportSystem.Application.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ChatSupportSystem.Infrastructure.BackgroundWorkers;

public class AssignmentWorker : BackgroundService
{
    private readonly IAssignmentService _assignmentService;
    private readonly ILogger<AssignmentWorker> _logger;

    public AssignmentWorker(
        IAssignmentService assignmentService,
        ILogger<AssignmentWorker> logger)
    {
        _assignmentService = assignmentService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Assignment worker started");

        while (!stoppingToken.IsCancellationRequested)
        {
            _assignmentService.AssignChats();

            await Task.Delay(1000, stoppingToken);
        }
    }
}
