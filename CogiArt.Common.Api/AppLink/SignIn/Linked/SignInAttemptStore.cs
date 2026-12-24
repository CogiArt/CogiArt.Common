// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The open attempts, in memory: a restart voids them. A caller address has at most <see cref="SignInLimits.MaxOpenAttemptsPerAddress"/>,
/// its oldest giving way; in all at most <see cref="SignInLimits.MaxOpenAttempts"/>. No attempt gives way to another address.
/// <see cref="EnterAsync"/> makes "use up the attempt and open its session" and a sign-out exclude each other.
/// </summary>
public sealed class SignInAttemptStore : IDisposable
{
    private readonly SemaphoreSlim _sessions = new(1, 1);
    private readonly Lock _gate = new();
    private readonly List<SignInAttempt> _attempts = [];

    private int _generation;

    /// <summary>Changes with every <see cref="Clear"/>.</summary>
    public int Generation
    {
        get
        {
            lock (_gate)
            {
                return _generation;
            }
        }
    }

    /// <param name="attempt">The new attempt</param>
    /// <param name="generation">The <see cref="Generation"/> read before the attempt was prepared</param>
    /// <returns>Whether it was added, and why not</returns>
    public SignInAttemptAdmission TryAdd(SignInAttempt attempt, int generation)
    {
        lock (_gate)
        {
            if (generation != _generation)
            {
                return SignInAttemptAdmission.Dropped;
            }

            Expire(attempt.CreatedUtc);
            var own = _attempts.Count(open => string.Equals(open.Address, attempt.Address, StringComparison.Ordinal));
            if (own >= SignInLimits.MaxOpenAttemptsPerAddress || (own > 0 && _attempts.Count >= SignInLimits.MaxOpenAttempts))
            {
                _attempts.RemoveAt(_attempts.FindIndex(open => string.Equals(open.Address, attempt.Address, StringComparison.Ordinal)));
            }
            else if (_attempts.Count >= SignInLimits.MaxOpenAttempts)
            {
                return SignInAttemptAdmission.Full;
            }

            _attempts.Add(attempt);
            return SignInAttemptAdmission.Added;
        }
    }

    public SignInAttempt? Find(Guid id, DateTime nowUtc)
    {
        lock (_gate)
        {
            Expire(nowUtc);
            return _attempts.Find(attempt => attempt.Id == id);
        }
    }

    /// <returns>False when the attempt is gone already</returns>
    public bool Remove(Guid id)
    {
        lock (_gate)
        {
            return _attempts.RemoveAll(attempt => attempt.Id == id) > 0;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _generation++;
            _attempts.Clear();
        }
    }

    /// <summary>Held while finish opens a session and while a sign-out drops attempts; dispose to leave.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _sessions.WaitAsync(cancellationToken);
        return new Lease(_sessions);
    }

    public void Dispose() => _sessions.Dispose();

    private void Expire(DateTime nowUtc) =>
        _attempts.RemoveAll(attempt => !SignInLimits.IsWithin(attempt.CreatedUtc, nowUtc, SignInLimits.AttemptLifetime));

    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
