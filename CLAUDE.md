# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository. All answers must be in Russian.

## Project state

This is an early scaffold. The repo contains only `.gitignore`, `.gitattributes` and `LICENSE` (MIT). There is no source code, solution or project file, build setup, or test suite yet, so there are no build, lint or test commands to document. Update this file once the first project is added.

The folder name suggests a Lineage 2 High Five server written in C#, but nothing in the repo confirms the language or framework.

## Things to know

- `.gitignore` is the GitHub **C** template (object files, kernel-module artifacts). It has no .NET entries such as `bin/`, `obj/`, `.vs/` or `*.user`. If this becomes a C# project, replace it with the GitHub `VisualStudio` template before the first build, or build output will show up as untracked.
- `.gitattributes` sets `* text=auto`, so files are stored with LF line endings in the repo.
- The GitHub remote is `lineage2-highfive-c--server` and the local folder is `lineage2-highfive-c#-server`. Quote the path in shell commands because of the `#`.
