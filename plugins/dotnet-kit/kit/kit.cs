// dotnet-kit plugin: hooks and helper commands, as a .NET file-based app.
// Works the same on Windows, macOS and Linux. Needs only the .NET SDK and git.
// Claude runs it as `dotnet-kit <command>` (the plugin's bin/ wrapper); hooks run it directly.
// Hooks are inactive in a repo until `dotnet-kit init` creates .claude/dotnet-kit.json there.
//
// Hook commands (read the hook's JSON on stdin):
//   pre-tool        PreToolUse: condense dotnet output, ask before structure changes,
//                   stop whole-file reads of very large files
//   gate            Stop / SubagentStop: format, build, test before finishing. On Stop, first: at half the
//                   auto-compact window, have Claude save its place and ask the user to /clear
//   session-start   SessionStart: restore the recorded workflow; nudge when a newer .NET SDK is installed
//                   or, at most once a week, when a tune-up is due
// Helper commands:
//   status                  JSON summary of this repo for /start
//   plugins                 compact plugin + MCP summary for /start
//   init --mode new|existing  set the repo up (never overwrites; merges settings)
//   facts                   deterministic codebase facts + deviations from kit defaults
//   run <cmd...>            run a command, print a condensed result (full log in .claude/.state)
//   review-bundle [base]    write the diff + structure report the reviewers read
//   centralize [csproj...]  after `dotnet new`: move versions/settings to the central files
//   metrics                 print the repo's structure metrics
//   tune-up [--done docs,ci,tests]  what a tune-up would work on; --done starts the count again
//   usage [--days N|--all] [--session id]  where this repo's Claude Code tokens go (from the session logs)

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
    "tune-up" => TuneUp.Command(args[1..]),
    "usage" => TokenUsage.Print(args[1..]),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("usage: dotnet-kit status|init --mode new|existing|facts|run <cmd...>|review-bundle [base]|centralize [csproj...]|metrics|tune-up [--done docs,ci,tests]|usage [--days N|--all] [--session id]");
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

    // What `dotnet test` should run: each test project in the build target, never the solution itself, because
    // `dotnet test` on a solution holding a multi-head app (Uno, MAUI) fails with "multiple devices are available".
    // Falls back to the build target when no test project is recognized, so tests are never skipped silently.
    public static List<string> TestTargets(string root, string target)
    {
        var solution = target.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? null : File.ReadAllText(target);
        var tests = Files(root, "*.csproj")
            .Where(p => IsTestProject(File.ReadAllText(p)))
            .Where(p => solution is null || solution.Contains(Relative(root, p), StringComparison.OrdinalIgnoreCase)
                || solution.Contains(Relative(root, p).Replace('/', '\\'), StringComparison.OrdinalIgnoreCase))
            .ToList();
        return tests.Count > 0 ? tests : [target];
    }

    public static bool IsTestProject(string csproj) =>
        Regex.IsMatch(csproj, @"<IsTestProject>true|<PackageReference\s+Include=""(Microsoft\.NET\.Test\.Sdk|xunit|NUnit|MSTest|TUnit)|Sdk=""MSTest\.Sdk", RegexOptions.IgnoreCase);
}

