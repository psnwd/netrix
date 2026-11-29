# Contributing to Netrix

Thanks for taking the time to help. Netrix is a Windows proxy client (WinForms, .NET 10, x64 only) and a fork of
[Netch](https://github.com/NetchX/Netch). It is licensed under the GPLv3; by contributing you agree that your work is
published under the same license.

## Before you start

- Small, focused pull requests are much easier to review than one large change.
- For a new feature or a behaviour change, open an issue first so the approach can be agreed on.
- By taking part you agree to the [Code of Conduct](.github/CODE_OF_CONDUCT.md); report problems privately, not in a
  public thread.
- Security problems do **not** belong in a public issue — see [SECURITY.md](SECURITY.md).

## Build

Windows only. The full build needs the .NET 10 SDK, MSBuild with the C++ toolchain (Redirector and RouteHelper), Go and
Rust for the helpers in `Other/`, and a MinGW `gcc` on `PATH` (aiodns is a cgo shared library).

```powershell
.\build.ps1                          # dev build into .\.build\dev, keeps .build\dev\data
.\build.ps1 -Release                 # release layout into .\.build\release
dotnet build Netrix\Netrix.csproj -c Debug -p:Platform=x64   # app only
dotnet test Tests\Tests.csproj -p:Platform=x64
.\clean.ps1                          # force a full rebuild
```

`build.ps1` skips a component whose output folder already exists; run `.\clean.ps1` when its sources changed. The
runtime expects `bin\` next to `Netrix.exe` and keeps user data in `data\`, `mode\`, `i18n\` and `logging\`.

## Tests

Run `dotnet test Tests\Tests.csproj -p:Platform=x64` before opening a pull request. Add a test when you change a parser,
a setting or a share link; `Tests/ShareLinkTests.cs` and `Tests/ModeSettingTests.cs` show the pattern. Keep tests
deterministic — no sleeps that depend on timing, no network access, no administrator rights.

The native helpers are not covered by that command: build them and say in the pull request how you exercised them.

## Conventions

- Nullable reference types and implicit usings are on. Analyzer and style warnings are errors in the build.
- VSTHRD analyzers are active and `ConfigureAwait.Fody` weaves the awaits: do not write `ConfigureAwait` by hand.
  `async void` is only for event handlers.
- Every user-visible string goes through `i18N.Translate`. Translations live in `Storage/i18n/` and
  `Netrix/Resources/zh-CN`; a missing key falls back to English.
- Keep native dependencies in `Other/` and their patches documented next to the source (see
  `Other/pcap2socks/VENDORED.md`).
- Adding a protocol: create `Netrix/Servers/<Name>/` with the server model, an `IServerUtil` (URI parsing, share link,
  controller factory) and the edit form. `ServerHelper` finds it by reflection, so no registration is needed. Add a
  round-trip test to `Tests/ShareLinkTests.cs`.
- Update `CHANGELOG.md` (under `Unreleased`) for anything a user would notice, and the documents in `.docs/` when you
  change an assumption they record.

## Pull requests

Describe what changes, why, and how you tested it. Mention the mode (Process, TUN, Share, Web) and the Windows version
when the change needs a real tunnel or administrator rights. Do not include unrelated reformatting or generated files.
