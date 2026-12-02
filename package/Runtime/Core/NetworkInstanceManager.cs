using System;
using System.Collections.Generic;
using Soso.Net.Behaviors;
using Soso.Net.Core.Instances;
using Soso.Net.Extensions;
using Soso.Net.Logging;
using Soso.Net.Objects;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Soso.Net.Core
{
	[Serializable]
    public class NetworkInstanceManager
    {
		/// <summary>
		/// <OwnerId, InstanceId[]>
		/// </summary>
		private readonly Dictionary<ushort, HashSet<NetworkInstanceId>> _owners = new Dictionary<ushort, HashSet<NetworkInstanceId>>();
		private readonly Dictionary<NetworkInstanceId, NetworkInstance> _instances = new Dictionary<NetworkInstanceId, NetworkInstance>();
		private object _instanceLock = new object();
		

		public void Initialize()
		{
			
		}

		public void Reset()
		{
			lock (_instanceLock)
			{
				_instances.Clear();
				_owners.Clear();
			}
		}
		
		public bool TryGetIdentity(NetworkInstanceId id, out INetworkIdentity identity)
		{
			lock (_instanceLock)
			{
				if (_instances.TryGetValue(id, out var instance))
				{
					identity = instance.Identity;
					return true;
				}
			}
			identity = null;
			return false;
		}

		public bool InstanceExists(NetworkInstanceId id)
		{
			lock (_instanceLock)
			{
				return _instances.ContainsKey(id);
			}
		}

		public NetworkInstance GetOrCreateInstance(NetworkInstanceId id)
		{
			lock (_instanceLock)
			{
				var instanceId = id;
				var ownerId = instanceId.SessionId;
				if (_instances.TryGetValue(instanceId, out var instance))
				{
					if (instance.Id != id)
					{
						NetworkLogger.Error("NetworkInstance {id} exists but its ID is set to {bad}", id, instance.Id);
					}
					return instance;
				}
				instance = new NetworkInstance(instanceId);
				_instances.Add(instanceId, instance);

				if (_owners.TryGetValue(ownerId, out var ids) == false)
				{
					ids = new HashSet<NetworkInstanceId>();
					_owners.Add(ownerId, ids);
				}
				ids.Add(instanceId);
				
				NetworkLogger.Info("Created instance [{instanceId}]", instanceId);
				
				return instance;
			}
		}

		public bool SetInstanceIdentity(int? type, INetworkIdentity identity, NetworkInstanceId id)
		{
			var instanceData = GetOrCreateInstance(id);
			
			if (instanceData.Identity == identity)
			{
				NetworkLogger.Warn("Instance identity {id} is already set to identity {inst}", id, identity.GetName());
				return true;
			}

			if (instanceData.Identity != null)
			{
				NetworkLogger.Error("Identity already exists for {name}({id}). Instance: {other}", identity.GetName(), id, instanceData.Identity.GetName());
				return false;
			}

			instanceData.SetInstance(identity, type);

			NetworkLogger.Debug("Set instance {name}[{instanceId}]", identity.GetName(), id);

			return true;
		}

		public IEnumerable<NetworkInstance> GetInstancesInScene(Scene scene)
			=> GetInstancesInScene(scene.GetNetworkId());
		
		public IEnumerable<NetworkInstance> GetInstancesInScene(ushort sceneId)
		{
			foreach (var instance in GetAllInstances())
			{
				if (instance.Id.SceneId == sceneId)
				{
					yield return instance;
				}
			}
		}
		
		public IEnumerable<NetworkInstance> GetAllInstances()
		{
			lock (_instanceLock)
			{
				return new List<NetworkInstance>(_instances.Values);
			}
		}
		
		public IEnumerable<INetworkIdentity> GetOwnedIdentities(ushort sessionId)
		{
			lock (_instanceLock)
			{
				if (_owners.TryGetValue(sessionId, out var ids) == false)
				{
					return Array.Empty<INetworkIdentity>();
				}
				var result = new List<INetworkIdentity>();
				foreach (var id in ids)
				{
					var instance = _instances[id];
					if (instance.Identity == null) continue;
					if (instance.Identity is BaseNetworkIdentity bni && bni == false) continue;
					result.Add(instance.Identity);
				}
				return result;
			}
		}
		public IEnumerable<NetworkInstance> GetOwnedInstances(ushort sessionId)
		{
			lock (_instanceLock)
			{
				if (_owners.TryGetValue(sessionId, out var ids) == false)
				{
					return Array.Empty<NetworkInstance>();
				}
				var result = new List<NetworkInstance>();
				foreach (var id in ids)
				{
					result.Add(_instances[id]);
				}
				return result;
			}
		}

		public bool TryGetInstance(NetworkInstanceId id, out NetworkInstance data)
		{
			lock (_instanceLock)
			{
				return _instances.TryGetValue(id, out data);
			}
		}

		public bool TryGetInstance<T>(NetworkInstanceId id, out T data)
			where T : Component
		{
			if (TryGetIdentity(id, out var identity) && identity is BaseNetworkIdentity goId && goId.gameObject.TryGetComponent(out data))
			{
				return true;
			}
			data = null;
			return false;
		}

		public bool DeleteData(NetworkInstanceId id, out NetworkInstance data)
		{
			lock (_instanceLock)
			{
				var owner = id.SessionId;
				bool removeInst = _instances.Remove(id, out data);
				bool removedOwner = _owners.TryGetValue(owner, out var ownerIds) && ownerIds.Remove(id);
				if (removeInst && removedOwner)
				{
					NetworkLogger.Info("Successfully deleted instance {id} | {type}", id, ToString(data.Type));
					return true;
				}

				NetworkLogger.Error("Failed to delete instance {id}. Inst found: {id} Owner delete: {od}", id, removeInst, removedOwner);
				return false;
			}
		}
		
		protected virtual string ToString(int? spawnType)
		{
			return spawnType != null ? spawnType.ToString() : "?";
		}
    }
}