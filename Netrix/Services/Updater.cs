using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using Netrix.Controllers;
using Netrix.Models;
using Netrix.Properties;
using Netrix.Utils;

namespace Netrix.Services;

public class Updater
{
    private string UpdateFile { get; }

    private string InstallDirectory { get; }

    private readonly string _tempDirectory;
    private static readonly string[] KeepDirectories = { "data", "mode\\Custom", "logging" };
    private static readonly string[] KeepFiles = { Constants.DisableModeDirectoryFileName };

    internal Updater(string updateFile, string installDirectory)
    {
        UpdateFile = updateFile;
        InstallDirectory = installDirectory;
        _tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        Directory.CreateDirectory(_tempDirectory);
    }

    #region Apply Update

    internal void ApplyUpdate()
    {
        var extractPath = Path.Combine(_tempDirectory, "extract");

        int exitCode;
        if ((exitCode = Extract(extractPath)) != 0)
            throw new MessageException(i18N.Translate($"7za unexpectedly exited. ({exitCode})"));

        // update archive file must have a top-level directory "Netrix"
        var updateDirectory = Path.Combine(extractPath, "Netrix");
        if (!Directory.Exists(updateDirectory))
            throw new MessageException(i18N.Translate("Update file top-level directory not exist"));

        // {_tempDirectory}/extract/Netrix/Netrix.exe
        var updateMainProgramFilePath = Path.Combine(updateDirectory, "Netrix.exe");
        if (!File.Exists(updateMainProgramFilePath))
            throw new MessageException(i18N.Translate($"Update file main program not exist"));

        try
        {
            // if the new build never reaches its window, the next start finds this marker and restores *.old
            MarkUpdatePending();
            MarkFilesOld();

            // move {tempDirectory}\extract\Netrix to install folder
            MoveFilesOver(updateDirectory, InstallDirectory);
        }
        catch (Exception e)
        {
            Log.Error(e, "Apply update failed, rolling back");
            RollbackOld();
            ClearUpdatePending(InstallDirectory);
            throw new MessageException(i18N.Translate("Update failed, the previous version was restored") + $"\n{e.Message}");
        }
    }

    /// <summary>
    ///     Written before the files of an update are replaced and deleted once the window is up. Finding it at
    ///     start means the new build never got that far.
    /// </summary>
    private static string PendingUpdatePath(string installDirectory)
    {
        return Path.Combine(installDirectory, "data", "update-pending");
    }

    private void MarkUpdatePending()
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(InstallDirectory, "data"));
            File.WriteAllText(PendingUpdatePath(InstallDirectory),
                $"{UpdateChecker.Version}{Environment.NewLine}{DateTime.UtcNow:u}{Environment.NewLine}");
        }
        catch (Exception e)
        {
            Log.Warning(e, "Could not mark the update as pending");
        }
    }

    internal static void ClearUpdatePending(string installDirectory)
    {
        try
        {
            File.Delete(PendingUpdatePath(installDirectory));
        }
        catch (Exception)
        {
            // nothing to clear, or the file is gone with the old install
        }
    }

    /// <summary>
    ///     Restore the files an interrupted update left as "*.old" when the previous start died before its
    ///     window appeared. Runs before <see cref="CleanOld" />, which would delete those backups.
    /// </summary>
    /// <returns>true when files were restored</returns>
    internal static bool RecoverInterruptedUpdate(string installDirectory)
    {
        var marker = PendingUpdatePath(installDirectory);
        if (!File.Exists(marker))
            return false;

        try
        {
            var oldFiles = Directory.GetFiles(installDirectory, "*.old", SearchOption.AllDirectories);
            foreach (var old in oldFiles)
            {
                var original = old[..^".old".Length];
                File.Delete(original);
                File.Move(old, original);
            }

            File.Delete(marker);
            Log.Error("The previous update did not reach its window, restored {Count} file(s)", oldFiles.Length);
            return oldFiles.Length > 0;
        }
        catch (Exception e)
        {
            Log.Error(e, "Restoring the previous version failed");
            return false;
        }
    }

    /// <summary>
    ///     Put every "*.old" file back over whatever replaced it
    /// </summary>
    private void RollbackOld()
    {
        foreach (var old in Directory.GetFiles(InstallDirectory, "*.old", SearchOption.AllDirectories))
            try
            {
                var original = old[..^".old".Length];
                File.Delete(original);
                File.Move(old, original);
            }
            catch (Exception e)
            {
                Log.Error(e, "failed to restore \"{File}\"", old);
            }
    }

    private void MarkFilesOld()
    {
        var keepDirFullPath = KeepDirectories.Select(d => Path.Combine(InstallDirectory, d)).ToImmutableList();

        foreach (var file in Directory.GetFiles(InstallDirectory, "*", SearchOption.AllDirectories))
        {
            if (keepDirFullPath.Any(p => file.StartsWith(p)))
                continue;

            if (KeepFiles.Contains(Path.GetFileName(file)))
                continue;

            try
            {
                File.Move(file, file + ".old");
            }
            catch (Exception e)
            {
                Log.Error(e, "failed to rename file \"{File}\"", file);
                throw;
            }
        }
    }

    private int Extract(string destDirName)
    {
        // release 7za.exe to {tempDirectory}\7za.exe
        var temp7za = Path.Combine(_tempDirectory, "7za.exe");

        if (!File.Exists(temp7za))
            File.WriteAllBytes(temp7za, Resources._7za);

        var argument = new StringBuilder($" x \"{UpdateFile}\" -o\"{destDirName}\" -y");
        var process = Process.Start(new ProcessStartInfo(temp7za, argument.ToString())
        {
            UseShellExecute = false
        })!;

        process.WaitForExit();
        return process.ExitCode;
    }

    private static void MoveFilesOver(string source, string target)
    {
        foreach (string directory in Directory.GetDirectories(source))
        {
            string dirName = Path.GetFileName(directory);

            if (!Directory.Exists(Path.Combine(target, dirName)))
                Directory.CreateDirectory(Path.Combine(target, dirName));

            MoveFilesOver(directory, Path.Combine(target, dirName));
        }

        foreach (string file in Directory.GetFiles(source))
        {
            var destFile = Path.Combine(target, Path.GetFileName(file));
            File.Delete(destFile);
            File.Move(file, destFile);
        }
    }

    #endregion

    #region Clean files marked as old when start

    public static void CleanOld(string targetPath)
    {
        foreach (var f in Directory.GetFiles(targetPath, "*.old", SearchOption.AllDirectories))
            try
            {
                File.Delete(f);
            }
            catch (Exception)
            {
                // ignored
            }
    }

    #endregion
}