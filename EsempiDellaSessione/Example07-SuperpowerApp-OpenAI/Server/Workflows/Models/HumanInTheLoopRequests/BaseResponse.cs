using System.Text.Json.Serialization;

namespace Workflows.Models.HumanInTheLoopRequests;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ApproveTripSuggestionResponse), nameof(ApproveTripSuggestionResponse))]
[JsonDerivedType(typeof(ConfirmCheckoutResponse), nameof(ConfirmCheckoutResponse))]
public abstract record BaseResponse();
