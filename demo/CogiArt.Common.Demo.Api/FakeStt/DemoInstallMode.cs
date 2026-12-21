// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The values of <c>Demo:Speech:InstallMode</c>: <see cref="Installed"/> (default) starts with every model of the stand-in speech
/// service installed (as before S3), <see cref="Slow"/> starts with none and takes <c>Demo:Speech:InstallSeconds</c> seconds
/// (default <see cref="DefaultInstallSeconds"/>) per installation, so the cards show "installing" and then "ready", and
/// <see cref="Refuse"/> starts with none and answers every installation with 502 <c>download_failed</c>, so the cards show "will be
/// tried again".
/// </summary>
public static class DemoInstallMode
{
    public const string Installed = "installed";
    public const string Slow = "slow";
    public const string Refuse = "refuse";
    public const int DefaultInstallSeconds = 20;
}