using ParentControl.Shared.Auth;

var deviceId = Environment.MachineName;
var token = TokenService.GenerateToken(deviceId);

Console.WriteLine($"DeviceId: {deviceId}");
Console.WriteLine($"Token: {token}");

