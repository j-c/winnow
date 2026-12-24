using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Json.Schema;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Llm;

/// <summary>
/// The shared part of every provider adapter (contracts/llm-port.md): turns a request into a chat call on an
/// <see cref="IChatClient"/>, validates the answer against the schema, makes one repair attempt, maps failures to
/// <see cref="LlmErrorKind"/> and records the call. Provider adapters only supply the chat client.
/// </summary>
public abstract partial class StructuredLlmClient(
    ILlmCallRecorder recorder,
    IIdGenerator ids,
    TimeProvider time,
    ILogger logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected abstract IChatClient ChatClient { get; }

    protected async Task<LlmResult<T>> CompleteAsync<T>(
        LlmRequest request, string providerName, LlmTaskOptions task, CancellationToken cancellationToken)
        where T : class
    {
        var started = Stopwatch.GetTimestamp();
        using var cost = ReportedCostCapture.Begin();
        // A private registry: the global one refuses to register a schema with the same $id twice.
        var schema = JsonSchema.FromText(request.OutputSchemaJson, new BuildOptions { SchemaRegistry = new SchemaRegistry() });
        var system = task.StructuredOutput == "prompt"
            ? request.SystemPrompt + "\n\nReply with a single JSON object that satisfies this JSON Schema, and nothing else:\n" + request.OutputSchemaJson
            : request.SystemPrompt;
        List<ChatMessage> messages = [new(ChatRole.System, system), new(ChatRole.User, request.UserContent)];
        var options = new ChatOptions
        {
            ModelId = task.Model,
            MaxOutputTokens = request.MaxOutputTokens ?? task.MaxOutputTokens,
            ResponseFormat = task.StructuredOutput == "prompt"
                ? null
                : ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(request.OutputSchemaJson).RootElement.Clone(), "gist_output", "Structured output"),
        };

        long? inputTokens = null, outputTokens = null;
        T? value = null;
        LlmError? error = null;
        try
        {
            for (var attempt = 0; attempt < 2 && value is null; attempt++)
            {
                var response = await ChatClient.GetResponseAsync(messages, options, cancellationToken);
                inputTokens = Add(inputTokens, response.Usage?.InputTokenCount);
                outputTokens = Add(outputTokens, response.Usage?.OutputTokenCount);
                var problem = TryParse(response.Text, schema, out value);
                if (value is null)
                {
                    error = new LlmError(LlmErrorKind.InvalidOutput, "The model's answer did not match the required format: " + problem);
                    messages.Add(new ChatMessage(ChatRole.Assistant, response.Text));
                    messages.Add(new ChatMessage(ChatRole.User, $"That reply was not valid: {problem}. Reply again with only the corrected JSON object."));
                }
            }

            if (value is not null)
            {
                error = null;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            error = new LlmError(LlmErrorKind.Cancelled, "The call was cancelled.");
        }
        catch (Exception ex)
        {
            error = Classify(ex);
            logger.LogWarning("LLM call for task {Task} failed with {Kind} ({ExceptionType})", request.Task, error.Kind, ex.GetType().Name);
        }

        var elapsed = Stopwatch.GetElapsedTime(started);
        var record = new LlmCallRecord
        {
            Id = ids.NewId(),
            ItemId = request.ItemId,
            CheckId = request.CheckId,
            Task = request.Task,
            Provider = providerName,
            Model = task.Model!,
            InputTokens = (int?)inputTokens,
            OutputTokens = (int?)outputTokens,
            TotalTokens = inputTokens is null && outputTokens is null ? null : (int)((inputTokens ?? 0) + (outputTokens ?? 0)),
            LatencyMs = (int)elapsed.TotalMilliseconds,
            Outcome = error is null ? LlmCallOutcome.Success : error.Kind == LlmErrorKind.InvalidOutput ? LlmCallOutcome.InvalidOutput : LlmCallOutcome.Error,
            ErrorCode = error?.Kind.ToString(),
            ReportedCost = cost.Holder.Cost,
            ReportedCostCurrency = cost.Holder.Cost is null ? null : cost.Holder.Currency,
            CreatedAt = time.GetUtcNow(),
        };
        await recorder.RecordAsync(record, CancellationToken.None);
        return new LlmResult<T>(value, record, error);
    }

    private static long? Add(long? total, long? next) => next is null ? total : (total ?? 0) + next;

    /// <summary>Returns the problem text when the answer is not usable; otherwise sets <paramref name="value"/>.</summary>
    private static string? TryParse<T>(string text, JsonSchema schema, out T? value)
        where T : class
    {
        value = null;
        var cleaned = StripFence(text);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(cleaned);
        }
        catch (JsonException)
        {
            return "it was not valid JSON";
        }

        using (document)
        {
            var evaluation = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
            if (!evaluation.IsValid)
            {
                var first = evaluation.Details?.FirstOrDefault(d => !d.IsValid && d.Errors is { Count: > 0 });
                var detail = first?.Errors?.First();
                return $"it does not satisfy the schema ({first?.InstanceLocation}: {detail?.Value})";
            }

            try
            {
                value = document.RootElement.Deserialize<T>(Json);
            }
            catch (JsonException ex)
            {
                return "it could not be read: " + ex.Message;
            }

            return value is null ? "it was empty" : null;
        }
    }

    private static string StripFence(string text)
    {
        var trimmed = text.Trim();
        var match = Fence().Match(trimmed);
        return match.Success ? match.Groups[1].Value.Trim() : trimmed;
    }

    [GeneratedRegex(@"^```(?:json)?\s*(.*?)\s*```$", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Fence();

    /// <summary>Transport errors, 5xx, 429 and timeouts are temporary; a too-long input is reported so the caller can split it.</summary>
    internal static LlmError Classify(Exception exception)
    {
        var message = exception.Message;
        if (ContextLength().IsMatch(message) || (exception.InnerException is { } inner && ContextLength().IsMatch(inner.Message)))
        {
            return new LlmError(LlmErrorKind.ContextTooLong, "The input is longer than the model's context window.");
        }

        var status = StatusOf(exception) is > 0 and var code ? code : (int?)null;
        return status switch
        {
            null when exception is TaskCanceledException or TimeoutException => new LlmError(LlmErrorKind.Unavailable, "The provider did not answer in time."),
            null => new LlmError(LlmErrorKind.Unavailable, "The provider could not be reached."),
            429 or >= 500 => new LlmError(LlmErrorKind.Unavailable, $"The provider returned HTTP {status}."),
            _ => new LlmError(LlmErrorKind.InvalidOutput, $"The provider rejected the request (HTTP {status})."),
        };
    }

    internal static int? StatusOf(Exception exception)
    {
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            if (e is HttpRequestException { StatusCode: { } code })
            {
                return (int)code;
            }

            // Provider SDKs expose the HTTP status as Status or StatusCode on their exception types.
            foreach (var name in new[] { "Status", "StatusCode" })
            {
                var property = e.GetType().GetProperty(name);
                if (property?.GetValue(e) is { } raw)
                {
                    return raw switch
                    {
                        int i => i,
                        HttpStatusCode h => (int)h,
                        _ => null,
                    };
                }
            }
        }

        return null;
    }

    [GeneratedRegex(@"context[_ ]length|maximum context|context window|prompt is too long|too many tokens|reduce the length|input is too long", RegexOptions.IgnoreCase)]
    private static partial Regex ContextLength();
}
