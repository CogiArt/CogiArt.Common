// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>Fixed values computed outside .NET with Node's crypto module (own length prefixing and GUID text).</summary>
internal static class SignInVectors
{
    public const string LinkKey = "oKGio6SlpqeoqaqrrK2ur6ChoqOkpaanqKmqq6ytrq8";
    public const string RequestNumber = "yMfGxcTDwsHAv769vLu6ubi3trW0s7KxsK-urayrqqk";
    public const string Verifier = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";
    public const string ReleaseValue = "ICEiIyQlJicoKSorLC0uLzAxMjM0NTY3ODk6Ozw9Pj8";
    public const string Reference = "MzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzMzM";
    public const string VerifierHash = "630dcd2966c4336691125448bbb25b4ff412a49c732db2c8abc1b8581bd710dd";
    public const string ReleaseValueHash = "72dbb7336c76780023f83da4c355f2eeea85733b13d3477697917790c1229084";

    public const string Request =
        "cogiart-signin1.11111111222233334444555555555555.aaaaaaaabbbbccccddddeeeeeeeeeeee."
        + "630dcd2966c4336691125448bbb25b4ff412a49c732db2c8abc1b8581bd710dd.open";

    public const string Approval =
        """{"version":1,"nonce":"AQEBAQEBAQEBAQEB","cipher":"irvTEL3BPB-maj2LYK8vhnTx83rRBGljNmM0BpgyzatgAdmJTDm7eVo-1pnAKV2jGe852iYe0EfTqyxa9a5TlKaimHvLOki3BHiAiM27UHqGndO5Agh04nt6LMhcexVCCZ7eRPf3_y3ghQsb-faPerPoY_o0b5QwCetQB-bVP52XLYy8w_LKYoJ6j8_Msqw","tag":"d2lWEqrHyCjHIwB14D_j2Q"}""";

    public const string Status =
        """{"version":1,"nonce":"AgICAgICAgICAgIC","cipher":"fRfE9XXeOCA3JYoj3U8sNwFrg_bs2v4uxYRNN6CAaxcLNlo_d5IxMtiV-dr0pG0O2r-fmVLzWD-2aNgMKXjTHtGjJ2KN5e25hwSQAWyZLztgBtizHspLCgbLEfuthTmGoE9o","tag":"yCbYXdTg72RImo_2JTrHOA"}""";

    public const string SignOff =
        """{"version":1,"nonce":"AwMDAwMDAwMDAwMD","cipher":"X3T8F0tPM_bejh_NLiktm7UvFmNN47leNJW-ZynuBB3ZyALX3M4ur3UibVPDhq-u4U82PZCSFFGWJwKLWdvDWfy2ZJzplLQJ9b8Zi2jKIPFacxYpAFi_KigNvyEee48H2HF8aqPq","tag":"a7JQAJVzggo9kfVi3Zlx8A"}""";

    public static readonly Guid LinkId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    public static readonly Guid AttemptId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
}
