// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Names the device of a sign-in from its User-Agent with fixed patterns, as a pair from the closed vocabulary. The User-Agent is only
/// searched (its first <see cref="OwnerSessionDefaults.UserAgentScanLength"/> characters) and never stored, logged or shown. The order of
/// the checks matters: iPhone and iPad call themselves "like Mac OS X", Android calls itself Linux, Edge and most others call themselves
/// Chrome and Safari.
/// </summary>
public static class UserAgentClassifier
{
    private const string IPhoneMarker = "iPhone";
    private const string IPadMarker = "iPad";
    private const string AndroidMarker = "Android";
    private const string WindowsMarker = "Windows";
    private const string MacintoshMarker = "Macintosh";
    private const string MacOsMarker = "Mac OS X";
    private const string LinuxMarker = "Linux";
    private static readonly string[] EdgeMarkers = ["Edg/", "EdgA/", "EdgiOS/"];
    private static readonly string[] FirefoxMarkers = ["Firefox/", "FxiOS/"];
    private static readonly string[] ChromeMarkers = ["Chrome/", "CriOS/", "Chromium/"];
    private static readonly string[] SafariMarkers = ["Safari/"];

    /// <param name="userAgent">The User-Agent header of the request, or null</param>
    public static (DevicePlatform Platform, DeviceBrowser Browser) Classify(string? userAgent)
    {
        if (string.IsNullOrEmpty(userAgent))
        {
            return (DevicePlatform.Unknown, DeviceBrowser.Other);
        }

        var scanned = userAgent.Length > OwnerSessionDefaults.UserAgentScanLength ? userAgent[..OwnerSessionDefaults.UserAgentScanLength] : userAgent;
        return (PlatformOf(scanned), BrowserOf(scanned));
    }

    private static DevicePlatform PlatformOf(string text) =>
        Has(text, IPhoneMarker) ? DevicePlatform.IPhone
        : Has(text, IPadMarker) ? DevicePlatform.IPad
        : Has(text, AndroidMarker) ? DevicePlatform.Android
        : Has(text, WindowsMarker) ? DevicePlatform.Windows
        : Has(text, MacintoshMarker) || Has(text, MacOsMarker) ? DevicePlatform.MacOs
        : Has(text, LinuxMarker) ? DevicePlatform.Linux
        : DevicePlatform.Unknown;

    private static DeviceBrowser BrowserOf(string text) =>
        HasAny(text, EdgeMarkers) ? DeviceBrowser.Edge
        : HasAny(text, FirefoxMarkers) ? DeviceBrowser.Firefox
        : HasAny(text, ChromeMarkers) ? DeviceBrowser.Chrome
        : HasAny(text, SafariMarkers) ? DeviceBrowser.Safari
        : DeviceBrowser.Other;

    private static bool HasAny(string text, string[] markers) => markers.Any(marker => Has(text, marker));

    private static bool Has(string text, string marker) => text.Contains(marker, StringComparison.Ordinal);
}