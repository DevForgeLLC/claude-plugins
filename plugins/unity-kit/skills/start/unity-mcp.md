# Set up the Unity CLI and Unity MCP

Walk the user through this one step at a time: say what the step does in a line, run what you can yourself, check it worked, then go on. Commands run from the repo root. `<project>` is the absolute path of the Unity project folder.

## Which does what

| | What it is | Use it for |
| --- | --- | --- |
| **Unity CLI** (`unity`) | Unity's free command-line tool. Manages editors and projects, and drives an open Editor with `unity command`. | Setup and checks; one-off Editor commands from the shell |
| **Pipeline package** (`com.unity.pipeline`) | Runs inside the project's Editor and accepts the CLI's commands. | Required by both `unity command` and the MCP server |
| **Unity MCP** (`unity mcp`) | An MCP server built into the CLI. Gives Claude typed tools for the open Editor: Console, scenes, prefabs, components, Play Mode, screenshots. | Seeing and changing the open Editor |
| **unity-kit** (`unity-kit compile`, `test`) | Runs a headless Unity while the Editor is closed. While it's open, compiles and runs EditMode tests in it through the CLI and Pipeline. | The compile gate |

- The MCP server needs the CLI, so install both. Unity says direct CLI commands are faster and use fewer tokens; MCP adds typed tools with per-tool approval.
- Don't set up the older MCP server in the AI Assistant package (`com.unity.ai.assistant`). Unity deprecated it in favor of the CLI: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli
- Needs Unity 6 (6000.0) or later. On an older project, say so and skip this setup; the compile gate still works. Never upgrade the project for this.

## 1. Install the CLI
Skip if `unityCli` in `unity-kit status` has a version. Otherwise ask, then have the user run:

- Windows: `winget install Unity.CLI`
- macOS: `brew install --cask unity-cli`
- Linux: `curl -fsSL https://unity.com/install.sh | UNITY_CLI_SKIP_SETUP=1 bash` (the variable stops the script from adding plugins and skills to AI tools on its own)

The new command isn't on the PATH of anything already running. Tell the user to close Claude Code and its terminal (or VS Code) completely, reopen the repo, and run `/unity-kit:start` again; it resumes here. Check: `unity --version`.

## 2. Add the Pipeline package to the project
Skip if `hasPipeline` is true. This adds `com.unity.pipeline` to `Packages/manifest.json`, so ask first. Then:

`unity pipeline install --project-path "<project>" --no-skill`

If it reports a sign-in problem, the user runs `unity auth login` (it opens a browser). Setup needs no Unity AI subscription.

## 3. Open the project in Unity
Tell the user: "Open the project from Unity Hub and wait until the import finishes. If Unity offers Safe Mode, there are compile errors to fix first." Then run:

`unity status --project-path "<project>" --until-ready --timeout 300`

It prints the project with state `ready`. If it times out, see Troubleshooting.

## 4. Register the MCP server with Claude Code
Skip if `mcpRegistered` is true. Otherwise:

`claude mcp add --scope local --transport stdio unity-editor-mcp -- unity mcp --tool-groups --project-path "<project>"`

- `--scope local` keeps it to this repo, for this user. Teammates run this setup on their own machines.
- `--tool-groups` gives about 45 grouped tools instead of 200+, which saves context.
- `unity mcp configure claude` is not a substitute: there `claude` means Claude **Desktop**. (`claude-code` is this app, but it registers for every repo.)

**Moving from the old server?** Run `claude mcp list`. If an entry runs `.unity/relay/...`, that's Unity's deprecated server: with the user's OK, remove it with `claude mcp remove <name>`. Leave the `com.unity.ai.assistant` package alone; its other features may be in use.

**`CLAUDE.md` from an older kit?** If it doesn't mention `unity-editor-mcp`, show the user the lines about the Unity MCP and `unity-kit compile` from `${CLAUDE_PLUGIN_ROOT}/templates/<mode>/CLAUDE.md` and, with their OK, update those lines. Change nothing else.

## 5. Connect and prove it
1. Keep Unity open. The user restarts Claude Code in this repo, then runs `/mcp`: `unity-editor-mcp` should say connected.
2. Prove it with a read-only call: use the MCP `console` tool to read the Console, and tell the user what it shows. "Connected" alone isn't proof; the server also connects with no Editor open, offering only a `unity-cli-status` tool.
3. Record the setup in the wiki's `environment/` if there is a wiki.

Tell the user once: these tools can change scenes and assets, and the `script` tools can run any C# in the Editor. Read each approval, and commit before large changes.

**Optional:** Unity's own plugin adds game-development skills: `claude plugin install unity@claude-plugins-official --scope local`. Offer it; don't install it unasked.

## Troubleshooting
| Symptom | Fix |
| --- | --- |
| `unity` not found after installing | Restart Claude Code and its terminal or VS Code, not only the session. |
| `/mcp` shows it failed | Run `claude mcp get unity-editor-mcp`; check the path, remove it with `claude mcp remove unity-editor-mcp --scope local`, and repeat step 4. |
| Only `unity-cli-status` is offered | No Editor was reachable. Open this project in Unity, run step 3's command, then reconnect from `/mcp` or restart Claude Code. |
| `unity status` lists nothing | Run `unity pipeline editors`: it shows whether the package is installed, the server is reachable, and Unity is in Safe Mode. |
| Tools hang | Look at Unity: a dialog (such as unsaved scenes) may be waiting for the user. |
| Anything else | `unity doctor` |
