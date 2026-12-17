namespace CfwBuilder;

public sealed class ComponentCheck
{
    public bool Accepted { get; init; }
    public string Summary { get; init; } = "";
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> StagedFiles { get; init; } = Array.Empty<string>();
}

public static class ComponentVerifier
{
    public static ComponentCheck Verify(string? componentsDirectory, CancellationToken cancellationToken = default)
    {
        ComponentCatalog.Validate();
        if (string.IsNullOrWhiteSpace(componentsDirectory) || !Directory.Exists(componentsDirectory))
        {
            return new ComponentCheck
            {
                Accepted = true,
                Summary = PermittedCount() == 0
                    ? "No component files are beside the application. No component is permitted to ship yet."
                    : "No extra component files are beside the application. Embedded components are checked separately.",
                Notes = HeldBackNotes(),
            };
        }

        var notes = new List<string>();
        var files = Directory.GetFiles(componentsDirectory);
        foreach (var path in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (IsIgnored(name))
                continue;

            if (IsForbidden(name))
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " must not be bundled with the Builder.",
                };
            }

            var component = ComponentCatalog.All.FirstOrDefault(item =>
                string.Equals(item.FileName, name, StringComparison.OrdinalIgnoreCase));
            if (component is null)
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is not in the approved component catalog.",
                };
            }

            if (component.Redistribution == Redistribution.NotIncluded)
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is not included and must not be bundled.",
                };
            }

            if (component.Sha256.Length != 64)
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is present, but Builder 1.0.0 has no integrity hash for it, so it cannot be staged.",
                };
            }

            if (component.Size > 0 && new FileInfo(path).Length != component.Size)
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is the wrong size for the approved component.",
                };
            }

            var hash = Hashing.Sha256File(path, cancellationToken);
            if (!string.Equals(hash, component.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " does not match the approved component hash.",
                };
            }

            notes.Add(component.Redistribution == Redistribution.Permitted
                ? name + " matches the embedded approved component."
                : name + " matches the approved component hash and stays unstaged because its redistribution requirements are not met.");
        }

        notes.AddRange(HeldBackNotes());
        return new ComponentCheck
        {
            Accepted = true,
            Summary = PermittedCount() == 0
                ? "Component catalog checked. No component is permitted to ship yet."
                : "Component catalog checked. " + PermittedCount() + " embedded component(s) are permitted.",
            Notes = notes,
        };
    }

    public static ComponentCheck Stage(
        string? componentsDirectory,
        string stagedDirectory,
        CancellationToken cancellationToken = default)
    {
        var check = Verify(componentsDirectory, cancellationToken);
        if (!check.Accepted)
            return check;

        Directory.CreateDirectory(stagedDirectory);
        var copied = new List<string>();
        foreach (var (component, bytes) in ComponentResources.LoadPermitted())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var destination = Path.Combine(stagedDirectory, component.FileName);
            File.WriteAllBytes(destination, bytes);
            var hash = Hashing.Sha256File(destination, cancellationToken);
            if (!string.Equals(hash, component.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destination);
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = component.FileName + " changed while it was being staged.",
                };
            }

            copied.Add(component.FileName);
        }

        var lines = new List<string>
        {
            "CFW Builder " + BuilderIdentity.Version,
            "Staged files: " + (copied.Count == 0 ? "none" : string.Join(", ", copied)),
            "",
            "Held back",
        };
        lines.AddRange(ComponentCatalog.All
            .Where(item => item.Redistribution != Redistribution.Permitted)
            .Select(item => item.StatusLabel + "  " + item.FileName + "  " + item.Reason));
        lines.Add("");
        lines.Add("Bundled with the Builder, not placed on the player");
        lines.AddRange(ComponentCatalog.All
            .Where(item => item.Redistribution == Redistribution.Permitted && !item.PlayerPayload)
            .Select(item => item.FileName + "  " + item.Reason));
        File.WriteAllLines(Path.Combine(stagedDirectory, "STAGED.txt"), lines);

        return new ComponentCheck
        {
            Accepted = true,
            Summary = copied.Count == 0
                ? "No permitted component was staged."
                : "Staged " + copied.Count + " component(s).",
            Notes = check.Notes,
            StagedFiles = copied,
        };
    }

    public static readonly IReadOnlyList<string> InternalTestFileNames = new[]
    {
        "sony_homebrew",
        "sony_homebrew_session.sh",
        "dfb_resource_stress",
        "dfb_shutdown_diag",
        "doom_sony",
    };

    /// <summary>
    /// Copies hash-checked binaries that are not already embedded.
    /// Approved player binaries are skipped.
    /// </summary>
    public static ComponentCheck StageInternal(
        string? sourceDirectory,
        string stagedDirectory,
        CancellationToken cancellationToken = default)
    {
        var pending = InternalTestFileNames.Where(name =>
            ComponentCatalog.All.First(item => string.Equals(item.FileName, name, StringComparison.OrdinalIgnoreCase)).Redistribution != Redistribution.Permitted).ToArray();
        if (pending.Length == 0)
        {
            return new ComponentCheck
            {
                Accepted = true,
                Summary = "The approved player binaries are embedded in the Builder.",
                StagedFiles = Array.Empty<string>(),
            };
        }

        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
        {
            return new ComponentCheck
            {
                Accepted = false,
                Summary = "The internal test component folder is missing.",
            };
        }

        Directory.CreateDirectory(stagedDirectory);
        var copied = new List<string>();
        foreach (var name in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var component = ComponentCatalog.All.First(item => string.Equals(item.FileName, name, StringComparison.OrdinalIgnoreCase));

            var source = Path.Combine(sourceDirectory, name);
            if (!File.Exists(source))
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is missing from the internal test folder.",
                };
            }

            if (new FileInfo(source).Length != component.Size)
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " is the wrong size for the hardware-validated V236 component.",
                };
            }

            var hash = Hashing.Sha256File(source, cancellationToken);
            if (!string.Equals(hash, component.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " does not match the hardware-validated V236 hash.",
                };
            }

            var destination = Path.Combine(stagedDirectory, name);
            File.Copy(source, destination, overwrite: true);
            var stagedHash = Hashing.Sha256File(destination, cancellationToken);
            if (!string.Equals(stagedHash, component.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(destination);
                return new ComponentCheck
                {
                    Accepted = false,
                    Summary = name + " changed while it was being staged.",
                };
            }

            copied.Add(name);
        }

        File.WriteAllLines(Path.Combine(stagedDirectory, "INTERNAL_TEST.txt"), new[]
        {
            "Internal test components. Not approved for public redistribution.",
            "Staged: " + string.Join(", ", copied),
            "These files are not part of the public executable.",
        });

        return new ComponentCheck
        {
            Accepted = true,
            Summary = "Staged " + copied.Count + " internal test component(s). They are not approved for public redistribution.",
            StagedFiles = copied,
        };
    }

    private static bool IsIgnored(string name)
    {
        return ComponentCatalog.IgnoredFileNames.Any(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsForbidden(string name)
    {
        return ComponentCatalog.ForbiddenFileNames.Any(item => string.Equals(item, name, StringComparison.OrdinalIgnoreCase));
    }

    private static int PermittedCount()
    {
        return ComponentCatalog.All.Count(item => item.Redistribution == Redistribution.Permitted && item.PlayerPayload);
    }

    private static List<string> HeldBackNotes()
    {
        return ComponentCatalog.All
            .Where(item => item.Redistribution != Redistribution.Permitted)
            .Select(item => item.StatusLabel + ": " + item.DisplayName + ". " + item.Reason)
            .ToList();
    }
}
