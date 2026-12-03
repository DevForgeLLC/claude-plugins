// dotnet-kit plugin: hooks and helper commands, as a .NET file-based app.
// Works the same on Windows, macOS and Linux. Needs only the .NET SDK and git.
// Claude runs it as `dotnet-kit <command>` (the plugin's bin/ wrapper); hooks run it directly.
// Hooks are inactive in a repo until `dotnet-kit init` creates .claude/dotnet-kit.json there.
//
// Hook commands (read the hook's JSON on stdin):
//   pre-tool        PreToolUse: condense dotnet output, ask before structure changes,
//                   stop whole-file reads of very large files
//   gate            Stop / SubagentStop: format, build, test before finishing
//   session-start   SessionStart: one-line nudge when a newer .NET SDK is installed
// Helper commands:
//   status                  JSON summary of this repo for /start
//   plugins                 compact plugin + MCP summary for /start
//   init --mode new|existing  set the repo up (never overwrites; merges settings)
//   facts                   deterministic codebase facts + deviations from kit defaults
//   run <cmd...>            run a command, print a condensed result (full log in .claude/.state)
//   review-bundle [base]    write the diff + structure report the reviewers read
//   centralize [csproj...]  after `dotnet new`: move versions/settings to the central files
//   metrics                 print the repo's structure metrics

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

return (args.Length > 0 ? args[0] : "") switch
{
    "pre-tool" => Hooks.PreTool(Console.In.ReadToEnd()),
    "gate" => Hooks.Gate(Console.In.ReadToEnd()),
    "session-start" => Hooks.SessionStart(),
    "run" when args.Length > 1 => Runner.RunCondensed(args[1..]),
    "status" => Setup.Status(),
    "plugins" => Setup.Plugins(),
    "init" => Setup.Init(args[1..]),
    "facts" => Facts.Print(Repo.Root()),
    "review-bundle" => Review.Bundle(args.Length > 1 ? args[1] : null),
    "centralize" => Projects.Centralize(args[1..]),
    "metrics" => Metrics.Print(Repo.Root()),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: dotnet-kit status|init --mode new|existing|facts|run <cmd...>|review-bundle [base]|centralize [csproj...]|metrics");
    return 2;
}

static class Settings
{
    public static int Int(string name, int fallback) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : fallback;

    public static bool Off(string name) => Environment.GetEnvironmentVariable(name) == "0";
}

static class Repo
{
    public static string Root(string? start = null)
    {
        var dir = new DirectoryInfo(start ?? Environment.CurrentDirectory);
        for (var d = dir; d is not null; d = d.Parent)
        {
            var git = Path.Combine(d.FullName, ".git");
            if (Directory.Exists(git) || File.Exists(git))
            {
                return d.FullName;
            }
        }
        return dir.FullName;
    }

    public static string StateDir(string root)
    {
        var path = Path.Combine(root, ".claude", ".state");
        Directory.CreateDirectory(path);
        return path;
    }

    public static string KitFile => Path.Combine(PluginRoot, "kit", "kit.cs").Replace('\\', '/');

    public static string PluginRoot =>
        Environment.GetEnvironmentVariable("CLAUDE_PLUGIN_ROOT") is { Length: > 0 } root
            ? root
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(AppContext.GetData("EntryPointFilePath") as string ?? ".")!, ".."));

    public static string MarkerFile(string root) => Path.Combine(root, ".claude", "dotnet-kit.json");

    public static bool IsActive(string root) => File.Exists(MarkerFile(root));

    // Unity regenerates its .csproj files and builds through the editor, so the kit does not support it (unity-kit does).
    public static bool IsUnity(string root) =>
        new[] { root }.Concat(Directory.EnumerateDirectories(root)).Any(d => File.Exists(Path.Combine(d, "ProjectSettings", "ProjectVersion.txt")));

    public static bool HasDotnet(string root) =>
        Directory.EnumerateFiles(root, "*.sln").Any() || Directory.EnumerateFiles(root, "*.slnx").Any() || Files(root, "*.csproj").Any();

    public static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    // Walks the tree without descending into build output, dependencies or tool folders.
    public static IEnumerable<string> Files(string root, string pattern)
    {
        var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "node_modules", ".git", ".vs", ".idea", "TestResults", "packages" };
        var pending = new Stack<string>([root]);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            IEnumerable<string> files, dirs;
            try
            {
                files = Directory.EnumerateFiles(dir, pattern);
                dirs = Directory.EnumerateDirectories(dir);
            }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }
            foreach (var file in files)
            {
                yield return file;
            }
            foreach (var sub in dirs)
            {
                var name = Path.GetFileName(sub);
                if (!skip.Contains(name) && !(name == ".claude" && dir == root))
                {
                    pending.Push(sub);
                }
            }
        }
    }

    // The solution or project `dotnet build` should target from the repo root, or null if unclear.
    public static string? BuildTarget(string root)
    {
        var solution = Directory.EnumerateFiles(root, "*.slnx").Concat(Directory.EnumerateFiles(root, "*.sln")).FirstOrDefault();
        if (solution is not null)
        {
            return solution;
        }
        var projects = Files(root, "*.csproj").Take(2).ToList();
        return projects.Count == 1 ? projects[0] : null;
    }
}

static class Proc
{
    public static (int Code, string Output) Run(string file, IEnumerable<string> arguments, string cwd, int timeoutMs = 600_000)
    {
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = cwd,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        var output = new StringBuilder();
        var sync = new object();
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (sync) { output.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (sync) { output.AppendLine(e.Data); } } };
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return (127, $"Could not start '{file}': {ex.Message}");
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(timeoutMs))
        {
            process.Kill(entireProcessTree: true);
            return (124, output + $"[timed out after {timeoutMs / 1000}s]");
        }
        process.WaitForExit();
        return (process.ExitCode, output.ToString());
    }

    public static string Git(string cwd, params string[] arguments)
    {
        var (code, output) = Run("git", arguments, cwd, 60_000);
        return code == 0 ? output : "";
    }
}

