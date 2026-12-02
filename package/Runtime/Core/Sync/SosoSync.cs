using System;
using Soso.Net.Behaviors.Rpc;
using Soso.Net.Core.Instances;
using Soso.Net.Logging;
using Soso.Net.Models;
using Soso.Net.Models.Packets;

namespace Soso.Net.Core.Sync
{
    internal interface ISosoSync
    {
        void Process(SyncCall sync);
        void Initialize(RpcManager manager);
        void Setup(string propName, INetworkProcessor target);
        int SyncId { get; }
        string Name { get; }
    }

    public class SosoSync<T> : ISosoSync
        where T : unmanaged
    {
        /// <summary>
        /// Old value, New value
        /// </summary>
        public Action<T, T> OnChanged;
        public readonly bool SyncTime;
        public T Value
        {
            get
            {
                return _value;
            }
            set => Set(value);
        }

        public T DirtyValue
        {
            get => _dirtyValue;
            set => Set(value);
        }

        public int SyncId => _syncId;
        public string Name => _name;
        
        private RpcManager _manager;
        private T _value;
        private T _dirtyValue;
        private string _name;
        private int _syncId;
        private INetworkProcessor _target;
        private bool _isDirty = false;
        private long _lastSync;
        private bool _requireAuthority = false;

        /// <summary>
        /// Sync the given value
        /// </summary>
        /// <param name="syncTime"></param>
        /// <param name="requireAuthority"></param>
        public SosoSync(bool syncTime = false, bool requireAuthority = false)
        {
            SyncTime = syncTime;
            _requireAuthority = requireAuthority;
        }

        public void Set(T value)
        {
            if (_isDirty && Equals(_dirtyValue, value))
            {
                NetworkLogger.Warn("{name} is already sending value {v}", _name, value);
                return;
            }
            
            if (_requireAuthority && (_target == null || _target.IsAuthority() == false))
            {
                NetworkLogger.Warn("{name} is not authority", _name);
                _isDirty = false;
                _dirtyValue = _value;
                return;
            }
            _isDirty = true;
            _dirtyValue = value;
            SendValue();
        }

        public void Reset()
        {
            _value = default;
            _dirtyValue = _value;
            _lastSync = 0;
            _isDirty = false;
        }

        private bool SetInternal(T value, long time)
        {
            if (time < _lastSync)
            {
                NetworkLogger.Warn("Counter was behind on {name}. Current: {c} given: {cn}", _name, _lastSync, time);
                return false;
            }

            var oldValue = _value;
            var newValue = value;
            _value = newValue;
            _dirtyValue = value;
            _isDirty = false;
            _lastSync = time;
            NetworkLogger.Debug("{name}:{id} - Set from {old} to {new}", nameof(SosoSync<T>), Name, oldValue, newValue);
            OnChanged?.Invoke(oldValue, newValue);
            return true;
        }

        public bool IsDirty()
        {
            return _isDirty;
        }

        public void Process(SyncCall sync)
        {
            var source = sync.SourceInstance;
            var localTime = NetworkTime.ToLocalTime(source.SessionId, sync.Time);
            var value = (T)sync.Arg;
            var sender = sync.SenderId;
            if (sync.Destination == DESTINATION.Server)
            {
                if (_requireAuthority && sender != SessionInfo.SERVER_SESSION_ID && sender != _target.AuthorityId)
                {
                    NetworkLogger.Warn("Source validation failed for {name}: sender {sender} is not authority {authority}", _name, sender, _target.AuthorityId);
                    return;
                }

                NetworkLogger.Debug("Server sync {name} received value {v} from {sender}", _name, value, sender);
                if (SetInternal(value, localTime))
                {
                    SyncCall call = new SyncCall()
                    {
                        Destination = DESTINATION.Client,
                        SyncTime = SyncTime,
                        Time = NetworkTime.Time,
                        TargetId = _target.GetLocalId(),
                        SyncId = SyncId,
                        Arg = value,
                    };
                    _manager.Send(call, 0, SOSO_SEND_TYPE.Reliable);
                }
            }
            else
            {
                if (sender != SessionInfo.SERVER_SESSION_ID)
                {
                    NetworkLogger.Warn("Ignoring client-bound sync {name} from {sender}: only the server may send these", _name, sender);
                    return;
                }
                NetworkLogger.Debug("Client sync {name} received value {v}", _name, value);
                SetInternal(value, localTime);
            }
        }
        
        private void SendValue()
        {
            if (_manager == null)
            {
                return;
            }
            var time = NetworkTime.Time;
            SyncCall call = new SyncCall()
            {
                Destination = DESTINATION.Server,
                SyncTime = SyncTime,
                Time = time,

                TargetId = _target.GetLocalId(),
                SyncId = SyncId,
                Arg = _dirtyValue,
            };

            if (INetworkManager.TryGetInstance(out var net) == false || net.IsOffline || net.IsServer)
            {
                // Processed locally, so it never gets stamped by the server (which is us anyway so...)
                call.SenderId = SessionInfo.SERVER_SESSION_ID;
                Process(call);
            }
            else
            {
                _manager.Send(call, 0, SOSO_SEND_TYPE.Reliable);
            }
            _isDirty = false;
        }

        public void Setup(string propName, INetworkProcessor target)
        {
            _name = propName;
            _syncId = _name.GetHashCode();
            _target = target;
            _lastSync = 0;
        }

        public void Initialize(RpcManager manager)
        {
            _manager = manager;
            if (IsDirty())
            {
                SendValue();
            }
        }

        public static implicit operator T (SosoSync<T> sync) => sync.Value;
    }
}