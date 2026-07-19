# Cross-DLL Result Mediation

AutoWin can act as a runtime mediator between independently loaded assemblies.

## Shared Contract Flow

Use this when producer and consumer DLLs agree on a public contract assembly.

1. `AutoWin.SampleProducerPlugin` returns `AutoWin.SampleContracts.SampleOrder`.
2. AutoWin stores the returned object in `ResultHistoryService` as a `RunResult`.
3. `AutoWin.SampleConsumerPlugin` accepts `SampleOrder`.
4. AutoWin selects the compatible result and passes it to the consumer method.

This keeps strong typing while allowing the producer and consumer assemblies to be loaded at runtime.

## No-Contract Flow

Use this when assemblies do not share a contract.

1. A producer returns a common runtime type such as `string`.
2. The string contains JSON or XML.
3. AutoWin stores the string as a `RunResult`.
4. A consumer accepts `string` and parses the JSON/XML.

This is less type-safe, but it allows useful mediation when only common framework types can be shared.

## Result Identity

Each `RunResult` has a stable `ResultId`. The ID is not meant to replace friendly names or notes, but it gives workflow artifacts a durable identity when results are filtered, copied, or passed between DLLs.
