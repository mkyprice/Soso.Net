using Soso.Net.Transports.TCP;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using K4os.Compression.LZ4;
using K4os.Compression.LZ4.Streams;
using Soso.Net.Logging;

namespace Soso.Net
{
	public static class SosoNetwork
	{
		public static int BUFFER_SIZE = 8 * 1024 * 1024;
		public static bool UseCompression = true;
		public static LZ4EncoderSettings CompressionSettings = new LZ4EncoderSettings()
		{
			CompressionLevel = LZ4Level.L00_FAST,
		};
		private static List<IProcessor> _processors = new List<IProcessor>();

		internal static void AddProcessor(IProcessor process)
		{
			_processors.Add(process);
		}

		internal static void RemoveProcessor(IProcessor process)
		{
			_processors.Remove(process);
		}

		public static void Process()
		{
			for (int i = 0; i < _processors.Count; i++)
			{
				var process = _processors[i];
				process.Tick();
				// In case we got rid of a processor
				if (i < _processors.Count && ReferenceEquals(_processors[i], process) == false) i--;
			}
		}
		
		/// <summary>
		/// Send all queued data in all sockets
		/// </summary>
		public static void Flush()
		{
			foreach (var process in _processors)
			{
				if (process is SosoSocket socket)
				{
					socket.Flush();
				}
			}
		}
		
		public static async Task<T> ConnectAsync<T>(ulong id, EndPoint ep)
			where T : SosoConnectionManager
		{
			var connection = new SosoTcpConnection();
			await connection.ConnectAsync(ep);
			T client = Activator.CreateInstance(typeof(T), id, connection) as T;

			if (client == null)
			{
				NetworkLogger.Error("Could not create type {nameof(T)}", nameof(T));
				return null;
			}

			while (client.Connection.Status == CONNECTION_STATUS.Connecting)
			{
				await Task.Delay(1);
				Process();
			}
			
			return client;
		}

		public static T CreateListener<T>(EndPoint ep)
			where T : SosoSocketManager
		{
			var listener = new  SosoTcpListener();

			var server = Activator.CreateInstance(typeof(T), listener) as T;
			
			if (server == null)
			{
				NetworkLogger.Error("Could not create type {nameof(T)}", nameof(T));
				return null;
			}
			
			listener.StartListener(ep, 100);
			
			return server;
		}
	}
}
