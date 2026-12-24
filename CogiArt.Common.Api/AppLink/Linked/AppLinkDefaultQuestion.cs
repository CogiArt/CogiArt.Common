// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The question whether the source's default model replaces the own one, local or not.</summary>
/// <param name="ModelId">The offered model</param>
/// <param name="Name">Its name</param>
/// <param name="OwnName">The name of the own default model</param>
/// <param name="OwnOff">True when the own one cannot be kept as it is: switched off, without its key, or its provider was replaced by one that is not local</param>
/// <param name="Provider">The name of the provider the offered model belongs to</param>
/// <param name="Host">Host of that provider's address; the name is free to choose, the host says where data goes</param>
public sealed record AppLinkDefaultQuestion(string ModelId, string Name, string OwnName, bool OwnOff = false, string Provider = "", string Host = "");
