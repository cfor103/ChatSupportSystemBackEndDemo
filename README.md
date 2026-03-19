# Chat Support System Architecture

A .NET-based chat support system that intelligently queues and assigns customer chats to support agents based on capacity, seniority, and availability.

## Table of Contents

1. [Architecture Overview](#architecture-overview)
2. [System Components](#system-components)
3. [Domain Model](#domain-model)
4. [Chat Assignment Flow](#chat-assignment-flow)
5. [Queue Management](#queue-management)
6. [Background Workers](#background-workers)
7. [Data Flow](#data-flow)

---

## Architecture Overview

The project follows Clean Architecture principles with clear separation of concerns across four main layers:

```mermaid
graph TB
    API["API Layer<br/>(ChatSupportSystem)"]
    APP["Application Layer<br/>(ChatSupportSystem.Application)"]
    INFRA["Infrastructure Layer<br/>(ChatSupportSystem.Infrastructure)"]
    DOMAIN["Domain Layer<br/>(ChatSupportSystem.Domain)"]
    TESTS["Tests<br/>(ChatSupportSystem.Tests)"]

    API -->|uses| APP
    APP -->|uses| DOMAIN
    INFRA -->|implements| APP
    INFRA -->|uses| DOMAIN
    TESTS -->|tests| APP
    TESTS -->|tests| INFRA

    style API fill:#4a90e2,color:#fff
    style APP fill:#f39c12,color:#fff
    style INFRA fill:#e74c3c,color:#fff
    style DOMAIN fill:#2ecc71,color:#fff
    style TESTS fill:#9b59b6,color:#fff
```

### Layer Responsibilities

| Layer | Purpose | Location |
|-------|---------|----------|
| **API** | HTTP endpoints, request handling | `ChatSupportSystem/` |
| **Application** | Business logic, services, interfaces | `ChatSupportSystem.Application/` |
| **Infrastructure** | Background workers, external concerns | `ChatSupportSystem.Infrastructure/` |
| **Domain** | Entities, enums, core models | `ChatSupportSystem.Domain/` |
| **Tests** | Unit tests, integration tests | `ChatSupportSystem.Tests/` |

---

## System Components

```mermaid
graph LR
    API["ChatSupportController"]
    Queue["QueueService"]
    Assignment["AssignmentService"]
    Capacity["CapacityService"]
    Store["InMemoryStore"]
    QMWorker["QueueMonitorWorker"]
    AWorker["AssignmentWorker"]

    API -->|enqueue| Queue
    API -->|check capacity| Capacity
    Queue -->|store sessions| Store
    Assignment -->|get/remove| Queue
    Assignment -->|check capacity| Capacity
    Assignment -->|access teams| Store
    QMWorker -->|poll sessions| Store
    AWorker -->|assign chats| Assignment
    
    style API fill:#4a90e2,color:#fff
    style Queue fill:#f39c12,color:#fff
    style Assignment fill:#f39c12,color:#fff
    style Capacity fill:#f39c12,color:#fff
    style Store fill:#e74c3c,color:#fff
    style QMWorker fill:#e74c3c,color:#fff
    style AWorker fill:#e74c3c,color:#fff
```

### Key Services

1. **QueueService** - FIFO queue management using `ConcurrentQueue`
2. **AssignmentService** - Smart agent selection based on capacity and seniority
3. **CapacityService** - Calculates agent/team capacity based on seniority multipliers
4. **InMemoryStore** - Central in-memory persistence layer

---

## Domain Model

```mermaid
erDiagram
    TEAM ||--o{ AGENT : "contains"
    TEAM ||--o{ CHATSESSION : "handles"
    AGENT ||--o{ CHATSESSION : "assigned-to"

    TEAM {
        string Name
        bool IsOverflow
        List~Agent~ Agents
    }

    AGENT {
        Guid Id
        string Name
        SeniorityLevel Seniority
        int ActiveChats
        AvailabilitySchedule Schedule
        double SeniorityMultiplier
    }

    CHATSESSION {
        Guid Id
        string TeamName
        DateTime CreatedAt
        DateTime LastPollAt
        SessionStatus Status
        Guid AssignedAgentId
        ChatBody Body
    }

    CHATBODY {
        string Subject
        string EmailAddress
        List~string~ Messages
    }

    CHATSESSION ||--|| CHATBODY : "contains"
```

### Entity Details

**Seniority Levels & Multipliers:**
- Junior: 40% capacity multiplier
- Mid: 60% capacity multiplier
- Senior: 80% capacity multiplier
- TeamLead: 50% capacity multiplier
- Overflow: 40% capacity multiplier (handles after-hours)

**Session Status:**
- `Queued` - Waiting for agent assignment
- `Assigned` - Assigned to an agent, pending pickup
- `Active` - Agent is actively handling chat
- `Inactive` - Session timed out or ended
- `Refused` - System rejected (team not found, queue full)

**Availability Schedule:**
- Morning: 5 AM - 12 PM
- Afternoon: 1 PM - 8 PM
- Night: 8 PM - 5 AM

---

## Chat Assignment Flow

### Step-by-Step Process

```mermaid
flowchart TD
    Start["Customer initiates chat"] --> Validate["Validate team exists"]
    Validate -->|Not found| Refuse["Refuse: Team not found"]
    Validate -->|Found| CheckQueueCap["Check queue capacity"]
    
    CheckQueueCap -->|Queue full| Refuse2["Refuse: Queue capacity reached"]
    CheckQueueCap -->|Space available| CreateSession["Create ChatSession"]
    
    CreateSession --> Enqueue["Enqueue session"]
    Refuse --> Return1["Return REFUSED"]
    Refuse2 --> Return1
    Enqueue --> Return2["Return QUEUED"]
    
    Return1 --> End["End"]
    Return2 --> BGWorker["Background Worker:
    AssignmentWorker polls
    every 1 second"]
    
    BGWorker --> Dequeue["Dequeue session"]
    Dequeue --> SelectAgent["SelectBestAgent"]
    SelectAgent -->|No capacity| Requeue["Requeue session"]
    SelectAgent -->|Found| Assign["Assign to agent<br/>Increment agent.ActiveChats"]
    
    Requeue --> Wait["Wait for
    next poll"]
    Assign --> Success["Session ASSIGNED"]
    
    Wait --> BGWorker
    Success --> End
    
    style Start fill:#4a90e2,color:#fff
    style CreateSession fill:#f39c12,color:#fff
    style Enqueue fill:#f39c12,color:#fff
    style SelectAgent fill:#f39c12,color:#fff
    style Assign fill:#2ecc71,color:#fff
    style Refuse fill:#e74c3c,color:#fff
    style Refuse2 fill:#e74c3c,color:#fff
```

### Agent Selection Algorithm

```mermaid
graph TD
    Start["Get all agents in team"] --> Filter["Filter agents with<br/>available capacity"]
    Filter --> Sort1["Sort by Seniority<br/>Priority"]
    Sort1 --> Sort2["Sort by<br/>Load Ratio"]
    Sort2 --> Sort3["Sort by<br/>ActiveChats count"]
    Sort3 --> Sort4["Sort by<br/>Agent name"]
    Sort4 --> Select["Select highest priority<br/>in order"]
    Select --> Return["Return agent<br/>or NULL if none qualify"]
    
    style Start fill:#4a90e2,color:#fff
    style Filter fill:#f39c12,color:#fff
    style Sort1 fill:#f39c12,color:#fff
    style Sort2 fill:#f39c12,color:#fff
    style Sort3 fill:#f39c12,color:#fff
    style Sort4 fill:#f39c12,color:#fff
    style Select fill:#2ecc71,color:#fff
    style Return fill:#2ecc71,color:#fff
```

**Selection Priority:**
1. **Must have availability** - Agent is on shift during current time
2. **Must have capacity** - `available_capacity = max_capacity - active_chats > 0`
3. **Junior agents preferred** - Lower seniority gets chats first (skill development)
4. **Load balanced** - Even distribution of workload
5. **Least loaded** - Agents with fewer active chats prioritized
6. **Alphabetical** - Consistent tiebreaker

---

## Queue Management

```mermaid
graph TB
    subgraph QueueService["QueueService"]
        FIFO["ConcurrentQueue<Guid>"]
        Dict["ConcurrentDictionary<Guid, ChatSession>"]
    end
    
    subgraph Operations
        ENQ["Enqueue<br/>- Add to Dict<br/>- Add ID to FIFO"]
        DEQ["Dequeue<br/>- Pop from FIFO<br/>- Get from Dict<br/>- Skip if not found"]
        REQ["Requeue<br/>- Add ID to FIFO"]
        GPC["GetPendingCount<br/>- Return FIFO.Count"]
    end
    
    ENQ --> FIFO
    ENQ --> Dict
    DEQ --> FIFO
    DEQ --> Dict
    REQ --> FIFO
    GPC --> FIFO
    
    style QueueService fill:#f39c12,color:#fff
    style FIFO fill:#e74c3c,color:#fff
    style Dict fill:#e74c3c,color:#fff
```

**Queue Characteristics:**
- **FIFO Order**: Maintains fair first-come-first-served ordering
- **Dual Structure**: `ConcurrentQueue<Guid>` for ordering, `ConcurrentDictionary<Guid, ChatSession>` for storage
- **Thread-Safe**: Uses .NET concurrent collections for multi-threaded access
- **Requeue Support**: Sessions can be requeued when no agents available

---

## Background Workers

### QueueMonitorWorker: Session Polling

```mermaid
graph TD
    Start["Worker starts"] --> Loop["Loop every
    PollingIntervalMs"]
    
    Loop --> GetNow["Get current time"]
    GetNow --> Iterate["Iterate all sessions"]
    
    Iterate --> Check["Check timeout:<br/>now - LastPollAt >
    PollTimeoutSeconds"]
    
    Check -->|Not timed out| Continue["Continue next session"]
    Check -->|Timed out| CheckStatus["Session status in
    [Queued, Assigned, Active]?"]
    
    CheckStatus -->|No| Continue
    CheckStatus -->|Yes| HasAgent["Has AssignedAgentId?"]
    
    HasAgent -->|No| SetInactive["Set Status = INACTIVE"]
    HasAgent -->|Yes| DecrementChat["Find agent<br/>Decrement ActiveChats"]
    
    DecrementChat --> SetInactive
    SetInactive --> Continue
    
    Continue --> Loop
    
    style Start fill:#4a90e2,color:#fff
    style Loop fill:#f39c12,color:#fff
    style Check fill:#f39c12,color:#fff
    style SetInactive fill:#2ecc71,color:#fff
```

**Purpose:** Detect stale sessions and mark them as inactive, freeing up agent capacity

### AssignmentWorker: Chat Distribution

```mermaid
graph TD
    Start["Worker starts"] --> Loop["Loop every 1 second"]
    
    Loop --> GetPending["Get pending count
    from queue"]
    
    GetPending --> For["For each pending chat"]
    
    For --> Dequeue["Dequeue next session"]
    Dequeue --> Validate["Is session still QUEUED?"]
    
    Validate -->|No| Continue["Continue to next"]
    Validate -->|Yes| SelectAgent["SelectBestAgent
    from team"]
    
    SelectAgent -->|Found| Assign["Assign to agent<br/>Increment ActiveChats<br/>Set Status = ASSIGNED"]
    SelectAgent -->|Not found| Requeue["Requeue session<br/>Try again later"]
    
    Assign --> Continue
    Requeue --> Continue
    
    Continue --> Loop
    
    style Start fill:#4a90e2,color:#fff
    style Loop fill:#f39c12,color:#fff
    style SelectAgent fill:#f39c12,color:#fff
    style Assign fill:#2ecc71,color:#fff
```

**Purpose:** Continuously assign queued chats to available agents

---

## Data Flow

### Complete Chat Lifecycle

```mermaid
sequenceDiagram
    participant Client as Customer
    participant API as ChatController
    participant Queue as QueueService
    participant Store as InMemoryStore
    participant BGAssign as AssignmentWorker
    participant BGPoll as QueueMonitorWorker
    participant Agent as Support Agent

    Client->>API: POST /StartChat
    API->>Store: GetTeamByName
    Store-->>API: Team found
    API->>Store: GetAvailableTeamCapacity
    Store-->>API: Capacity available
    API->>Queue: Enqueue(session)
    Queue->>Store: Save session
    Queue->>Queue: Add to FIFO
    API-->>Client: Status: QUEUED

    loop Every 1 second
        BGAssign->>Queue: Dequeue()
        Queue->>Store: Get session
        BGAssign->>Store: SelectBestAgent
        Store-->>BGAssign: Agent found with capacity
        BGAssign->>Store: Assign to agent
        BGAssign->>Store: Increment ActiveChats
        BGAssign->>Store: Set Status = ASSIGNED
    end

    loop Every PollingInterval ms
        BGPoll->>Store: Check all sessions
        BGPoll->>Store: Timeout check
        alt Session timed out
            BGPoll->>Store: Set Status = INACTIVE
            BGPoll->>Store: Decrement agent ActiveChats
        end
    end

    Store-->>Agent: Session available for pickup
    Agent->>API: GET /Status
    API-->>Agent: Chat assigned
```

---

## Capacity Calculation

### Formula

```
Agent Capacity = MaxConcurrency × SeniorityMultiplier

Team Capacity = Σ(Agent Capacity for all agents in team)

Queue Limit = Team Capacity × QueueMultiplier

Available Capacity = Max Capacity - Active Chats
```

### Example Calculation

Team with configuration:
- MaxConcurrency: 10 chats
- QueueMultiplier: 1.5

Agents:
- Junior (40% multiplier): 10 × 0.4 = 4 capacity
- Mid (60% multiplier): 10 × 0.6 = 6 capacity

Team capacity: 4 + 6 = 10 chats
Queue limit: 10 × 1.5 = 15 pending chats

---

## Configuration

Settings from `appsettings.json`:

```json
{
  "ChatSettings": {
    "MaxConcurrency": 10,
    "QueueMultiplier": 1.5,
    "PollTimeoutSeconds": 3,
    "PollingIntervalMs": 1000
  }
}
```

| Setting | Default | Purpose |
|---------|---------|---------|
| `MaxConcurrency` | 10 | Base concurrent chats per agent (modified by seniority) |
| `QueueMultiplier` | 1.5 | Queue size = capacity × this multiplier |
| `PollTimeoutSeconds` | 3 | Seconds before session marked inactive |
| `PollingIntervalMs` | 1000 | Background worker poll interval (ms) |

---

## Error Handling & Edge Cases

### Scenarios Handled

1. **Team Not Found**
   - ➜ Session status = `REFUSED`
   - ➜ Return error to client

2. **Queue Full**
   - ➜ Session status = `REFUSED`
   - ➜ Return error to client

3. **No Agents Available**
   - ➜ Session requeued
   - ➜ Worker retries on next poll cycle
   - ➜ Eventually succeeds when agent capacity opens up

4. **Session Timeout**
   - ➜ QueueMonitorWorker marks as `INACTIVE`
   - ➜ Frees up agent capacity
   - ➜ Other queued sessions can be assigned

5. **Concurrent Access**
   - ➜ `ConcurrentQueue` and `ConcurrentDictionary` ensure thread safety
   - ➜ Multiple workers can safely read/write simultaneously

---

## Testing

The project includes 16 comprehensive unit tests covering core functionality, edge cases, and team dynamics:

### Capacity & Seniority Tests

1. **CalculateTeamCapacity_UsesConfiguredConcurrencyAndSeniority**
   - Validates team capacity calculation with mixed seniority levels
   - Verifies mid-level and junior agents' capacity multipliers work correctly
   - Ensures queue limits respect the `QueueMultiplier` configuration

2. **CalculateAgentCapacity_JuniorAgentHasLowerCapacity**
   - Confirms seniority multipliers produce correct individual agent capacities
   - Tests Junior (40%), Mid (60%), and Senior (80%) multipliers
   - Verifies capacity scales with `MaxConcurrency` setting

### Agent Selection & Assignment Tests

3. **AssignChats_PrefersJuniorsBeforeMid**
   - Verifies junior agents are prioritized for assignment
   - Confirms load distribution: juniors get chats first, mids picked only when juniors full
   - Validates the seniority-based selection algorithm

4. **AssignChats_SeniorsPickUpWhenJuniorsAtCapacity**
   - Tests fallback behavior when junior agents reach capacity
   - Confirms senior agents accept chats when lower seniority is full
   - Validates multi-tier load balancing

5. **AssignChats_SkipsAlreadyAssignedSessions**
   - Ensures assignment service doesn't re-assign already-assigned chats
   - Confirms session status is checked before assignment attempt
   - Validates agent active chat counts aren't double-incremented

### Queue & FIFO Tests

6. **QueueService_EnqueueAndDequeueOrderIsPreserved**
   - Validates FIFO (first-in-first-out) ordering in queue
   - Confirms sessions are processed in enqueue order
   - Tests the dual `ConcurrentQueue<Guid>` and `ConcurrentDictionary` structure

### Overflow Team Tests

7. **InMemoryStore_OverflowTeamOnlyAvailableDuringOfficeHours**
   - Confirms overflow team structure exists and is correctly marked
   - Validates all overflow agents have `SeniorityLevel.Overflow`
   - Verifies overflow agents have 0.4 capacity multiplier (junior-equivalent)

8. **AssignChats_BaseTeamsPreferredOverOverflow**
   - Tests that base teams handle their own chats first
   - Confirms overflow is NOT used when scheduled teams have capacity
   - Validates separation between scheduled and overflow tiers

### Night Shift & Availability Tests

9. **InMemoryStore_IsOfficeHours_ReturnsCorrectTimeWindow**
   - Validates office hours detection (5 AM - 8 PM UTC)
   - Confirms correct hour boundary checks
   - Tests availability logic used for overflow eligibility

10. **InMemoryStore_NightTeamOnlyOnShiftAtNight**
    - Confirms Team C specialty structure exists
    - Validates all night agents have `AvailabilitySchedule.Night`
    - Tests night shift time windows (9 PM - 5 AM)

11. **AssignChats_NightTeamHandlesChatsWithoutOverflow**
    - Verifies scheduled teams handle chats during their shift
    - Confirms overflow is not used for scheduled team chats
    - Validates independent team operation

### No Capacity Scenario Test

12. **AssignChats_RequeuesChatsWhenNoAgentsAvailable**
    - Tests requeuing behavior when all agents at full capacity
    - Confirms sessions remain `Queued` when no assignment possible
    - Validates system handles gracefully without errors

### Team Filtering & Availability Tests

13. **InMemoryStore_GetActiveBaseTeams_ExcludesOverflowAndOffShiftTeams**
    - Validates `GetActiveBaseTeams()` correctly filters teams
    - Confirms only non-overflow teams are returned
    - Verifies only teams with agents currently on shift are included
    - Tests exclusion of overflow teams regardless of agent status
    - Validates off-shift scheduled teams are excluded

14. **InMemoryStore_GetAvailableTeam_IncludesOverflowDuringOfficeHours**
    - Tests `GetAvailableTeam()` includes overflow during office hours
    - Confirms base teams are always included if they have on-shift agents
    - Validates overflow is added to available pool during business hours (5 AM - 8 PM)
    - Verifies correct behavior varies based on `IsOfficeHours()` status

15. **InMemoryStore_GetAvailableTeam_ExcludesOverflowOutsideOfficeHours**
    - Tests `GetAvailableTeam()` excludes overflow outside office hours
    - Confirms overflow team is NOT in available pool after hours
    - Validates night shift teams can operate independently without overflow support
    - Tests separation of concerns: scheduled teams vs overflow escalation

16. **InMemoryStore_GetActiveBaseTeams_ReturnsEmptyWhenNoTeamsOnShift**
    - Tests edge case when no teams have agents on current shift
    - Validates `GetActiveBaseTeams()` returns empty list gracefully
    - Confirms method handles time-based availability correctly
    - Tests robustness when schedules don't match current time

### Running Tests

```bash
# Run all tests
dotnet test ChatSupportSystem.Tests/ChatSupportSystem.Tests.csproj

# Run with verbose output
dotnet test ChatSupportSystem.Tests/ChatSupportSystem.Tests.csproj --verbosity normal

# Run specific test
dotnet test ChatSupportSystem.Tests/ChatSupportSystem.Tests.csproj --filter "GetActiveBaseTeams"
```

### Test Results
- **Total:** 16 tests
- **Passing:** 16
- **Coverage:** Capacity calculations, agent selection, queue operations, overflow behavior, team filtering, availability scheduling, and edge cases

---

## API Endpoints

### GET `/api/ChatSupport/status`
Returns system status message

### GET `/api/ChatSupport/availableTeams`
Lists all supported teams

### POST `/api/ChatSupport/startChat`
Initiates a new chat session

**Request Body:**
```json
{
  "teamName": "SalesTeam",
  "subject": "Billing inquiry",
  "emailAddress": "customer@example.com",
  "messages": ["I have a question about my invoice"]
}
```

**Response:**
```json
{
  "status": "QUEUED",
  "sessionId": "550e8400-e29b-41d4-a716-446655440000",
  "message": "Your chat has been queued"
}
```

---
 

