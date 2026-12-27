using System;

namespace Soso.Net.Components.NetworkedBodies.Snapshots
{
    /// <summary>
    /// Works out how far in the past to show a remote body, so the next snapshot has arrived by the time it's needed
    /// </summary>
    public class SnapshotDelay
    {
        private const long MAX_DELAY_MS = 500;
        private const int SAMPLE_COUNT = 32;
        private const long MARGIN_MS = 10;
        
        // Amount of MS to change between updates
        private const double RISE_PER_MS = 0.2;
        private const double FALL_PER_MS = 0.1;

        public long DelayMs => (long)_delayMs;

        private readonly long[] _samples = new long[SAMPLE_COUNT];
        private int _sampleCount;
        private int _nextSample;
        private double _delayMs;
        private long _targetMs;
        private long _lastUpdateTime;

        /// <summary>
        /// Record a snapshot's arrival
        /// </summary>
        /// <param name="latenessMs">Time between the snapshot being sent and received</param>
        /// <param name="gapMs">Time between this snapshot and the one before it beyond the expected interval</param>
        public void AddSample(long latenessMs, long gapMs)
        {
            // Too long to be a slow frame rate. The sender mustn't have sent in a while
            if (gapMs > MAX_DELAY_MS) gapMs = 0;

            _samples[_nextSample] = Math.Max(0, latenessMs) + Math.Max(0, gapMs);
            _nextSample = (_nextSample + 1) % SAMPLE_COUNT;
            _sampleCount = Math.Min(_sampleCount + 1, SAMPLE_COUNT);

            long worst = 0;
            for (int i = 0; i < _sampleCount; i++)
            {
                worst = Math.Max(worst, _samples[i]);
            }
            _targetMs = Math.Min(worst + MARGIN_MS, MAX_DELAY_MS);

            if (_sampleCount == 1)
            {
                _delayMs = _targetMs;
            }
        }

        public void Update(long time)
        {
            long elapsed = Math.Max(0, time - _lastUpdateTime);
            _lastUpdateTime = time;

            _delayMs = _delayMs < _targetMs
                ? Math.Min(_delayMs + elapsed * RISE_PER_MS, _targetMs)
                : Math.Max(_delayMs - elapsed * FALL_PER_MS, _targetMs);
        }

        public void Reset()
        {
            _sampleCount = 0;
            _nextSample = 0;
            _delayMs = 0;
            _targetMs = 0;
        }
    }
}