static class Proc
{
    public static (int Code, string Output) Run(string file, IEnumerable<string> arguments, string cwd, int timeoutMs = 600_000, bool stderr = true)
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
        // '\n', not AppendLine: on Windows AppendLine adds "\r\n", and callers that split on '\n' kept a '\r' in each git path.
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (sync) { output.Append(e.Data).Append('\n'); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null && stderr) { lock (sync) { output.Append(e.Data).Append('\n'); } } };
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
        // stdout only: git's stderr warnings (e.g. "LF will be replaced by CRLF") would land in file lists and diffs.
        var (code, output) = Run("git", arguments, cwd, 60_000, stderr: false);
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
        // Reviewers have to read the whole diff.
        if (!file.Exists || file.Length < max * 20L || file.FullName.Replace('\\', '/').Contains("/.claude/.state/review/", StringComparison.OrdinalIgnoreCase))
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
    static readonly string[] DotnetPaths = ["*.cs", "*.csproj", "*.props", "*.targets", "*.razor", "*.cshtml", "*.json", "*.sql", ".editorconfig", "*.sln", "*.slnx", ":(exclude).claude"];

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
        if (JsonNode.Parse(json) is not JsonObject input)
        {
            return 0;
        }
        var hookEvent = input["hook_event_name"]?.GetValue<string>() ?? "Stop";
        // Part of this hook, not one of its own: two `dotnet run --file` starting together collide on the first build.
        // The gate runs at the next stop, once Claude has answered the nudge.
        if ((hookEvent == "Stop" && NudgeToClear(input)) || Settings.Off("CLAUDE_GATE"))
        {
            return 0;
        }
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
        var worktrees = hookEvent == "SubagentStop" ? TouchedWorktrees(top, input["agent_transcript_path"]?.GetValue<string>()) : [];
        foreach (var tree in worktrees.Count > 0 ? worktrees : [top])
        {
            // A hook prints one JSON answer, so the first tree with something to say ends the check.
            if (GateTree(Path.GetFullPath(tree), hookEvent))
            {
                break;
            }
        }
        return 0;
    }

    // A subagent told to work in a worktree often keeps the main checkout as its folder, so go by the paths in its edits and commands.
    static List<string> TouchedWorktrees(string top, string? transcript)
    {
        if (transcript is null || !File.Exists(transcript))
        {
            return [];
        }
        using var stream = new FileStream(transcript, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var touched = new StringBuilder();
        foreach (var line in new StreamReader(stream).ReadToEnd().Split('\n').Where(l => l.Contains("\"tool_use\"")))
        {
            try
            {
                foreach (var block in JsonNode.Parse(line)?["message"]?["content"] as JsonArray ?? [])
                {
                    if (block?["name"]?.ToString() is "Edit" or "Write" or "Bash" or "PowerShell")
                    {
                        touched.Append(block["input"]?["file_path"] ?? block["input"]?["command"]).Append('\n');
                    }
                }
            }
            catch (System.Text.Json.JsonException) { } // a line still being written
        }
        var paths = Regex.Replace(touched.ToString(), @"[\\/]+", "/");
        // The first entry is the main checkout. Match on the last two folders: shells write the drive differently.
        return Proc.Git(top, "worktree", "list", "--porcelain").Split('\n').Where(l => l.StartsWith("worktree ", StringComparison.Ordinal)).Skip(1).Select(l => l[9..].Trim())
            .Where(w => Regex.IsMatch(paths, Regex.Escape(string.Join('/', w.Split('/').TakeLast(2))) + @"(?![\w.-])", RegexOptions.IgnoreCase)).ToList();
    }

    // Returns whether it printed an answer.
    static bool GateTree(string root, string hookEvent)
    {
        if (!Repo.IsActive(root))
        {
            return false;
        }
        var target = Repo.BuildTarget(root);
        if (target is null || (Changes(root).Length == 0 && !(hookEvent == "SubagentStop" && HasOwnCommits(root))))
        {
            return false;
        }

        var state = Repo.StateDir(root);
        var passFile = Path.Combine(state, "gate-pass");
        var blocksFile = Path.Combine(state, "gate-blocks");
        if (File.Exists(passFile) && File.ReadAllText(passFile) == Fingerprint(root))
        {
            return false;
        }

        // Fix whitespace first: deterministic and free of tokens. Only in changed files, so untouched code isn't rewritten.
        var changedCs = (Proc.Git(root, "diff", "HEAD", "--name-only", "--diff-filter=d", "--", "*.cs") + Proc.Git(root, "ls-files", "--others", "--exclude-standard", "--", "*.cs"))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
        if (changedCs.Length > 0)
        {
            Proc.Run("dotnet", ["format", "whitespace", target, "--no-restore", "--include", .. changedCs], root);
        }

        // Taken before the build, so an edit made while it runs is checked next time.
        var fingerprint = Fingerprint(root);
        var report = Check(root, ["build", target, "--nologo"]);
        if (report is not null && NotTheCode(report))
        {
            // Another build, a virus scan or a running app often lets go within seconds.
            Thread.Sleep(Settings.Int("CLAUDE_GATE_RETRY_SECONDS", 10) * 1000);
            report = Check(root, ["build", target, "--nologo"]);
        }
        if (report is null && !Settings.Off("CLAUDE_GATE_TESTS"))
        {
            var watch = Stopwatch.StartNew();
            foreach (var project in Repo.TestTargets(root, target))
            {
                report ??= Check(root, ["test", project, "--no-build", "--nologo"]);
            }
            if (report is null)
            {
                TuneUp.RecordTests(root, watch.Elapsed.TotalSeconds);
            }
        }

        if (report is null)
        {
            File.WriteAllText(passFile, fingerprint);
            File.Delete(blocksFile);
            return false;
        }
        if (NotTheCode(report))
        {
            Console.WriteLine(new JsonObject { ["systemMessage"] = "Quality gate: Not checked. Locked files or a package advisory stopped the build, not the code. Close the app or build that holds the files, or decide on the package.\n" + report }.ToJsonString());
            return true;
        }

        var blocks = (File.Exists(blocksFile) && int.TryParse(File.ReadAllText(blocksFile), out var n) ? n : 0) + 1;
        File.WriteAllText(blocksFile, blocks.ToString());
        if (blocks > Settings.Int("CLAUDE_GATE_MAX_BLOCKS", 3))
        {
            File.Delete(blocksFile);
            Console.WriteLine(new JsonObject { ["systemMessage"] = "Quality gate still failing after several attempts; handing back to you.\n" + report }.ToJsonString());
            return true;
        }
        Console.WriteLine(new JsonObject
        {
            ["decision"] = "block",
            ["reason"] = $"Quality gate failed ({hookEvent}). Fix the cause; don't suppress analyzers or skip tests:\n{report}",
        }.ToJsonString());
        return true;
    }

    static string? Check(string root, string[] dotnetArgs)
    {
        var (code, log) = Proc.Run("dotnet", dotnetArgs, root);
        File.WriteAllText(Path.Combine(Repo.StateDir(root), "last-dotnet.log"), log);
        var shown = "dotnet " + string.Join(' ', dotnetArgs.Select(a => File.Exists(a) ? Repo.Relative(root, a) : a));
        return code == 0 ? null : Condense.Summarize(shown, code, log, root);
    }

    // An implementer may have committed its work, which leaves no changes to see.
    static bool HasOwnCommits(string root) =>
        new[] { "main", "master" }.Any(b => Proc.Git(root, ["log", "-1", "--format=%h", $"{b}..HEAD", "--", .. DotnetPaths]).Length > 0);

    static string Changes(string root) => Proc.Git(root, ["status", "--porcelain", "--", .. DotnetPaths]);

    static readonly Regex Outside = new("being used by another process|file is locked by|user-mapped section|error NU190[1-4]");
    static readonly Regex CodeError = new("error (?!CS2012|NU190[1-4])(CS|CA|IDE|RZ|NU)[0-9]+");

    static bool NotTheCode(string report) => Outside.IsMatch(report) && !CodeError.IsMatch(report);

    // Path and content hash of every .NET file in the working tree, so staging or committing checked code doesn't run the gate again.
    static string Fingerprint(string root)
    {
        string[] Lines(params string[] arguments) =>
            Proc.Git(root, ["-c", "core.quotepath=off", .. arguments, "--", .. DotnetPaths]).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in Lines("ls-files", "-s"))
        {
            var tab = line.IndexOf('\t');
            files[line[(tab + 1)..]] = line.Split(' ')[1];
        }
        var changed = Lines("diff", "--name-only").Concat(Lines("ls-files", "--others", "--exclude-standard")).Distinct().ToList();
        changed.ForEach(path => files.Remove(path));
        foreach (var batch in changed.Where(path => File.Exists(Path.Combine(root, path))).Chunk(100))
        {
            var hashes = Proc.Git(root, ["hash-object", "--", .. batch]).Split('\n');
            for (var i = 0; i < batch.Length; i++)
            {
                files[batch[i]] = i < hashes.Length ? hashes[i] : "";
            }
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', files))))[..16];
    }

    // Compaction can't be asked to wait, so prompt for /clear well before it: at half the window, then every further tenth.
    static bool NudgeToClear(JsonObject input)
    {
        if (input["transcript_path"]?.GetValue<string>() is not { } transcript || !File.Exists(transcript))
        {
            return false;
        }
        var root = Repo.Root(input["cwd"]?.GetValue<string>());
        if (!Repo.IsActive(root))
        {
            return false;
        }
        var window = Math.Max(100_000, Settings.Int("CLAUDE_CODE_AUTO_COMPACT_WINDOW", 300_000));
        var tokens = ContextTokens(transcript);
        var session = Regex.Replace(input["session_id"]?.GetValue<string>() ?? "", "[^A-Za-z0-9-]", "");
        var nudgeFile = Path.Combine(Repo.StateDir(root), $"context-nudge-{session}");
        if (tokens < window / 2)
        {
            File.Delete(nudgeFile);
            return false;
        }
        if (File.Exists(nudgeFile) && long.TryParse(File.ReadAllText(nudgeFile), out var last) && tokens < last + window / 10)
        {
            return false;
        }
        File.WriteAllText(nudgeFile, tokens.ToString());
        Console.WriteLine(new JsonObject
        {
            ["decision"] = "block",
            ["reason"] = $"dotnet-kit: context is at {tokens / 1000}k tokens and compacts before {window / 1000}k. Start no new work. If the project has a wiki, add what this session taught that isn't recorded yet, following the wiki's rules. Last, overwrite docs/wiki/handoff.md with where things stand: the goal, what's done, what's still running, open questions, and the next step. Then tell the user: \"Good moment to clear: type /dotnet-continue (or /clear, then continue).\" If subagents are still running, tell them to wait for those first. Repeat any question or result from your last message that they still need.",
        }.ToJsonString());
        return true;
    }

    // Prompt size of the last model request in the transcript (0 if none in its last 4 MB).
    static long ContextTokens(string transcript)
    {
        using var stream = new FileStream(transcript, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Seek(-Math.Min(stream.Length, 4_000_000), SeekOrigin.End);
        foreach (var line in new StreamReader(stream).ReadToEnd().Split('\n').Reverse().Where(l => l.Contains("\"type\":\"assistant\"")))
        {
            try
            {
                var entry = JsonNode.Parse(line);
                if (entry?["isSidechain"]?.GetValue<bool>() != true && entry?["message"]?["usage"] is JsonObject usage)
                {
                    var total = new[] { "input_tokens", "cache_creation_input_tokens", "cache_read_input_tokens" }.Sum(k => usage[k]?.GetValue<long>() ?? 0);
                    if (total > 0)
                    {
                        return total;
                    }
                }
            }
            catch (System.Text.Json.JsonException) { } // the cut-off first line, or one still being written
        }
        return 0;
    }

    public static int SessionStart()
    {
        _ = Console.In.ReadToEnd();
        var root = Repo.Root();
        // /dotnet-continue works in any repo, so point to the handoff even where the kit isn't set up.
        var handoff = Path.Combine(root, "docs", "wiki", "handoff.md");
        if (File.Exists(handoff))
        {
            Console.WriteLine($"The last handoff is docs/wiki/handoff.md (written {File.GetLastWriteTime(handoff):yyyy-MM-dd HH:mm}). When the user says \"continue\", read it and take its next step.");
        }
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
        // The chief's instructions arrive only through /dotnet-kit:start, so /clear and compaction would drop the role.
        var workflow = (JsonNode.Parse(File.ReadAllText(Repo.MarkerFile(root)))?["choices"]?["workflow"] as JsonValue)?.ToString();
        if (workflow is "new-app" or "chief")
        {
            Console.WriteLine($"This repo runs the dotnet-kit chief-of-staff workflow. Before anything else, read {Repo.PluginRoot.Replace('\\', '/')}/skills/chief-of-staff/SKILL.md and act as the chief of staff it describes: delegate code to dotnet-kit:implementer and reviews to the review procedure; don't write code yourself. Pick up the thread from docs/wiki/index.md.");
        }
        else if (workflow is "evaluate")
        {
            Console.WriteLine($"This repo is in the dotnet-kit evaluate workflow. If the evaluation isn't finished (no evaluation in docs/wiki/findings/), read {Repo.PluginRoot.Replace('\\', '/')}/skills/evaluate/SKILL.md and carry on from the first step not done.");
        }
        else if (workflow is "targeted")
        {
            Console.WriteLine("This repo is in dotnet-kit targeted mode: work directly in this session, one focused task at a time, by the rules in CLAUDE.md. When a task adds or changes behavior, end with the taste and design decisions the user's request didn't settle, the ones they're most likely to disagree with first, each with the main alternative and what switching would take. Offer /dotnet-kit:review after a meaningful change.");
        }
        if (workflow is not null)
        {
            Console.WriteLine("Open your first reply with one line naming the active dotnet-kit workflow. It is active even though no skill was invoked in this session; say so if asked.");
        }
        if (TuneUp.Reminder(root) is { } reminder)
        {
            Console.WriteLine(reminder);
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

// Decides when a repo is worth a tune-up, from what agents, pushes and the gate leave behind. Costs no tokens until something is due.
static class TuneUp
{
    const int NewLessons = 10, MinPushes = 20, MaxPushes = 30, DocsOnlyPercent = 25, SlowerPercent = 50, MinTestSeconds = 30, TestRuns = 5, ReminderDays = 7;

    static readonly Regex LessonEntry = new(@"^(#{2,}|[-*]) +\**\d{4}-\d\d-\d\d", RegexOptions.Multiline);
    static readonly Regex OnPush = new(@"^\s*(push:|-\s*push\s*$|[""']?on[""']?:.*\bpush\b)", RegexOptions.Multiline);
    static readonly Regex PathFilter = new(@"^\s*paths(-ignore)?:", RegexOptions.Multiline);

    public static int Command(string[] args)
    {
        var root = Repo.Root();
        var state = Load(root);
        if (args is ["--done", ..])
        {
            var parts = string.Join(',', args[1..]).Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || parts.Except(["docs", "ci", "tests"]).Any())
            {
                Console.Error.WriteLine("usage: dotnet-kit tune-up --done docs,ci,tests");
                return 2;
            }
            if (parts.Contains("docs"))
            {
                state["lessons"] = Lessons(root);
            }
            if (parts.Contains("ci"))
            {
                state["ciSince"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }
            if (parts.Contains("tests"))
            {
                // The next runs set the new normal: the user may still be applying the changes.
                state.Remove("testSeconds");
                state.Remove("normalTestSeconds");
            }
            Save(root, state);
            Console.WriteLine($"Tune-up recorded: {string.Join(", ", parts)}.");
            return 0;
        }
        foreach (var (part, due, text) in Signals(root, state))
        {
            Console.WriteLine($"{part,-6}{(due ? "due      " : "not due  ")}{text}");
        }
        return 0;
    }

    // One line for the session start, or null. Looks at most once a day and speaks at most once a week.
    public static string? Reminder(string root)
    {
        if (Settings.Off("CLAUDE_TUNE_UP"))
        {
            return null;
        }
        var state = Load(root);
        var today = DateTime.Today;
        if (Date(state, "checked") == today || Date(state, "reminded") > today.AddDays(-ReminderDays))
        {
            return null;
        }
        state["checked"] = $"{today:yyyy-MM-dd}";
        var due = Signals(root, state).Where(s => s.Due).ToList();
        if (due.Count > 0)
        {
            state["reminded"] = $"{today:yyyy-MM-dd}";
        }
        Save(root, state);
        return due.Count == 0 ? null
            : $"A dotnet-kit tune-up is due: {string.Join("; ", due.Select(s => s.Text))}. In your first reply, tell the user in one line, with the reason and the command: /dotnet-kit:tune-up {string.Join(' ', due.Select(s => s.Part))}. Don't start it unless they ask, and don't bring it up again this session.";
    }

    // The gate reports how long the whole suite took when it passed.
    public static void RecordTests(string root, double seconds)
    {
        var state = Load(root);
        var runs = Seconds(state).Append(Math.Round(seconds, 1)).TakeLast(TestRuns).ToList();
        state["testSeconds"] = new JsonArray(runs.Select(s => (JsonNode)s).ToArray());
        if (runs.Count == TestRuns)
        {
            state["normalTestSeconds"] ??= Median(runs);
        }
        Save(root, state);
    }

    static IEnumerable<(string Part, bool Due, string Text)> Signals(string root, JsonObject state)
    {
        var lessons = Lessons(root);
        var added = lessons - Math.Min(lessons, state["lessons"]?.GetValue<int>() ?? 0);
        yield return ("docs", added >= NewLessons, $"{added} lessons recorded since the last tune-up");

        var (docsOnly, pushes) = CiRunsOnDocs(root) ? Pushes(root, state["ciSince"]?.GetValue<long>() ?? 0) : (0, 0);
        yield return ("ci", pushes >= MinPushes && docsOnly * 100 > pushes * DocsOnlyPercent, pushes == 0
            ? "no recent pushes that CI could have skipped"
            : $"{docsOnly} of the last {pushes} pushes changed only docs, and CI has no path filter to skip them");

        var runs = Seconds(state);
        var normal = state["normalTestSeconds"]?.GetValue<double>() ?? 0;
        var recent = runs.Count > 0 ? Median(runs) : 0;
        yield return ("tests", normal > 0 && recent >= MinTestSeconds && recent * 100 >= normal * (100 + SlowerPercent), normal > 0
            ? $"the test suite takes {recent:0}s, was {normal:0}s"
            : $"not enough test runs recorded yet ({runs.Count} of {TestRuns})");
    }

    static int Lessons(string root)
    {
        var file = new[] { "docs/wiki", "wiki" }.Select(w => Path.Combine(root, w, "operations", "lessons.md")).FirstOrDefault(File.Exists);
        return file is null ? 0 : LessonEntry.Count(File.ReadAllText(file));
    }

    static bool CiRunsOnDocs(string root)
    {
        var folder = Path.Combine(root, ".github", "workflows");
        return Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.y*ml").Select(File.ReadAllText)
            .Any(y => OnPush.IsMatch(y) && !PathFilter.IsMatch(y));
    }

    // Pushes made from this machine, from git's own record of the remote branch. No network.
    static (int DocsOnly, int Total) Pushes(string root, long since)
    {
        var branch = Proc.Git(root, "symbolic-ref", "--short", "refs/remotes/origin/HEAD").Trim();
        var log = new[] { branch, "origin/main", "origin/master" }.Where(b => b.Length > 0)
            .Select(b => Proc.Git(root, "reflog", "show", b, "--date=unix", "--format=%H|%gd|%gs")).FirstOrDefault(l => l.Length > 0) ?? "";
        var entries = log.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('|', 3)).Where(e => e.Length == 3).ToList();
        int docsOnly = 0, total = 0;
        foreach (var (now, before) in entries.Zip(entries.Skip(1)))
        {
            if (total == MaxPushes || (long.TryParse(Regex.Match(now[1], @"@\{(\d+)").Groups[1].Value, out var time) && time < since))
            {
                break;
            }
            var files = now[2].Contains("push", StringComparison.Ordinal)
                ? Proc.Git(root, "diff", "--name-only", before[0], now[0]).Split('\n', StringSplitOptions.RemoveEmptyEntries) : [];
            if (files.Length > 0)
            {
                total++;
                docsOnly += files.All(f => f.StartsWith("docs/", StringComparison.Ordinal) || f.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
            }
        }
        return (docsOnly, total);
    }

    static double Median(List<double> values) => values.Order().ElementAt(values.Count / 2);

    static List<double> Seconds(JsonObject state) => (state["testSeconds"] as JsonArray ?? []).Select(n => n!.GetValue<double>()).ToList();

    static DateTime? Date(JsonObject state, string key) => DateTime.TryParse(state[key]?.ToString(), out var date) ? date : null;

    // Kept in the main checkout, so gates that run in worktrees add to the same record.
    static string StateFile(string root)
    {
        var git = Proc.Git(root, "rev-parse", "--path-format=absolute", "--git-common-dir").Trim();
        return Path.Combine(Repo.StateDir(Path.GetFileName(git) == ".git" ? Path.GetDirectoryName(git)! : root), "tune-up.json");
    }

    static JsonObject Load(string root)
    {
        try
        {
            return File.Exists(StateFile(root)) ? JsonNode.Parse(File.ReadAllText(StateFile(root))) as JsonObject ?? [] : [];
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            return []; // another gate is writing it
        }
    }

    static void Save(string root, JsonObject state)
    {
        try
        {
            File.WriteAllText(StateFile(root), state.ToJsonString());
        }
        catch (IOException) { } // only a reminder: never fail a hook over it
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
            var isTest = Repo.IsTestProject(text);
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
                var runs = Repo.TestTargets(root, target).Select(p => Proc.Run("dotnet", ["test", p, "--no-build", "--nologo"], root)).ToList();
                var (testCode, testLog) = (runs.Max(r => r.Code), string.Concat(runs.Select(r => r.Output)));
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

// `dotnet-kit usage`: where this repo's Claude Code tokens go, read from the session logs Claude Code keeps
// (~/.claude/projects/<folder>/<session>.jsonl plus <session>/subagents/*.jsonl). Read-only; nothing leaves the machine.
static class TokenUsage
{
    // Per million tokens, from the claude-api skill's model table (cached 2026-12-10). Cache writes are 1.25x input (5-minute)
    // or 2x (1-hour); fast mode doubles everything.
    // shortcut: hard-coded prices; when a model shows up under "unpriced", add it here.
    sealed record Price(double In, double Out, double Read);
    static readonly Dictionary<string, Price> Prices = new()
    {
        ["claude-fable-5-2"] = new(8, 40, 0.20), ["claude-mythos-5-2"] = new(8, 40, 0.20),
        ["claude-fable-5-1"] = new(10, 50, 0.25), ["claude-mythos-5-1"] = new(10, 50, 0.25),
        ["claude-fable-5"] = new(10, 50, 1.00), ["claude-mythos-5"] = new(10, 50, 1.00),
        ["claude-opus-5-6"] = new(4, 20, 0.20), ["claude-opus-5-5"] = new(4, 20, 0.20), ["claude-opus-5"] = new(5, 25, 0.50),
        ["claude-opus-4-8"] = new(5, 25, 0.50), ["claude-opus-4-7"] = new(5, 25, 0.50), ["claude-opus-4-6"] = new(5, 25, 0.50),
        ["claude-sonnet-5-6"] = new(2, 10, 0.10), ["claude-sonnet-5-5"] = new(2, 10, 0.10), ["claude-sonnet-5"] = new(2, 10, 0.20), ["claude-sonnet-4-6"] = new(3, 15, 0.30),
        ["claude-haiku-5-5"] = new(0.10, 0.50, 0.01), ["claude-haiku-4-5"] = new(1, 5, 0.10),
    };

    sealed class Req
    {
        public required string Model;
        public long In, Write5m, Write1h, Read, Out;
        public bool Fast;
        public DateTimeOffset Time;
        public int Segment;
        public long Prompt => In + Write5m + Write1h + Read;
        public long Writes => Write5m + Write1h;
    }

    sealed record ToolResult(string Tool, string Key, string Detail, long Tokens, int AfterReq, int Segment, DateTimeOffset Time)
    {
        public long Carried { get; set; }
    }

    sealed class Transcript
    {
        public required string Session;
        public required string Agent; // "main" or the subagent type
        public string? Title;
        public readonly List<Req> Reqs = [];
        public readonly List<ToolResult> Results = [];
        public readonly HashSet<string> Workflows = [];
        public int Compactions;
    }

    public static int Print(string[] args)
    {
        // Fixed number formatting, so reports read the same on every machine.
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var root = Repo.Root();
        int? days = 30;
        string? session = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--days" when i + 1 < args.Length && int.TryParse(args[i + 1], out var d) && d > 0: days = d; i++; break;
                case "--all": days = null; break;
                case "--session" when i + 1 < args.Length: session = args[++i]; break;
                default:
                    Console.Error.WriteLine("usage: dotnet-kit usage [--days N | --all] [--session <id>]");
                    return 2;
            }
        }
        var since = days is { } n && n < (DateTimeOffset.UtcNow - DateTimeOffset.MinValue).TotalDays ? DateTimeOffset.UtcNow.AddDays(-n) : DateTimeOffset.MinValue;
        var folders = LogFolders(root).ToList();
        if (folders.Count == 0)
        {
            Console.WriteLine($"No Claude Code session logs found for {root} (looked in {ProjectsDir()}).");
            return 0;
        }
        var transcripts = folders.SelectMany(f => Transcripts(f, since))
            .Where(t => session is null || t.Session.StartsWith(session, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var period = days is { } dd ? $"last {dd} days" : "all time";
        var label = session is null ? period : $"session {session}";
        var full = Render(root, transcripts, since, label, 30);
        var file = Path.Combine(Repo.StateDir(root), "usage.md");
        File.WriteAllText(file, full);
        Console.Write(Render(root, transcripts, since, label, 6));
        Console.WriteLine($"Full report: {Repo.Relative(root, file)}");
        return 0;
    }

    static string ProjectsDir() =>
        Path.Combine(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } c ? c
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"), "projects");

    // Claude Code names each log folder after the session's working directory with every non-alphanumeric character as '-'.
    // Sessions started in a subfolder or a worktree get longer names with the same prefix; the cwd inside confirms each match.
    static IEnumerable<string> LogFolders(string root)
    {
        var dir = ProjectsDir();
        if (!Directory.Exists(dir)) yield break;
        var prefix = Regex.Replace(root, "[^A-Za-z0-9]", "-");
        foreach (var folder in Directory.EnumerateDirectories(dir))
        {
            var name = Path.GetFileName(folder);
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (name.Length == prefix.Length || CwdUnder(folder, root)) yield return folder;
        }
    }

    static bool CwdUnder(string folder, string root)
    {
        var norm = (string p) => p.Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
        var want = norm(root);
        foreach (var file in Directory.EnumerateFiles(folder, "*.jsonl"))
        {
            foreach (var line in File.ReadLines(file).Take(200))
            {
                var m = Regex.Match(line, "\"cwd\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (!m.Success) continue;
                var cwd = norm(Regex.Unescape(m.Groups[1].Value));
                return cwd == want || cwd.StartsWith(want + "/");
            }
        }
        return false;
    }

    static IEnumerable<Transcript> Transcripts(string folder, DateTimeOffset since)
    {
        foreach (var main in Directory.EnumerateFiles(folder, "*.jsonl"))
        {
            var session = Path.GetFileNameWithoutExtension(main);
            var subDir = Path.Combine(folder, session);
            var subs = Directory.Exists(subDir) ? Directory.EnumerateFiles(subDir, "*.jsonl", SearchOption.AllDirectories).ToList() : [];
            if (File.GetLastWriteTimeUtc(main) < since.UtcDateTime && subs.All(s => File.GetLastWriteTimeUtc(s) < since.UtcDateTime)) continue;
            var parent = Parse(main, session, "main");
            yield return parent;
            foreach (var sub in subs)
            {
                var t = Parse(sub, session, AgentType(sub));
                t.Workflows.UnionWith(parent.Workflows);
                t.Title = parent.Title;
                yield return t;
            }
        }
    }

    static string AgentType(string file)
    {
        var meta = Path.ChangeExtension(file, ".meta.json");
        try
        {
            return File.Exists(meta) && JsonNode.Parse(File.ReadAllText(meta))?["agentType"]?.GetValue<string>() is { Length: > 0 } t ? t : "subagent";
        }
        catch (System.Text.Json.JsonException)
        {
            return "subagent";
        }
    }

    static Transcript Parse(string file, string session, string agent)
    {
        var t = new Transcript { Session = session, Agent = agent };
        var seen = new HashSet<string>();
        var tools = new Dictionary<string, (string Tool, string Key, string Detail)>();
        var segment = 0;
        foreach (var line in File.ReadLines(file))
        {
            // Most lines are bookkeeping; parse only the ones that carry tokens, tool results, compactions, or the title.
            var kind = line.Contains("\"type\":\"assistant\"") ? 'a'
                : line.Contains("\"type\":\"user\"") ? 'u'
                : line.Contains("\"compact_boundary\"") ? 'c'
                : line.Contains("\"type\":\"ai-title\"") ? 't' : ' ';
            if (kind == ' ') continue;
            JsonNode? r;
            try { r = JsonNode.Parse(line); } catch (System.Text.Json.JsonException) { continue; }
            if (r is null) continue;
            var time = DateTimeOffset.TryParse(r["timestamp"]?.GetValue<string>(), out var ts) ? ts : DateTimeOffset.MinValue;
            switch (r["type"]?.GetValue<string>())
            {
                case "assistant" when r["message"] is JsonObject msg:
                    // A response is logged once per content block, each line repeating the same usage: count each message id once.
                    if (msg["id"]?.GetValue<string>() is { } id && seen.Add(id) && msg["usage"] is JsonObject u)
                    {
                        var writes = Long(u["cache_creation_input_tokens"]);
                        var w1h = Long(u["cache_creation"]?["ephemeral_1h_input_tokens"]);
                        var w5m = u["cache_creation"] is null ? writes : Long(u["cache_creation"]?["ephemeral_5m_input_tokens"]);
                        t.Reqs.Add(new Req
                        {
                            Model = Normalize(msg["model"]?.GetValue<string>() ?? "unknown"),
                            In = Long(u["input_tokens"]), Write5m = w5m, Write1h = w1h,
                            Read = Long(u["cache_read_input_tokens"]), Out = Long(u["output_tokens"]),
                            Fast = u["speed"]?.GetValue<string>() == "fast", Time = time, Segment = segment,
                        });
                    }
                    foreach (var block in msg["content"] as JsonArray ?? [])
                    {
                        if (block?["type"]?.GetValue<string>() != "tool_use" || block["id"]?.GetValue<string>() is not { } toolId) continue;
                        var name = block["name"]?.GetValue<string>() ?? "?";
                        var target = Target(name, block["input"] as JsonObject);
                        tools[toolId] = (name, target.Key, target.Detail);
                        if (name == "Skill" && block["input"]?["skill"]?.GetValue<string>() is { } skill && skill.StartsWith("dotnet-kit:"))
                            t.Workflows.Add(skill["dotnet-kit:".Length..]);
                    }
                    break;
                case "user":
                    var content = r["message"]?["content"];
                    if (content is JsonValue v && v.GetValue<string>() is { } text)
                    {
                        foreach (Match m in Regex.Matches(text, "<command-name>/dotnet-kit:([a-z-]+)</command-name>")) t.Workflows.Add(m.Groups[1].Value);
                        break;
                    }
                    foreach (var block in content as JsonArray ?? [])
                    {
                        if (block?["type"]?.GetValue<string>() != "tool_result") continue;
                        var info = tools.GetValueOrDefault(block["tool_use_id"]?.GetValue<string>() ?? "", (Tool: "?", Key: "", Detail: ""));
                        t.Results.Add(new ToolResult(info.Tool, info.Key, info.Detail, ResultTokens(block["content"]), t.Reqs.Count, segment, time));
                    }
                    break;
                case "system":
                    segment++;
                    t.Compactions++;
                    break;
                case "ai-title":
                    t.Title = r["aiTitle"]?.GetValue<string>() ?? t.Title;
                    break;
            }
        }
        // A tool result stays in context, and is re-sent (mostly as cache reads), on every later request until compaction.
        foreach (var result in t.Results)
            result.Carried = result.Tokens * t.Reqs.Skip(result.AfterReq).Count(q => q.Segment == result.Segment);
        return t;
    }

    static long Long(JsonNode? node) => node is JsonValue v && v.TryGetValue<long>(out var n) ? n : 0;

    static string Normalize(string model) => Regex.Replace(Regex.Replace(model, @"\[.*\]$", ""), @"-\d{8}$", "");

    // shortcut: ~4 characters per token, and a flat 1,500 tokens per image; good enough to rank, not to bill.
    static long ResultTokens(JsonNode? content) => content switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s.Length / 4,
        JsonArray a => a.Sum(b => b?["type"]?.GetValue<string>() switch
        {
            "text" => (b["text"]?.GetValue<string>()?.Length ?? 0) / 4,
            "image" => 1500,
            _ => 0,
        }),
        _ => 0,
    };

    static readonly HashSet<string> TwoWordCommands = ["dotnet", "git", "npm", "npx", "gh", "docker", "claude", "dotnet-kit", "unity-kit", "az", "kubectl"];

    static (string Key, string Detail) Target(string tool, JsonObject? input)
    {
        string Str(string field) => input?[field] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        switch (tool)
        {
            case "Read" or "Edit" or "Write" or "NotebookEdit":
                var path = Str("file_path");
                var ext = Path.GetExtension(path);
                return (ext.Length > 0 ? "*" + ext.ToLowerInvariant() : Path.GetFileName(path), path);
            case "Bash" or "PowerShell":
                var command = Str("command").ReplaceLineEndings(" ");
                // Skip leading `cd x &&` so the command that produced the output is what's counted.
                var main = Regex.Split(command, @"\s*(?:&&|;)\s*").FirstOrDefault(p => p.Length > 0 && !p.StartsWith("cd ")) ?? command;
                var words = main.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var first = words.Length > 0 ? Path.GetFileName(words[0].Trim('"', '\'')) : "?";
                var key = first is "for" or "while" ? "(shell loop)" : TwoWordCommands.Contains(first) && words.Length > 1 ? first + " " + words[1] : first;
                return (key, command.Length > 90 ? command[..90] + "..." : command);
            case "Agent" or "Task":
                return (Str("subagent_type") is { Length: > 0 } a ? a : "general-purpose", Str("description"));
            case "Skill":
                return (Str("skill"), Str("skill"));
            case "Grep" or "Glob":
                return ("", Str("pattern"));
            default:
                return ("", "");
        }
    }

    static double Cost(Req q)
    {
        if (!Prices.TryGetValue(q.Model, out var p)) return 0;
        // Haiku 5.5 is priced 5x for prompts over 100K tokens.
        var scale = (q.Fast ? 2 : 1) * (q.Model == "claude-haiku-5-5" && q.Prompt > 100_000 ? 5 : 1);
        return scale * (q.In * p.In + q.Write5m * p.In * 1.25 + q.Write1h * p.In * 2 + q.Read * p.Read + q.Out * p.Out) / 1_000_000;
    }

    static double ReadPrice(string model) => Prices.TryGetValue(model, out var p) ? p.Read : 0;

    // A cache rebuild: a later request in the same stretch of conversation rewrites most of its prompt into the cache.
    static IEnumerable<(Req Req, Req Prev)> Rebuilds(Transcript t)
    {
        for (var i = 1; i < t.Reqs.Count; i++)
        {
            var (q, prev) = (t.Reqs[i], t.Reqs[i - 1]);
            // A rebuild re-writes what the previous request had cached: most of that prefix isn't read back. New content alone isn't one.
            if (q.Segment == prev.Segment && q.Writes >= 10_000 && q.Read * 2 < prev.Prompt) yield return (q, prev);
        }
    }

    static string Render(string root, List<Transcript> all, DateTimeOffset since, string label, int top)
    {
        var o = new StringBuilder();
        var reqs = all.SelectMany(t => t.Reqs.Where(q => q.Time >= since).Select(q => (t, q))).ToList();
        o.AppendLine($"# Claude Code usage: {Path.GetFileName(root)}, {label}");
        if (reqs.Count == 0)
        {
            o.AppendLine("No requests in this period.");
            return o.ToString();
        }
        var total = reqs.Sum(x => Cost(x.q));
        string Pct(double part) => total > 0 ? $"{part / total * 100:0}%" : "-";
        var mains = all.Where(t => t.Agent == "main" && t.Reqs.Any(q => q.Time >= since)).ToList();
        var subs = all.Where(t => t.Agent != "main" && t.Reqs.Any(q => q.Time >= since)).ToList();
        o.AppendLine($"{mains.Select(t => t.Session).Distinct().Count()} sessions, {subs.Count} subagent runs, {reqs.Count:N0} model requests, {Money(total)} at API prices.");
        o.AppendLine("API-price equivalent: a Claude subscription isn't billed per token; use it to compare where usage goes.");
        var unpriced = reqs.Select(x => x.q.Model).Where(m => !Prices.ContainsKey(m)).Distinct().ToList();
        if (unpriced.Count > 0) o.AppendLine($"Unpriced (counted as $0): {string.Join(", ", unpriced)}.");

        o.AppendLine();
        o.AppendLine("## Where it goes");
        var mainCost = reqs.Where(x => x.t.Agent == "main").Sum(x => Cost(x.q));
        o.AppendLine($"- Main sessions: {Money(mainCost)} ({Pct(mainCost)})");
        o.AppendLine($"- Subagents: {Money(total - mainCost)} ({Pct(total - mainCost)})");
        foreach (var g in reqs.GroupBy(x => x.q.Model).OrderByDescending(g => g.Sum(x => Cost(x.q))))
            o.AppendLine($"- {g.Key}: {Money(g.Sum(x => Cost(x.q)))} ({Pct(g.Sum(x => Cost(x.q)))}), {g.Count():N0} requests");

        o.AppendLine();
        o.AppendLine("## Tokens");
        long sIn = reqs.Sum(x => x.q.In), sW = reqs.Sum(x => x.q.Writes), sR = reqs.Sum(x => x.q.Read), sOut = reqs.Sum(x => x.q.Out);
        double cIn = 0, cW = 0, cR = 0, cOut = 0;
        foreach (var (_, q) in reqs)
        {
            if (!Prices.TryGetValue(q.Model, out var p)) continue;
            var k = Cost(q) / Math.Max(1e-12, (q.In * p.In + q.Write5m * p.In * 1.25 + q.Write1h * p.In * 2 + q.Read * p.Read + q.Out * p.Out) / 1_000_000);
            cIn += k * q.In * p.In / 1e6; cW += k * (q.Write5m * 1.25 + q.Write1h * 2) * p.In / 1e6; cR += k * q.Read * p.Read / 1e6; cOut += k * q.Out * p.Out / 1e6;
        }
        o.AppendLine($"- Cache reads: {Tok(sR)} ({Pct(cR)} of cost)");
        o.AppendLine($"- Cache writes: {Tok(sW)} ({Pct(cW)} of cost)");
        o.AppendLine($"- Output (includes thinking): {Tok(sOut)} ({Pct(cOut)} of cost)");
        o.AppendLine($"- Uncached input: {Tok(sIn)} ({Pct(cIn)} of cost)");
        o.AppendLine($"- Cache hit rate: {(double)sR / Math.Max(1, sR + sW + sIn) * 100:0.0}% of prompt tokens");

        o.AppendLine();
        o.AppendLine("## Subagents by type");
        if (subs.Count == 0) o.AppendLine("- None.");
        foreach (var g in subs.GroupBy(t => t.Agent).Select(g => (Agent: g.Key, Runs: g.ToList(), Cost: g.Sum(t => t.Reqs.Where(q => q.Time >= since).Sum(Cost))))
                     .OrderByDescending(g => g.Cost).Take(top))
            o.AppendLine($"- {g.Agent}: {g.Runs.Count} runs, {Money(g.Cost)} ({Pct(g.Cost)}), {Money(g.Cost / g.Runs.Count)}/run, {g.Runs.Average(t => t.Reqs.Count):N0} requests/run, peak context {Tok((long)g.Runs.Average(t => t.Reqs.Max(q => q.Prompt)))} avg");

        o.AppendLine();
        o.AppendLine("## By dotnet-kit workflow (sessions, including their subagents)");
        foreach (var g in all.GroupBy(t => t.Workflows.Count == 0 ? "(no dotnet-kit command)" : string.Join("+", t.Workflows.Order()))
                     .Select(g => (Name: g.Key, Sessions: g.Select(t => t.Session).Distinct().Count(), Cost: g.Sum(t => t.Reqs.Where(q => q.Time >= since).Sum(Cost))))
                     .Where(g => g.Cost > 0).OrderByDescending(g => g.Cost).Take(top))
            o.AppendLine($"- {g.Name}: {g.Sessions} sessions, {Money(g.Cost)} ({Pct(g.Cost)}), {Money(g.Cost / g.Sessions)}/session");

        o.AppendLine();
        o.AppendLine("## Tool results (estimated: ~4 characters per token)");
        o.AppendLine("Returned: tokens the tool put into context. Carried: those tokens times the later requests that re-sent them before a compaction.");
        var results = all.SelectMany(t => t.Results.Where(r => r.Time >= since).Select(r => (t, r))).ToList();
        var carryCost = (Transcript t, ToolResult r) => r.Carried * ReadPrice(t.Reqs.FirstOrDefault()?.Model ?? "") / 1e6;
        foreach (var g in results.GroupBy(x => x.r.Key.Length > 0 ? $"{x.r.Tool} {x.r.Key}" : x.r.Tool)
                     .Select(g => (Name: g.Key, Calls: g.Count(), Returned: g.Sum(x => x.r.Tokens), Carried: g.Sum(x => x.r.Carried), Cost: g.Sum(x => carryCost(x.t, x.r))))
                     .OrderByDescending(g => g.Carried).Take(top))
            o.AppendLine($"- {g.Name}: {g.Calls:N0} calls, returned {Tok(g.Returned)} ({Tok(g.Returned / Math.Max(1, g.Calls))} avg), carried {Tok(g.Carried)} (~{Money(g.Cost)})");
        o.AppendLine();
        o.AppendLine("Largest single results:");
        foreach (var (t, r) in results.OrderByDescending(x => x.r.Carried).Take(top))
            o.AppendLine($"- {r.Tool}{(r.Detail.Length > 0 ? " " + Clip(r.Detail, 70) : "")}: {Tok(r.Tokens)} returned, carried {Tok(r.Carried)} ({(t.Agent == "main" ? "main" : t.Agent)}, {r.Time:yyyy-MM-dd})");

        o.AppendLine();
        o.AppendLine("## Cache rebuilds and compactions");
        var rebuilds = all.SelectMany(t => Rebuilds(t).Where(x => x.Req.Time >= since).Select(x => (t, x.Req, x.Prev))).ToList();
        var writeCost = (Req q) => Prices.TryGetValue(q.Model, out var p) ? (q.Write5m * 1.25 + q.Write1h * 2) * p.In / 1e6 * (q.Fast ? 2 : 1) : 0;
        var idle = rebuilds.Where(x => x.Req.Time - x.Prev.Time > TimeSpan.FromMinutes(x.Req.Write1h > 0 ? 60 : 5)).ToList();
        o.AppendLine($"- Cache rebuilds: {rebuilds.Count} ({Money(rebuilds.Sum(x => writeCost(x.Req)))} in cache writes). After an idle gap longer than the cache lifetime: {idle.Count}; other causes (model or effort change, edited history): {rebuilds.Count - idle.Count}.");
        o.AppendLine($"- Compactions: {all.Where(t => t.Reqs.Any(q => q.Time >= since)).Sum(t => t.Compactions)}.");

        o.AppendLine();
        o.AppendLine("## Most expensive sessions");
        foreach (var g in all.GroupBy(t => t.Session)
                     .Select(g => (Id: g.Key, Main: g.FirstOrDefault(t => t.Agent == "main"), Subs: g.Count(t => t.Agent != "main"), Cost: g.Sum(t => t.Reqs.Where(q => q.Time >= since).Sum(Cost))))
                     .Where(g => g.Cost > 0).OrderByDescending(g => g.Cost).Take(top))
        {
            var main = g.Main;
            var start = main?.Reqs.FirstOrDefault()?.Time ?? DateTimeOffset.MinValue;
            var peak = main?.Reqs.Count > 0 ? main.Reqs.Max(q => q.Prompt) : 0;
            o.AppendLine($"- {start:yyyy-MM-dd} {g.Id[..Math.Min(8, g.Id.Length)]} \"{Clip(main?.Title ?? "untitled", 50)}\": {Money(g.Cost)}, {main?.Reqs.Count ?? 0} requests, {g.Subs} subagents, peak context {Tok(peak)}");
        }
        return o.ToString();
    }

    static string Money(double d) => d >= 100 ? $"${d:N0}" : $"${d:N2}";

    static string Tok(long n) => n >= 1_000_000 ? $"{n / 1e6:0.0}M" : n >= 1_000 ? $"{n / 1e3:0}k" : n.ToString();

    static string Clip(string s, int max) => s.Length > max ? s[..(max - 3)] + "..." : s;
}
