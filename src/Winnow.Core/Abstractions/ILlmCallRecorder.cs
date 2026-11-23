using Winnow.Core.Llm;

namespace Winnow.Core.Abstractions;

public interface ILlmCallRecorder
{
    /// <summary>Persists the record and writes a structured log event. Never throws for storage problems.</summary>
    Task RecordAsync(LlmCallRecord record, CancellationToken cancellationToken);
}
