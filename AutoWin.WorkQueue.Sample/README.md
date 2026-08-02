# AutoWin Work Queue Sample

This small WPF application demonstrates that AutoWin is independently useful without WinAutomator. It references only `AutoWin.dll` and uses AutoWin's object-driven UI as its application shell.

Run it from the repository root:

```powershell
dotnet run --project AutoWin.WorkQueue.Sample\AutoWin.WorkQueue.Sample.csproj
```

## Five-minute walkthrough

1. Expand **Work Queue**, **Current Item**, and **Items**.
2. Use the selection action beside **Current Item** to choose another typed `WorkItem`.
3. Run **Advance** on a work item and observe its state change.
4. Run **Publish Current Item** so a `WorkItem` enters result history.
5. Run **Decide**. Use either **Use Current Item** or the compatible recent result, then choose **Approve** or **Return** for the decision.
6. Run the attached `DescribeQueue` ReflectionScript method.
7. Inspect or edit the host's extension members to see how behavior can evolve without changing `WorkQueue.cs`.

## What it demonstrates

- an ordinary typed domain model with no AutoWin base class;
- one `DynHost` root and object graph;
- display, inline-action, selection, and parameter-source attributes;
- typed producer/consumer result flow;
- an explicit human decision;
- a runtime ReflectionScript extension method;
- reuse of AutoWin WPF display and invocation surfaces.

The sample deliberately does not automate other applications. Windows input, browser, OCR, recording, and hotkeys belong to WinAutomator.
