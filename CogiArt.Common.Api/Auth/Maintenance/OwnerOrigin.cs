// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>Whose sign-in the stored owner has: none stored, one of this app with a password of its own, or the house's.</summary>
public enum OwnerOrigin
{
    None,
    Own,
    House,
}
