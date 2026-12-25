// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>The places of an app that can answer outside its routes, read from its source.</summary>
[TestFixture]
public class KcPipelineStepsTests
{
    [Test]
    public void Every_place_is_named_with_its_file_and_a_task_the_start_or_a_build_folder_is_not()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kc-pipeline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Web"));
        Directory.CreateDirectory(Path.Combine(folder, "obj"));
        File.WriteAllText(Path.Combine(folder, "obj", "Built.cs"), "app.Use(x);");
        File.WriteAllText(Path.Combine(folder, "Program.cs"), "app.UseMiddleware<Guard>();\napp.UseMiddleware<Other<Inner>> (1);\nawait Task.Run(() => 1);\napp.Run();");
        File.WriteAllText(
            Path.Combine(folder, "Web", "Ui.cs"), "app\n    .UseWhen(x, branch => branch.Run(y));\napp.Use(z);\napp.Use(z);\napp.Map(\"/a\", b);\nvar r = new A.Run(p);");

        KcPipelineSteps.In(folder).ShouldBe(
        [
            "Program.cs: UseMiddleware<Guard>", "Program.cs: UseMiddleware<Other<Inner>>",
            "Web/Ui.cs: Map", "Web/Ui.cs: Run", "Web/Ui.cs: Use", "Web/Ui.cs: Use", "Web/Ui.cs: UseWhen",
        ]);
    }
}
