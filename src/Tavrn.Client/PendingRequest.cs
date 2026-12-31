using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>A request whose reply has not arrived yet.</summary>
internal sealed class PendingRequest
{
    // Without this option, the code of the app would continue inside the loop that receives messages, and hold it up.
    private readonly TaskCompletionSource<Reply> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public PendingRequest(Request request)
    {
        Message = new AppMessage { Request = request };
    }

    public AppMessage Message { get; }

    public uint Id => Message.Request.RequestId;

    public Task<Reply> Reply => _reply.Task;

    public void Complete(Reply reply)
    {
        _reply.TrySetResult(reply);
    }

    public void Cancel()
    {
        _reply.TrySetCanceled();
    }
}
