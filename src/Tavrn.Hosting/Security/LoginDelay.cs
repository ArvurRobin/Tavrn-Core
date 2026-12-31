namespace Tavrn.Hosting.Security;

/// <summary>
/// Slows down guessing: after a few failed tries for one account, each further one has to wait longer. Everything is
/// only kept in memory. Names are forgotten an hour after the last try, as soon as someone else tries to log in.
/// </summary>
public sealed class LoginDelay
{
    private const int FreeTries = 5;

    // Needs a few megabytes at most. More names than this within a short time are an attack with invented ones.
    private const int MostNames = 20_000;

    private static readonly TimeSpan s_firstWait = TimeSpan.FromSeconds(30);

    // Not longer, because someone else can cause the wait. Even so, only about 100 guesses a day are left.
    private static readonly TimeSpan s_longestWait = TimeSpan.FromMinutes(15);

    // After this time without a try, an account starts again with its free tries.
    private static readonly TimeSpan s_memory = TimeSpan.FromHours(1);

    private static readonly TimeSpan s_pause = TimeSpan.FromMinutes(1);

    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Tries> _tries = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset _nextTidying;

    /// <param name="time">The clock, which tests replace.</param>
    public LoginDelay(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>
    /// Counts a try before its password is checked, so that many tries at the same moment do not slip through. A
    /// successful one is taken back with <see cref="Forget"/>.
    /// </summary>
    /// <param name="name">The account. Names that do not exist count too, so the answer does not reveal them.</param>
    /// <param name="wait">How long to wait before the next try, or zero.</param>
    /// <returns>False if this try comes too early. It does not count then.</returns>
    public bool TryBegin(string name, out TimeSpan wait)
    {
        DateTimeOffset now = _time.GetUtcNow();
        wait = TimeSpan.Zero;
        lock (_lock)
        {
            ForgetOldTries(now);
            bool isKnown = _tries.TryGetValue(name, out Tries tries);
            wait = tries.Last + FindWait(tries.Count) - now;
            if (tries.Count >= FreeTries && wait > TimeSpan.Zero)
            {
                return false;
            }

            wait = TimeSpan.Zero;

            // Without room, a further name is not counted. Refusing it instead would let an attacker lock out everyone.
            if (isKnown || _tries.Count < MostNames)
            {
                _tries[name] = new Tries(tries.Count + 1, now);
            }

            return true;
        }
    }

    /// <summary>Gives the account its free tries back, after a successful login.</summary>
    public void Forget(string name)
    {
        lock (_lock)
        {
            _tries.Remove(name);
        }
    }

    private static TimeSpan FindWait(int count)
    {
        if (count < FreeTries)
        {
            return TimeSpan.Zero;
        }

        // Doubles with each further try. The exponent stays small, so the number cannot overflow.
        double factor = Math.Pow(2, Math.Min(count - FreeTries, 10));
        TimeSpan wait = s_firstWait * factor;
        return wait < s_longestWait ? wait : s_longestWait;
    }

    private void ForgetOldTries(DateTimeOffset now)
    {
        // Looks through all names at most once a minute, so that many tries do not cause much work.
        if (now < _nextTidying)
        {
            return;
        }

        foreach ((string name, Tries tries) in _tries)
        {
            if (now - tries.Last >= s_memory)
            {
                _tries.Remove(name);
            }
        }

        _nextTidying = now + s_pause;
    }

    /// <param name="Count">Tries since the last successful one.</param>
    /// <param name="Last">When the last one that counted began.</param>
    private readonly record struct Tries(int Count, DateTimeOffset Last);
}