static class Condense
{
    static readonly Regex Diagnostic = new(@": (error|warning) [A-Z]+[0-9]+");
    static readonly Regex Summary = new(@"^(Passed!|Failed!)|Test summary:|Total tests:|Build succeeded|Build FAILED|[0-9]+ Warning\(s\)|[0-9]+ Error\(s\)|Formatted code file");
    static readonly Regex VsTestFailed = new(@"^\s+Failed \S+ \[[^\]]*\]$");
    static readonly Regex MtpFailed = new(@"^\s*failed .+ \([0-9.]+ ?m?s\)$");

    public static string Summarize(string command, int code, string log, string root)
    {
        var max = Settings.Int("CLAUDE_DOTNET_MAX_LINES", 40);
        var lines = log.Replace("\r", "").Split('\n');
        var diagnostics = lines.Where(l => Diagnostic.IsMatch(l)).Select(l => Clean(l, root)).Distinct().ToList();
        var summary = lines.Select(l => l.Trim()).Where(l => Summary.IsMatch(l)).Distinct().Take(8).ToList();
        var output = new StringBuilder();

        if (code == 0)
        {
            output.AppendLine($"OK: {command}");
            summary.ForEach(l => output.AppendLine(l));
            var warnings = diagnostics.Where(d => d.Contains(": warning ")).ToList();
            if (warnings.Count > 0)
            {
                output.AppendLine("Warnings:");
                Cap(output, warnings, max);
            }
            return output.ToString().TrimEnd();
        }

        output.AppendLine($"FAILED (exit {code}): {command}");
        var errors = diagnostics.Where(d => d.Contains(": error ")).ToList();
        var failures = TestFailures(lines, root);
        if (errors.Count > 0)
        {
            output.AppendLine("Errors:");
            Cap(output, errors, max);
        }
        if (failures.Count > 0)
        {
            output.AppendLine("Failed tests:");
            Cap(output, failures, max);
        }
        if (errors.Count == 0 && failures.Count == 0)
        {
            output.AppendLine("Last lines of output:");
            foreach (var line in lines.Where(l => l.Length > 0).TakeLast(max))
            {
                output.AppendLine(StripRoot(line, root));
            }
        }
        summary.ForEach(l => output.AppendLine(l));
        return output.ToString().TrimEnd();
    }

    static List<string> TestFailures(string[] lines, string root)
    {
        var result = new List<string>();
        var showing = false;
        var shown = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (VsTestFailed.IsMatch(line) || MtpFailed.IsMatch(line))
            {
                showing = true;
                shown = 0;
            }
            if (line.TrimStart().StartsWith("Stack Trace:", StringComparison.Ordinal))
            {
                if (showing && i + 1 < lines.Length)
                {
                    result.Add("    " + StripRoot(lines[i + 1].Trim(), root));
                }
                showing = false;
                continue;
            }
            if (showing && shown < 8)
            {
                result.Add(StripRoot(line, root));
                shown++;
            }
        }
        return result;
    }

    static string Clean(string line, string root)
    {
        line = Regex.Replace(line, @" \(https?://[^)]*\)", "");
        line = Regex.Replace(line, @"\s+\[[^\]]*\]$", "");
        return StripRoot(line.Trim(), root);
    }

    static string StripRoot(string line, string root)
    {
        foreach (var form in new[] { root.Replace('\\', '/') + "/", root.Replace('/', '\\') + "\\" })
        {
            line = line.Replace(form, "", StringComparison.OrdinalIgnoreCase);
        }
        return line;
    }

    static void Cap(StringBuilder output, List<string> items, int max)
    {
        foreach (var item in items.Take(max))
        {
            output.AppendLine(item);
        }
        if (items.Count > max)
        {
            output.AppendLine($"... {items.Count - max} more (see .claude/.state/last-dotnet.log)");
        }
    }
}

static class Runner
{
    public static int RunCondensed(string[] command)
    {
        var root = Repo.Root();
        var (code, log) = Proc.Run(command[0], command[1..], Environment.CurrentDirectory);
        File.WriteAllText(Path.Combine(Repo.StateDir(root), "last-dotnet.log"), log);
        Console.WriteLine(Condense.Summarize(string.Join(' ', command), code, log, root));
        return code;
    }
}

