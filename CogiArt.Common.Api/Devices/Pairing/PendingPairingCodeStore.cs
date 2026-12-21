// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Pairing;

/// <summary>
/// The waiting pairing codes, in memory (a singleton; one instance only, a restart ends every code): one per owner, a new one replaces
/// the waiting one (a reserved one is then ended: its pairing hands out no token, as after <see cref="Cancel"/>). Only the code's HMAC is kept (<see cref="PairingCodeGenerator.Hash"/>). Every try counts one failure on every waiting
/// code before the comparison (a try could have hit any of them), so a client cannot escape the count; the try that reaches
/// <see cref="KcDevicesOptions.MaxPairingFailures"/> burns a code, which then stays visible as burnt until it would have expired. After
/// a wrong try, every try (from any address, right or wrong) is refused for <see cref="KcDevicesOptions.GlobalPairingFailureIntervalMilliseconds"/>
/// before anything is compared or counted: a flood cannot burn the codes faster than one wrong try per interval, and a refused try
/// learns nothing about the codes. A right
/// try reserves the code (compared in fixed time) so parallel tries take it once; the pairing step then completes it (paired, with the
/// device id) or releases it (back to waiting, its own count taken back: a refusal after the code was right never burns it).
/// </summary>
/// <param name="options">The wrong-try limit</param>
public sealed class PendingPairingCodeStore(IOptions<CogiArtCommonOptions> options) : IPairingCodeRevoker
{
    private readonly Lock _gate = new();
    private readonly Dictionary<int, Entry> _codes = [];
    private readonly HashSet<PendingPairingCode> _ended = new(ReferenceEqualityComparer.Instance);
    private DateTime _nextTryUtc = DateTime.MinValue;

    /// <summary>Makes a new code for the owner (replacing a waiting one) and returns it in its shown form, once.</summary>
    /// <param name="ownerId">The owner</param>
    /// <param name="sessionId">The owner session that asks; the code dies with it</param>
    /// <param name="label">The owner's name for the device, or null</param>
    /// <param name="scope">The scope the device gets</param>
    /// <param name="nowUtc">The moment of creation</param>
    /// <param name="lifetime">How long the code lives</param>
    public string Create(int ownerId, Guid sessionId, string? label, string scope, DateTime nowUtc, TimeSpan lifetime)
    {
        var code = PairingCodeGenerator.NewCode();
        var entry = new Entry(
            PairingCodeGenerator.Hash(code), new PendingPairingCode(ownerId, sessionId, label, scope, nowUtc + lifetime));
        lock (_gate)
        {
            EndReserved(ownerId);
            _codes[ownerId] = entry;
        }

        return PairingCodeGenerator.Format(code);
    }

    /// <param name="codeHash">The hash of the normalised code the client sent</param>
    /// <param name="nowUtc">The moment of the try</param>
    public PairingCodeReservation Reserve(string codeHash, DateTime nowUtc)
    {
        var settings = options.Value.Devices;
        var maxFailures = settings.MaxPairingFailures;
        var typed = Encoding.ASCII.GetBytes(codeHash);
        var burnt = new List<int>();
        PendingPairingCode? reserved = null;
        lock (_gate)
        {
            if (nowUtc < _nextTryUtc)
            {
                return new PairingCodeReservation(null, [], _nextTryUtc - nowUtc);
            }

            foreach (var (ownerId, entry) in _codes)
            {
                if (entry.State != PairingCodeState.Waiting || entry.Code.ExpiresUtc <= nowUtc)
                {
                    continue;
                }

                entry.Failures++;
                if (reserved is null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(entry.Hash), typed))
                {
                    entry.State = PairingCodeState.Reserved;
                    reserved = entry.Code;
                }
                else if (entry.Failures >= maxFailures)
                {
                    entry.State = PairingCodeState.Burnt;
                    burnt.Add(ownerId);
                }
            }

            if (reserved is null)
            {
                _nextTryUtc = nowUtc.AddMilliseconds(settings.GlobalPairingFailureIntervalMilliseconds);
            }
        }

