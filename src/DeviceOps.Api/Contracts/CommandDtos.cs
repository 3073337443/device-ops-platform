namespace DeviceOps.Api.Contracts;

public record CreateCommandRequest(long DeviceId, string Type, string? Payload);