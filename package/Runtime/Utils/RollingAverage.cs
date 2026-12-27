using System;

namespace Soso.Net.Utils
{
    /// <summary>
    /// Average of the most recent samples
    /// </summary>
    public class RollingAverage
    {
        public int Count => _count;
        public long Average
        {
            get
            {
                if (_count == 0)
                {
                    return 0;
                }
                return _sum / _count;
            }
        }

        private readonly long[] _samples;
        private int _count;
        private int _next;
        private long _sum;

        public RollingAverage(int capacity)
        {
            _samples = new long[capacity];
        }

        public void Add(long sample)
        {
            _sum += sample - _samples[_next];
            _samples[_next] = sample;
            _next = (_next + 1) % _samples.Length;
            _count = Math.Min(_count + 1, _samples.Length);
        }

        public void Clear()
        {
            Array.Clear(_samples, 0, _samples.Length);
            _count = 0;
            _next = 0;
            _sum = 0;
        }
    }
}
