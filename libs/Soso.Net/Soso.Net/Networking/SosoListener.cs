using System;
using System.Collections.Generic;
using Soso.Net.Logging;
using Soso.Net.Packets;
using Soso.Net.Transports;
using Soso.Utils.Concurrency;

namespace Soso.Net;

public class SosoListener : ISocketProcessor, IProcessor
{
    private readonly List<SosoSocket> _sockets = new List<SosoSocket>();
    private readonly ISocketListener _listener;
    private readonly ISocketManager _socketManager;
    private readonly SosoConcurrentQueue<ISocketConnection> _pendingConnections = new SosoConcurrentQueue<ISocketConnection>();

    internal SosoListener(ISocketListener listener, ISocketManager socketManager)
    {
        _listener = listener;
        _socketManager = socketManager;
        _listener.Connected(OnConnected);

        SosoNetwork.AddProcessor(this);
    }
    
    public IEnumerable<SosoSocket> Sockets => _sockets;

    private void OnConnected(ISocketConnection connection)
    {
        _pendingConnections.EnqueueBack(connection);
    }

    public void Tick()
    {
        while (_pendingConnections.TryDequeue(out var connection))
        {
            SosoSocket socket = new SosoSocket(connection, this);
            _sockets.Add(socket);
        }
    }

    public void Shutdown()
    {
        SosoNetwork.RemoveProcessor(this);
        _listener.Shutdown();
        foreach (var socket in _sockets.ToArray())
        {
            try
            {
                socket.Shutdown();
            }
            catch (Exception e)
            {
                NetworkLogger.Warn("Shutting down socket on listener encountered error: {e}", e.Message);
            }
        }
        while (_pendingConnections.TryDequeue(out var pending))
        {
            try
            {
                pending?.Shutdown();
            }
            catch (Exception e)
            {
                NetworkLogger.Warn("Shutting down pending connection on listener encountered error: {e}", e.Message);
            }
        }
    }

    public void OnStateChanged(SosoSocket socket, CONNECTION_STATUS status)
    {
        _socketManager.ConnectionChanged(socket, status);
        if (status == CONNECTION_STATUS.Disconnected)
        {
            _sockets.Remove(socket);
        }
    }

    public void OnMessage(SosoSocket socket, int packetType, ReadOnlySpan<byte> data, ushort channel, long timestamp, long messageNumber)
    {
        if (socket.State.Status == CONNECTION_STATUS.Connecting ||
            socket.State.Status == CONNECTION_STATUS.None)
        {
            if (packetType == 1)
            {
                var negotiation = Negotiation.FromBytes(data);
                socket.State.SetId(negotiation.Id);
                socket.SetState(CONNECTION_STATUS.Connecting);

                if (_socketManager.AcceptConnection(socket))
                {
                    socket.SetState(CONNECTION_STATUS.Connected);
                    socket.Send(negotiation.ToBytes(), 0, 1);
                }
                else
                {
                    negotiation = new Negotiation();
                    negotiation.Id = 0;
                    socket.Send(negotiation.ToBytes(), 0, 1);
                }
            }
            else
            {
                NetworkLogger.Warn("Received packet during socket handshake");
            }
				
        }
        else
        {
            _socketManager.OnMessage(socket, data, channel, timestamp, messageNumber);
        }
    }
}

public interface ISocketManager
{
    bool AcceptConnection(SosoSocket connection);
    void ConnectionChanged(SosoSocket connection, CONNECTION_STATUS status);
    void OnMessage(SosoSocket connection, ReadOnlySpan<byte> data, ushort channel, long timestamp, long messageNumber);
}