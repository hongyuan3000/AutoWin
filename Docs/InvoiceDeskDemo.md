# Northstar Invoice Exception Desk Demo

Northstar is a self-contained, synthetic professional-office environment for demonstrating WinAutomator. It contains no employer data, real vendors, online accounts, or external services.

## Start the environment

1. Start WinAutomator. New installations place **Invoice Desk** first; existing registries retain their current order and receive Invoice Desk without changing other Automators.
2. Press `F8`, select **Invoice Desk**, and run **Launch six demo tools**. The method is an editable ReflectionScript EM.
3. Six independent windows open in a centered cascade: Inbox, Invoice Viewer, Purchasing Portal, Receiving Register, Approval Portal, and Case Archive. Their logical size stays bounded on large displays, while the cascade remains usable on a 1080p notebook.
4. Pressing `F9` while the pointer is over any Northstar window opens the compatible Invoice Desk host because the Automator has a partial-title `Northstar` context.

The default global hotkeys are `F8` for the Automator holder and `F9` for the context-aware runner. They remain configurable in Settings.

## Run the typed workflow

1. **Launch six demo tools** returns an `InvoiceDemoSession`. The runner automatically reappears with **Capture invoice from Inbox** as the one compatible next operation.
2. Capture foregrounds the Inbox, types `INV-1042` into its search box, clicks **Find messages**, selects the displayed invoice number, and copies it through the Windows clipboard. It returns an `InvoiceCase`.
3. The runner automatically offers **Find purchase order and receipt**. That EM foregrounds the Purchasing Portal and Receiving Register in turn, visibly types and clicks their searches, and copies the displayed PO total and received quantity through the clipboard. It returns `InvoiceEvidence`.
4. The runner offers **Compare invoice to evidence**. The EM foregrounds the Invoice Viewer, copies the invoice total, compares the collected values, and foregrounds the Approval Portal with the $50 exception.
5. The runner presents three compatible human choices: **Approve delivery surcharge**, **Request vendor correction**, and **Escalate exception**. A person must choose one; the demo never automatically approves the discrepancy. The selected EM visibly clicks the corresponding Approval Portal button.
6. The runner offers **Archive resolution package**. The Case Archive receives the invoice copy and a plain-text audit note, and then the runner closes because the typed workflow has no next operation.

Each result type narrows the operations offered for the next stage. Invoice Desk's **Continue With Typed Results** option automatically selects the new result, restores the runner, and filters the next choices. Other Automators keep the original close-after-run behavior unless this option is enabled.

## Execution overlay

The overlay is separate from all six simulated applications, stays on top without taking keyboard focus, and shows the current EM name. ReflectionScript can add or replace its progress message:

```text
{AutoWin.AW}.ShowOverlayMessage("Searching the purchasing portal...", -1)
```

`-1` keeps the message until the next message. A non-negative duration hides that message after the specified milliseconds. `AW.HideOverlayMessage()` hides it immediately. The simulated applications keep only their own local search/result status; WinAutomator narration is not written into their status bars.

## Demonstrate user-authored skills

The Northstar windows are ordinary WPF targets suitable for WinAutomator's manual and automatic recorder.

- Record a short Purchasing Portal interaction, inspect the generated ReflectionScript on the Script tab, edit its selector or timing, validate it, test it, and use **Add as EM** on Invoice Desk.
- Open Invoice Desk EMs in the ReflectionScript editor. **AI assistance** builds a prompt containing the current object model, EM context, and optional manual excerpt. Paste an AI-produced structured proposal into the proposal editor, preview and validate it, edit if needed, and explicitly apply it. AI proposals are drafts and do not execute merely because they were generated.

## Reset and recover

Run **Reset demo data** to recreate the original fictional invoice, purchase-order data, and receipt and to remove previous demo archive output. If built-in demo scripts were edited or removed unintentionally, enable edit mode and choose **Install/Update Invoice Desk Demo**. This explicit command replaces only the known Invoice Desk demo EM names; it does not alter other Automators or unrelated EMs.

The demo workspace is `%AppData%\WinAutomator\Demo\NorthstarInvoiceDesk`.

Closing the main WinAutomator executor closes all six Northstar windows and the execution overlay.
