using CfwBuilder.Filesystem;

namespace CfwBuilder;

public sealed class BuildPipeline
{
    public BuildReport Run(
        BuildRequest request,
        IProgress<BuildProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var stages = new List<StageResult>();
        string? runDirectory = null;
        string? logPath = null;
        StreamWriter? log = null;

        void Report(string stageId, string message)
        {
            progress?.Report(new BuildProgress(stageId, message));
            log?.WriteLine(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message);
            log?.Flush();
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var prepare = Prepare(request, out runDirectory, out logPath, out log);
            stages.Add(prepare);
            Report(prepare.Id, prepare.Detail);
            if (prepare.Status != StageStatus.Passed)
                return Finish(BuildOutcome.Failed, prepare.Detail, stages, runDirectory, logPath, null, null, log);

            Report("verify-firmware", "Reading the official firmware. The zip is not modified.");
            var firmware = FirmwareVerifier.Verify(
                request.OfficialFirmwareZip,
                new Progress<string>(message => Report("verify-firmware", message)),
                cancellationToken);
            var firmwareStage = new StageResult
            {
                Id = "verify-firmware",
                Title = "Verify official firmware",
                Status = firmware.Accepted ? StageStatus.Passed : StageStatus.Failed,
                Detail = firmware.Summary,
            };
            stages.Add(firmwareStage);
            foreach (var note in firmware.Notes)
                Report("verify-firmware", note);
            Report("verify-firmware", firmware.Summary);
            if (!firmware.Accepted)
            {
                SkipRemaining(stages, "firmware-key", "verify-components", "stage-components", "package-update");
                var failed = Finish(BuildOutcome.Failed, firmware.Summary, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            cancellationToken.ThrowIfCancellationRequested();
            Report("firmware-key", "Checking the authorised firmware key resource. It is not downloaded or copied.");
            var key = FirmwareKeyResource.Validate(
                request.FirmwareKeyPath,
                AppContext.BaseDirectory,
                request.OutputDirectory,
                request.WorkingDirectory);
            stages.Add(new StageResult
            {
                Id = "firmware-key",
                Title = "Firmware key resource",
                Status = key.Accepted ? StageStatus.Passed : StageStatus.Failed,
                Detail = key.Detail,
            });
            Report("firmware-key", key.Detail);
            if (!key.Accepted)
            {
                SkipRemaining(stages, "verify-components", "stage-components", "package-update");
                var failed = Finish(BuildOutcome.Failed, key.Detail, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            cancellationToken.ThrowIfCancellationRequested();
            Report("verify-components", "Checking the approved components for the M19.R.0241 package.");
            var components = ComponentVerifier.Verify(request.ComponentsDirectory, cancellationToken);
            stages.Add(new StageResult
            {
                Id = "verify-components",
                Title = "Verify component integrity",
                Status = components.Accepted ? StageStatus.Passed : StageStatus.Failed,
                Detail = components.Summary,
            });
            foreach (var note in components.Notes)
                Report("verify-components", note);
            Report("verify-components", components.Summary);
            if (!components.Accepted)
            {
                SkipRemaining(stages, "stage-components", "package-update");
                var failed = Finish(BuildOutcome.Failed, components.Summary, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var stagedDirectory = Path.Combine(runDirectory!, "staged");
            Report("stage-components", "Staging the approved components embedded in the Builder.");
            var staged = ComponentVerifier.Stage(request.ComponentsDirectory, stagedDirectory, cancellationToken);
            stages.Add(new StageResult
            {
                Id = "stage-components",
                Title = "Stage permitted components",
                Status = staged.Accepted ? StageStatus.Passed : StageStatus.Failed,
                Detail = staged.Summary,
            });
            Report("stage-components", staged.Summary);
            if (!staged.Accepted)
            {
                SkipRemaining(stages, "package-update");
                var failed = Finish(BuildOutcome.Failed, staged.Summary, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            if (!string.IsNullOrWhiteSpace(request.InternalTestDirectory))
            {
                var rejected = "Private and internal components are not used for the M19.R.0241 package.";
                stages.Add(new StageResult
                {
                    Id = "package-update",
                    Title = "Package player update",
                    Status = StageStatus.Failed,
                    Detail = rejected,
                });
                var failed = Finish(BuildOutcome.Failed, rejected, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            if (!HostRuntime.TryLocate(AppContext.BaseDirectory, out var python, out var openSsl, out var scripts))
            {
                var missing = "The bundled Python, OpenSSL, and packaging scripts were not found beside the application.";
                stages.Add(new StageResult
                {
                    Id = "package-update",
                    Title = "Package player update",
                    Status = StageStatus.Failed,
                    Detail = missing,
                });
                Report("package-update", missing);
                var failed = Finish(BuildOutcome.Failed, missing, stages, runDirectory, logPath, null, firmware, log);
                WriteReport(failed, log);
                return failed;
            }

            Report("package-update", "Building the M19.R.0241 package from the official firmware. The key file stays where you selected it.");
            var workForPackage = Path.Combine(Path.GetFullPath(request.WorkingDirectory), Path.GetFileName(runDirectory!));
            var packaged = StockPackage.BuildHardwareValidation(
                request.OfficialFirmwareZip,
                stagedDirectory,
                runDirectory!,
                workForPackage,
                python,
                openSsl,
                scripts,
                request.FirmwareKeyPath ?? "",
                message => Report("package-update", message),
                cancellationToken);
            var archive = Path.Combine(runDirectory!, StockPackage.HardwareValidationArchiveName);
            var produced = packaged.UpdateProduced && packaged.Deterministic && File.Exists(archive);
            stages.Add(new StageResult
            {
                Id = "package-update",
                Title = "Package player update",
                Status = produced ? StageStatus.Passed : StageStatus.Failed,
                Detail = packaged.Summary,
            });
            Report("package-update", packaged.Summary);
            if (!produced && File.Exists(archive))
                File.Delete(archive);
            var outcome = produced ? BuildOutcome.PackageVerified : BuildOutcome.Failed;
            var done = Finish(outcome, packaged.Summary, stages, runDirectory, logPath, null, firmware, log, produced);
            WriteReport(done, log);
            return WithReportPath(done, Path.Combine(runDirectory!, "BUILD_REPORT.txt"));
        }
        catch (OperationCanceledException)
        {
            stages.Add(new StageResult
            {
                Id = "cancelled",
                Title = "Cancelled",
                Status = StageStatus.Failed,
                Detail = "The run was cancelled.",
            });
            var cancelled = Finish(BuildOutcome.Cancelled, "The run was cancelled.", stages, runDirectory, logPath, null, null, log);
            WriteMarker(runDirectory, "CANCELLED.txt", cancelled.Summary);
            return cancelled;
        }
        catch (Exception ex)
        {
            var message = PlainError(ex);
            Report("error", message);
            log?.WriteLine(ex);
            stages.Add(new StageResult
            {
                Id = "error",
                Title = "Error",
                Status = StageStatus.Failed,
                Detail = message,
            });
            var failed = Finish(BuildOutcome.Failed, message, stages, runDirectory, logPath, null, null, log);
            WriteMarker(runDirectory, "FAILED.txt", message);
            return failed;
        }
        finally
        {
            log?.Dispose();
        }
    }

    private static StageResult Prepare(
        BuildRequest request,
        out string? runDirectory,
        out string? logPath,
        out StreamWriter? log)
    {
        runDirectory = null;
        logPath = null;
        log = null;

        if (string.IsNullOrWhiteSpace(request.OfficialFirmwareZip))
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "Choose the official UPDATE_M19R0181.zip.",
            };
        }

        string zipFull;
        string workFull;
        string outputFull;
        try
        {
            zipFull = Path.GetFullPath(request.OfficialFirmwareZip);
            workFull = Path.GetFullPath(request.WorkingDirectory);
            outputFull = Path.GetFullPath(request.OutputDirectory);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "One of the selected paths is not usable. " + ex.Message,
            };
        }

        if (File.Exists(workFull))
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "Choose a folder for working files. That path is a file.",
            };
        }

        if (File.Exists(outputFull))
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "Choose a folder for the output. That path is a file.",
            };
        }

        if (string.Equals(zipFull, workFull, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(zipFull, outputFull, StringComparison.OrdinalIgnoreCase))
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "The working and output folders must be folders. The firmware zip is only an input.",
            };
        }

        try
        {
            var blocked = ProtectedBuildFolder(workFull) ?? ProtectedBuildFolder(outputFull);
            if (blocked is not null)
            {
                return new StageResult
                {
                    Id = "prepare",
                    Title = "Prepare folders",
                    Status = StageStatus.Failed,
                    Detail = blocked,
                };
            }

            Directory.CreateDirectory(workFull);
            Directory.CreateDirectory(outputFull);
            var runId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var candidate = Path.Combine(outputFull, "run-" + runId);
            var suffix = 2;
            while (Directory.Exists(candidate) || File.Exists(candidate))
            {
                candidate = Path.Combine(outputFull, "run-" + runId + "-" + suffix);
                suffix++;
            }

            Directory.CreateDirectory(candidate);
            Directory.CreateDirectory(Path.Combine(workFull, Path.GetFileName(candidate)));
            var probe = Path.Combine(candidate, ".write-probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);

            logPath = Path.Combine(candidate, "build.log");
            log = new StreamWriter(logPath, append: false) { AutoFlush = true };
            log.WriteLine("CFW Builder " + BuilderIdentity.Version);
            log.WriteLine("Developer: " + BuilderIdentity.Developer);
            log.WriteLine("Target: " + BuilderIdentity.CfwName + " " + BuilderIdentity.FirmwareTarget +
                " Homebrew " + BuilderIdentity.HomebrewVersion + " " + BuilderIdentity.HomebrewBuild);
            log.WriteLine("Model: " + BuilderIdentity.PlayerModel + " only");
            log.WriteLine("Official input: " + OfficialFirmware.FileName);
            log.WriteLine("Input zip: " + zipFull);
            log.WriteLine("Working: " + Path.Combine(workFull, Path.GetFileName(candidate)));
            log.WriteLine("Output: " + candidate);
            log.WriteLine(BuilderIdentity.Warning);
            runDirectory = candidate;
        }
        catch (UnauthorizedAccessException)
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "The output folder is not writable. Choose a folder under your user profile. Administrator privileges are not required.",
            };
        }
        catch (Exception ex) when (ex is IOException or ArgumentException)
        {
            return new StageResult
            {
                Id = "prepare",
                Title = "Prepare folders",
                Status = StageStatus.Failed,
                Detail = "The output folder is not writable. " + ex.Message,
            };
        }

        return new StageResult
        {
            Id = "prepare",
            Title = "Prepare folders",
            Status = StageStatus.Passed,
            Detail = "Created " + runDirectory + ". Existing results were left in place.",
        };
    }

    private static void WriteReport(BuildReport report, StreamWriter? log)
    {
        if (string.IsNullOrEmpty(report.RunDirectory))
            return;

        var path = Path.Combine(report.RunDirectory, report.Outcome == BuildOutcome.Failed ? "FAILED.txt" : "BUILD_REPORT.txt");
        var lines = new List<string>
        {
            BuilderIdentity.Product,
            "Builder " + BuilderIdentity.Version,
            "Developer: " + BuilderIdentity.Developer,
            "Supported model: " + BuilderIdentity.PlayerModel + " only",
            "Firmware target: " + BuilderIdentity.CfwName + " " + BuilderIdentity.FirmwareTarget,
            "Homebrew components: " + BuilderIdentity.HomebrewVersion + ", " + BuilderIdentity.HomebrewBuild,
            "Official input recognised: " + BuilderIdentity.OfficialInput,
            "Installable package produced: " + (report.InstallablePackageProduced ? "yes" : "no"),
            "Outcome: " + report.Summary,
            BuilderIdentity.Warning,
            "",
            "Stages",
        };
        foreach (var stage in report.Stages)
            lines.Add("  " + stage.Status + "  " + stage.Title + " — " + stage.Detail);

        lines.Add("");
        lines.Add("Component states");
        foreach (var component in ComponentCatalog.All)
            lines.Add("  " + component.FileName + "  licence=" + component.Licence + "  internal=" + component.Internal + "  public=" + component.PublicRelease);
        lines.Add("");
        lines.Add("Outstanding integration");
        lines.Add("  " + BuilderIdentity.Publication);
        lines.Add("  The launcher, session, diagnostics, DOOM binary, and the soft-float DirectFB libraries those programs load are embedded. The session system and graphics paths link to the stock MediaTek modules in the user's firmware. Experimental JPEG and PNG providers, and the temporary join diagnostic, are not in the payload.");
        lines.Add("  DOOM's corresponding source and GPL notices are in the Builder with the binary.");
        lines.Add("  The public DirectFB core is the binary in the hardware-tested M19.R.0241 package. The stock MediaTek modules stay in the user's firmware and are linked from the session paths. They are not embedded in the executable.");
        lines.Add("  The package places Homebrew 0.4.30, HB070, under /usr/bin and doom1.wad at /usr/share/homebrew/doom/doom1.wad, mode 0777, owner 1000. The library path is usr/local/cfw_graphics/lib, with the SONAME stored as a second regular file.");
        lines.Add("  doom1.wad is embedded unmodified with its shareware terms.");
        lines.Add("  The container, ID record, and internal player revision written into a successful package are M19.R.0241.");
        lines.Add("  The package is built from the official firmware with the bundled scripts, the public DirectFB core, and the stock MediaTek modules. keys.ukf stays outside this executable.");
        lines.Add("  The firmware key resource is a separate local file. The Builder creates the firmware update package; installation is performed manually by the user.");
        if (report.Firmware is not null)
        {
            lines.Add("");
            lines.Add("Official zip SHA-256: " + report.Firmware.ZipSha256);
            lines.Add("Zip container hash matched the tested copy: " + (report.Firmware.ZipContainerHashMatched ? "yes" : "no"));
            foreach (var member in report.Firmware.Members)
                lines.Add(member.Name + "  " + member.Size + "  " + member.Sha256);
        }

        File.WriteAllLines(path, lines);
        log?.WriteLine("Wrote " + path);
    }

    private static BuildReport WithReportPath(BuildReport report, string reportPath)
    {
        return new BuildReport
        {
            Outcome = report.Outcome,
            Summary = report.Summary,
            InstallablePackageProduced = report.InstallablePackageProduced,
            Stages = report.Stages,
            RunDirectory = report.RunDirectory,
            LogPath = report.LogPath,
            ReportPath = reportPath,
            Firmware = report.Firmware,
        };
    }

    private static BuildReport Finish(
        BuildOutcome outcome,
        string summary,
        List<StageResult> stages,
        string? runDirectory,
        string? logPath,
        string? reportPath,
        FirmwareCheck? firmware,
        StreamWriter? log,
        bool packageProduced = false)
    {
        log?.WriteLine("Outcome: " + summary);
        log?.Flush();
        var reportName = outcome == BuildOutcome.Failed ? "FAILED.txt" : "BUILD_REPORT.txt";
        return new BuildReport
        {
            Outcome = outcome,
            Summary = summary,
            InstallablePackageProduced = packageProduced && outcome == BuildOutcome.PackageVerified,
            Stages = stages,
            RunDirectory = runDirectory,
            LogPath = logPath,
            ReportPath = runDirectory is null ? reportPath : Path.Combine(runDirectory, reportName),
            Firmware = firmware,
        };
    }

    private static StageResult Blocked(string id, string title, string detail)
    {
        return new StageResult
        {
            Id = id,
            Title = title,
            Status = StageStatus.Blocked,
            Detail = detail,
        };
    }

    private static string? ProtectedBuildFolder(string path)
    {
        foreach (var segment in new[] { "experimental", "stock-package", "stock-parity", "stock-corrected", "Stable_Releases", "Firmware_Tools", "Custom_Firmware", "unixtract", "V8", "CFW_Builder" })
        {
            var hit = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(part => string.Equals(part, segment, StringComparison.OrdinalIgnoreCase));
            if (hit)
                return "Choose working and output folders outside the private development directory and the existing experimental packages.";
        }

        return null;
    }

    private static void SkipRemaining(List<StageResult> stages, params string[] ids)
    {
        foreach (var id in ids)
        {
            stages.Add(new StageResult
            {
                Id = id,
                Title = TitleFor(id),
                Status = StageStatus.Skipped,
                Detail = "Skipped because an earlier stage failed.",
            });
        }
    }

    private static string TitleFor(string id) => id switch
    {
        "firmware-key" => "Firmware key resource",
        "verify-components" => "Verify component integrity",
        "stage-components" => "Stage permitted components",
        "assemble-rootfs" => "Assemble filesystem",
        "player-version" => "Player version field",
        "package-update" => "Package player update",
        _ => id,
    };

    private static void WriteMarker(string? runDirectory, string name, string message)
    {
        if (string.IsNullOrEmpty(runDirectory))
            return;
        try
        {
            File.WriteAllText(Path.Combine(runDirectory, name), message + Environment.NewLine);
        }
        catch (IOException)
        {
        }
    }

    private static string PlainError(Exception ex)
    {
        return ex switch
        {
            UnauthorizedAccessException =>
                "A folder is not writable. Choose a folder under your user profile. Administrator privileges are not required.",
            IOException => "A file could not be read or written. " + ex.Message,
            _ => "The build stopped. " + ex.Message,
        };
    }
}
