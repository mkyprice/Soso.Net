using System;
using System.Collections.Generic;
using Soso.Net.Core.Instances;
using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;

namespace Soso.Net.Behaviors.Rpc
{
    public class RpcManager
    {
	    public bool IsServer => INetworkManager.TryGetInstance(out var nm) == false || nm.IsServer;
	    private readonly Action<INetworkMessage, ushort, SOSO_SEND_TYPE> _send;
	    private readonly Dictionary<ushort, RpcContainer> _rpcs = new Dictionary<ushort, RpcContainer>();
	    private readonly Dictionary<ushort, SyncContainer> _syncs = new Dictionary<ushort, SyncContainer>();

	    public RpcContext CurrentContext { get; private set; }

	    /// <summary>
	    /// What this machine counts as when it invokes an RPC on itself
	    /// </summary>
	    public ushort LocalSenderId => IsServer ? SessionInfo.SERVER_SESSION_ID : INetworkManager.SessionId;

	    public RpcManager(Action<INetworkMessage, ushort, SOSO_SEND_TYPE> send)
	    {
		    _send = send;
	    }

	    internal SenderScopeHandle SetContext(ushort sender)
	    {
		    var previous = CurrentContext;
		    CurrentContext = new RpcContext(sender);
		    return new SenderScopeHandle(this, previous);
	    }

	    internal readonly struct SenderScopeHandle : IDisposable
	    {
		    private readonly RpcManager _manager;
		    private readonly RpcContext _previous;

		    public SenderScopeHandle(RpcManager manager, RpcContext previous)
		    {
			    _manager = manager;
			    _previous = previous;
		    }

		    public void Dispose() => _manager.CurrentContext = _previous;
	    }

	    public void AddTarget(INetworkProcessor target)
	    {
		    var targetId = target.GetLocalId();
		    _rpcs[targetId] = new RpcContainer(target, this);
		    _syncs[targetId] = new SyncContainer(target, this);
	    }
	    
	    public void RemoveTarget(INetworkProcessor target)
	    {
		    var id = target.GetLocalId();
		    _syncs.Remove(id);
		    _rpcs.Remove(id);
	    }
	    
	    public void Clear()
	    {
		    _syncs.Clear();
		    _rpcs.Clear();
	    }
	    
		public void Process(RpcCall rpc)
		{
			if (_rpcs.TryGetValue(rpc.TargetId, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: Target({rpc}) not found. RPC method: {method}", rpc.TargetId, rpc.Method);
				return;
			}
			targetHandler.Process(rpc);
		}

		public void Process(SyncCall sync)
		{
			if (_syncs.TryGetValue(sync.TargetId, out var targetHandler) == false)
			{
				NetworkLogger.Error("SYNC: Target({rpc}) not found. Sync ID: {sync}", sync.TargetId, sync.SyncId);
				return;
			}
			targetHandler.Process(sync);
		}

		public void Send(INetworkMessage message, ushort channel, SOSO_SEND_TYPE sendType)
		{
			_send(message, channel, sendType);
		}

		#region RPC Calls

		public void Rpc(Action function, ushort id)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function);
		}
		public void Rpc<T>(Action<T> function, ushort id, T arg0)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function, arg0);
		}
		public void Rpc<T0, T1>(Action<T0, T1> function, ushort id, T0 arg0, T1 arg1)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function, arg0, arg1);
		}
		public void Rpc<T0, T1, T2>(Action<T0, T1, T2> function, ushort id, T0 arg0, T1 arg1, T2 arg2)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function, arg0, arg1, arg2);
		}
		public void Rpc<T0, T1, T2, T3>(Action<T0, T1, T2, T3> function, ushort id, T0 arg0, T1 arg1, T2 arg2, T3 arg3)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function, arg0, arg1, arg2, arg3);
		}
		public void Rpc<T0, T1, T2, T3, T4>(Action<T0, T1, T2, T3, T4> function, ushort id, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
		{
			if (_rpcs.TryGetValue(id, out var targetHandler) == false)
			{
				NetworkLogger.Error("RPC: {rpc} ({id}) target not found", id, function.Method.Name);
				return;
			}
			targetHandler.Rpc(function, arg0, arg1, arg2, arg3, arg4);
		}

		#endregion
    }
}