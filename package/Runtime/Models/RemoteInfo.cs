using System;
using Soso.Net.Utils;

namespace Soso.Net.Models
{
    [Serializable]
    public class RemoteInfo
    {
        public ushort SessionId;
        public ulong ConnectionId;
        /// <summary>
        /// Time on remote adjusted for local
        /// </summary>
        public long RemoteTime;
        public long LastPingTime;
        /// <summary>
        /// Time for a message to get from the remote to us
        /// </summary>
        public long PingMs;
        
        private readonly RollingAverage _pingAverage = new RollingAverage(16);

        public override string ToString()
        {
            return $"{nameof(RemoteInfo)}(SID:{SessionId} RT:{RemoteTime} TD:{PingMs})";
        }
        
        public long ToLocalTime(long remoteTime)
        {
            return remoteTime 
                   + PingMs 
                   // + info.PingSec
                   + NetworkTime.TimeAdjustmentMs;
        }
        
        public void AddPingTime(long ping)
        {
            _pingAverage.Add(ping);
            PingMs = _pingAverage.Average;
        }
    }
}