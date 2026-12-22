using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;

namespace Winnow.Infrastructure.Persistence;

public sealed partial class LlmCallRecorder(IDbContextFactory<WinnowDbContext> factory, ILogger<LlmCallRecorder> logger) : ILlmCallRecorder
{
    public async Task RecordAsync(LlmCallRecord record, CancellationToken cancellationToken)
    {
        LogCall(
            record.Task, record.Provider, record.Model, record.Outcome, record.LatencyMs,
            record.InputTokens, record.OutputTokens, record.ReportedCost, record.ReportedCostCurrency, record.ItemId, record.ErrorCode);

        try
        {
            await SaveAsync(record, cancellationToken);
        }
        catch (DbUpdateException) when (record.ItemId is not null || record.CheckId is not null)
        {
            // The item or the check was deleted while the call was in flight: keep the usage, drop the links.
            try
            {
                await SaveAsync(record with { ItemId = null, CheckId = null }, cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                LogSaveFailed(ex, record.Id);
            }
        }
        catch (DbUpdateException ex)
        {
            LogSaveFailed(ex, record.Id);
        }
    }

    private async Task SaveAsync(LlmCallRecord record, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.LlmCalls.Add(record);
        await db.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "LLM call task={Task} provider={Provider} model={Model} outcome={Outcome} latencyMs={LatencyMs} inputTokens={InputTokens} outputTokens={OutputTokens} reportedCost={ReportedCost} currency={Currency} item={ItemId} error={ErrorCode}")]
    private partial void LogCall(string task, string provider, string model, LlmCallOutcome outcome, int latencyMs, int? inputTokens, int? outputTokens, decimal? reportedCost, string? currency, string? itemId, string? errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not store LLM call record {RecordId}")]
    private partial void LogSaveFailed(Exception exception, string recordId);
}
