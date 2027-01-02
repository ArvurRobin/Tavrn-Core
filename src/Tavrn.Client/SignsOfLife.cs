using Tavrn.Protocol.Messages;

namespace Tavrn.Client;

/// <summary>
/// Regularly shows the Node that the app is there, and notices when the Node is not: a broken network often gives no
/// error, only silence.
/// </summary>
internal sealed class SignsOfLife
{
    private static readonly AppMessage s_sign = new()
    {
        Signal = new AppSignal { SignOfLife = new AppSignOfLife() },
    };

    private readonly LiveConnection _connection;
    private readonly TimeSpan _pause;

    // The first round has no question that the Node could have left unanswered.
    private volatile bool _hasHeardSomething = true;

    public SignsOfLife(LiveConnection connection, TimeSpan pause)
    {
        _connection = connection;
        _pause = pause;
    }

    /// <summary>Must be called for each message of the Node.</summary>
    public void Hear()
    {
        _hasHeardSomething = true;
    }

    /// <summary>
    /// Runs until it is stopped, or until the Node is silent for too long, which ends the connection.
    /// </summary>
    public async Task GiveAsync(CancellationToken stop)
    {
        try
        {
            using var timer = new PeriodicTimer(_pause);
            while (await timer.WaitForNextTickAsync(stop))
            {
                if (!_hasHeardSomething)
                {
                    _connection.Abort();
                    return;
                }

                _hasHeardSomething = false;
                await _connection.TrySendAsync(s_sign, stop);
            }
        }
        catch (OperationCanceledException)
        {
            // The connection has ended for another reason.
        }
    }
}
