using System.Collections.Generic;
using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;
using System;
using Soso.Net.Core;
using UnityEngine;

namespace Soso.Net.Behaviors
{
	[Serializable]
	public sealed class NetworkController
	{
		[SerializeField, Range(0, 200)] public long SendIntervalMs = 50;
		[SerializeField] public long TimelineOffsetMs = 20;

		[Header("Debug - DO NOT MODIFY")] 
		[SerializeField] private ushort _sessionId;

		public INetworkManager Network;
		public NetworkInstanceManager Instances;
		public ushort SessionId => INetworkManager.SessionId;
		
		/// <summary>
		/// Attempt to adjust to remote time given send interval and offset
		/// </summary>
		public long TimeAdjustment => SendIntervalMs + TimelineOffsetMs;
		
		private Queue<INetworkMessage> _reliableSendQueue = new Queue<INetworkMessage>();
		private long _lastSendTime;
		private bool _isInitialized = false;

		public void Initialize()
		{
			if (_isInitialized)
			{
				return;
			}
			Network = INetworkManager.GetInstance();
			Instances = Network.Instances;
			if (Network.IsOffline)
			{
				_isInitialized = true;
				NetworkLogger.Warn("You are offline. No messages will be processed");
				return;
			}
			
			_sessionId = INetworkManager.SessionId;
			
			NetworkTime.TimeAdjustmentMs = TimeAdjustment;

			Network.ClientProcessor.Subscribe<NetworkPacket>(0, OnClientNetworkMessageReceived);
			Network.ServerProcessor.Subscribe<NetworkPacket>(0, OnServerNetworkMessageReceived);
			
			Network.ClientProcessor.Subscribe<UnreliablePacket>(0, OnUnreliableClientNetworkMessageReceived);
			Network.ServerProcessor.Subscribe<UnreliablePacket>(0, OnUnreliableServerNetworkMessageReceived);
			
			_isInitialized = true;
		}

		public void Shutdown()
		{
			_isInitialized = false;
			
			Clear();
			
			Network?.ClientProcessor.Unsubscribe<NetworkPacket>(0, OnClientNetworkMessageReceived);
			Network?.ServerProcessor.Unsubscribe<NetworkPacket>(0, OnServerNetworkMessageReceived);
			
			Network?.ClientProcessor.Unsubscribe<UnreliablePacket>(0, OnUnreliableClientNetworkMessageReceived);
			Network?.ServerProcessor.Unsubscribe<UnreliablePacket>(0, OnUnreliableServerNetworkMessageReceived);
		}

		public void Broadcast(NetworkInstanceId sourceId, INetworkMessage data, ushort channel, SOSO_SEND_TYPE sendType)
		{
			if (Network == false || Network.IsOffline)
			{
				return;
			}
			
			if (data.SourceInstance == NetworkInstanceId.Invalid)
			{
				data.SourceInstance = sourceId;
			}
			data.Time = NetworkTime.Time;

			if (data is IVerifiedSender stamped)
			{
				stamped.SenderId = Network.IsServer ? SessionInfo.SERVER_SESSION_ID : SessionId;
			}

			// Sending to the server and we are the server
			if (data.Destination == DESTINATION.Server && Network.IsServer)
			{
				// Process immediately and do not send
				ProcessIncomingMessage(NetworkTime.GetRemoteInfo(SessionId), data);
				return;
			}
			
			if (sendType == SOSO_SEND_TYPE.Reliable)
			{
				lock (_reliableSendQueue)
				{
					_reliableSendQueue.Enqueue(data);
				}
			}
			else
			{
				// Its okay to drop early
				if (_isInitialized == false || Network.IsConnected == false)
				{
					return;
				}
				UnreliablePacket packet = new UnreliablePacket()
				{
					Message = data,
				};
				// If server, skip the trip through our client connection
				if (Network.IsServer)
				{
					Network.Broadcast(packet, 0, sendType);
				}
				else
				{
					Network.Send(packet, 0, sendType);
				}
			}
		}

		internal void Update()
		{
			if (_isInitialized == false || Network.IsOffline)
			{
				return;
			}
			if (IsSendReady())
			{
				lock (_reliableSendQueue)
				{
					if (_reliableSendQueue.Count > 0)
					{
						long time = NetworkTime.Time;
						_lastSendTime = time;
					
						NetworkPacket packet = new NetworkPacket();
						packet.SourceId = SessionId;
						packet.SendTime = time;
						packet.Messages = _reliableSendQueue.ToArray();
						_reliableSendQueue.Clear();

						NetworkLogger.Debug("Sending {count} messages in packet", packet.Messages.Length);
						// If server, skip the trip through our client connection
						if (Network.IsServer)
						{
							Network.Broadcast(packet, 0, SOSO_SEND_TYPE.Reliable);
						}
						else
						{
							Network.Send(packet, 0, SOSO_SEND_TYPE.Reliable);
						}
					}
				}
			}
		}

