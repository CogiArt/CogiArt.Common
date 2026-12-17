// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Core;

/// <summary>
/// The optional areas whose tables <see cref="KlacksCommonModelBuilderExtensions.ApplyKlacksCommonConfigurations"/> adds to the
/// app's model; the preferences and the speech tables are always added.
/// </summary>
[Flags]
public enum KlacksCommonAreas
{
    None = 0,
    Llm = 1,
}