static class Guards
{
    static readonly Regex Condensable = new(@"^dotnet (build|test|restore|format|publish|pack)( [A-Za-z0-9_./\\:=,@+~-]+)*$");
    static readonly Regex WantsDetail = new(@"(^| )(-v|--verbosity|-bl|--binaryLogger|--logger|-l|--list-tests)( |$|:)");
    static readonly Regex DotnetNew = new(@"\bdotnet\s+new\s+(?<t>[A-Za-z][\w.-]*)");
    static readonly Regex SolutionAdd = new(@"\bdotnet\s+(sln|solution)\b[^;&|]*\badd\b");
    static readonly Regex ReferenceAdd = new(@"\bdotnet\s+(add\b[^;&|]*\breference\b|reference\s+add\b)");
    static readonly Regex PackageChange = new(@"\bdotnet\s+(add\b[^;&|]*\bpackage\b|remove\b[^;&|]*\bpackage\b|package\s+(add|remove|update)\b)");
    static readonly Regex ShellRead = new(@"^\s*(cat(\s+-n)?|type|Get-Content(\s+-Raw)?|gc)\s+(-Path\s+)?(?<q>[""']?)(?<path>[^""'|;&<>]+?)\k<q>\s*$", RegexOptions.IgnoreCase);
    static readonly HashSet<string> ItemTemplates = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "interface", "record", "struct", "enum", "gitignore", "editorconfig", "globaljson", "nugetconfig",
        "tool-manifest", "buildprops", "packagesprops", "buildtargets", "razorcomponent", "page", "view",
        "viewimports", "viewstart", "proto", "resx", "webconfig",
    };
    static readonly string[] BinaryExtensions = [".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".ico", ".pdf", ".ipynb", ".dll", ".exe", ".zip"];

    public static bool IsCondensable(string command) => Condensable.IsMatch(command) && !WantsDetail.IsMatch(command);

    public static string? StructureChange(string command)
    {
        var newTemplate = DotnetNew.Match(command);
        if (newTemplate.Success && !ItemTemplates.Contains(newTemplate.Groups["t"].Value))
        {
            return $"Creates a new project or solution ('dotnet new {newTemplate.Groups["t"].Value}'). Default is one app project plus one test project; approve only if this one is warranted.";
        }
        if (SolutionAdd.IsMatch(command))
        {
            return "Adds a project to the solution. Default is one app project plus one test project; approve only if it's warranted.";
        }
        if (ReferenceAdd.IsMatch(command))
        {
            return "Adds a project reference (couples two projects).";
        }
        if (PackageChange.IsMatch(command))
        {
            return "Changes a NuGet package (supply chain). Banned packages fail the build anyway.";
        }
        return null;
    }

    public static string? NewProjectFile(string path) =>
        Regex.IsMatch(path, @"\.(csproj|sln|slnx)$", RegexOptions.IgnoreCase) && !File.Exists(path)
            ? $"Creates {Path.GetFileName(path)}, a new project or solution file. Default is one app project plus one test project."
            : null;

    public static string? WholeFileShellRead(string command, string cwd)
    {
        var match = ShellRead.Match(command);
        return match.Success ? TooBig(ToLocalPath(match.Groups["path"].Value.Trim(), cwd), "the shell") : null;
    }

    public static string? WholeFileRead(JsonObject toolInput)
    {
        if (toolInput["offset"] is not null || toolInput["limit"] is not null || toolInput["pages"] is not null)
        {
            return null;
        }
        var path = toolInput["file_path"]?.GetValue<string>();
        return path is null ? null : TooBig(path, "Read");
    }

    static string? TooBig(string path, string how)
    {
        var max = Settings.Int("KIT_MAX_FULL_READ_LINES", 1000);
        if (max <= 0 || BinaryExtensions.Any(e => path.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }
        var file = new FileInfo(path);
        if (!file.Exists || file.Length < max * 20L)
        {
            return null;
        }
        var lines = 0;
        using (var reader = file.OpenText())
        {
            while (reader.ReadLine() is not null)
            {
                lines++;
            }
        }
        return lines <= max
            ? null
            : $"{Path.GetFileName(path)} has {lines:N0} lines, too many to read whole through {how}. Read only what you need: find the spot with Grep (or the LSP tool), then use Read with offset/limit around it.";
    }

    static string ToLocalPath(string path, string cwd)
    {
        var drive = Regex.Match(path, "^/([a-zA-Z])/(.*)$");
        if (OperatingSystem.IsWindows() && drive.Success)
        {
            path = $"{drive.Groups[1].Value}:/{drive.Groups[2].Value}";
        }
        return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(cwd, path));
    }
}

static class Hooks
{
    static readonly string[] DotnetPaths = ["*.cs", "*.csproj", "*.props", "*.targets", "*.razor", "*.cshtml", "*.json", "*.sql", ".editorconfig", "*.sln", "*.slnx"];

    public static int PreTool(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject input || input["tool_input"] is not JsonObject toolInput)
        {
            return 0;
        }
        var tool = input["tool_name"]?.GetValue<string>();
        var cwd = input["cwd"]?.GetValue<string>() ?? Environment.CurrentDirectory;
        if (!Repo.IsActive(Repo.Root(cwd)))
        {
            return 0;
        }

