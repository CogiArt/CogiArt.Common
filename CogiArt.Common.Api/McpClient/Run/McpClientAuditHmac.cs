// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Core.Audit;
using CogiArt.Common.Api.McpClient.Store;
using Microsoft.AspNetCore.DataProtection;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The McpClient area's keyed HMAC of audited arguments and results (<see cref="KcAuditKeyring"/> under the area's own purpose), so the
/// audit can tell equal calls apart without storing their text.
/// </summary>
/// <param name="store">The area's key row</param>
/// <param name="protection">The app's Data Protection</param>
/// <param name="cache">The area's opened key for the process</param>
/// <param name="time">The clock of a new key</param>
public sealed class McpClientAuditHmac(IKcAuditKeyStore store, IDataProtectionProvider protection, McpClientAuditKeyCache cache, TimeProvider time)
{
    public const string Purpose = "CogiArt.Common.McpClient.AuditHmac.v1";
    private readonly KcAuditKeyring _keyring = new(store, protection.CreateProtector(Purpose), cache.Value, time);

    public Task<string> OfAsync(string text) => _keyring.HmacAsync(Encoding.UTF8.GetBytes(text));

    public override string ToString() => nameof(McpClientAuditHmac);
}
