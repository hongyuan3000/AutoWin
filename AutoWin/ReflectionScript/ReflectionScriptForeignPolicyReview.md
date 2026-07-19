# ReflectionScript Foreign Policy Review

This note records the current v1 access-policy shape for foreign `DynHost` execution. It is intentionally conservative for data/CLR access and explicit for helpers that can mutate host state.

## Current Default Foreign Profile

`ReflectionScriptExecutionRequestFactory.CreateForeignAccessPolicy()` creates the standard profile:

- foreign data and extension-member access require explicit Dyn allow rules unless a member has `PeerAccessibleDynAttribute`
- CLR type/member access requires explicit allow rules and approved assemblies
- the ReflectionScript assembly is approved so structured result/error/helper DTOs can be inspected
- helper access is `ReflectionScriptForeignHelperAccess.Standard`
- foreign execution uses the foreign default budget

`Standard` currently includes:

- `EmInspect`: inspect visible/shareable EM metadata, source, clones, preview, safety, and values
- `ReceptorInspect`: inspect existing receptor offers and preview/safety reports
- `ResultsRead`: inspect the shared RunResult clipboard
- `AppExplain`: check/explain app launch policy and read audit state
- `AppStart`: attempt app start, still gated by an explicit app launch allow rule

`Standard` intentionally excludes:

- `EmWrite`, `EmCreate`, `EmImport`
- `ReceptorReceive`, `ReceptorTrial`, `ReceptorAccept`, `ReceptorManage`
- `ResultsWrite`
- `PolicyInspect`, `PolicyApply`

## EM Exchange Strict Preset

`CreateForeignExtensionMemberExchangeAccessPolicy()` and `host.policy.ApplyForeignEmExchangeStrict()` enable safe EM exchange for foreign hosts:

- requires safe ReflectionScript EM enforcement
- allows `EmInspect` and `EmImport`
- allows receptor inspect/receive/trial/accept
- does not allow app launch
- does not allow EM creation/write helpers outside import
- does not allow receptor management cleanup/pass/reject
- does not allow RunResult writes
- does not allow policy inspection/application after the preset is applied

This is the right default preset for host-to-host EM encounters where the receiver may preview, trial, and accept script-backed EMs, but should not hand the foreign host broad mutation authority.

## Keep For V1

- Keep local hosts unlimited by policy unless the caller explicitly attaches restrictions.
- Keep app launching as two gates: helper access plus app allow rule. `AppStart` in Standard is acceptable only because no app can start without a matching app rule.
- Keep PeerShare separate from read/write/execute. Sharing source code is a distinct decision.
- Keep import restricted to ReflectionScript-backed EMs so safety analysis can reason about code.
- Keep generated/member identity names policy-neutral. Identity affects resolution and grafting, not permission by itself.

## Deferred

- per-host grant dictionaries keyed by host id
- cryptographic enforcement for script secrecy or usage limits
- app-category policies beyond explicit app path/name and argument rules
- code-hash source identity generation
- automatic C# compilation policy

## Open Review Points

- Whether `AppStart` should remain in `Standard` or move to a separate preset if user testing shows the two-gate model is still too permissive.
- Whether `PolicyInspect` should be allowed for foreign hosts in a read-only way. It is currently denied by default to avoid leaking server policy details.
- Whether a future encounter preset should allow `ReceptorManage` for rejecting/removing offers. Current strict exchange leaves cleanup to the local host/user.
