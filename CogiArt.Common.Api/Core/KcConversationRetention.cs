// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The times a stored conversation may live, counted from its last message. The one in force is a setting of the owner, the same in
/// all linked apps: <see cref="IConversationRetention"/> says it.
/// </summary>
public static class KcConversationRetention
{
    public const int DefaultDays = 92;

    private const int FiveDays = 5;
    private const int ThirtyDays = 30;
    private const int HalfYearDays = 180;
    private const int YearDays = 365;

    public static IReadOnlyList<int> Choices { get; } = [FiveDays, ThirtyDays, DefaultDays, HalfYearDays, YearDays];

    public static bool IsChoice(int days) => Choices.Contains(days);
}
