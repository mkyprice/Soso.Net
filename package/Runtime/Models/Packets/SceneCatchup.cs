
using Soso.Net.Extensions;
using Soso.Net.Serializers;
using Soso.Serialization;
using Soso.Serialization.Binary;
using Soso.Serialization.Serializers;
using System.Collections.Generic;

namespace Soso.Net.Models.Packets
{
	public class SceneCatchup : INetworkMessage
	{
		public DESTINATION Destination { get; set; }
		public NetworkInstanceId SourceInstance { get; set; }
		public long Time { get; set; }
		public bool SyncTime => false;

		public ushort SceneId;
		public List<SpawnCommand> SpawnCommands = new List<SpawnCommand>();
		
		public class Serializer : ISerializer<SceneCatchup>
		{
			public void Serialize(ref ByteWriter writer, SceneCatchup value, SerializationConfig config)
			{
				writer.Write((byte)value.Destination);
				writer.Write(value.SourceInstance);
				writer.Write(value.Time);
				writer.Write(value.SceneId);
				SosoSerializer.Serialize(ref writer, value.SpawnCommands, SerializationFlags.None, config);
			}
			public SceneCatchup Deserialize(ref ByteReader reader, SerializationConfig config)
			{
				SceneCatchup value = new SceneCatchup();
				value.Destination = (DESTINATION)reader.ReadByte();
				value.SourceInstance = (NetworkInstanceId)reader.ReadULong();
				value.Time = reader.ReadLong();
				reader.Read(out value.SceneId);
				value.SpawnCommands = SosoSerializer.Deserialize<List<SpawnCommand>>(ref reader, SerializationFlags.None, config);
				return value;
			}
		}
	}
}
