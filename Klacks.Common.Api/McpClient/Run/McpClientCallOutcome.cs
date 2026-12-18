// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Run;

/// <summary>
/// The closed list of what a tool call of a run can end in. Only <see cref="Ok"/> and <see cref="ToolError"/> carry the server's
/// content (framed as untrusted); <see cref="RequiresConfirmation"/> carries the pending call; every other value is a refusal before the
/// network or a failure of the transport, told by status code and exception type only.
/// </summary>
public enum McpClientCallOutcome : short
{
    Ok = 0,
    ToolError = 1,
    RequiresConfirmation = 2,
    ToolUnknown = 3,
    ToolOff = 4,
    ToolChanged = 5,
    ConnectionDisabled = 6,
    CallBudgetExceeded = 7,
    Busy = 8,
    RepeatedWriteRefused = 9,
    ArgumentsTooLarge = 10,
    ArgumentsInvalid = 11,
    SecretInArguments = 12,
    PendingNotFound = 13,
    Unauthorized = 14,
    Unreachable = 15,
    AddressRefused = 16,
    Redirected = 17,
    Timeout = 18,
    ResponseTooLarge = 19,
    ProtocolError = 20,
    ServerError = 21,
    Declined = 22,
    TokenUnreadable = 23,
    TooManyPendingCalls = 24,
    ServerChanged = 25,
}
