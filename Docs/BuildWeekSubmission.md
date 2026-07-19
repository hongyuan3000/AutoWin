# OpenAI Build Week Submission Draft

This document is working copy for the Devpost form. Replace bracketed links and verify the final rules before submission.

## Project identity

**Title:** WinAutomator

**Tagline:** Inspectable Windows automation that turns recorded or AI-proposed operations into typed, reusable skills while keeping the user in control.

**Repository:** `https://github.com/hongyuan3000/AutoWin`

**Demo video:** `[Unlisted YouTube URL after upload]`

## Short description

WinAutomator records or accepts AI-proposed Windows operations, represents them as visible ReflectionScript extension methods on a typed object graph, and lets users invoke context-aware workflows with only a few keys. Typed results connect reliable steps while preserving human judgment at important boundaries.

## Full description

Professional office workflows rarely live in one application. A person may search an inbox, inspect an invoice, retrieve a purchase order, verify receiving data, make a judgment, enter a decision, and preserve an audit record across several independent tools. Traditional macros are often fragile and opaque, while fully autonomous agents may hide the exact steps or cross a decision boundary without sufficient domain knowledge.

WinAutomator takes a different approach. A user can record ordinary mouse and keyboard work manually or automatically, inspect the generated ReflectionScript, edit selectors and timing, validate it, and explicitly publish it as a reusable extension method. An AI assistant can propose the same kind of typed operation, but the proposal is previewed and validated before the user decides whether to apply it.

At runtime, F8 opens an Automator and F9 selects context-compatible operations. Numeric or letter shortcuts make frequent work available in two to four keys. Returned objects enter typed result history, allowing compatible later skills to use recent evidence and causing the runner to offer only appropriate next operations. Multiple compatible choices remain visible when human judgment is required.

The included Northstar Invoice Desk is a synthetic six-application environment. It searches an inbox for invoice INV-1042, retrieves purchase-order and receiving evidence through visible window, input, and clipboard operations, detects a $50 delivery surcharge, pauses for a human resolution, enters the selected decision, and produces an audit package. No employer data or external accounts are used.

## Problem

- Repeated multi-application work is expensive and error-prone.
- The correct next action often depends on a professional's judgment, not merely a rule.
- Conventional recorded macros are difficult for people and AI to understand or evolve.
- End-to-end autonomous automation can obscure what will happen and who approved it.

## Solution

- Make recorded operations visible as editable scripts.
- Organize data and behavior as a typed, inspectable object graph.
- Let AI propose operations through the same contract used by human authors.
- Validate before installation and require explicit application of AI proposals.
- Carry typed results between independent skills.
- Pause at judgment boundaries and let the person choose a compatible branch.
- Show active operations and progress through a non-activating overlay.

## Technical implementation

AutoWin is a C#/.NET 8 WPF runtime centered on `DynHost`, dynamic properties/methods, ReflectionScript, centralized invocation, result history, and object-driven displayers. WinAutomator adds global hotkeys, Automator/window-context matching, manual and automatic recording, script generation/validation, native Windows input and clipboard operations, file and workspace automation, Windows OCR, and Chromium DevTools Protocol automation.

Each Automator is a `DynHost` whose ReflectionScript EMs have parameters, return types, documentation, dependencies, and policy metadata. `InvocationService` executes the selected method and publishes its result. Typed-result continuation binds the returned object to compatible later operations and restores a filtered method runner. The Northstar workflow is composed from this general mechanism rather than a fixed wizard.

## Use of Codex and GPT-5.6

The project used Codex with GPT-5.6 Sol as a development collaborator during Build Week. Codex helped inspect the existing AutoWin/WinAutomator architecture, implement and test the hotkey and runner flow, build the synthetic Northstar environment, add typed continuation and execution visibility, diagnose UI timing and dispatcher behavior, produce the three-minute demonstration, and prepare the public documentation and release boundary.

The product also demonstrates an AI authoring boundary: WinAutomator creates a structured prompt from the current object/EM context; an AI-generated proposal can be pasted, previewed, validated, and edited; only an explicit user action installs it. No proposal is silently executed.

