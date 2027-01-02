// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>One page that can be shown on request, as its app's role and its fixed name.</summary>
public sealed record KcShownPage(string Role, string Name);
