# Install Copyblock

Check the [Community Licence](LICENSE.md) for eligibility. Use a local assistant or a hosted agent with terms and settings that prevent training on your submission and reuse for other customers.

Open your website project in a coding agent. Use the [full preview bundle](https://github.com/SamPotts1996/Copyblock/releases/download/v0.1.0-preview.5/copyblock-preview-0.1.0-preview.5.zip) for the offline installer or give the agent the GitHub URL below.

## Use a coding agent

1. Extract the preview ZIP. Open `dist/install.html` in a browser. It works offline.
2. Click **Download ZIP**. Attach the ZIP to your agent. If it cannot open attachments, put the ZIP in the workspace outside the public web folder.
3. Enter a path such as `/portfolio` or leave it blank to let the agent choose a page.
4. Pick a visitor puzzle and crawler response. The defaults are **Match the symbol** and **Block (403)**. Choosing **Decoy page** reveals the templates, starting with **Plain notice**.
5. Click **Copy prompt** and paste it into the agent. Review the changes before enabling protection.

**Show my branding first** is optional in Decoy mode. Choose a landing path and approve the exact standalone HTML file your agent will use. Protect the landing page and each deeper page. [See the settings and a worked example](collective.md).

The installer never reads your project. Your coding agent needs access to the project and follows its own data settings. Keep the ZIP out of source control.

## Install from a URL

Paste this instruction into an agent that can open GitHub and edit your project.

```text
Install Copyblock on this website using https://raw.githubusercontent.com/SamPotts1996/Copyblock/v0.1.0-preview.5/agent/start.md
```

Your agent needs access to the instructions and the ZIP. The instructions identify one exact kit, its checksum and a JSON file for each framework. If the agent cannot fetch the kit, attach it yourself using the steps above.

The local docs server offers the same flow under **Local URL**. Use that option only when the agent can reach the same computer.

## Use the terminal

For the shortest route, select **Codex CLI** in the installer and copy the command. Run it from your website’s Git root with the ZIP in the workspace.

If you already extracted the trusted kit into `copyblock-ai/` at the Git root, use one of the commands below. Both pass [the installation instructions](INSTALL.md) to [Codex](https://developers.openai.com/codex/noninteractive/). You need a signed-in Codex CLI with access to the project.

**PowerShell**

```powershell
Get-Content -Raw ./copyblock-ai/INSTALL.md |
  codex exec --sandbox workspace-write "Install from ./copyblock-ai in Observe mode. Do not deploy."
```

**macOS or Linux**

```sh
codex exec --sandbox workspace-write \
  "Install from ./copyblock-ai in Observe mode. Do not deploy." \
  < ./copyblock-ai/INSTALL.md
```

## Check the result

Open the chosen page and look for an Observe decision in the local logs. An ordinary visit should still reach the page. Even in Observe mode, selected routes have cache and method restrictions. A missing local service can return 503.

Test on staging before you switch to Enforce. Check a phone, a direct file link and an unrelated public page. See [rollout and recovery](operations.md) for the expected results.

## Build from source

For the [Linux Host](linux/README.md) alone, run `python3 build.py --linux` with Python 3.10+ and the .NET 10 SDK. The four archives and checksums go to `dist/linux/<version>/`.

You need the .NET 10 SDK, Node 22+ with npm and Python 3.10+. Run these commands from the folder containing `build.py` in your development environment.

```sh
python -m pip install markdown-it-py Pygments
python build.py
```

The build writes a self-contained release folder under `dist/0.1.0-preview.5/`. Open that folder first. The paths below are relative to it, or to the root of an extracted preview. Existing downloads stay untouched.

For the three NuGet packages, npm tarball and local Host alone, use `python build.py --packages`. See [the module guide](MODULES.md) to choose what to install.

| File | Use it for |
| --- | --- |
| `dist/install.html` | Download the kit and copy a prompt or CLI command. |
| `dist/install.md` and `dist/install.json` | Read the versioned instructions and the machine-readable release manifest. |
| `docs/index.html` | Try the symbol check and browse the setup guides offline. |
| `dist/copyblock-preview-*.zip` | Move the complete preview to another machine. |
| `dist/SHA256SUMS.txt` | Check the packaged files against the build’s checksums. |

The Rust adapter ships as source. WordPress runs the plugin in PHP. The full bundle includes the publisher source. Site installations do not need the publisher or a private signing key.
