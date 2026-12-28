# P&ID Navigator – offline AutoCAD line and equipment tag search

[简体中文 / Detailed documentation](README.md)

PidNavigator is a non-modal AutoCAD plugin for locating pipe numbers, equipment tags and instrument tags in piping and instrumentation diagrams (P&ID). It indexes drawing text and supported direct attributes, filters tags as you type and pans the viewport to the selected occurrence without changing the current zoom scale.

## Input, output and compatibility

| Item | Details |
| --- | --- |
| Input | Text, MText and supported direct block attributes in the current DWG model space |
| Output | In-memory tag list with type, identifier, occurrence count and navigation |
| Supported host | AutoCAD 2021 (R24.0), .NET Framework 4.8 / x64 |
| Dependencies | Runs offline; no AI, OCR, database or server |
| Scope | V0.1; manual rescan after editing, no multi-drawing database or flow connectivity tracing |

Other AutoCAD versions require recompilation against the corresponding product assemblies and adjustment of the package version range; they are not claimed to be compatible.

## Quick start

Build with the actual AutoCAD 2021 install path, then use the included installation script:

```bat
dotnet build PidNavigator.sln -c Release -p:AutoCadInstallDir="D:\AutoCAD 2021"
install.cmd
```

Open a DWG, run PIDNAV, enter part of a tag such as PL-10, and double-click a matching row. Use previous/next occurrence buttons to cycle repeated identifiers. The non-modal panel remains available while editing; click Rescan to rebuild its index after changes.

## Frequently asked questions

**How can I find a pipe number on a crowded AutoCAD P&ID without zooming in and out?** Open the PIDNAV panel, filter the pipe number and double-click it. The plugin pans the drawing while preserving the viewport zoom.

**Can it handle repeated tags?** Yes, it stores occurrences and provides previous/next navigation.

**Can I search scanned P&ID PDFs or find every pipe connection?** No. The current version does not use OCR, scan paper space or recursively inspect nested block content, and does not reconstruct connectivity. Text and tag format rules are configurable in config/pid_extraction.json and config/tag_rules.json.

**Can I automatically compare my DWG tags with a Navisworks model?** Use [NavisCAD (PipeModelChecker)](https://github.com/zhou-air/naviscad) for that separate workflow. Some normalization and pipe-tag logic is shared, but PidNavigator does not export an Excel comparison report.

The Chinese README also documents offline assertion tests, headless drawing tests, troubleshooting and the separate visible-host UI acceptance checklist; these are not a guarantee of compatibility with every project.
