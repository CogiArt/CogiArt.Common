// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class SharedPictureRulesTests
{
    [Test]
    public void A_small_jpeg_passes() => SharedPictureRules.IsAcceptable(TestPictures.Jpeg()).ShouldBeTrue();

    [Test]
    public void Anything_else_is_refused()
    {
        var jpeg = TestPictures.Jpeg();
        byte[][] refused =
        [
            [],
            Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script/></svg>"),
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            jpeg[..^2],
            jpeg[2..],
            [0xFF, 0xD8, 0xFF, 0xD9],
            TestPictures.Jpeg(width: 0),
            TestPictures.Jpeg(width: SharedPictureRules.MaxSidePixels + 1),
            TestPictures.Jpeg(height: SharedPictureRules.MaxSidePixels + 1),
            TestPictures.Jpeg(padding: SharedPictureRules.MaxBytes),
        ];

        refused.ShouldAllBe(picture => !SharedPictureRules.IsAcceptable(picture));
    }

    [Test]
    public void A_cut_segment_is_refused_without_an_error() =>
        SharedPictureRules.IsAcceptable([0xFF, 0xD8, 0xFF, 0xE0, 0xFF, 0xFF, 0xFF, 0xD9]).ShouldBeFalse();
}
