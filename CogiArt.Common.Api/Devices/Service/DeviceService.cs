// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Devices.Store;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// The owner's side of the Devices area: asks for a pairing code (bound to the owner session that asks, refused at the device limit),
/// watches and cancels it, lists, renames and revokes devices, lets a device end itself and reads the device audit. Creating and
/// cancelling a code, a rename and a revocation write an audit row with the audit value of the address (never the code). The audit
/// is read with "same address as the device's last one" or "another" per row, never the value itself. Works without HTTP; the endpoints decide who may call it.
/// </summary>
/// <param name="devices">The device store</param>
/// <param name="codes">The waiting pairing codes</param>
/// <param name="owner">The current owner</param>
/// <param name="addresses">The audit value of an address</param>
/// <param name="options">Scopes, limits, link scheme</param>
/// <param name="time">The clock</param>
public sealed class DeviceService(
    IPairedDeviceRepository devices,
    PendingPairingCodeStore codes,
    ICurrentOwnerId owner,
    DeviceAddressPseudonym addresses,
    IOptions<CogiArtCommonOptions> options,
    TimeProvider time)
{
    public const int ListLimit = 200;
    public const int MaxEventPageSize = 200;
    private const string LinkFormat = "{0}://pair?server={1}&code={2}";

    /// <param name="sessionId">The owner session that asks; the code dies with it</param>
    /// <param name="label">The owner's name for the device, or null/empty for none</param>
    /// <param name="scope">The scope the device gets, or null for the default scope</param>
    /// <param name="serverOrigin">The origin the link names</param>
    /// <param name="ip">The owner's address, for the audit</param>
    /// <param name="cancellationToken">Ends the count early</param>
    public async Task<DeviceCodeResult> CreateCodeAsync(
        Guid sessionId, string? label, string? scope, string serverOrigin, string? ip, CancellationToken cancellationToken)
    {
        var settings = options.Value.Devices;
        var cleanLabel = DeviceText.CleanLine(label, DevicesFieldLimits.LabelLength);
        if (cleanLabel is null && !string.IsNullOrWhiteSpace(label))
        {
            return new DeviceCodeResult(DeviceCodeOutcome.InvalidLabel);
        }

        var effectiveScope = scope ?? settings.DefaultScope;
        if (effectiveScope is null || !settings.Scopes.Contains(effectiveScope, StringComparer.Ordinal))
        {
            return new DeviceCodeResult(DeviceCodeOutcome.InvalidScope);
        }

        var now = Now();
        if (await devices.CountActiveAsync(owner.Value, DeviceExpiry.At(now, settings), cancellationToken) >= settings.MaxActiveDevices)
        {
            return new DeviceCodeResult(DeviceCodeOutcome.TooManyDevices);
        }

        await devices.AddEventsAsync([DeviceAudit.Event(DeviceEventKind.CodeCreated, now, await addresses.OfAsync(ip))]);
        var lifetime = TimeSpan.FromMinutes(settings.PairingCodeLifetimeMinutes);
        var code = codes.Create(owner.Value, sessionId, cleanLabel, effectiveScope, now, lifetime);
        var link = settings.LinkScheme is null
            ? null
            : string.Format(
                CultureInfo.InvariantCulture, LinkFormat, settings.LinkScheme, Uri.EscapeDataString(serverOrigin), Uri.EscapeDataString(code));
        return new DeviceCodeResult(DeviceCodeOutcome.Created, new DeviceCodeCreated(code, now + lifetime, link));
    }

    public PairingCodeStatus CodeStatus() => codes.Status(owner.Value, Now());

    /// <param name="ip">The owner's address, for the audit</param>
    public async Task CancelCodeAsync(string? ip)
    {
        if (codes.Cancel(owner.Value))
        {
            await devices.AddEventsAsync([DeviceAudit.Event(DeviceEventKind.CodeCancelled, Now(), await addresses.OfAsync(ip))]);
        }
    }

    public async Task<IReadOnlyList<DeviceSummary>> ListAsync(CancellationToken cancellationToken)
    {
        var expiry = DeviceExpiry.At(Now(), options.Value.Devices);
        var stored = await devices.ListAsync(owner.Value, ListLimit, cancellationToken);
        return stored.Select(device => new DeviceSummary(
                device.Id, device.Name, device.Label, device.Os, device.Arch, device.Scope, device.DisplaySuffix, device.StateAt(expiry),
                device.CreatedUtc, device.LastUsedUtc, device.RevokedUtc, device.LastSeenIp, device.Origin))
            .ToList();
    }

    /// <param name="id">The device</param>
    /// <param name="label">The new label, or null/empty to clear it</param>
    /// <param name="ip">The owner's address, for the audit pseudonym</param>
    public async Task<DeviceRenameOutcome> RenameAsync(Guid id, string? label, string? ip)
    {
        var cleanLabel = DeviceText.CleanLine(label, DevicesFieldLimits.LabelLength);
        if (cleanLabel is null && !string.IsNullOrWhiteSpace(label))
        {
            return DeviceRenameOutcome.InvalidLabel;
        }

        return await devices.RenameAsync(owner.Value, id, cleanLabel, DeviceAudit.Event(DeviceEventKind.Renamed, Now(), await addresses.OfAsync(ip)))
            ? DeviceRenameOutcome.Renamed
            : DeviceRenameOutcome.NotFound;
    }

    /// <param name="id">The device</param>
    /// <param name="ip">The owner's address, for the audit pseudonym</param>
    /// <returns>False when the owner has no such device</returns>
    public async Task<bool> RevokeAsync(Guid id, string? ip)
    {
        var now = Now();
        return await devices.RevokeAsync(owner.Value, id, now, DeviceAudit.Event(DeviceEventKind.Revoked, now, await addresses.OfAsync(ip)));
    }

    /// <summary>A device ends itself (its own token signed the request in).</summary>
    /// <param name="deviceId">The calling device</param>
    /// <param name="ownerId">Its owner</param>
    /// <param name="ip">The device's address, for the audit pseudonym</param>
    public async Task<bool> RevokeSelfAsync(Guid deviceId, int ownerId, string? ip)
    {
        var now = Now();
        return await devices.RevokeAsync(ownerId, deviceId, now, DeviceAudit.Event(DeviceEventKind.SelfRevoked, now, await addresses.OfAsync(ip)));
    }

    /// <param name="page">The page, from 1</param>
    /// <param name="pageSize">Rows per page, 1 to <see cref="MaxEventPageSize"/></param>
    /// <param name="cancellationToken">Ends the read early</param>
    public async Task<IReadOnlyList<DeviceEventSummary>> ListEventsAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var size = Math.Clamp(pageSize, 1, MaxEventPageSize);
        var skip = (Math.Max(page, 1) - 1) * size;
        var rows = await devices.ListEventsAsync(skip, size, cancellationToken);
        var lastAddresses = await LastAddressValuesAsync(rows, cancellationToken);
        return rows.Select(row => new DeviceEventSummary(
                row.Id, row.OccurredUtc, row.Kind, row.DeviceId, row.DeviceName, Compare(row, lastAddresses)))
            .ToList();
    }

    private static DeviceEventAddress? Compare(DeviceEvent row, IReadOnlyDictionary<Guid, string> lastAddresses) =>
        row.IpHash is null || row.DeviceId is not { } deviceId || !lastAddresses.TryGetValue(deviceId, out var last)
            ? null
            : string.Equals(row.IpHash, last, StringComparison.Ordinal) ? DeviceEventAddress.Same : DeviceEventAddress.Other;

    private async Task<IReadOnlyDictionary<Guid, string>> LastAddressValuesAsync(IReadOnlyList<DeviceEvent> rows, CancellationToken cancellationToken)
    {
        var wanted = rows.Where(row => row.IpHash is not null).Select(row => row.DeviceId).OfType<Guid>().ToHashSet();
        var values = new Dictionary<Guid, string>();
        if (wanted.Count == 0)
        {
            return values;
        }

        foreach (var device in await devices.ListAsync(owner.Value, ListLimit, cancellationToken))
        {
            if (wanted.Contains(device.Id) && await addresses.OfAsync(device.LastSeenIp) is { } value)
            {
                values[device.Id] = value;
            }
        }

        return values;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
