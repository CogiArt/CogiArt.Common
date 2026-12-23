// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>One section of shared settings the linked app takes over.</summary>
public interface IAppLinkSectionConsumer
{
    string Section { get; }

    /// <summary>Whether received content may be stored; it is refused whole otherwise.</summary>
    bool Accepts(byte[] content);

    /// <summary>Called after new content of the section was stored.</summary>
    void Taken()
    {
    }
}
