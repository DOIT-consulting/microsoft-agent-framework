namespace Workflows.Models.WorkflowOutputs;

public record FailedCompletionOutput(string Error)
    : BaseOutput("failed-completion-output");