using Soso.Serialization;
using Soso.Serialization.Binary;
using Soso.Serialization.Serializers;

namespace Soso.Net.Models.Packets
{
    public struct PingPacket
    {
        public ushort SourceId;
        public long ServerTimeMs;
        /// <summary>
        /// Send time on the sender's own clock
        /// </summary>
        public long RealtimeSendMs;
        /// <summary>
        /// Send time on the server's clock, or 0 if the sender hasn't synced with it yet
        /// </summary>
        public long NetworkSendMs;
        
        public class Serializer : ISerializer<PingPacket>
        {
            public PingPacket Deserialize(ref ByteReader reader, SerializationConfig config)
            {
                var value = reader.ReadBlittable<PingPacket>();
                return value;
            }

            public void Serialize(ref ByteWriter writer, PingPacket value, SerializationConfig config)
            {
                writer.WriteBlittable(value);
            }
            
            public void Serialize(ref ByteWriter writer, object value, SerializationConfig config)
            {
                Serialize(ref writer, (PingPacket)value, config);
            }

            object ISerializer.Deserialize(ref ByteReader reader, SerializationConfig config)
            {
                return Deserialize(ref reader, config);
            }
        }
    }
}