        if (tool is "Bash" or "PowerShell")
        {
            var command = toolInput["command"]?.GetValue<string>() ?? "";
            if (Guards.StructureChange(command) is { } why)
            {
                return Decide("ask", why);
            }
            if (Guards.WholeFileShellRead(command, cwd) is { } tooBig)
            {
                return Decide("deny", tooBig);
            }
            if (Guards.IsCondensable(command))
            {
                var updated = toolInput.DeepClone().AsObject();
                updated["command"] = $"dotnet run --file \"{Repo.KitFile}\" -- run {command}";
                // "allow" only skips the prompt for this narrowly matched command; deny/ask rules still apply.
                return Decide("allow", "dotnet output condensed by the kit", updated);
            }
        }
        else if (tool is "Write" && toolInput["file_path"]?.GetValue<string>() is { } path && Guards.NewProjectFile(path) is { } why)
        {
            return Decide("ask", why);
        }
        else if (tool is "Read" && Guards.WholeFileRead(toolInput) is { } tooBig)
        {
            return Decide("deny", tooBig);
        }
        return 0;
    }

    static int Decide(string decision, string reason, JsonObject? updatedInput = null)
    {
        var output = new JsonObject
        {
            ["hookEventName"] = "PreToolUse",
            ["permissionDecision"] = decision,
            ["permissionDecisionReason"] = reason,
        };
        if (updatedInput is not null)
        {
            output["updatedInput"] = updatedInput;
        }
        Console.WriteLine(new JsonObject { ["hookSpecificOutput"] = output }.ToJsonString());
        return 0;
    }

    public static int Gate(string json)
    {
        if (Settings.Off("CLAUDE_GATE") || JsonNode.Parse(json) is not JsonObject input)
        {
            return 0;
        }
        var hookEvent = input["hook_event_name"]?.GetValue<string>() ?? "Stop";
        // Main session pausing while background work runs: don't judge half-finished code.
        if (hookEvent == "Stop" && input["background_tasks"] is JsonArray { Count: > 0 })
        {
            return 0;
        }
        var cwd = input["cwd"]?.GetValue<string>() ?? Environment.CurrentDirectory;
        var top = Proc.Git(cwd, "rev-parse", "--show-toplevel").Trim();
        if (top.Length == 0)
        {
            return 0;
        }
        var root = Path.GetFullPath(top);
        if (!Repo.IsActive(root))
        {
            return 0;
        }
        var target = Repo.BuildTarget(root);
        var changes = Changes(root);
        if (target is null || changes.Length == 0)
        {
            return 0;
        }

        var state = Repo.StateDir(root);
        var passFile = Path.Combine(state, "gate-pass");
        var blocksFile = Path.Combine(state, "gate-blocks");
        if (File.Exists(passFile) && File.ReadAllText(passFile) == Fingerprint(changes))
        {
            return 0;
        }

        // Fix whitespace first: deterministic and free of tokens.
        Proc.Run("dotnet", ["format", "whitespace", target, "--no-restore"], root);

        var report = Check(root, ["build", target, "--nologo"]);
        if (report is null && !Settings.Off("CLAUDE_GATE_TESTS"))
        {
            report = Check(root, ["test", target, "--no-build", "--nologo"]);
        }

        if (report is null)
        {
            File.WriteAllText(passFile, Fingerprint(Changes(root)));
            File.Delete(blocksFile);
            return 0;
        }

        var blocks = (File.Exists(blocksFile) && int.TryParse(File.ReadAllText(blocksFile), out var n) ? n : 0) + 1;
        File.WriteAllText(blocksFile, blocks.ToString());
        if (blocks > Settings.Int("CLAUDE_GATE_MAX_BLOCKS", 3))
        {
            File.Delete(blocksFile);
            Console.WriteLine(new JsonObject { ["systemMessage"] = "Quality gate still failing after several attempts; handing back to you.\n" + report }.ToJsonString());
            return 0;
        }
        Console.WriteLine(new JsonObject
        {
            ["decision"] = "block",
            ["reason"] = $"Quality gate failed ({hookEvent}). Fix the cause; don't suppress analyzers or skip tests:\n{report}",
        }.ToJsonString());
        return 0;
    }

    static string? Check(string root, string[] dotnetArgs)
    {
        var (code, log) = Proc.Run("dotnet", dotnetArgs, root);
        File.WriteAllText(Path.Combine(Repo.StateDir(root), "last-dotnet.log"), log);
        var shown = "dotnet " + string.Join(' ', dotnetArgs.Select(a => File.Exists(a) ? Repo.Relative(root, a) : a));
        return code == 0 ? null : Condense.Summarize(shown, code, log, root);
    }

    static string Changes(string root) =>
        Proc.Git(root, ["status", "--porcelain", "--", .. DotnetPaths]) + Proc.Git(root, ["diff", "HEAD", "--", .. DotnetPaths]);

    static string Fingerprint(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    public static int SessionStart()
    {
        _ = Console.In.ReadToEnd();
        var root = Repo.Root();
        if (!Repo.IsActive(root))
        {
            if (Repo.HasDotnet(root) && !Repo.IsUnity(root))
            {
                Console.WriteLine("This .NET repo isn't set up with dotnet-kit yet. At a natural point, suggest the user run /dotnet-kit:start (one question flow: evaluate the app, hand work to the chief of staff, or do a targeted task).");
            }
            return 0;
        }
        if (!File.Exists(Path.Combine(root, "docs", "wiki", "index.md")))
        {
            Console.WriteLine("This repo has no project wiki yet (docs/wiki/index.md). At a natural point, suggest /dotnet-kit:start, which can evaluate the codebase and build the wiki.");
        }
        var props = Path.Combine(root, "Directory.Build.props");
        if (!File.Exists(props))
        {
            return 0;
        }
        var target = Regex.Match(File.ReadAllText(props), @"<TargetFramework>net(\d+)\.");
        var latest = Sdk.Latest(root);
        if (target.Success && latest is not null && latest.Value.Major > int.Parse(target.Groups[1].Value))
        {
            Console.WriteLine($"Note: .NET SDK {latest.Value.Version} is installed but this repo targets net{target.Groups[1].Value}.0. Mention that /dotnet-kit:upgrade can move it to net{latest.Value.Major}.0.");
        }
        return 0;
    }
}

static class Sdk
{
    public static (int Major, string Version)? Latest(string cwd)
    {
        var sdks = Proc.Run("dotnet", ["--list-sdks"], cwd, 30_000).Output;
        var all = Regex.Matches(sdks, @"^(\d+)\.(\d+)\.(\d+) ", RegexOptions.Multiline)
            .Select(m => (Major: int.Parse(m.Groups[1].Value), Version: m.Value.Trim()))
            .OrderBy(v => Version.Parse(v.Version)).ToList();
        return all.Count == 0 ? null : all[^1];
    }
}

