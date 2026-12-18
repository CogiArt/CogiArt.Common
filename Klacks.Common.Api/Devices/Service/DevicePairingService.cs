// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Core.Tokens;
using Klacks.Common.Api.Devices.Pairing;
using Klacks.Common.Api.Devices.Store;
using Klacks.Common.Api.Hosting;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Devices.Service;

/// <summary>
/// The anonymous pairing step. In this order: the origin rule (refused before anything counts), the device name (refused before anything
/// counts), the client address (a request whose address cannot be determined is refused, so no shared "unknown" counter can lock every
/// client out), the brake of the client address (counted before the code is looked at; a pairing clears it), the global failure interval
/// of the code store (refused before any code counts), the code (every try counts on every waiting code; a code that reaches its limit is
/// burnt and audited), then one transaction that checks the code's session and the
/// device limit and stores the device with its audit row. A code that was right but could not be used goes back to waiting (device limit,
/// or any failure of the store); a code whose session ended is dropped. Only the token's hash is stored; the token is returned once.
/// </summary>
/// <param name="devices">The device store</param>
/// <param name="codes">The waiting pairing codes</param>
/// <param name="brake">The persistent brake (the address counter of the pairing route)</param>
/// <param name="options">Prefix, limits, origin rule</param>
/// <param name="time">The clock</param>
public sealed class DevicePairingService(
    IPairedDeviceRepository devices,
    PendingPairingCodeStore codes,
    IAuthThrottleRepository brake,
    IOptions<KlacksCommonOptions> options,
    TimeProvider time)
{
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

        if (tried.Burnt.Count > 0)
        {
            await devices.AddEventsAsync(tried.Burnt.Select(_ => DeviceAudit.Event(DeviceEventKind.CodeBurnt, now, client.Ip)).ToList());
        }

        if (tried.Code is not { } code)
        {
            return new DevicePairResult(DevicePairOutcome.CodeInvalid);
        }

        return await StoreAsync(code, name, request, client, counter, now);
    }

    private async Task<DevicePairResult> StoreAsync(
        PendingPairingCode code, string name, DevicePairRequest request, DeviceClient client, IReadOnlyList<AuthThrottleCounter> counter, DateTime now)
    {
        var settings = options.Value.Devices;
        var generated = KcTokenGenerator.Generate(settings.TokenPrefix);
        var device = new PairedDevice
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
        DeviceAddOutcome outcome;
        try
        {
            outcome = await devices.AddAsync(
                device, code.SessionId, settings.MaxActiveDevices, DeviceExpiry.At(now, settings), DeviceAudit.Event(DeviceEventKind.Paired, now, client.Ip));
        }
        catch
        {
            codes.Release(code);
            throw;
        }

        switch (outcome)
        {
            case DeviceAddOutcome.Added:
                codes.Complete(code, device.Id);
                await brake.ClearAsync(counter);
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

    private static bool IsOriginAllowed(string? origin, KcDevicesOptions settings) =>
        origin is null || (settings.OriginMode == DeviceOriginMode.AllowList && KcAllowedOrigins.IsListed(origin, settings.AllowedOrigins));
}
