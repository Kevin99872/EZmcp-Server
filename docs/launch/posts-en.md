# EZmcp-Server v1.0.0 launch posts (English)

## Reddit r/LocalLLaMA

Title

```text
I made an open-source GUI/TUI for local LLM setup: MCP config, models that fit your VRAM, launch commands. Windows-tested only, looking for testers
```

Body

```text
Setting up a local LLM involves a lot of small chores: hand-editing JSON to add an MCP server, guessing whether a quant will fit in VRAM, and looking up launch flags again because every framework names them differently.

I built EZmcp-Server to put those in one place. It has a desktop app (Avalonia) and a terminal UI on the same core, written in C#, Apache-2.0. This is the first public version, so I would rather be clear about what is and isn't proven.

**What it does**

- Writes MCP servers into Claude Desktop, Cursor or a project `.mcp.json`. It merges with what's there, backs up the file first, and has a dry run.
- Recommends an ollama model for your GPU. The rule is simple: estimated size plus 20% has to fit in 90% of VRAM. The built-in list is short (Qwen2.5, Llama 3.1/3.2, Gemma 2), but you can set any tag yourself.
- Searches Hugging Face and lists each build with its size and whether it fits. Your search words and filters go to huggingface.co.
- Lists options per framework and generates a launch command to copy. It doesn't run it for you. Covers ollama, llama.cpp, vLLM, SGLang, LM Studio, KoboldCpp, Strata, mlx-lm, mtplx and oMLX.
- Finds the agent tools you have installed (OpenCode, Codex, Qwen Code, Mistral Vibe, Goose, Cline, Kilo Code, Pi, Hermes Agent, Aider) and points them at your local model in one step, with a preview and a backup.
- Can install missing frameworks and tools. You see the script first, and nothing is pre-selected.
- Can build a client package so other people can use your model through a gateway that checks a key. It defaults to this machine only.

**What isn't proven yet**

- The Windows, macOS and Linux packages pass automated install and launch tests, but I've only used it with a real model on Windows, with NVIDIA and Intel integrated graphics. AMD is untested.
- The install scripts passed syntax checks and simulated runs, not real installs.
- Launch flags come from each project's docs or source as of December 2026. I haven't run the generated commands against the frameworks.
- I launched all 10 agent tools against ollama on Windows and they answered. Other frameworks are untested, and Hermes was only tested with a simulated 64K context.
- LAN and public access for the gateway are untested, and LAN traffic is plain HTTP.
- None of the packages are code-signed, so Windows and macOS will warn you.
- The automated tests cover installing, opening and the main commands, not frameworks or GPUs.

**Try it**

Download: https://github.com/Kevin99872/EZmcp-Server/releases/latest

To see what it would write without changing your MCP config:

    ezmcp quick --dry-run

Repo: https://github.com/Kevin99872/EZmcp-Server

Screenshots and guide: https://kevin99872.github.io/EZmcp-Server/

If you try it on macOS, Linux or AMD, please tell me what happened here or in a GitHub issue. Failures are just as useful. I'd also like to hear about any flag that is wrong for your framework, or if the VRAM rule is off for how you run models.
```

## Show HN