		public void Clear()
		{
			lock (_reliableSendQueue)
			{
				_reliableSendQueue.Clear();
			}
		}

		private bool IsSendReady()
		{
			if (Network.IsConnected == false)
			{
				return false;
			}
			long localTime = NetworkTime.Time;
			// Note: Network time can move backwards when it syncs with the server
			return localTime < _lastSendTime || localTime - _lastSendTime >= SendIntervalMs;
		}

		private void ProcessIncomingMessage(RemoteInfo remoteInfo, INetworkMessage message)
		{
			if (message.Destination == DESTINATION.Client && remoteInfo.SessionId == SessionId)
			{
				// I sent the message
				return;
			}
			
			// Adjust time to be in local time
			long adjustedLocalTime;
			if (remoteInfo.SessionId == SessionId)
			{
				adjustedLocalTime = message.Time;
			}
			else
			{
				adjustedLocalTime = remoteInfo.ToLocalTime(message.Time);
			}
			message.Time = adjustedLocalTime;

			NetworkLogger.Debug("Processing message {msg} from {re}", message, remoteInfo);
			
			// Enqueue our message
			NetworkInstanceId target = message.SourceInstance;
			var instance = Instances.GetOrCreateInstance(target);
			instance.AppendMessage(message);
		}

		#region Sender Verification

		private ushort GetVerifiedSessionId(IUserConnection connection)
		{
			if (connection != null && Network.Session.TryGetSessionInfo(connection.Id, out SessionInfo session))
			{
				// If we're the server, stamp it as the server.
				// This gets a little goofy since we are also potentially joined as a client
				if (session.SessionId == SessionId)
				{
					return SessionInfo.SERVER_SESSION_ID;
				}
				return session.SessionId;
			}
			NetworkLogger.Warn("Received message from connection {id} with no session", connection?.Id);
			return 0;
		}

		private static void StampVerifiedSender(INetworkMessage message, ushort verifiedSessionId)
		{
			if (message is IVerifiedSender stamped)
			{
				stamped.SenderId = verifiedSessionId;
			}
		}

		#endregion

		#region Message Callbacks

		private void OnUnreliableServerNetworkMessageReceived(UnreliablePacket packet, long arg2, long arg3, IUserConnection connection)
		{
			var message = packet.Message;

			if (message == null)
			{
				NetworkLogger.Error("Unreliable packet - message was null");
				return;
			}

			StampVerifiedSender(message, GetVerifiedSessionId(connection));

			if (message.Destination == DESTINATION.Client)
			{
				Network.Broadcast(packet, 0, SOSO_SEND_TYPE.Unreliable);
			}
			else
			{
				var remoteInfo = NetworkTime.GetRemoteInfo(message.SourceInstance.SessionId);
				ProcessIncomingMessage(remoteInfo, message);
			}
		}
		
		private void OnUnreliableClientNetworkMessageReceived(UnreliablePacket packet, long arg2, long arg3, IUserConnection connection)
		{
			var message = packet.Message;
			
			if (message == null)
			{
				NetworkLogger.Error("Unreliable packet - message was null");
				return;
			}
			
			var remoteInfo = NetworkTime.GetRemoteInfo(message.SourceInstance.SessionId);
			ProcessIncomingMessage(remoteInfo, message);
		}

		private void OnServerNetworkMessageReceived(NetworkPacket packet, long a, long b, IUserConnection connection)
		{
			List<INetworkMessage> forwardMessages = new List<INetworkMessage>(packet.Messages.Length);
			var remoteInfo = NetworkTime.GetRemoteInfo(packet.SourceId);
			var verifiedSessionId = GetVerifiedSessionId(connection);

			foreach (INetworkMessage message in packet.Messages)
			{
				StampVerifiedSender(message, verifiedSessionId);

				if (message.Destination == DESTINATION.Client)
				{
					NetworkLogger.Debug("Forwarding message {msg} from {re}", message, remoteInfo);
					forwardMessages.Add(message);
				}
				else if (message.Destination == DESTINATION.Server)
				{
					ProcessIncomingMessage(remoteInfo, message);
				}
			}

			if (forwardMessages.Count > 0)
			{
				NetworkPacket forwardPacket = new NetworkPacket();
				forwardPacket.SourceId = packet.SourceId;
				forwardPacket.Messages = forwardMessages.ToArray();
				forwardPacket.SendTime = packet.SendTime;
				
				Network.Broadcast(forwardPacket, 0, SOSO_SEND_TYPE.Reliable);
			}
		}

		private void OnClientNetworkMessageReceived(NetworkPacket packet, long a, long b, IUserConnection connection)
		{
			var remoteInfo = NetworkTime.GetRemoteInfo(packet.SourceId);
			foreach (INetworkMessage message in packet.Messages)
			{
				ProcessIncomingMessage(remoteInfo, message);
			}
		}

		#endregion
	}
}
