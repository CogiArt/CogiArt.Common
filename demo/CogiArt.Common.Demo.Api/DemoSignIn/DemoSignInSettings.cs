// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>The keys, names and demo routes of the shared sign-in demo.</summary>
public static class DemoSignInSettings
{
    public const string RoleKey = "Demo:SignIn:Role";
    public const string AddressKey = "Demo:SignIn:Address";
    public const string ReturnOriginKey = "Demo:SignIn:ReturnOrigin";
    public const string FreshProofKey = "Demo:SignIn:FreshProof";
    public const string SensitiveRoute = "api/demo/sensitive";
    public const string EmergencyLinkFileKey = "Demo:SignIn:EmergencyLinkFile";
    public const string SourceConnectionName = "SignInSource";
    public const string LinkedConnectionName = "SignInLinked";
    public const string SourceName = "Sign-in demo source";
    public const string AppName = "Sign-in demo linked app";
    public const string SourceCookie = "kc_demo_source_owner_session";
    public const string LinkedCookie = "kc_demo_linked_owner_session";
    public const string LinkSecretPurpose = "CogiArt.Common.Demo.SignIn.Link.v1";
    public const string SignOutEverywhereRoute = "api/demo/sign-in/sign-out-everywhere";
}
