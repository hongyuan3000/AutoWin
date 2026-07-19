# WinAutomator three-minute demo video

The master demonstrates a fully synthetic Northstar invoice exception workflow. It contains no employer data, online accounts, or external vendor information.

Final video: [WinAutomator — Inspectable Windows Automation | OpenAI Build Week](https://youtu.be/V0kLApxTGKQ)

## Final run of show

| Time | Visual | Message |
|---|---|---|
| 0:00–0:03 | WinAutomator title card | Inspectable automation, typed continuity, and human control. |
| 0:03–0:15 | Purchasing Portal interaction while the recorder is active | Record ordinary work and choose what becomes a reusable skill. |
| 0:15–0:35 | Three recorded steps, generated ReflectionScript, and successful validation | The generated behavior is visible and editable before it becomes an EM. |
| 0:35–1:00 | ReflectionScript AI Assist and a valid typed proposal preview | AI proposes; the user validates and decides whether to apply. The proposal is not applied in the video. |
| 1:00–1:35 | Inbox search and `InvoiceCase` result | Hotkey and numeric choices invoke the workflow. Visible UI and clipboard interaction capture the invoice. |
| 1:35–2:05 | Purchasing, receiving, invoice comparison, and `MatchResult` | A recent typed result becomes input to compatible later operations. |
| 2:05–2:30 | Three resolution choices beside the Approval Portal | The $50 discrepancy stops for human judgment. |
| 2:30–2:50 | Approval selection and Case Archive | The selected decision and supporting evidence become a plain-text audit package. |
| 2:50–3:00 | Typed object graph and reusable-operation summary | Skills remain inspectable, sustainable, and evolvable. |

## Narration

**Authoring:** WinAutomator begins with work the user already understands. Here, a purchasing portal lookup is recorded as ordinary mouse and keyboard activity. The recorder turns those actions into a named target and three explicit steps. The generated ReflectionScript is inspectable, editable, and validated before it becomes a reusable extension member.

**AI assistance:** AI follows the same control boundary. WinAutomator supplies the object model and current script context. An AI-generated JSON proposal accepts a typed MatchResult and explains the discrepancy. The proposal is previewed and validated, but it is not executed or installed until the user chooses Apply.

**Capture:** Now the live workflow begins. A hotkey opens Invoice Desk, and numeric choices launch each operation. The Inbox is foregrounded, searched for invoice INV-1042, and the visible invoice number is copied through the Windows clipboard. Capture returns an InvoiceCase. That typed result brings the runner back with only compatible next operations.

**Evidence:** The recent InvoiceCase becomes input to the next skill. WinAutomator foregrounds the purchasing portal and receiving register, enters the purchase-order number, and copies independent evidence. The comparison then reads the invoice total. The result is a typed MatchResult showing a fifty-dollar delivery surcharge.

**Decision:** Automation stops at the judgment boundary. The quantities match, but the invoice is fifty dollars higher than the purchase order. Three compatible choices appear: approve the explained surcharge, request a correction, or escalate. A person reviews the evidence and chooses the resolution.

**Archive:** WinAutomator enters the selected decision in the approval portal, then offers the archive operation. The case archive receives the invoice copy and a plain-text audit note, preserving both the machine-collected evidence and the human decision.

**Close:** Typed results connect reusable skills while scripts remain visible, editable, and under user control.

## Recording notes

- Record at 1920×1080 or crop a 4K desktop to that frame.
- Keep the runner and foreground application visible together during typed continuation pauses.
- Keep the execution overlay inside the captured frame.
- Use the exact built-in Invoice Desk EMs; do not apply the temporary AI proposal.
- Reset the Invoice Desk demo after recording to remove the generated archive package.
- A clean installation places Invoice Desk first. On an existing registry, use the number displayed beside Invoice Desk rather than assuming `1`.
