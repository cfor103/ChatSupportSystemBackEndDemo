using System;
using ChatSupportSystem.Domain.Entities;

namespace ChatSupportSystem.Application.Interfaces;

public interface IQueueService
{
    void Enqueue(ChatSession session);
    void Requeue(ChatSession session);
    ChatSession? Dequeue();
    int GetPendingCount();
}