static class Review
{
    public static int Bundle(string? baseRef)
    {
        var root = Repo.Root();
        if (string.IsNullOrEmpty(baseRef))
        {
            var branch = Proc.Git(root, "rev-parse", "--abbrev-ref", "HEAD").Trim();
            foreach (var candidate in new[] { "main", "master" })
            {
                if (branch != candidate && Proc.Git(root, "rev-parse", "--verify", "-q", candidate).Length > 0)
                {
                    baseRef = Proc.Git(root, "merge-base", candidate, "HEAD").Trim();
                    break;
                }
            }
            baseRef = string.IsNullOrEmpty(baseRef) ? "HEAD" : baseRef;
        }
        if (Proc.Git(root, "rev-parse", "--verify", "-q", baseRef + "^{commit}").Length == 0)
        {
            Console.Error.WriteLine($"Base '{baseRef}' does not resolve.");
            return 1;
        }

        var outDir = Path.Combine(Repo.StateDir(root), "review");
        if (Directory.Exists(outDir))
        {
            Directory.Delete(outDir, recursive: true);
        }
        Directory.CreateDirectory(outDir);

        var diff = new StringBuilder(Proc.Git(root, "diff", baseRef));
        var files = Proc.Git(root, "diff", baseRef, "--name-only").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        var untracked = Proc.Git(root, "ls-files", "--others", "--exclude-standard").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(f => !f.StartsWith(".claude/.state", StringComparison.Ordinal)).ToList();
        foreach (var file in untracked)
        {
            var text = File.ReadAllText(Path.Combine(root, file));
            if (text.Contains('\0'))
            {
                continue;
            }
            var lines = text.Replace("\r", "").TrimEnd('\n').Split('\n');
            diff.AppendLine($"diff --git a/{file} b/{file}\nnew file mode 100644\n--- /dev/null\n+++ b/{file}\n@@ -0,0 +1,{lines.Length} @@");
            foreach (var line in lines)
            {
                diff.Append('+').AppendLine(line);
            }
            files.Add(file);
        }
        if (files.Count == 0)
        {
            Console.Error.WriteLine($"No changes against {baseRef}.");
            return 1;
        }

        var added = Proc.Git(root, "diff", baseRef, "--name-only", "--diff-filter=A").Split('\n', StringSplitOptions.RemoveEmptyEntries).Concat(untracked);
        var newInterfaces = Regex.Matches(diff.ToString(), @"^\+.*\binterface\s+(I[A-Z]\w*)", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Distinct();
        var structure = new StringBuilder();
        structure.AppendLine("## Introduced by this change");
        structure.AppendLine("New projects/solutions: " + Join(added.Where(f => Regex.IsMatch(f, @"\.(csproj|sln|slnx)$"))));
        structure.AppendLine("New interfaces: " + Join(newInterfaces));
        structure.AppendLine();
        structure.Append(Metrics.Report(root));

        File.WriteAllText(Path.Combine(outDir, "diff.patch"), diff.ToString());
        File.WriteAllLines(Path.Combine(outDir, "files.txt"), files);
        File.WriteAllText(Path.Combine(outDir, "commits.txt"), Proc.Git(root, "log", $"{baseRef}..HEAD", "--oneline"));
        File.WriteAllText(Path.Combine(outDir, "structure.txt"), structure.ToString());
        var diffLines = diff.ToString().Count(c => c == '\n');
        Console.WriteLine($"Review bundle: {files.Count} files, {diffLines} diff lines vs {baseRef[..Math.Min(baseRef.Length, 10)]} -> .claude/.state/review/ (diff.patch, files.txt, commits.txt, structure.txt)");
        return 0;
    }

    static string Join(IEnumerable<string> items)
    {
        var list = items.ToList();
        return list.Count == 0 ? "none" : string.Join(", ", list);
    }
}

static class Metrics
{
    static readonly Regex InterfaceDeclaration = new(@"\binterface\s+(I[A-Z]\w*)");
    static readonly Regex TypeWithBases = new(@"\b(?:class|record|struct)\s+(\w+)(?:<[^>{]*>)?(?:\([^)]*\))?\s*:\s*([^{\r\n]+)");
    static readonly (string Label, Regex Pattern)[] Smells =
    [
        ("Repository classes", new(@"\bclass\s+\w+Repository\b")),
        ("Mediator handlers", new(@"\bIRequestHandler<|\bIMediator\b|\bISender\b")),
        ("Controllers", new(@":\s*(Controller|ControllerBase)\b|\[ApiController\]|\bAddControllers\(")),
        ("EF Core", new(@"\bDbContext\b|\bDbSet<")),
        ("Object mappers", new(@"\bIMapper\b|\bCreateMap<|\bTypeAdapterConfig\b")),
    ];

    public static int Print(string root)
    {
        Console.Write(Report(root));
        return 0;
    }

    public static string Report(string root)
    {
        var projects = Repo.Files(root, "*.csproj").Select(p => Repo.Relative(root, p)).OrderBy(p => p).ToList();
        var sources = Repo.Files(root, "*.cs").Select(p => (Path: Repo.Relative(root, p), Text: File.ReadAllText(p))).ToList();
        static bool IsTest(string path) => Regex.IsMatch(path, @"(^|/)[^/]*Tests?[^/]*/|Tests?\.cs$", RegexOptions.IgnoreCase);

        var interfaces = sources.Where(s => !IsTest(s.Path))
            .SelectMany(s => InterfaceDeclaration.Matches(s.Text).Select(m => m.Groups[1].Value)).Distinct().ToList();
        var implementations = interfaces.ToDictionary(i => i, _ => new List<string>());
        foreach (var source in sources.Where(s => !IsTest(s.Path)))
        {
            foreach (Match type in TypeWithBases.Matches(source.Text))
            {
                foreach (var baseName in type.Groups[2].Value.Split(',').Select(b => Regex.Replace(b.Trim(), @"<.*$", "").Split(' ')[0]))
                {
                    if (implementations.TryGetValue(baseName, out var list))
                    {
                        list.Add(type.Groups[1].Value);
                    }
                }
            }
        }
        var thin = implementations.Where(kv => kv.Value.Count <= 1).OrderBy(kv => kv.Key)
            .Select(kv => kv.Value.Count == 0 ? $"{kv.Key} (no implementation)" : $"{kv.Key} -> {kv.Value[0]}").ToList();

        var report = new StringBuilder();
        report.AppendLine("## Repo structure");
        report.AppendLine($"Projects ({projects.Count}): {(projects.Count == 0 ? "none" : string.Join(", ", projects))}");
        report.AppendLine($"C# files outside tests: {sources.Count(s => !IsTest(s.Path))}");
        report.AppendLine($"Interfaces with at most one implementation ({thin.Count} of {interfaces.Count}): {(thin.Count == 0 ? "none" : string.Join(", ", thin.Take(30)))}");
        foreach (var (label, pattern) in Smells)
        {
            var hits = sources.Where(s => !IsTest(s.Path) && pattern.IsMatch(s.Text)).Select(s => s.Path).ToList();
            if (hits.Count > 0)
            {
                report.AppendLine($"{label} ({hits.Count} files): {string.Join(", ", hits.Take(10))}");
            }
        }
        return report.ToString();
    }
}

static class Projects
{
    public static int Centralize(string[] projectPaths)
    {
        var root = Repo.Root();
        var central = Path.Combine(root, "Directory.Packages.props");
        if (!File.Exists(central))
        {
            Console.Error.WriteLine("No Directory.Packages.props at the repo root.");
            return 1;
        }
        var projects = projectPaths.Length > 0 ? projectPaths.Select(Path.GetFullPath) : Repo.Files(root, "*.csproj");
        var centralText = File.ReadAllText(central);
        foreach (var project in projects)
        {
            var text = File.ReadAllText(project);
            foreach (Match reference in Regex.Matches(text, @"<PackageReference Include=""([^""]+)"" Version=""([^""]+)"""))
            {
                var (package, version) = (reference.Groups[1].Value, reference.Groups[2].Value);
                if (!centralText.Contains($"<PackageVersion Include=\"{package}\"", StringComparison.OrdinalIgnoreCase))
                {
                    var close = centralText.IndexOf("</ItemGroup>", StringComparison.Ordinal);
                    var entry = $"  <PackageVersion Include=\"{package}\" Version=\"{version}\" />\n  ";
                    centralText = close < 0 ? centralText : centralText.Insert(close, entry);
                    Console.WriteLine($"central: {package} {version}");
                }
            }
            text = Regex.Replace(text, @"(<PackageReference Include=""[^""]+"") Version=""[^""]+""", "$1");
            text = Regex.Replace(text, @"^[ \t]*<(TargetFramework|Nullable|ImplicitUsings)>[^<]*</\1>[ \t]*\r?\n", "", RegexOptions.Multiline);
            File.WriteAllText(project, text);
            Console.WriteLine($"centralized: {Repo.Relative(root, project)}");
        }
        File.WriteAllText(central, centralText);
        return 0;
    }
}

static class Setup
{
    static readonly string[] IgnoreLines = [".claude/.state/", ".claude/settings.local.json", "bin/", "obj/", "TestResults/"];

