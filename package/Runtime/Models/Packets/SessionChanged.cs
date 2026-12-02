using Soso.Serialization;
using Soso.Serialization.Binary;
using Soso.Serialization.Serializers;

namespace Soso.Net.Models.Packets
{
	public struct SessionChanged
	{
		public enum STATE_CHANGE : byte
		{
			None = 0,
			Connected = 1,
			Disconnected = 2,
		}
		public SessionInfo Session;
		public STATE_CHANGE StateChange;
		
		
		public class Serializer : ISerializer<SessionChanged>
		{
			public void Serialize(ref ByteWriter writer, SessionChanged value, SerializationConfig config)
			{
				writer.WriteBlittable(value);
			}
			public SessionChanged Deserialize(ref ByteReader reader, SerializationConfig config)
			{
				return reader.ReadBlittable<SessionChanged>();
			}
		}
	}
}
