# Contract: LLM Port (internal)

The single interface through which Winnow calls any LLM (Principle III). Feature code
depends only on this. Adapters live in `Winnow.Infrastructure` and must pass the shared
adapter contract test suite (research R13).

## Shape (conceptual; C# signatures finalised during implementation)

```text
ILlmClient
  CompleteStructured<T>(LlmRequest request, CancellationToken ct) -> LlmResult<T>

LlmRequest
  Task: string                 # "gist" | "section-summary"; resolves provider + model from config
  SystemPrompt: string
  UserContent: string
  OutputSchema: JSON Schema    # e.g. gist-output.schema.json
  MaxOutputTokens: int?

LlmResult<T>
  Value: T?                    # parsed and schema-valid, or null on failure
  Call: LlmCallRecord          # always present (data-model.md)
  Error: LlmError?             # Unavailable | InvalidOutput | ContextTooLong | Cancelled
```

## Behavioural rules every adapter must satisfy

1. Resolves provider and model from the task configuration. Callers never name a
   provider or model.
2. Returns `LlmCallRecord` for every attempt, including failures: provider, model,
   latency and outcome. Token counts only when the provider returns them.
3. Sets `ReportedCost` only when the response contains a cost value (body or header).
   Never computes one.
4. Validates output against `OutputSchema`. On failure, makes **one** repair attempt
   (re-asks with the validation error). If that also fails, returns `InvalidOutput`.
5. Maps transport errors, 5xx, 429 and timeouts to `Unavailable` (retryable). Maps
   context-length errors to `ContextTooLong`, so the caller can re-section.
6. Never logs prompts, content or API keys at Information level or above.
7. Honours cancellation promptly.

## Provided adapters (spec 1)

| Type | Covers |
|---|---|
| `openai-compatible` | OpenAI, Azure model inference / Microsoft Foundry (OpenAI v1 endpoint), LiteLLM, OpenRouter, Ollama, vLLM, other gateways |
| `anthropic` | Anthropic Messages API, including Claude on Microsoft Foundry |
