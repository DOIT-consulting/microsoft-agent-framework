using Microsoft.Extensions.AI;
namespace Workflows.Models.WorkflowOutputs;

public record SuccessfulCompletionOutput(string Destination, string? Pnr, string? TransactionId)
    : BaseOutput("successful-completion-output");