// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// The demo's configuration keys and its request header. <see cref="SpeechSectionKey"/> is bound into the library's speech options
/// (the addresses of the fake services); <see cref="CorrectionModeKey"/> picks the behaviour of the demo's correction model, <see cref="VoiceModeKey"/> the one of its stand-in voice, and <see cref="FakeCloudProviderKey"/> names a stand-in cloud provider (empty: none), and <see cref="LlmSectionKey"/> is bound into the library's LLM options. The header stands for the CSRF or session check a real app attaches to its
/// write endpoints; the demo asks for it on every endpoint that writes. <see cref="DataProtectionApplicationName"/> and
/// <see cref="SecretPurpose"/> protect the stored LLM keys, as an app sets its own. <see cref="AuthSectionKey"/> is bound into the library's Auth options;
/// <see cref="AuthSecretPurpose"/> protects the authenticator secret and <see cref="TotpIssuer"/> names the demo in the authenticator app.
/// <see cref="HostingSectionKey"/> is bound into the
/// library's hosting options (the server profile, appsettings.Server.json); <see cref="KeyRingCertificateKey"/> and
/// <see cref="KeyRingCertificatePasswordKey"/> name a PKCS#12 file that protects the server key ring (required off Windows).
/// <see cref="OutboundAddressGuardSectionKey"/> is bound into the library's outbound address guard (off unless configured);
/// <see cref="LlmLoopbackOnlyKey"/> = false drops the demo's own loopback-only rule of the LLM clients (default on), so a test setup
/// such as deploy/linux-check can let the guard alone decide which internal address a provider may reach.
/// </summary>
public static class DemoSettings
{
    public const string ConnectionStringName = "Default";
    public const string SupportedUiLanguagesKey = "Demo:SupportedUiLanguages";
    public const string SpeechSectionKey = "Demo:Speech";
    public const string CorrectionModeKey = "Demo:Speech:CorrectionMode";
    public const string VoiceModeKey = "Demo:Speech:VoiceMode";
    public const string InstallModeKey = "Demo:Speech:InstallMode";
    public const string InstallSecondsKey = "Demo:Speech:InstallSeconds";
    public const string FakeCloudProviderKey = "Demo:Speech:FakeCloudProvider";
    public const string FakeCloudUrlKey = "Demo:Speech:FakeCloudUrl";
    public const string LlmSectionKey = "Demo:Llm";
    public const string McpSectionKey = "Demo:Mcp";
    public const string AuthSectionKey = "Demo:Auth";
    public const string AuthSecretPurpose = "CogiArt.Common.Demo.Auth.v1";
    public const string TotpIssuer = "CogiArt Common Demo";
    public const string HostingSectionKey = "Demo:Hosting";
    public const string OutboundAddressGuardSectionKey = "Demo:OutboundAddressGuard";
    public const string LlmLoopbackOnlyKey = "Demo:LlmLoopbackOnly";
    public const string KeyRingCertificateKey = "Demo:KeyRingCertificate";
    public const string KeyRingCertificatePasswordKey = "Demo:KeyRingCertificatePassword";
    public const string McpTokenPrefix = "demo_mcp_";
    public const string McpServerName = "cogiart-common-demo";
    public const string DevicesSectionKey = "Demo:Devices";
    public const string DeviceTokenPrefix = "demo_dev_";
    public const string DeviceScope = "demo";
    public const string DeviceLinkScheme = "kc-demo";
    public const string DevicePingRoute = "api/demo/device/ping";
    public const string FakeSttAdminKey = "demo-fake-stt-admin-key";
    public const char LanguageSeparator = ',';
    public const string RequestHeader = "X-Kc-Demo-Request";
    public const string RequestHeaderValue = "1";
    public const string MissingHeaderTitle = "The demo request header X-Kc-Demo-Request: 1 is missing.";
    public const string DataProtectionApplicationName = "CogiArt.Common.Demo";
    public const string SecretPurpose = "CogiArt.Common.Demo.Secrets.v1";
    public const string DesignTimeConnectionString = "Host=localhost;Port=5434;Database=cogiart_common_demo;Username=postgres;Password=admin";
}