    public static int Status()
    {
        var root = Repo.Root();
        var marker = Repo.IsActive(root) ? JsonNode.Parse(File.ReadAllText(Repo.MarkerFile(root))) as JsonObject : null;
        var projects = Repo.Files(root, "*.csproj").Select(p => Repo.Relative(root, p)).OrderBy(p => p).ToList();
        var latest = Sdk.Latest(root);
        var status = new JsonObject
        {
            ["root"] = root,
            ["isGitRepo"] = Directory.Exists(Path.Combine(root, ".git")) || File.Exists(Path.Combine(root, ".git")),
            ["hasDotnetCode"] = Repo.HasDotnet(root),
            ["isUnity"] = Repo.IsUnity(root),
            ["initialized"] = marker is not null,
            ["mode"] = marker?["mode"]?.DeepClone(),
            ["lastChoices"] = marker?["choices"]?.DeepClone(),
            ["hasWiki"] = File.Exists(Path.Combine(root, "docs", "wiki", "index.md")),
            ["hasClaudeMd"] = File.Exists(Path.Combine(root, "CLAUDE.md")),
            ["projects"] = new JsonArray(projects.Select(p => (JsonNode)p).ToArray()),
            ["latestSdk"] = latest?.Version,
        };
        Console.WriteLine(status.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }

    // Compact view of plugins and MCP servers: installed plugins, the .NET skills on offer, MCP servers.
    public static int Plugins()
    {
        var root = Repo.Root();
        var (code, json) = Claude(root, "plugin", "list", "--json", "--available");
        if (code != 0 || JsonNode.Parse(json[json.IndexOf('{')..]) is not JsonObject list)
        {
            Console.Error.WriteLine("Could not run 'claude plugin list'. Is the Claude CLI on PATH?");
            return 1;
        }
        var installed = (list["installed"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(p => $"{p["id"]} (enabled: {p["enabled"]}, scope: {p["scope"]})").ToList();
        var dotnetSkills = (list["available"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(p => p["pluginId"]?.ToString().EndsWith("@dotnet-agent-skills", StringComparison.Ordinal) == true
                     || p["marketplaceName"]?.ToString() == "dotnet-agent-skills")
            .Select(p => (p["pluginId"] ?? p["name"])!.ToString()).OrderBy(n => n).ToList();
        var marketplaces = Claude(root, "plugin", "marketplace", "list").Output;
        Console.WriteLine("Installed plugins:");
        installed.ForEach(p => Console.WriteLine("  " + p));
        Console.WriteLine(marketplaces.Contains("dotnet-agent-skills", StringComparison.Ordinal) || dotnetSkills.Count > 0
            ? $"dotnet/skills marketplace: added. Not yet installed: {(dotnetSkills.Count == 0 ? "none" : string.Join(", ", dotnetSkills))}"
            : "dotnet/skills marketplace: not added (claude plugin marketplace add dotnet/skills)");
        Console.WriteLine("MCP servers:");
        Console.WriteLine(Claude(root, "mcp", "list").Output.TrimEnd());
        return 0;
    }

    static (int Code, string Output) Claude(string cwd, params string[] args)
    {
        var result = Proc.Run("claude", args, cwd, 120_000);
        // On Windows an npm-installed CLI is a .cmd shim, which needs cmd.exe to run.
        return result.Code == 127 && OperatingSystem.IsWindows() ? Proc.Run("cmd", ["/c", "claude", .. args], cwd, 120_000) : result;
    }

    // dotnet-kit init --mode new|existing [--choices '<json>']
    public static int Init(string[] args)
    {
        var mode = Option(args, "--mode");
        if (mode is not ("new" or "existing"))
        {
            Console.Error.WriteLine("usage: dotnet-kit init --mode new|existing [--choices <json>]");
            return 2;
        }
        var root = Repo.Root();
        if (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git")))
        {
            Proc.Run("git", ["init", "-q"], root);
        }
        var latest = Sdk.Latest(root);
        if (latest is null)
        {
            Console.Error.WriteLine("No .NET SDK found (dotnet --list-sdks).");
            return 1;
        }
        var templates = Path.Combine(Repo.PluginRoot, "templates");
        var replacements = new Dictionary<string, string>
        {
            ["__TFM__"] = $"net{latest.Value.Major}.0",
            ["__SDK__"] = latest.Value.Version,
            ["__REPO_NAME__"] = Path.GetFileName(root),
        };
        List<string> written = [], kept = [];

        // Build files only for new apps: existing apps keep their conventions (deviations are reported by /evaluate).
        if (mode == "new")
        {
            foreach (var source in Directory.EnumerateFiles(Path.Combine(templates, "new")).Where(f => Path.GetFileName(f) != "CLAUDE.md"))
            {
                var dest = Path.Combine(root, Path.GetFileName(source));
                if (File.Exists(dest)) { kept.Add(Path.GetFileName(dest)); continue; }
                File.WriteAllText(dest, Fill(File.ReadAllText(source), replacements));
                written.Add(Path.GetFileName(dest));
            }
        }

        // CLAUDE.md: create it, or append the kit's section to an existing one (once).
        var claudeMd = Path.Combine(root, "CLAUDE.md");
        var template = Fill(File.ReadAllText(Path.Combine(templates, mode, "CLAUDE.md")), replacements);
        if (!File.Exists(claudeMd))
        {
            File.WriteAllText(claudeMd, template);
            written.Add("CLAUDE.md");
        }
        else if (!File.ReadAllText(claudeMd).Contains("<!-- dotnet-kit -->", StringComparison.Ordinal))
        {
            var section = template[template.IndexOf("<!-- dotnet-kit -->", StringComparison.Ordinal)..];
            File.AppendAllText(claudeMd, "\n" + section);
            written.Add("CLAUDE.md (kit section appended)");
        }
        else
        {
            kept.Add("CLAUDE.md");
        }

        MergeSettings(root, Path.Combine(templates, "settings.json"));
        written.Add(".claude/settings.json (merged)");

        var gitignore = Path.Combine(root, ".gitignore");
        var existing = File.Exists(gitignore) ? File.ReadAllLines(gitignore).ToHashSet() : [];
        var missing = IgnoreLines.Where(l => !existing.Contains(l)).ToList();
        if (missing.Count > 0)
        {
            File.AppendAllLines(gitignore, missing);
        }

        var marker = File.Exists(Repo.MarkerFile(root)) ? JsonNode.Parse(File.ReadAllText(Repo.MarkerFile(root))) as JsonObject ?? [] : [];
        marker["mode"] = mode;
        marker["initialized"] ??= DateTime.UtcNow.ToString("yyyy-MM-dd");
        if (Option(args, "--choices") is { } choices)
        {
            marker["choices"] = JsonNode.Parse(choices);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Repo.MarkerFile(root))!);
        File.WriteAllText(Repo.MarkerFile(root), marker.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        written.Add(".claude/dotnet-kit.json");

        Console.WriteLine($"dotnet-kit initialized ({mode}, net{latest.Value.Major}.0) in {root}");
        Console.WriteLine("Written: " + string.Join(", ", written));
        if (kept.Count > 0)
        {
            Console.WriteLine("Kept (already existed): " + string.Join(", ", kept));
        }
        return 0;
    }

    static void MergeSettings(string root, string templatePath)
    {
        var path = Path.Combine(root, ".claude", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var target = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? [] : [];
        var template = JsonNode.Parse(File.ReadAllText(templatePath))!.AsObject();

        var env = target["env"] as JsonObject ?? [];
        foreach (var (key, value) in template["env"]!.AsObject())
        {
            env[key] ??= value!.DeepClone();
        }
        target["env"] = env;

        var permissions = target["permissions"] as JsonObject ?? [];
        foreach (var (kind, rules) in template["permissions"]!.AsObject())
        {
            var list = permissions[kind] as JsonArray ?? [];
            var have = list.Select(n => n!.GetValue<string>()).ToHashSet();
            foreach (var rule in rules!.AsArray().Select(n => n!.GetValue<string>()).Where(r => !have.Contains(r)))
            {
                list.Add(rule);
            }
            permissions[kind] = list;
        }
        target["permissions"] = permissions;
        File.WriteAllText(path, target.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    }

    static string Fill(string text, Dictionary<string, string> values) =>
        values.Aggregate(text, (current, pair) => current.Replace(pair.Key, pair.Value));

    static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}

static class Facts
{
    static readonly Regex PackageReference = new(@"<PackageReference\s+Include=""([^""]+)""(?:\s+Version=""([^""]+)"")?");
    static readonly Regex PackageVersion = new(@"<PackageVersion\s+Include=""([^""]+)""\s+Version=""([^""]+)""");

    public static int Print(string root)
    {
        var report = Build(root);
        File.WriteAllText(Path.Combine(Repo.StateDir(root), "facts.md"), report);
        Console.Write(report);
        return 0;
    }

    static string Build(string root)
    {
        var output = new StringBuilder();
        output.AppendLine($"# Codebase facts ({DateTime.UtcNow:yyyy-MM-dd}, commit {Proc.Git(root, "rev-parse", "--short", "HEAD").Trim()})");
        output.AppendLine();

        var central = File.Exists(Path.Combine(root, "Directory.Packages.props"))
            ? PackageVersion.Matches(File.ReadAllText(Path.Combine(root, "Directory.Packages.props"))).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value)
            : [];
        var buildProps = File.Exists(Path.Combine(root, "Directory.Build.props")) ? File.ReadAllText(Path.Combine(root, "Directory.Build.props")) : "";
        var latest = Sdk.Latest(root);
        var projects = Repo.Files(root, "*.csproj").OrderBy(p => p).ToList();

        output.AppendLine("## Projects");
        output.AppendLine("| Project | Target | Kind | Packages |");
        output.AppendLine("| --- | --- | --- | --- |");
        var appProjects = new List<string>();
        var allPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var targets = new HashSet<string>();
        foreach (var project in projects)
        {
            var text = File.ReadAllText(project);
            var tfm = Regex.Match(text, @"<TargetFrameworks?>([^<]+)<").Groups[1].Value;
            if (tfm.Length == 0)
            {
                tfm = Regex.Match(buildProps, @"<TargetFrameworks?>([^<]+)<").Groups[1].Value;
            }
            targets.UnionWith(tfm.Split(';', StringSplitOptions.RemoveEmptyEntries));
            var packages = PackageReference.Matches(text).Select(m =>
            {
                allPackages.Add(m.Groups[1].Value);
                var version = m.Groups[2].Success ? m.Groups[2].Value : central.GetValueOrDefault(m.Groups[1].Value, "?");
                return $"{m.Groups[1].Value} {version}";
            }).ToList();
            var isTest = Regex.IsMatch(text, @"<IsTestProject>true", RegexOptions.IgnoreCase)
                || packages.Any(p => Regex.IsMatch(p, @"^(Microsoft\.NET\.Test\.Sdk|xunit|NUnit|MSTest|TUnit)", RegexOptions.IgnoreCase));
            var sdk = Regex.Match(text, @"<Project\s+Sdk=""([^""]+)""").Groups[1].Value;
            var kind = isTest ? "test" : sdk.Contains("Web", StringComparison.Ordinal) ? "web" : Regex.IsMatch(text, @"<OutputType>(Win)?Exe", RegexOptions.IgnoreCase) ? "app" : "library";
            if (!isTest)
            {
                appProjects.Add(Repo.Relative(root, project));
            }
            output.AppendLine($"| {Repo.Relative(root, project)} | {tfm} | {kind} | {(packages.Count == 0 ? "-" : string.Join(", ", packages))} |");
        }
        output.AppendLine();

        var sources = Repo.Files(root, "*.cs").ToList();
        output.AppendLine($"Size: {sources.Count} C# files, {sources.Sum(f => File.ReadLines(f).Count()):N0} lines. Newest SDK installed: {latest?.Version ?? "none"}.");
        output.AppendLine($"Last commit: {Proc.Git(root, "log", "-1", "--format=%cs %s").Trim()}. Commits: {Proc.Git(root, "rev-list", "--count", "HEAD").Trim()}.");
        output.AppendLine();

        output.AppendLine("## Build and tests");
        var target = Repo.BuildTarget(root);
        if (target is null)
        {
            output.AppendLine("No single solution or project at the root; build not run.");
        }
        else
        {
            var (code, log) = Proc.Run("dotnet", ["build", target, "--nologo"], root);
            output.AppendLine($"Build: {(code == 0 ? "succeeded" : "FAILED")}, {Regex.Matches(log, @": warning [A-Z]+\d+").Select(m => m.Value).Count()} warning lines, {Regex.Matches(log, @": error [A-Z]+\d+").Count} error lines.");
            if (code == 0)
            {
                var (testCode, testLog) = Proc.Run("dotnet", ["test", target, "--no-build", "--nologo"], root);
                var summary = testLog.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => Regex.IsMatch(l, @"^(Passed!|Failed!)|Test summary:|Total tests:")).Distinct().ToList();
                output.AppendLine($"Tests: {(testCode == 0 ? "passing" : "FAILING")}{(summary.Count > 0 ? " - " + string.Join(" | ", summary) : "")}");
            }
            var (_, vulnerable) = Proc.Run("dotnet", ["list", target, "package", "--vulnerable", "--include-transitive"], root, 180_000);
            var vulnerableLines = vulnerable.Split('\n').Where(l => l.TrimStart().StartsWith('>')).Select(l => l.Trim()).ToList();
            output.AppendLine($"Vulnerable packages: {(vulnerableLines.Count == 0 ? "none reported" : string.Join("; ", vulnerableLines))}");
        }
        output.AppendLine();

        output.Append(Metrics.Report(root));
        output.AppendLine();

        output.AppendLine("## Deviations from the kit's defaults");
        output.AppendLine("Existing conventions win; these are listed so a rewrite can be a deliberate choice.");
        var deviations = new List<string>();
        if (appProjects.Count > 1) deviations.Add($"{appProjects.Count} non-test projects (default: one app project): {string.Join(", ", appProjects)}");
        var layered = appProjects.Where(p => Regex.IsMatch(p, @"\.(Domain|Application|Infrastructure|Persistence|Contracts|Core)\.csproj$", RegexOptions.IgnoreCase)).ToList();
        if (layered.Count > 0) deviations.Add($"Layered project structure: {string.Join(", ", layered)}");
        foreach (var (pattern, label) in new[]
        {
            (@"(^|\.)EntityFramework(Core)?(\.|$)", "EF Core / Entity Framework (default: Dapper for SQL, the database's SDK for NoSQL)"),
            (@"^(MediatR|Mediator)", "Mediator library (default: direct calls)"),
            (@"^(AutoMapper|Mapster)", "Object mapper (default: plain mapping code)"),
            (@"^NHibernate", "NHibernate ORM"),
        })
        {
            var hits = allPackages.Where(p => Regex.IsMatch(p, pattern)).ToList();
            if (hits.Count > 0) deviations.Add($"{label}: {string.Join(", ", hits)}");
        }
        if (sources.Any(f => Regex.IsMatch(File.ReadAllText(f), @":\s*(Controller|ControllerBase)\b|\[ApiController\]"))) deviations.Add("MVC/API controllers (default: Minimal APIs)");
        if (!Regex.IsMatch(buildProps + string.Join("", projects.Select(File.ReadAllText)), @"<Nullable>enable", RegexOptions.IgnoreCase)) deviations.Add("Nullable reference types not enabled");
        if (!Regex.IsMatch(buildProps, @"<TreatWarningsAsErrors>true", RegexOptions.IgnoreCase)) deviations.Add("Warnings are not errors (no TreatWarningsAsErrors in Directory.Build.props)");
        if (central.Count == 0) deviations.Add("No central package management (Directory.Packages.props)");
        var oldTargets = targets.Where(t => Regex.Match(t, @"^net(\d+)\.").Groups[1].Value is { Length: > 0 } major && latest is not null && int.Parse(major) < latest.Value.Major).ToList();
        if (oldTargets.Count > 0) deviations.Add($"Targets {string.Join(", ", oldTargets)} (newest installed SDK is {latest?.Major})");
        output.AppendLine(deviations.Count == 0 ? "- None found." : string.Join(Environment.NewLine, deviations.Select(d => "- " + d)));
        return output.ToString();
    }
}
