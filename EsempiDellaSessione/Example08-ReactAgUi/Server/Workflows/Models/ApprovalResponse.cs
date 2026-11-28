using System.Text.Json.Serialization;

namespace AgentFrameworkSamples.Workflows.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "approve")]
[JsonDerivedType(typeof(TripApprovalResponse), "Trip")]
[JsonDerivedType(typeof(ReservationApprovalResponse), "Reservation")]
public abstract record ApprovalResponse();