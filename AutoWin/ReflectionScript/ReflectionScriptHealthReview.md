# ReflectionScript Health Review

Reviewed: 2026-05-11

This review reflects the current ReflectionScript v1 cleanup after removing the old `ReflectionScriptor`, `DynObject`, `ExtenderClass`, `DynField`, `ScriptDynProperty`, extra generated-name metadata, and old multi-part EM identity surfaces. The current system is usable, well covered, and ready for polish work. The main risks are now file size, editor/runtime drift, and keeping EM exchange semantics simple under real use.

## Highest Priority

1. Continue splitting editor responsibilities out of `WinReflectionScriptEditor.xaml.cs`.

`WinReflectionScriptEditor.xaml.cs` is still the largest ReflectionScript file by far. The cleanup passes moved RunResult clipboard formatting, run diagnostic formatting, editor run orchestration, language hint snippets, receptor report formatting, member draft/test-assignment helpers, and policy-line parsing into focused services. The window still contains policy/receptor button workflows, completion orchestration, signature help, type inference glue, save-state handling, and testing hooks. This keeps some small editor changes riskier than they need to be, but the most reusable non-UI pieces are now outside the window.

Suggested extraction order:

- completion orchestration and type-aware hint generation into an editor completion service when there is a concrete hint change to make
- policy and app-launch button workflows into focused helpers if the policy tab grows again
- receptor action workflows into a focused presenter/controller if encounter testing adds more offer actions
- save/open member UI orchestration into focused helpers if the editor keeps growing

2. Keep IntelliSense and runtime behavior aligned.

The editor has independent type inference and completion-path parsing, while the interpreter has its own expression/member resolution. This is useful for responsive hints, but it creates drift risk.

Suggested direction:

- add focused tests whenever a runtime expression feature affects hints
- prefer shared helper methods for path splitting, argument counting, type literal resolution, and indexer inference
- keep `ReflectionScriptCompletionService` as the boundary for completion parsing

## Medium Priority

3. Split interpreter concerns when adding the next runtime feature.

`ReflectionScriptInterpreter.cs` is large because it owns statement execution, expression parsing, member/call resolution, array/indexer handling, arithmetic, local functions, control flow, and budget checks. It has good coverage, so refactoring should be opportunistic rather than broad.

Suggested extraction order:

- expression/token helpers
- indexer get/set helpers
- arithmetic/conversion helpers
- local function invocation helpers

4. Reduce test concentration.

The ReflectionScript tests are strong, but most runtime coverage lives in `ReflectionScriptInterpreterTests.cs` and most resolver coverage lives in `ReflectionScriptMemberResolverTests.cs`.

Suggested direction:

- keep existing tests stable
- add new tests in narrower files by feature area, such as diagnostics, indexing, local functions, and EM creation
- split only when a file is already being edited for nearby tests

5. Keep EM workflow terminology consistent.

Several EM workflows now exist: editable members, stored properties, peer-share, receptor offers, import preview, dependencies, metadata editor, and AI proposal. The underlying model is solid, but naming in UI/services should stay consistent as new flows are added.

Suggested terms:

- "peer-share" for clonable public EM transfer
- "receptor offer" for received EM proposals
- "trial" for running an offer before acceptance
- "stored property" for field-like ReflectionScript properties

## Lower Priority

6. Keep manual and README in sync.

`ReflectionScriptManual.md` is the canonical human/AI contract. The README should stay architectural and point to the manual for syntax. Any syntax/runtime change should update the manual in the same step.

7. Revisit compilation only after runtime and EM exchange behavior settle.

C# conversion or compiled EM support is feasible, but it should wait until dependency metadata, source fingerprints, and EM exchange behavior are stable enough to preserve in a generated manifest.

## Current Strengths

- The old scripting and dynamic-object surfaces are removed.
- EM identity is now root/fork plus script fingerprint; extra generated-name identity rules are gone.
- `ReflectionScriptManual.md` is comprehensive and AI-readable.
- Runtime tests are broad, especially interpreter, resolver, editor inference, completion, run diagnostics, editor run orchestration, EM editor service, and peer-share behavior.
- Foreign-host policy, app-launch policy, receptor offers, stored properties, and RunResult integration have usable foundations.
- The editor's run path is now separated from WPF controls: the window selects text and refreshes views, while `ReflectionScriptEditorRunService` owns setup assignments, script execution, RunResult publication, snapshots, and diagnostic assembly.
- Several editor helper surfaces now have separate homes: language snippets, receptor report formatting, member draft/test assignments, and policy-line parsing.

## Completed Follow-up: Structured Runtime Diagnostics

`ReflectionScriptResult` now carries optional `ErrorKind`, `ErrorCode`, and `ErrorMember` fields. `FromError(...)` auto-classifies existing message prefixes for compatibility, and `ReflectionScriptError.FromResult(...)` prefers structured fields while keeping the old text-based fallback. The first tests cover missing-member results and structured fields preserved through error-location wrapping.

## Completed Follow-up: Named Error Factories

`ReflectionScriptResult` now has named helpers for common runtime failures, including member-not-found, access-denied, member-not-writable, invalid `host.em` calls, indexer errors, argument errors, constructor-not-found, and budget-exceeded errors. `ReflectionScriptResolveResult` carries the same structured fields, and the resolver/runtime hot paths now use stable error codes for internal branching instead of checking `"Member not found:"` message prefixes.

## Completed Follow-up: Runtime Error Category Helpers

Named helpers now also cover conversion, invocation, constructor execution, parse, arithmetic, not-enumerable, and type-not-found failures. Direct runtime paths for casts, invocations, arithmetic, analyzer failures, property/method definition parse errors, and foreach type checks now produce structured diagnostics at creation time instead of relying on later text classification.

## Completed Follow-up: Analyzer Issue Metadata

`ReflectionScriptIssue` now carries optional structured `Kind` and `MemberName` data in addition to its existing `Code` and `Location`. `ReflectionScriptAnalysisResult` exposes the first error issue as raw text/location/kind/code/member fields, and interpreter execution now preserves those fields when reporting analyzer failures. Duplicate-function errors now surface as `Kind=Parse`, `Code=RS_DUPLICATE_FUNCTION`, and `MemberName=<function name>`.

## Completed Follow-up: Member Set Error Code

Setter exceptions now use `Kind=Member`, `Code=RS_MEMBER_SET_ERROR`, and the target member name. This keeps true read-only/not-settable failures under `RS_MEMBER_NOT_WRITABLE`, while runtime setter failures have a separate stable code.

## Completed Follow-up: Parser, EM, And App Diagnostics

Property and method definition parsers now expose structured `ReflectionScriptIssue` results while preserving the old `out string errorMessage` APIs. EM dependency validation now uses stable `Dependency`/`ExtensionMember` codes, EM import preview items expose diagnostic kind/code/member fields, and app launch decisions/results/audit entries expose `AppLaunch` diagnostics for denied or failed starts.

## Completed Follow-up: Final Diagnostic Hardening

Argument diagnostics are now split into `RS_ARGUMENT_COUNT_ERROR`, `RS_OVERLOAD_NOT_FOUND`, and `RS_AMBIGUOUS_OVERLOAD` while keeping `RS_ARGUMENT_ERROR` for general helper misuse. `ReflectionScriptDiagnosticCatalog` centralizes the stable code list for humans, AI, editor tooling, and scripts. Remaining interpreter fallback paths now preserve classified resolve errors, and editor script diagnostics show issue kind/code/member details.

## Recommended Next Implementation Step

Diagnostics are now in good shape. Move back to runtime or EM semantics unless a real diagnostic gap appears during use.
