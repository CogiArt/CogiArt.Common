// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Outbound;

/// <summary>
/// Thrown by the connect step of the outbound address guard when a resolved address is private, loopback, link-local or otherwise
/// internal and not on the allow-list. The message is fixed and names neither the address nor the URL (a key can sit in a query). It
/// is no <see cref="IOException"/>, so nothing retries it as a network error. The handler wraps it in an
/// <see cref="HttpRequestException"/>; <see cref="IsIn"/> finds it in the chain. The model update reports it as its own category
/// (<c>AddressNotAllowed</c>), never as the app's refusal (<c>DestinationNotApproved</c>).
/// </summary>
public sealed class KcOutboundAddressRefusedException() : Exception(RefusedMessage)
{
    public const string RefusedMessage = "Address not allowed: private network; add it to the allowed local endpoints.";

    /// <param name="exception">The failure of a request</param>
    /// <returns>True when the failure, or one of its inner exceptions, is the guard's refusal</returns>
    public static bool IsIn(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is KcOutboundAddressRefusedException)
            {
                return true;
            }
        }

        return false;
    }
}
