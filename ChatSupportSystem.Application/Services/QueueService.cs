using System;
using System.Collections.Concurrent;
using ChatSupportSystem.Application.Interfaces;
using ChatSupportSystem.Application.Storage;
using ChatSupportSystem.Domain.Entities;   

namespace ChatSupportSystem.Application.Services;

public class QueueService : IQueueService
{ 
    private readonly InMemoryStore _store;
    private readonly ConcurrentQueue<Guid> _fifoQueue = new();

    public QueueService(InMemoryStore store)
    {
        _store = store;
    }

    public void Enqueue(ChatSession session)
    {
        _store.Sessions[session.Id] = session;
        _fifoQueue.Enqueue(session.Id);
    }

    public void Requeue(ChatSession session)
    {
        _store.Sessions[session.Id] = session;
        _fifoQueue.Enqueue(session.Id);
    }

    public ChatSession? Dequeue()
    {
        while (_fifoQueue.TryDequeue(out var id))
        {
            if (_store.Sessions.TryGetValue(id, out var session))
            {
                return session;
            }
        }

        return null;
    }

    public int GetPendingCount()
    {
        return _fifoQueue.Count;
    }
}