## Build Week boundary record

AutoWin and early WinAutomator capabilities existed before the challenge. The submission should claim the substantial work performed from the July 13 challenge opening through the deadline, not the entire earlier codebase.

| Build Week work | Evidence to include before submission |
|---|---|
| Reliable configurable bare F8/F9 global hotkeys, single-instance behavior, holder minimization, and runner activation | Commit `180c8ea` and related tests/documentation |
| Typed result continuation that restores a filtered runner | Final qualifying commit and behavior tests |
| Non-activating execution overlay and script-controlled progress messages | Final qualifying commit and demo footage |
| Synthetic Northstar six-window invoice environment and human decision branch | Final qualifying commit, `Docs/InvoiceDeskDemo.md`, and demo footage |
| Recorder/AI authoring portion of the Build Week demonstration | Final qualifying commit and demo footage |
| Build Week video, public documentation, and safe core-only release boundary | Final documentation/release commit |

Before submission, replace “final qualifying commit” with commit hashes and confirm that every claimed change was completed during the eligibility period.

## Three-minute demonstration

1. Record a portal operation and inspect/edit the generated script.
2. Import and validate an AI-generated typed operation without applying it.
3. Invoke Invoice Desk and capture the invoice.
4. Reuse the typed case to retrieve purchase-order and receiving evidence.
5. Compare values and expose the $50 discrepancy.
6. Let the human choose approve, correct, or escalate.
7. Enter the decision and archive an audit note.
8. Close on the typed object graph and reusable skills.

See [BuildWeekVideo.md](BuildWeekVideo.md) for the exact narration and timing.

## Setup instructions for judges

Suggested short form (under 500 characters):

> Requires Windows 10 1809+ and .NET 8 SDK. Clone the repository, run `dotnet build WinAutomator\WinAutomator.csproj`, then `dotnet run --project WinAutomator\WinAutomator.csproj`. Press F8, select Invoice Desk, and run Launch six demo tools. The complete demo does not require online accounts. Windows built-in OCR requires launching the included MSIX package project from Visual Studio.

## Judging criteria mapping

### Technical implementation

- General typed object/member runtime rather than a demo-specific wizard.
- Manual and automatic capture with generated, validated ReflectionScript.
- Native Windows, clipboard, file, OCR, and Chromium automation surfaces.
- Typed result binding, context matching, interruption, and overlay services.

### Design and user experience

- Bare hotkeys plus short visible selection keys.
- Relevant application foregrounded within a notebook-sized cascading workspace.
- Active operation and progress remain visible without stealing focus.
- Compatible next choices reappear automatically.

### Potential impact

- Targets repeated professional workflows across many disconnected tools.
- Preserves domain experts' judgment while automating mechanical transfer and entry.
- Makes learned skills inspectable and evolvable by both people and AI.

### Idea quality

- Treats automation as durable typed behavior on an object graph.
- Uses AI as a proposal author inside an explicit human validation boundary.
- Connects small reliable skills through returned types instead of hiding an autonomous plan.

## Known limitations

- Windows-only and currently distributed as source.
- Pre-1.0 APIs and serialized formats may change.
- Built-in Windows OCR requires MSIX package identity and an installed OCR language.
- Native UI automation still depends on applications exposing stable windows, controls, coordinates, images, or text.
- AI proposal generation currently uses a copy/paste review workflow rather than silently calling and trusting a hosted model.

## Submission checklist

- [ ] Replace repository and video placeholders.
- [x] Add the chosen open-source license (MIT, Hongyuan Li).
- [ ] Verify final eligible-period commit hashes.
- [ ] Confirm the public repository contains no employer data, credentials, personal recordings, or excluded experiments.
- [ ] Clone the public repository into a clean folder and build it.
- [ ] Verify the unlisted YouTube video in a signed-out/private browser at 1080p.
- [ ] Copy the final description and links into Devpost.
- [ ] Submit before July 21 and retain a copy of the submitted text.
