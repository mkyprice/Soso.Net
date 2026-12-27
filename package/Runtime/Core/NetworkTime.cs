using System;
using System.Collections.Generic;
using System.Diagnostics;
using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;
using Soso.Net.Utils;
using Soso.Serialization;
using System.Threading;
using UnityEngine;

namespace Soso.Net
{
    public static class NetworkTime
    {
        public static long Time => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + _clientServerDeltaMs;
        private static long _lastPingTime;
        public static long PingIntervalMs = 2000;
        public static long TimeAdjustmentMs { get; set; }
        public static bool IsSynced => _clientServerDelta.Count > 0;
        
        private static readonly Dictionary<ushort, RemoteInfo> _connectionInfo = new Dictionary<ushort, RemoteInfo>();
        private static readonly ushort PING_CHANNEL = 0;
        private static long _clientServerDeltaMs;
        private static readonly RollingAverage _clientServerDelta = new RollingAverage(10);

        public static void Initialize()
        {
            SosoSerializer.Config
                .AddSerializer(new PingPacket.Serializer());

            _clientServerDeltaMs = 0;
            
            var network = INetworkManager.GetInstance();
            network.ClientProcessor.Subscribe<PingPacket>(PING_CHANNEL, OnClientPingMessageReceived);
            network.ServerProcessor.Subscribe<PingPacket>(PING_CHANNEL, OnServerPingMessageReceived);
        }

        public static void Clear()
        {
            _connectionInfo.Clear();
            _clientServerDelta.Clear();
            _clientServerDeltaMs = 0;
            _lastPingTime = 0;
        }

        /// <summary>
        /// Wait for our first ping to return. Until then our time is just the local clock
        /// </summary>
        /// <returns>False if we disconnect or run out of time</returns>
        public static async Awaitable<bool> WaitForSyncWithServerAsync(TimeSpan timeout, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            var network = INetworkManager.GetInstance();
            var timer = Stopwatch.StartNew();
            while (IsSynced == false)
            {
                if (network.IsConnected == false || timer.Elapsed >= timeout)
                {
                    break;
                }
                await Awaitable.NextFrameAsync(token);
            }
            return IsSynced;
        }

        private static void Ping(ushort sessionId)
        {
            var network = INetworkManager.GetInstance();
            if (network.IsConnected == false)
            {
                // We are not connected
                return;
            }
            _lastPingTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            PingPacket ping = new PingPacket();
            ping.SourceId = sessionId;
            ping.RealtimeSendMs = _lastPingTime;
            ping.NetworkSendMs = IsSynced ? Time : 0;
            NetworkLogger.Debug("Sending ping with id {id} and time {time}", ping.SourceId, _lastPingTime);
            network.Send(ping, 0, SOSO_SEND_TYPE.Reliable);
        }
        
        public static bool IsPingReady()
        {
            long localTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return localTime - _lastPingTime >= PingIntervalMs;
        }
        
        public static long ToLocalTime(ushort netId, long remoteTime)
        {
            if (_connectionInfo.TryGetValue(netId, out var info))
            {
                return info.ToLocalTime(remoteTime);
            }
            return remoteTime;
        }
        
        private static void OnServerPingMessageReceived(PingPacket ping, long arg2, long arg3, IUserConnection connection)
        {
            // Forward message to all
            ping.ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            INetworkManager.GetInstance().Broadcast(ping, PING_CHANNEL, SOSO_SEND_TYPE.Reliable);
        }
        
        private static void OnClientPingMessageReceived(PingPacket packet, long arg2, long arg3, IUserConnection connection)
        {
            if (INetworkManager.GetInstance().IsConnected == false)
            {
                return;
            }
            ushort source = packet.SourceId;
            ulong connectionId = connection.Id;
            
            long realtimeReceiveMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            
            // Calculate our own RTT
            if (source == INetworkManager.SessionId)
            {
                long rtt = realtimeReceiveMs - packet.RealtimeSendMs;
                long serverTimeAtArrival = packet.ServerTimeMs + (rtt / 2);
                var clientServerDeltaMs = serverTimeAtArrival - realtimeReceiveMs;
                _clientServerDelta.Add(clientServerDeltaMs);
                _clientServerDeltaMs = _clientServerDelta.Average;
                return;
            }
            
            
            // Figure out other users time to get to us
            if (_connectionInfo.TryGetValue(source, out var info) == false)
            {
                info = new RemoteInfo()
                {
                    SessionId = source,
                    ConnectionId = connectionId,
                };
                _connectionInfo.Add(source, info);
            }
			
            // Set remote info
            if (IsSynced && packet.NetworkSendMs != 0)
            {
                info.AddPingTime(Math.Max(0, Time - packet.NetworkSendMs));
            }
            info.RemoteTime = Time;
            info.LastPingTime = realtimeReceiveMs;
            
            // Give our info
            var instances = INetworkManager.GetInstanceManager();
            if (instances != null)
            {
                foreach (var instance in instances.GetOwnedInstances(source))
                {
                    instance.SetRemoteInfo(info);
                }
            }
        }

        public static RemoteInfo GetRemoteInfo(ushort sessionId)
        {
            if (_connectionInfo.TryGetValue(sessionId, out var info))
            {
                return info;
            }
            RemoteInfo remoteInfo = new RemoteInfo()
            {
                SessionId = sessionId,
            };
            if (sessionId == INetworkManager.SessionId)
            {
                // This is us, we can just add it with no remote time
                remoteInfo.ConnectionId = INetworkManager.ClientId;
                remoteInfo.PingMs = 0;
                remoteInfo.RemoteTime = Time;
                _connectionInfo.Add(sessionId, remoteInfo);
            }
            else
            {
                NetworkLogger.Warn("No remote info found for network id {id}", sessionId);
            }
            return remoteInfo;
        }

        public static void Update()
        {
            var network = INetworkManager.GetInstance();
            if (network.IsOffline || network.IsConnected == false || network.Session == null) return;
            if (IsPingReady())
            {
                Ping(INetworkManager.SessionId);
                if (network.IsServer)
                {
                    Ping(SessionInfo.SERVER_SESSION_ID);
                }
            }
        }
    }
}