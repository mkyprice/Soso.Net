using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;
using System;
using Soso.Net.Core.Instances;

namespace Soso.Net.Behaviors.Rpc
{
	public class RpcContainer
	{
		public readonly INetworkProcessor Target;
		public readonly ushort TargetId;
		private readonly RpcManager _manager;
		private readonly RpcCache _cache;
		
		public RpcContainer(INetworkProcessor target, RpcManager manager)
		{
			Target = target;
			TargetId = Target.GetLocalId();
			_manager = manager;
			_cache = RpcCache.Get(target.GetType());
			NetworkLogger.Debug("Created {name} for {target}({id}). RPCs: {rpcCount}", 
				nameof(RpcContainer), Target.GetType().Name, TargetId, _cache.Count);
		}

		private bool ShouldInvokeLocal(RpcMethod rpc)
		{
			return (rpc.Rpc.CallLocal && rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			       || (rpc.Rpc.CallType == RPC_CALL_TYPE.Server && _manager.IsServer);
		}

		private bool HasAuthority(RpcMethod rpc)
		{
			if (rpc.Rpc.RequireAuthority && _manager.IsServer == false && Target.IsAuthority() == false)
			{
				return false;
			}
			return true;
		}

		private bool IsSenderAuthorized(RpcMethod rpc, ushort sender)
		{
			return rpc.Rpc.RequireAuthority == false || sender == SessionInfo.SERVER_SESSION_ID || sender == Target.AuthorityId;
		}
		
	    public void Rpc(Action function)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function();
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}

		public void Rpc<T>(Action<T> function, T arg0)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function(arg0);
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			call.Args = new object[]
			{
				arg0
			};
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}

		public void Rpc<T0, T1>(Action<T0, T1> function, T0 arg0, T1 arg1)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function(arg0, arg1);
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			call.Args = new object[]
			{
				arg0,
				arg1
			};
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}

		public void Rpc<T0, T1, T2>(Action<T0, T1, T2> function, T0 arg0, T1 arg1, T2 arg2)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function(arg0, arg1, arg2);
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			call.Args = new object[]
			{
				arg0,
				arg1,
				arg2,
			};
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}
		
		public void Rpc<T0, T1, T2, T3>(Action<T0, T1, T2, T3> function, T0 arg0, T1 arg1, T2 arg2, T3 arg3)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function(arg0, arg1, arg2, arg3);
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			call.Args = new object[]
			{
				arg0,
				arg1,
				arg2,
				arg3
			};
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}
		
		public void Rpc<T0, T1, T2, T3, T4>(Action<T0, T1, T2, T3, T4> function, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
		{
			var method = _cache.GetRpcKey(function.Method);
			if (_cache.TryGetValue(method, out var rpc) == false)
			{
				NetworkLogger.Error("{rpc} is not registered on target: {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (HasAuthority(rpc) == false)
			{
				NetworkLogger.Warn("{rpc} requires authority on {target}", function.Method.Name, Target.GetType().Name);
				return;
			}

			if (ShouldInvokeLocal(rpc))
			{
				using (_manager.SetContext(_manager.LocalSenderId))
				{
					function(arg0, arg1, arg2, arg3, arg4);
				}
				if (rpc.Rpc.CallType == RPC_CALL_TYPE.Server)
				{
					return;
				}
			}

			DESTINATION destination;
			if (rpc.Rpc.CallType == RPC_CALL_TYPE.Client)
			{
				destination = DESTINATION.Client;
			}
			else
			{
				destination = DESTINATION.Server;
			}
			
			RpcCall call = new RpcCall()
			{
				Destination = destination,
				SyncTime = rpc.Rpc.SyncTime,
				Time = NetworkTime.Time,
			};
			call.TargetId = TargetId;
			call.Method = method;
			call.Args = new object[]
			{
				arg0,
				arg1,
				arg2,
				arg3,
				arg4
			};
			_manager.Send(call, 0, rpc.Rpc.SendType);
		}
		
		public void Process(RpcCall rpc)
		{
			if (_cache.TryGetValue(rpc.Method, out var handler))
			{
				// SenderId was stamped by the server from the verified connection
				if (IsSenderAuthorized(handler, rpc.SenderId) == false)
				{
					NetworkLogger.Warn("Rejected {rpc} from {sender}: requires authority {authority}", 
						handler.Method.Name, rpc.SenderId, Target.AuthorityId);
					return;
				}
				try
				{
					using (_manager.SetContext(rpc.SenderId))
					{
						handler.Method.Invoke(Target, rpc.Args);
					}
				}
				catch (Exception e)
				{
					NetworkLogger.Error("{rpc} ({id}) failed with exception: {e}\n{st}", 
						handler.Method.Name, rpc.Method, e.Message, e.StackTrace);
				}
			}
			else
			{
				NetworkLogger.Error("RPC {id} not found on target {target}", rpc.Method, Target);
			}
		}
	}
}
