namespace DeviceOps.Api.Auth;

public class JwtOptions
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = "DeviceOps";
    public string Audience { get; set; } = "DeviceOpsClients";
    public int ExpiryMinutes { get; set; } = 60;
}