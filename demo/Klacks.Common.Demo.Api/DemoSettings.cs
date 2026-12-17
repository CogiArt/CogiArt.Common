// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Demo.Api;

/// <summary>
/// The demo's configuration keys and its request header. <see cref="SpeechSectionKey"/> is bound into the library's speech options
/// (the addresses of the fake services); <see cref="CorrectionModeKey"/> picks the behaviour of the demo's correction model. The header stands for the CSRF or session check a real app attaches to its
/// write endpoints; the demo asks for it on every endpoint that writes.
/// </summary>
public static class DemoSettings
{
    public const string ConnectionStringName = "Default";
    public const string SupportedUiLanguagesKey = "Demo:SupportedUiLanguages";
    public const string SpeechSectionKey = "Demo:Speech";
    public const string CorrectionModeKey = "Demo:Speech:CorrectionMode";
    public const char LanguageSeparator = ',';
    public const string RequestHeader = "X-Kc-Demo-Request";
    public const string RequestHeaderValue = "1";
    public const string MissingHeaderTitle = "The demo request header X-Kc-Demo-Request: 1 is missing.";
    public const string DesignTimeConnectionString = "Host=localhost;Port=5434;Database=klacks_common_demo;Username=postgres;Password=admin";
}