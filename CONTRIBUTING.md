# Contributing

AutoWin and WinAutomator are pre-1.0 projects. Focused bug reports, documentation corrections, tests, and small behavior-preserving improvements are welcome after the public repository opens.

## Before contributing

- Do not include employer data, private recordings, credentials, access tokens, browser profiles, certificates, or package signing keys.
- Discuss broad changes to the `DynHost`, invocation, serialization, or ReflectionScript contracts before implementation.
- Keep WinAutomator operations visible and user-directed; do not remove validation or explicit human decision boundaries merely to shorten a workflow.
- Keep unrelated applications and experiments outside the public repository.

## Build

```powershell
dotnet build AutoWin\AutoWin.csproj
dotnet build WinAutomator\WinAutomator.csproj
```

The MSIX wrapper requires the Visual Studio components listed in `.vsconfig` and a development signing certificate.

## Pull requests

- Explain the user-visible problem and the chosen behavior.
- Include proportionate tests or reproducible verification steps.
- Update the relevant manual or architecture section when a public workflow or contract changes.
- Keep changes narrowly scoped and avoid generated build output.

By submitting a contribution, you agree that it may be distributed under the repository's license.
