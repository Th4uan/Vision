using System.Text.Json.Serialization;

using Vision.Protocol.Session;

namespace Vision.Protocol;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(DiscoveryReply))]
[JsonSerializable(typeof(ClientHello))]
[JsonSerializable(typeof(ServerHello))]
[JsonSerializable(typeof(AuthMessage))]
[JsonSerializable(typeof(PhoneStatus))]
[JsonSerializable(typeof(RemoteState))]
[JsonSerializable(typeof(RemoteCommand))]
public sealed partial class ProtocolJson : JsonSerializerContext;