        return new PairingCodeReservation(reserved, burnt);
    }

    /// <summary>Reads the global pause after a wrong try, without counting anything (so a refused try charges no other brake).</summary>
    /// <param name="nowUtc">The moment of the try</param>
    /// <returns>The time left of the pause, or null when tries are open</returns>
    public TimeSpan? PausedFor(DateTime nowUtc)
    {
        lock (_gate)
        {
            return nowUtc < _nextTryUtc ? _nextTryUtc - nowUtc : null;
        }
    }

    /// <summary>Marks a reserved code as used for the device.</summary>
    /// <returns>False when the code was ended (<see cref="EndAll"/>) while it was reserved: the device must not stay</returns>
    public bool Complete(PendingPairingCode code, Guid deviceId)
    {
        lock (_gate)
        {
            if (_ended.Remove(code))
            {
                return false;
            }
        }

        Update(code, entry =>
        {
            entry.State = PairingCodeState.Paired;
            entry.DeviceId = deviceId;
        });
        return true;
    }

    /// <summary>Ends every code at once (password change, authenticator change, owner reset); a reserved one is remembered as ended.</summary>
    public int EndAll()
    {
        lock (_gate)
        {
            var open = 0;
            foreach (var entry in _codes.Values)
            {
                if (entry.State == PairingCodeState.Reserved)
                {
                    _ended.Add(entry.Code);
                    open++;
                }
                else if (entry.State == PairingCodeState.Waiting)
                {
                    open++;
                }
            }

            _codes.Clear();
            return open;
        }
    }

    /// <summary>Puts a reserved code back to waiting and takes back the count of the right try (an ended code stays ended).</summary>
    public void Release(PendingPairingCode code)
    {
        lock (_gate)
        {
            _ended.Remove(code);
        }

        Update(code, entry =>
        {
            entry.State = PairingCodeState.Waiting;
            entry.Failures--;
        });
    }

    /// <summary>Ends a reserved code for good (its session ended).</summary>
    public void Discard(PendingPairingCode code)
    {
        lock (_gate)
        {
            _ended.Remove(code);
            if (_codes.TryGetValue(code.OwnerId, out var entry) && ReferenceEquals(entry.Code, code))
            {
                _codes.Remove(code.OwnerId);
            }
        }
    }

    /// <summary>Ends the owner's code, whatever its state; a reserved one is remembered as ended, so its pairing hands out no token.</summary>
    /// <returns>True when a code was still waiting or reserved</returns>
    public bool Cancel(int ownerId)
    {
        lock (_gate)
        {
            var open = _codes.TryGetValue(ownerId, out var entry)
                && entry.State is PairingCodeState.Waiting or PairingCodeState.Reserved;
            EndReserved(ownerId);
            _codes.Remove(ownerId);
            return open;
        }
    }

    /// <param name="ownerId">The owner</param>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public PairingCodeStatus Status(int ownerId, DateTime nowUtc)
    {
        lock (_gate)
        {
            if (!_codes.TryGetValue(ownerId, out var entry))
            {
                return new PairingCodeStatus(PairingCodeState.None, null, null);
            }

            var state = entry.State switch
            {
                PairingCodeState.Paired => PairingCodeState.Paired,
                _ when entry.Code.ExpiresUtc <= nowUtc => PairingCodeState.Expired,
                PairingCodeState.Reserved => PairingCodeState.Waiting,
                _ => entry.State,
            };
            return new PairingCodeStatus(state, entry.Code.ExpiresUtc, entry.DeviceId);
        }
    }

    public override string ToString() => nameof(PendingPairingCodeStore);

    private void EndReserved(int ownerId)
    {
        if (_codes.TryGetValue(ownerId, out var entry) && entry.State == PairingCodeState.Reserved)
        {
            _ended.Add(entry.Code);
        }
    }

    private void Update(PendingPairingCode code, Action<Entry> change)
    {
        lock (_gate)
        {
            if (_codes.TryGetValue(code.OwnerId, out var entry) && ReferenceEquals(entry.Code, code) && entry.State == PairingCodeState.Reserved)
            {
                change(entry);
            }
        }
    }

    private sealed class Entry(string hash, PendingPairingCode code)
    {
        public string Hash { get; } = hash;

        public PendingPairingCode Code { get; } = code;

        public int Failures { get; set; }

        public PairingCodeState State { get; set; } = PairingCodeState.Waiting;

        public Guid? DeviceId { get; set; }
    }
}
