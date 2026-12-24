// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// Holds the one-time setup code in memory only as its SHA-256 and writes the code itself only to the code file
/// (<c>Auth.SetupCodeFile</c>; outside Windows with mode 0600 through a temporary file, a new folder with 0700); the log only says how to
/// show the setup link (<see cref="SetupCodeRules.LinkSwitch"/>), never the code. <see cref="Issue"/> keeps a code still in the file, so a
/// restart keeps the setup link; a code lives at most <see cref="SetupCodeRules.MaxAgeDays"/> days from the file's last write time (a time
/// in the future counts as expired) and is replaced at the start, at the next check or when <see cref="RenewIfExpired"/> runs. After
/// <see cref="SetupCodeRules.MaxFailedAttempts"/> wrong candidates every check is blocked for <see cref="SetupCodeRules.BlockMinutes"/>
/// minutes (one window for all callers). Ported from the reference app; thread-safe.
/// </summary>
/// <param name="options">The Auth and hosting options: whether a code is required and where its file is</param>
/// <param name="time">The clock of the block window and the code age</param>
/// <param name="logger">Receives the hint to the setup link and the outcome kinds, never the code</param>
/// <param name="page">The page that leads to the setup link; it goes with its code</param>
public sealed class SetupCodeGate(IOptions<CogiArtCommonOptions> options, TimeProvider time, ILogger<SetupCodeGate> logger, SetupLinkFile? page = null)
    : ISetupCodeGate
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerFolder = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly Lock _lock = new();
    private byte[]? _hash;
    private int _failures;
    private DateTimeOffset? _blockedUntil;
    private DateTimeOffset _issuedUtc;
    private bool _renewalFailed;

    public bool IsRequired => options.Value.Auth.NeedsSetupCode(options.Value.Hosting);

    private string FilePath => options.Value.Auth.SetupCodeFile!;

    public void Issue()
    {
        if (!IsRequired)
        {
            return;
        }

        lock (_lock)
        {
            var now = time.GetUtcNow();
            if (ReadKeptCode(now) is { } kept)
            {
                _hash = Hash(kept.Code);
                _issuedUtc = kept.IssuedUtc;
            }
            else
            {
                MakeNewCode(now);
            }

            _renewalFailed = false;
            _failures = 0;
            _blockedUntil = null;
            logger.LogWarning("The owner setup is open: start the app with {SetupLinkSwitch} on this machine to show the setup link.", SetupCodeRules.LinkSwitch);
        }
    }

    public SetupCodeVerdict Verify(string? candidate)
    {
        lock (_lock)
        {
            if (!IsRequired || _hash is null)
            {
                return new SetupCodeVerdict(SetupCodeCheck.Refused, null);
            }

            var now = time.GetUtcNow();
            RenewWhenExpired(now);
            if (_hash is null)
            {
                return new SetupCodeVerdict(SetupCodeCheck.Refused, null);
            }

            if (_blockedUntil is { } until)
            {
                if (now < until)
                {
                    return new SetupCodeVerdict(SetupCodeCheck.Blocked, until - now);
                }

                _blockedUntil = null;
                _failures = 0;
            }

            var normalized = Normalize(candidate);
            if (normalized is not null && CryptographicOperations.FixedTimeEquals(Hash(normalized), _hash))
            {
                return new SetupCodeVerdict(SetupCodeCheck.Accepted, null);
            }

            _failures++;
            logger.LogWarning("Owner setup refused: the setup code is wrong or missing");
            if (_failures >= SetupCodeRules.MaxFailedAttempts)
            {
                _blockedUntil = now.AddMinutes(SetupCodeRules.BlockMinutes);
                logger.LogWarning("Owner setup blocked for {BlockMinutes} minutes after {MaxFailedAttempts} wrong setup codes",
                    SetupCodeRules.BlockMinutes, SetupCodeRules.MaxFailedAttempts);
            }

            return new SetupCodeVerdict(SetupCodeCheck.Refused, null);
        }
    }

    public void RenewIfExpired()
    {
        if (!IsRequired)
        {
            return;
        }

        lock (_lock)
        {
            RenewWhenExpired(time.GetUtcNow());
        }
    }

    public void Retire()
    {
        if (!IsRequired)
        {
            return;
        }

        lock (_lock)
        {
            _hash = null;
            _renewalFailed = false;
            _failures = 0;
            _blockedUntil = null;
            page?.Remove();
            if (!SetupCodeFile.TryDelete(FilePath))
            {
                logger.LogWarning("The setup code file could not be deleted after the setup; delete it by hand: {SetupCodeFile}", FilePath);
            }
        }
    }

    internal static string? Normalize(string? candidate)
    {
        if (candidate is null || candidate.Length > SetupCodeRules.MaxInputLength)
        {
            return null;
        }

        var compact = new StringBuilder(SetupCodeRules.Length);
        foreach (var character in candidate.Where(character => !char.IsWhiteSpace(character) && character != SetupCodeRules.GroupSeparator))
        {
            compact.Append(char.ToUpperInvariant(character));
        }

        return compact.Length == SetupCodeRules.Length ? compact.ToString() : null;
    }

    internal static string Format(string code) =>
        string.Join(SetupCodeRules.GroupSeparator, code.Chunk(SetupCodeRules.GroupLength).Select(group => new string(group)));

    private static bool IsExpired(DateTimeOffset issuedUtc, DateTimeOffset now) =>
        issuedUtc > now || now - issuedUtc >= TimeSpan.FromDays(SetupCodeRules.MaxAgeDays);

    private void RenewWhenExpired(DateTimeOffset now)
    {
        if (!_renewalFailed && (_hash is null || !IsExpired(_issuedUtc, now)))
        {
            return;
        }

        try
        {
            MakeNewCode(now);
            _renewalFailed = false;
            logger.LogWarning("The setup code was older than {MaxAgeDays} days and was replaced: start the app with {SetupLinkSwitch} to show the new setup link.",
                SetupCodeRules.MaxAgeDays, SetupCodeRules.LinkSwitch);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _hash = null;
            _renewalFailed = true;
            logger.LogWarning("The expired setup code could not be replaced ({ExceptionType}); the next check tries again", exception.GetType().Name);
        }
    }

    private void MakeNewCode(DateTimeOffset now)
    {
        var code = RandomNumberGenerator.GetString(SetupCodeRules.Alphabet, SetupCodeRules.Length);
        page?.Remove();
        WriteFile(Format(code), now);
        _hash = Hash(code);
        _issuedUtc = now;
    }

    private KeptSetupCode? ReadKeptCode(DateTimeOffset now)
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            var issuedUtc = new DateTimeOffset(File.GetLastWriteTimeUtc(FilePath), TimeSpan.Zero);
            if (IsExpired(issuedUtc, now) || Normalize(SetupCodeFile.ReadCode(FilePath)) is not { } code)
            {
                return null;
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(FilePath, OwnerReadWrite);
            }

            return new KeptSetupCode(code, issuedUtc);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void WriteFile(string shown, DateTimeOffset now)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(FilePath));
        if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(folder);
            }
            else
            {
                Directory.CreateDirectory(folder, OwnerFolder);
            }
        }

        var temporary = FilePath + SetupCodeRules.TemporaryFileSuffix;
        if (File.Exists(temporary))
        {
            File.Delete(temporary);
        }

        var fileOptions = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            fileOptions.UnixCreateMode = OwnerReadWrite;
        }

        try
        {
            using (var writer = new StreamWriter(temporary, Encoding.ASCII, fileOptions))
            {
                writer.WriteLine(shown);
            }

            File.SetLastWriteTimeUtc(temporary, now.UtcDateTime);
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static byte[] Hash(string code) => SHA256.HashData(Encoding.ASCII.GetBytes(code));
}