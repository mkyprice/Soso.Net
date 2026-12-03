using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Soso.Net.Components.Spawning;
using Soso.Net.Extensions;
using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;
using Soso.Net.Objects;
using Soso.Net.Utils;
using Soso.Utils.Concurrency;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Soso.Net.Behaviors
{
	public class INetworkSpawner : BaseNetworkIdentity
	{
		[SerializeField] public SpawnList Prefabs;
		
		public override bool IsAuthority() => true;
		protected ushort SessionId { get; private set; }
		public new NetworkController Network { get; private set; }
		
		private NetworkIdGenerator _idGenerator;
		private NetworkIdGenerator _serverObjectIdGenerator;
		private Dictionary<Scene, GameObjectPool> _pools = new Dictionary<Scene, GameObjectPool>();
		private ConcurrentDictionary<ushort, SosoConcurrentQueue<SpawnCommand>> _spawnQueue = new ConcurrentDictionary<ushort, SosoConcurrentQueue<SpawnCommand>>();
		private SosoConcurrentQueue<DespawnCommand> _despawnQueue = new SosoConcurrentQueue<DespawnCommand>();

		private void Start()
		{
			if (TryGetComponent(out INetworkManager _) == false)
			{
				DestroyImmediate(gameObject);
				return;
			}
			SceneManager.sceneLoaded += OnSceneLoaded;
			SceneManager.sceneUnloaded += OnSceneUnloaded;
			
			// In case there are multiple
			var networkManager = INetworkManager.GetInstance();
			networkManager.ClientProcessor.Subscribe<SceneCatchup>(0, OnClientCatchupReceived);
			networkManager.ServerProcessor.Subscribe<SceneCatchup>(0, OnServerCatchupReceived);
		}

		protected virtual void OnDestroy()
		{
			SceneManager.sceneLoaded -= OnSceneLoaded;
			SceneManager.sceneUnloaded -= OnSceneUnloaded;

			if (INetworkManager.TryGetInstance(out INetworkManager networkManager))
			{
				networkManager.ClientProcessor.Unsubscribe<SceneCatchup>(0, OnClientCatchupReceived);
				networkManager.ServerProcessor.Unsubscribe<SceneCatchup>(0, OnServerCatchupReceived);
			
				if (networkManager.Session != null)
				{
					networkManager.Session.OnUserDisconnected -= OnUserDisconnected;
				}
			}

			Shutdown();
		}

		public void Reset()
		{
			_sceneInitialization.Clear();
			INetworkManager.GetInstanceManager().DeleteData(NetworkInstanceId.Spawner, out _);
			ResetInstance();
		}

		public void InitializeSpawner()
		{
			var networkManager = INetworkManager.GetInstance();
			Network = networkManager.Network;
			SessionId = networkManager.Session.Session?.SessionId ?? SessionInfo.SERVER_SESSION_ID;
			
			_idGenerator = new NetworkIdGenerator(SessionId);
			_serverObjectIdGenerator = new NetworkIdGenerator(SessionInfo.SERVER_SESSION_ID);

			// Initialize the starting scene
			InitializeScene(gameObject.scene);

			// Subscribe to disconnections
			networkManager.Session.OnUserDisconnected -= OnUserDisconnected;
			networkManager.Session.OnUserDisconnected += OnUserDisconnected;
		}

		public virtual void Shutdown()
		{
		}

		protected override void Update()
		{
			base.Update();

			// Spawning
			foreach (var kvp in _spawnQueue)
			{
				var sceneId = kvp.Key;
				var queue = kvp.Value;

				if (IsSceneInitialized(sceneId))
				{
					var scene = GetSceneById(sceneId);
					while (queue.TryDequeue(out var cmd))
					{
						NetworkLogger.Info("Spawning: {Id}:{type} from queue...", cmd.Id, ToString(cmd.SpawnType));
						int spawnable = cmd.SpawnType;
						var instance = InstantiateIdentity(scene, spawnable, cmd.Position, cmd.Rotation);
						InitializeIdentity(spawnable, instance, cmd.Id);
					}
				}
			}

			// Despawning
			while (_despawnQueue.TryDequeue(out var despawn))
			{
				DestroyInstance(despawn.Id);
			}
		}

		#region Scene Management

		private Dictionary<ushort, bool> _sceneInitialization = new Dictionary<ushort, bool>();
		
		public void InitializeScene(Scene scene)
		{
			var sceneId = scene.GetNetworkId();
			if (IsSceneInitialized(sceneId))
			{
				return;
			}

			// Initialize the spawner
			if (INetworkManager.GetInstanceManager().InstanceExists(NetworkInstanceId.Spawner) == false
			    && INetworkManager.GetInstanceManager().SetInstanceIdentity(null, this, NetworkInstanceId.Spawner) == false)
			{
				NetworkLogger.Error("Could not register {name}", name);
			}
			
			// Find all NetworkId instances in the scene
			var networkInstances = scene.GetRootGameObjects()
				.SelectMany(go => go.GetComponentsInChildren<NetworkIdentity>(true))
				.Where(net => net.BakedId != 0);

			ulong offset = 0;
			foreach (var networkInstance in networkInstances)
			{
				offset++;
				RegisterStaticInstance(networkInstance);
			}
			_serverObjectIdGenerator.SetSequenceOffset(sceneId, offset);
			_sceneInitialization[sceneId] = true;

			if (IsServer == false && scene.IsDontDestroyOnLoad() == false)
			{
				INetworkManager.GetInstance().Send(new SceneCatchup()
				{
					Destination = DESTINATION.Server,
					SceneId = sceneId,
				}, 0, SOSO_SEND_TYPE.Reliable);
			}
		}

		public bool IsSceneInitialized(ushort sceneId)
		{
			return _sceneInitialization.TryGetValue(sceneId, out var isInitialized) && isInitialized;
		}

		public Scene GetSceneById(ushort sceneId)
		{
			return SceneExtensions.GetSceneFromNetworkId(sceneId);
		}

		public virtual void Clear(Scene scene)
		{
			var sceneId = scene.GetNetworkId();
			_sceneInitialization.Remove(sceneId);
			_spawnQueue.Remove(sceneId, out _);
			
			foreach (var instance in INetworkManager.GetInstanceManager().GetInstancesInScene(sceneId))
			{
				DestroyInstance(instance.Id);
			}
			
			// Cleanup pool
			if (_pools.TryGetValue(scene, out GameObjectPool pool))
			{
				pool.Cleanup();
				_pools.Remove(scene);
			}
		}
		
		protected virtual void OnSceneLoaded(Scene scene, LoadSceneMode arg1)
		{
			if (IsInitialized == false)
			{
				return;
			}
			InitializeScene(scene);
		}
		
		protected virtual void OnSceneUnloaded(Scene scene)
		{
			Clear(scene);
		}
		
		private void OnUserDisconnected(SessionInfo session)
		{
			if (IsServer)
			{
				// Despawn all entities owned by user
				foreach (var instance in INetworkManager.GetInstanceManager().GetOwnedInstances(session.SessionId).ToList())
				{
					Despawn(instance.Id, false);
				}
			}
			
			// Let all the instances know
			foreach (var instance in INetworkManager.GetInstanceManager().GetAllInstances())
			{
				if (instance.Identity == null) continue;
				if (instance.Identity is BaseNetworkIdentity netIdentity && netIdentity == false) continue;
				
				instance.Identity.UserDisconnected(session);
			}
		}

		#endregion

		#region Despawning
		
		/// <summary>
		/// Despawn identity across all clients
		/// </summary>
		/// <param name="go"></param>
		/// <param name="syncTime"></param>
		public void Despawn(GameObject go, bool syncTime = true)
		{
			if (go.TryGetComponent(out NetworkIdentity instance))
			{
				Despawn(instance, syncTime);
			}
			else
			{
				NetworkLogger.Error("Could not find NetworkIdentity on {go}", go.name);
			}
		}

		/// <summary>
		/// Despawn ID across all clients
		/// </summary>
		/// <param name="id"></param>
		/// <param name="syncTime"></param>
		public void Despawn(NetworkInstanceId id, bool syncTime = true)
		{
			if (id == NetworkInstanceId.Invalid)
			{
				NetworkLogger.Warn("Identity has a default ID. Not despawning");
				return;
			}
			
			DestroyInstance(id);
			
			var cmd = new DespawnCommand()
			{
				Id = id,
				SourceId = SessionId,
				SyncTime = syncTime,
			};
			Send(cmd, 0, SOSO_SEND_TYPE.Reliable);
			
			NetworkLogger.Info("Despawning instance with Id: {Id}", id);
		}

		/// <summary>
		/// Despawn identity across all clients
		/// </summary>
		/// <param name="instance"></param>
		/// <param name="syncTime"></param>
		public void Despawn(NetworkIdentity instance, bool syncTime = true)
		{
			var id = instance.InstanceId;
			Despawn(id, syncTime);
		}
		
		/// <summary>
		/// Despawns instance but does not send despawn command
		/// </summary>
		/// <param name="go"></param>
		public void DespawnLocal(GameObject go)
		{
			if (go.TryGetComponent(out NetworkIdentity identity))
			{
				DespawnLocal(identity);
			}
			else
			{
				NetworkLogger.Error("Could not find NetworkIdentity on {go}", go.name);
			}
		}

		/// <summary>
		/// Despawns instance but does not send despawn command
		/// </summary>
		/// <param name="id"></param>
		public void DespawnLocal(NetworkIdentity id)
		{
			if (id == null)
			{
				NetworkLogger.Error("Despawn - networkId is null");
				return;
			}
			DestroyInstance(id.InstanceId);
		}
		
		/// <summary>
		/// Internally destroy or return an instance to the pool
		/// </summary>
		/// <param name="instanceId"></param>
		private void DestroyInstance(NetworkInstanceId instanceId)
		{
			if (INetworkManager.GetInstanceManager().DeleteData(instanceId, out var instance) == false || instance.Identity is BaseNetworkIdentity instanceObj == false)
			{
				NetworkLogger.Warn("Failed to delete instance {id}. Instance not found", instanceId);
				return;
			}
			
			if (instanceObj == false || instanceObj.gameObject == false)
			{
				NetworkLogger.Warn("Failed to despawn {id}. Object is not loaded", instanceId);
				return;
			}

			var scene = instanceObj.gameObject.scene;
			if (scene.isLoaded == false)
			{
				NetworkLogger.Info("Failed to despawn {name}({id}). Scene is not loaded", instanceObj.GetName(), instanceId);
				return;
			}
			
			var identity = (NetworkIdentity)instanceObj;
			if (identity == false)
			{
				NetworkLogger.Warn("Could not find Identity: {id}", instanceId);
				return;
			}
			
			NetworkLogger.Info("Despawning: Id:{id} Name: {name}", instanceId, identity.name);
			
			// Return to pool
			var instanceType = instance.Type;
			var pool = GetPool(scene);
			if (instanceType != null && pool.HasType(instanceType.Value))
			{
				pool.Return(identity, instanceType.Value);
			}
			else
			{
				identity.OnDespawn();
				DestroyImmediate(identity.gameObject);
			}

			OnDespawnInternal(instance.Id, identity);
		}

		#endregion

		#region Spawning
		
		
		public void RegisterStaticInstance(NetworkIdentity identity)
		{
			NetworkInstanceId instanceId = identity.BakedId;
			InitializeIdentity(null, identity, instanceId);
		}

		public NetworkIdentity Spawn(Scene scene, GameObject prefab, Vector3 position, Quaternion rotation)
		{
			var pool = GetPool(scene);
			int typeValue = pool.FindType(prefab);
			if (typeValue < 0)
			{
				throw new ArgumentException($"Cannot find spawnable {prefab.name} to {nameof(Spawn)}");
			}
			return Spawn(scene, typeValue, position, rotation);
		}
		
		public NetworkIdentity Spawn(Scene scene, int typeValue, Vector3 position, Quaternion rotation, bool syncTime = true)
		{
			ushort sceneId = scene.GetNetworkId();
			if (IsSceneInitialized(sceneId) == false)
			{
				NetworkLogger.Warn("Scene {name} is not initialized", scene.name);
				InitializeScene(scene);
			}
			var instance = InstantiateIdentity(scene, typeValue, position, rotation);

			NetworkInstanceId id;
			if (instance.IsServerAuthority && instance.IsClientAuthority == false)
			{
				if (INetworkManager.GetInstance().IsServer == false)
				{
					throw new Exception($"Trying to spawn a server controlled instance {ToString(typeValue)} as client");
				}
				id = _serverObjectIdGenerator.GetNextId(sceneId);
			}
			else
			{
				id = _idGenerator.GetNextId(sceneId);
			}

			var cmd = new SpawnCommand()
			{
				Id = id,
				SpawnType = typeValue,
				Position = position,
				Rotation = rotation,
				SyncTime = syncTime,
			};

			// Send message before initialization (very important)
			// Rpc(RpcSpawn, cmd);

			Send(cmd, 0, SOSO_SEND_TYPE.Reliable);
			
			InitializeIdentity(typeValue, instance, id);

			return instance;
		}

		public NetworkIdentity LoadSpawn(Scene scene, GameObject prefab, Vector3 position, Quaternion rotation)
		{
			var pool = GetPool(scene);
			int typeValue = pool.FindType(prefab);
			if (typeValue < 0)
			{
				throw new ArgumentException($"Cannot find spawnable {prefab.name} to {nameof(LoadSpawn)}");
			}
			return LoadSpawn(scene, typeValue, position, rotation);
		}
		
		public NetworkIdentity LoadSpawn(Scene scene, int typeValue, Vector3 position, Quaternion rotation)
		{
			ushort sceneId = scene.GetNetworkId();
			if (IsSceneInitialized(sceneId) == false)
			{
				NetworkLogger.Warn("Scene {name} is not initialized", scene.name);
				InitializeScene(scene);
			}
			var instance = InstantiateIdentity(scene, typeValue, position, rotation);
			
			NetworkInstanceId id;
			if (instance.IsServerAuthority)
			{
				id = _serverObjectIdGenerator.GetNextId(sceneId);
			}
			else
			{
				throw new ArgumentException($"Spawnable {ToString(typeValue)} is not set to server authority and {nameof(LoadSpawn)} was called");
			}
			
			InitializeIdentity(typeValue, instance, id);
			
			return instance;
		}
		
		private bool InitializeIdentity(int? spawnType, NetworkIdentity identity, NetworkInstanceId instanceId)
		{
			if (INetworkManager.GetInstanceManager().SetInstanceIdentity(spawnType, identity, instanceId) == false)
			{
				NetworkLogger.Error($"Failed to create identity {identity} - Could not register");
				Destroy(identity.gameObject);
				return false;
			}
			
			OnSpawnInternal(spawnType, identity);
			
			NetworkLogger.Info("Spawned {inst} with id {id}", ToString(spawnType), instanceId);
			return true;
		}

		private NetworkIdentity InstantiateIdentity(Scene scene, int spawnType, Vector3 position, Quaternion rotation)
		{
			var parent = SpawnerRegistry.GetParent(spawnType);
			var pool = GetPool(scene);
			var inst = pool.Spawn(spawnType, position, rotation, parent);
			return inst;
		}

		#endregion

		#region Pools
		
		private GameObjectPool GetPool(Scene scene)
		{
			if (_pools.TryGetValue(scene, out GameObjectPool pool) == false)
			{
				pool = new GameObjectPool(Prefabs);
				_pools[scene] = pool;
			}
			return pool;
		}

		#endregion
		
		#region Virtual Methods

		protected virtual string ToString(int? spawnType)
		{
			return spawnType != null ? spawnType.ToString() : "?";
		}
		
		protected virtual void OnSpawnInternal(int? spawnType, NetworkIdentity identity)
		{
		}
		
		protected virtual void OnDespawnInternal(NetworkInstanceId oldId, NetworkIdentity identity)
		{
		}

		#endregion

		#region Network Messages
		
		public override void HandleMessage(INetworkMessage incoming)
		{
			switch (incoming)
			{
				case SpawnCommand spawn:
					HandleSpawnMessage(spawn);
					break;
				case DespawnCommand despawn:
					HandleDespawnMessage(despawn);
					break;
				default:
					base.HandleMessage(incoming);
					break;
			}
		}
		
		private void HandleSpawnMessage(SpawnCommand cmd)
		{
			var source = cmd.Id.SessionId;
			// Ours
			if (source == SessionId || (source == 0 && INetworkManager.GetInstance().IsServer)) return;
			
			NetworkLogger.Info("Client received spawn command. Id: {Id}:{type}", cmd.Id, ToString(cmd.SpawnType));
			var sceneId = cmd.Id.SceneId;
			if (_spawnQueue.TryGetValue(sceneId, out var queue) == false)
			{
				queue = new SosoConcurrentQueue<SpawnCommand>();
				_spawnQueue[sceneId] = queue;
			}
			queue.EnqueueBack(cmd);
		}

		private void HandleDespawnMessage(DespawnCommand cmd)
		{
			NetworkLogger.Info("Client received despawn command. Id: {Id}", cmd.Id);
			
			// We sent it and have already deleted it
			var source = cmd.SourceId;
			if (source == SessionId) return;

			_despawnQueue.EnqueueBack(cmd);
		}
		
		private void OnClientCatchupReceived(SceneCatchup catchup, long arg2, long arg3, IUserConnection arg4)
		{
			if (catchup.SpawnCommands != null)
			{
				foreach (var cmd in catchup.SpawnCommands)
				{
					HandleSpawnMessage(cmd);
				}
			}
		}
		
		private void OnServerCatchupReceived(SceneCatchup catchup, long arg2, long arg3, IUserConnection connection)
		{
			var instancesInScene = Network.Instances.GetInstancesInScene(catchup.SceneId);

			SceneCatchup serverCatchup = new SceneCatchup();
			serverCatchup.SourceInstance = InstanceId;
			serverCatchup.Time = NetworkTime.Time;
			serverCatchup.Destination = DESTINATION.Client;
			serverCatchup.SceneId = catchup.SceneId;
			serverCatchup.SpawnCommands = new List<SpawnCommand>();
			foreach (var instance in instancesInScene)
			{
				if (instance.Type == null || instance.Id.SessionId == catchup.SourceInstance.SessionId)
				{
					continue;
				}
				Vector3 position = Vector3.zero;
				Quaternion rotation = Quaternion.identity;

				if (instance.Identity is BaseNetworkIdentity bni)
				{
					position = bni.transform.position;
					rotation = bni.transform.rotation;
				}
				
				var cmd = new SpawnCommand()
				{
					Id = instance.Id,
					SourceInstance = InstanceId,
					Time = NetworkTime.Time,
					SyncTime = false,
					SpawnType = instance.Type.Value,
					Position = position,
					Rotation = rotation,
				};
				serverCatchup.SpawnCommands.Add(cmd);
			}

			INetworkManager.GetInstance().SendTo(serverCatchup, 0, SOSO_SEND_TYPE.Reliable, connection.Id);
		}
		
		#endregion
	}
}