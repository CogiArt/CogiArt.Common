// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The anonymous pairing step. In this order: the origin rule (refused before anything counts), the device name (refused before anything
/// counts), the client address (a request whose address cannot be determined is refused, so no shared "unknown" counter can lock every
/// client out), the global failure interval of the code store (read only, so a try it refuses charges no brake), the brake of the client
/// address (counted before the code is looked at; a pairing clears it), the global failure interval again inside the code store (refused
/// before any code counts), the code (every try counts on every waiting code; a code that reaches its limit is
/// burnt and audited), then one transaction that checks the code's session and the
/// device limit and stores the device with its audit row. From the reservation to the end one try/finally holds the code: it goes back
/// to waiting (device limit, or any failure before the store answered) unless it was completed or discarded; once the store reports the
/// device row committed it is never released again. The audit of a burnt code and clearing the brake are best effort (logged, never
/// turning a try or a pairing into an error). A code whose session ended is dropped; a code ended while its device was written (password
/// or authenticator change, owner reset, or the owner cancelled or replaced the code) hands out no token and its device is revoked. Only the token's hash is stored; the token is returned once.
/// </summary>
/// <param name="devices">The device store</param>
/// <param name="codes">The waiting pairing codes</param>
/// <param name="brake">The persistent brake (the address counter of the pairing route)</param>
/// <param name="addresses">The audit value of the client's address</param>
/// <param name="options">Prefix, limits, origin rule</param>
/// <param name="time">The clock</param>
/// <param name="logger">Logs the best-effort steps that failed (audit of a burnt code, clearing the brake)</param>
public sealed class DevicePairingService(
    IPairedDeviceRepository devices,
    PendingPairingCodeStore codes,
    IAuthThrottleRepository brake,
    DeviceAddressPseudonym addresses,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time,
    ILogger<DevicePairingService> logger)
{
    private const string BurntAuditFailedMessage = "The audit row of a burnt pairing code could not be written ({ErrorType}).";
    private const string EndedRevokeFailedMessage =
        "A device paired with a code that was ended meanwhile could not be revoked; its token was never handed out ({ErrorType}).";
    private const string BrakeClearFailedMessage = "The pairing brake could not be cleared after a pairing ({ErrorType}).";

    /// <param name="request">The code and the client's description of itself</param>
    /// <param name="client">The client's address and origin, and the server's origin</param>
    public async Task<DevicePairResult> PairAsync(DevicePairRequest request, DeviceClient client)
    {
        var settings = options.Value.Devices;
        if (!IsOriginAllowed(client.Origin, settings))
        {
            return new DevicePairResult(DevicePairOutcome.OriginRefused);
        }

        var name = DeviceText.CleanLine(request.Name, DevicesFieldLimits.NameLength);
        if (name is null)
        {
            return new DevicePairResult(DevicePairOutcome.InvalidName);
        }

        if (client.Ip is null)
        {
            return new DevicePairResult(DevicePairOutcome.AddressUnknown);
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (codes.PausedFor(now) is { } paused)
        {
            return new DevicePairResult(DevicePairOutcome.Throttled, RetryAfter: paused);
        }

        var ipHash = await addresses.OfAsync(client.Ip);
        IReadOnlyList<AuthThrottleCounter> counter = [AuthThrottleCounters.ForPairingAddress(client.Ip)];
        var reservation = await brake.ReserveAsync(counter, [], now);
        if (reservation.RetryAfter is { } retryAfter)
        {
            return new DevicePairResult(DevicePairOutcome.Throttled, RetryAfter: retryAfter);
        }

        var normalized = PairingCodeGenerator.Normalize(request.Code);
        var tried = codes.Reserve(normalized is null ? string.Empty : PairingCodeGenerator.Hash(normalized), now);
        if (tried.RetryAfter is { } wait)
        {
            return new DevicePairResult(DevicePairOutcome.Throttled, RetryAfter: wait);
        }

        var held = tried.Code;
        try
        {
            if (tried.Burnt.Count > 0)
            {
                await AuditBurntAsync(tried.Burnt.Count, now, ipHash);
            }

            if (held is null)
            {
                return new DevicePairResult(DevicePairOutcome.CodeInvalid);
            }

            var generated = KcTokenGenerator.Generate(settings.TokenPrefix);
            var device = NewDevice(held, name, request, client, generated, now);
            var outcome = await devices.AddAsync(
                device, held.SessionId, settings.MaxActiveDevices, DeviceExpiry.At(now, settings), DeviceAudit.Event(DeviceEventKind.Paired, now, ipHash));
            var code = held;
            held = null;
            switch (outcome)
            {
                case DeviceAddOutcome.Added:
                    if (!codes.Complete(code, device.Id))
                    {
                        await RevokeEndedAsync(device, now);
                        return new DevicePairResult(DevicePairOutcome.CodeInvalid);
                    }

                    await ClearBrakeAsync(counter);
                    return new DevicePairResult(
                        DevicePairOutcome.Paired, new DevicePaired(device.Id, generated.PlainKey, device.Scope, client.ServerOrigin));
                case DeviceAddOutcome.TooManyDevices:
                    codes.Release(code);
                    return new DevicePairResult(DevicePairOutcome.TooManyDevices);
                default:
                    codes.Discard(code);
                    return new DevicePairResult(DevicePairOutcome.CodeInvalid);
            }
        }
        finally
        {
            if (held is not null)
            {
                codes.Release(held);
            }
        }
    }

    private PairedDevice NewDevice(
        PendingPairingCode code, string name, DevicePairRequest request, DeviceClient client, KcGeneratedToken generated, DateTime now)
    {
        var settings = options.Value.Devices;
        return new PairedDevice
        {
            Id = Guid.NewGuid(),
            OwnerId = code.OwnerId,
            Name = name,
            Label = code.Label,
            Os = DevicePlatforms.KnownOs(request.Os),
            Arch = DevicePlatforms.KnownArch(request.Arch),
            TokenHash = generated.Hash,
            DisplaySuffix = generated.DisplaySuffix,
            Scope = code.Scope,
            Origin = settings.OriginMode == DeviceOriginMode.AllowList ? KcAllowedOrigins.Normalize(client.Origin) : null,
            LastSeenIp = client.Ip,
            CreatedUtc = now,
        };
    }

    private async Task AuditBurntAsync(int count, DateTime now, string? ipHash)
    {
        try
        {
            await devices.AddEventsAsync(Enumerable.Range(0, count).Select(_ => DeviceAudit.Event(DeviceEventKind.CodeBurnt, now, ipHash)).ToList());
        }
        catch (Exception exception)
        {
            logger.LogWarning(BurntAuditFailedMessage, exception.GetType().Name);
        }
    }

    private async Task RevokeEndedAsync(PairedDevice device, DateTime now)
    {
        try
        {
            await devices.RevokeAsync(device.OwnerId, device.Id, now, DeviceAudit.Event(DeviceEventKind.RevokedWithSessions, now, null));
        }
        catch (Exception exception)
        {
            logger.LogWarning(EndedRevokeFailedMessage, exception.GetType().Name);
        }
    }

    private async Task ClearBrakeAsync(IReadOnlyList<AuthThrottleCounter> counter)
    {
        try
        {
            await brake.ClearAsync(counter);
        }
        catch (Exception exception)
        {
            logger.LogWarning(BrakeClearFailedMessage, exception.GetType().Name);
        }
    }

    private static bool IsOriginAllowed(string? origin, KcDevicesOptions settings) =>
        origin is null || (settings.OriginMode == DeviceOriginMode.AllowList && KcAllowedOrigins.IsListed(origin, settings.AllowedOrigins));
}
