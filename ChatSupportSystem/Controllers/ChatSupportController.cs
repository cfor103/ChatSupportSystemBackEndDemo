using ChatSupportSystem.Application.Interfaces;
using ChatSupportSystem.Domain.Entities;
using ChatSupportSystem.Domain.Enums;
using ChatSupportSystem.Application.Storage;
using ChatSupportSystem.Model;
using Microsoft.AspNetCore.Mvc;

namespace ChatSupportSystem.Controllers
{
    [Route("api/[controller]/[action]")]
    [ApiController]
    public class ChatSupportController : ControllerBase
    {
        private readonly IQueueService _queueService;
        private readonly ICapacityService _capacityService;
        private readonly InMemoryStore _memoryStore;

        public ChatSupportController(
            IQueueService queueService,
            ICapacityService capacityService,
            IAssignmentService assignmentService,
            InMemoryStore memoryStore)
        {
            _queueService = queueService;
            _capacityService = capacityService;
            _memoryStore = memoryStore;
        }

        [HttpGet]
        public IActionResult Status()
        {
            return Ok("Chat support system is running");
        }

        [HttpGet]
        public IActionResult AvailableTeams()
        {
            return Ok(_memoryStore.Teams);
        }

        [HttpPost]
        public IActionResult StartChat([FromBody] ChatRequest request)
        {
            var selectedTeam = SelectQueueTeam();
            if (selectedTeam is null)
            {
                return Ok(new
                {
                    status = "REFUSED",
                    reason = "Queue capacity reached"
                });
            }

            var sessionId = Guid.NewGuid();
            var now = DateTime.UtcNow;

            var session = new ChatSession
            {
                Id = sessionId,
                TeamName = selectedTeam.Name,
                ChatBody = new ChatBody
                {
                    Subject = request.Subject,
                    EmailAddress = request.EmailAddress,
                    Messages = new List<string> { request.Message }
                },
                CreatedAt = now,
                LastPollAt = now,
                Status = SessionStatus.Queued
            };

            _queueService.Enqueue(session);

            return Ok(new
            {
                status = "OK",
                sessionId,
                team = selectedTeam.Name,
                pollEveryMs = 1000
            });
        }

        [HttpPost]
        public IActionResult Poll([FromQuery] Guid sessionId)
        {
            if (!_memoryStore.Sessions.TryGetValue(sessionId, out var session))
            {
                return NotFound(new
                {
                    status = "NOT_FOUND"
                });
            }

            session.LastPollAt = DateTime.UtcNow;

            return Ok(new
            {
                status = session.Status.ToString().ToUpperInvariant(),
                assignedAgentId = session.AssignedAgentId
            });
        }

        [HttpGet]
        public IActionResult Session([FromQuery] Guid sessionId)
        {
            if (!_memoryStore.Sessions.TryGetValue(sessionId, out var session))
            {
                return NotFound();
            }

            return Ok(session);
        }

        private Team? SelectQueueTeam()
        {
            var activeTeams = _memoryStore.GetActiveBaseTeams();

            var baseCandidate = activeTeams
                .Where(team => GetQueuedCount(team.Name) < _capacityService.CalculateQueueLimit(team))
                .OrderBy(team => (double)GetQueuedCount(team.Name) /
                    Math.Max(1, _capacityService.CalculateQueueLimit(team)))
                .ThenBy(team => team.Name)
                .FirstOrDefault();

            if (baseCandidate is not null)
            {
                return baseCandidate;
            }

            if (!_memoryStore.IsOfficeHours())
            {
                return null;
            }

            var overflowTeam = _memoryStore.GetOverflowTeam();
            if (overflowTeam is null)
            {
                return null;
            }

            var overflowQueueLimit = _capacityService.CalculateQueueLimit(overflowTeam);
            if (GetQueuedCount(overflowTeam.Name) >= overflowQueueLimit)
            {
                return null;
            }

            return overflowTeam;
        }

        private int GetQueuedCount(string teamName)
        {
            return _memoryStore.Sessions.Values.Count(s =>
                s.Status == SessionStatus.Queued
                && string.Equals(s.TeamName, teamName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