Title (submit with the URL https://github.com/Kevin99872/EZmcp-Server)

```text
Show HN: EZmcp-Server – Set up local LLMs and MCP without hand-editing JSON
```

First comment

```text
Getting a local LLM working with MCP tools usually means editing a JSON config by hand, guessing which model fits in GPU memory, and looking up launch flags that differ for every framework. I built EZmcp-Server to handle those steps in one place.

It is a desktop app (Avalonia) and a terminal UI (Spectre.Console) over a shared C# core, licensed Apache-2.0. It can:

- merge MCP server entries into Claude Desktop, Cursor or .mcp.json config, with a backup and a dry run

- recommend an ollama model from your video memory, and show whether Hugging Face builds fit (searches go to huggingface.co)

- list options for ten frameworks, including ollama, llama.cpp, vLLM and SGLang, and generate a launch command that you copy and run yourself

- detect ten agent tools, including OpenCode, Codex, Goose and Cline, and point them at the local model

- install missing components from a script you read and confirm first

This is a first release and parts of it are unproven. The packages pass automated install and launch tests on Windows, macOS and Linux, but I have only used it with a real model on Windows. The install scripts have been through syntax checks and simulated runs, not real installs. The launch flags come from each framework's docs or source, and I have not run the generated commands against them. There is also a key-checking gateway for sharing a model with other people, but I have only tested it locally, not over a LAN or the internet.

Packages for Windows, macOS and Linux are on the releases page. They are not code-signed:

  https://github.com/Kevin99872/EZmcp-Server/releases/latest

This previews the MCP config changes without writing them:

  ezmcp quick --dry-run

Screenshots and a guide: https://kevin99872.github.io/EZmcp-Server/

If you try it, I'd like to know how it goes, especially on macOS, Linux or AMD GPUs, where I have no results at all.
```

## X

```text
Local LLM setup: hand-edited MCP JSON, guessing what fits your GPU, new flags per framework.

EZmcp-Server is an open-source desktop/terminal tool for this. v1.0.0 runs on Windows, macOS and Linux.

Try it and report macOS/Linux/AMD results:
https://github.com/Kevin99872/EZmcp-Server
```

## LinkedIn

```text
Running an LLM on your own machine often gets stuck on setup: hand-editing JSON to connect MCP servers, working out which model fits your GPU, and learning different launch flags for each framework.

I have released EZmcp-Server v1.0.0, an open-source tool that brings those steps together. It has a desktop app and a terminal interface, in English and Traditional Chinese.

What it does:

• Checks your framework, model and model server, and tells you the next step
• Writes MCP servers to your client config, with a backup and a preview mode
• Recommends an ollama model based on your video memory
• Shows the size of Hugging Face model builds and whether they fit
• Generates a launch command for the framework you choose
• Connects ten agent tools, including OpenCode, Codex and Cline, to your local model in one step

This is a first public release, and some of it still needs proving. The Windows, macOS and Linux packages pass automated install and launch tests, but it has only been used with a real model on Windows. The install scripts have not been verified by a real install, the generated launch commands have not been run against each framework, and sharing a model over a local network or the internet is untested.

That is where help would matter most. If you have a macOS or Linux machine, or an AMD GPU, please try it and report what works and what doesn't in a GitHub issue.

Download: https://github.com/Kevin99872/EZmcp-Server/releases/latest
Source code (Apache-2.0): https://github.com/Kevin99872/EZmcp-Server
Guide and screenshots: https://kevin99872.github.io/EZmcp-Server/
```

## YouTube

Title

```text
Set up local LLMs and MCP without hand-editing JSON | EZmcp-Server v1.0.0 demo
```

Description

```text
Hand-editing MCP config, guessing which model fits your GPU, looking up launch flags for every framework: EZmcp-Server is an open-source tool that puts those steps in one place. It has a desktop app and a terminal interface, in English and Traditional Chinese. This video demonstrates the first public release, v1.0.0.

Chapters
0:00 Why this exists
0:10 Getting-started checklist
0:20 Models that fit your GPU
0:30 Model hub
0:44 MCP and agent config
1:03 Share with others
1:13 Terminal version and how to get it

What it does
• Checks your framework, model and model server, and tells you the next step
• Writes MCP servers to Claude Desktop, Cursor or .mcp.json, with a backup and a dry run
• Recommends an ollama model that fits your video memory
• Searches Hugging Face and shows build sizes and whether they fit
• Generates a launch command for you to copy and run
• Connects 10 agent tools (OpenCode, Codex, Qwen Code, Goose, Cline and more) to your local model in one step

Download (Windows, macOS, Linux)
https://github.com/Kevin99872/EZmcp-Server/releases/latest

Current limitations
• Packages pass automated install and launch tests on Windows, macOS and Linux; use with a real model is only tested on Windows
• The packages are not code-signed, so expect a warning on first launch
• Install scripts have not been verified by a real install, and launch commands have not been run against each framework
• LAN and public access for the deploy feature are untested

Source code (Apache-2.0): https://github.com/Kevin99872/EZmcp-Server
Guide: https://kevin99872.github.io/EZmcp-Server/

Try it and report how it goes. Results from macOS, Linux and AMD GPUs are especially useful, whether it worked or not: please open a GitHub issue.
```

Tags

```text
EZmcp-Server,local LLM,MCP,MCP server,Model Context Protocol,ollama,llama.cpp,vLLM,SGLang,LM Studio,KoboldCpp,Hugging Face,GGUF,VRAM,open source,Avalonia,.NET,Windows
```
