// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.IO.Pipes;
using System.Net.Sockets;
using CogiArt.Common.Api.Mcp.Tokens;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// A real process, started by the shell of the system: only an output that goes into a pipe counts as one; a file and the null device do
/// not. Runs on Windows and Linux.
/// </summary>
[TestFixture]
public class StandardOutputPipeTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("kc-output-pipe-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task An_output_into_another_program_is_a_pipe() =>
        (await ProbeAsync(OperatingSystem.IsWindows() ? "| findstr x" : "| cat")).ShouldContain(Program.PipeAnswer);

    [Test]
    public async Task An_output_into_a_file_is_none() =>
        (await ProbeAsync($"> \"{Path.Combine(_folder, "out.txt")}\"")).ShouldContain(Program.OtherAnswer);

    [Test]
    public async Task An_output_into_nothing_is_none() =>
        (await ProbeAsync(OperatingSystem.IsWindows() ? "> nul" : "> /dev/null")).ShouldContain(Program.OtherAnswer);

    [Test]
    [Platform("Win")]
    public void On_Windows_a_socket_and_a_terminal_pipe_of_msys_or_cygwin_are_none()
    {
        using var anonymous = new AnonymousPipeServerStream(PipeDirection.Out);
        using var msys = new NamedPipeServerStream($"msys-{Guid.NewGuid():N}-pty0-to-master");
        using var cygwin = new NamedPipeServerStream($"cygwin-{Guid.NewGuid():N}-pty0-to-master");
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

        StandardOutputPipe.IsWindowsPipe(anonymous.SafePipeHandle.DangerousGetHandle()).ShouldBeTrue();
        StandardOutputPipe.IsWindowsPipe(msys.SafePipeHandle.DangerousGetHandle()).ShouldBeFalse();
        StandardOutputPipe.IsWindowsPipe(cygwin.SafePipeHandle.DangerousGetHandle()).ShouldBeFalse();
        StandardOutputPipe.IsWindowsPipe(socket.Handle).ShouldBeFalse();
    }

    private static async Task<string> ProbeAsync(string target)
    {
        var line = $"\"{Environment.ProcessPath}\" \"{typeof(Program).Assembly.Location}\" {Program.OutputPipeProbe} {target}";
        if (!Path.GetFileNameWithoutExtension(Environment.ProcessPath!).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            line = $"dotnet \"{typeof(Program).Assembly.Location}\" {Program.OutputPipeProbe} {target}";
        }

        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/d /s /c \"{line}\"")
            : new ProcessStartInfo("/bin/sh", ["-c", line]);
        start.RedirectStandardError = true;
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        using var process = Process.Start(start).ShouldNotBeNull();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var answer = await process.StandardError.ReadToEndAsync(deadline.Token);
        await process.WaitForExitAsync(deadline.Token);
        return answer;
    }
}
