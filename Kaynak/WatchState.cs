using System;

namespace NovaLight {
    // No I/O: one successful write per appearance, at most three retries on failure.
    public sealed class WatchState {
        public bool Present, Applied;
        public int Attempts;
        public long Revision;
        public DateTime Due;
        public void Reset(DateTime now) { Revision++; Applied=false; Attempts=0; Due=now.AddMilliseconds(800); }
        public void Observe(bool present, DateTime now) {
            if (present != Present) { Present=present; Reset(now); }
        }
        public void Arrival(DateTime now) { Reset(now); }
        public bool Ready(bool enabled, DateTime now) { return enabled && Present && !Applied && Attempts < 3 && now >= Due; }
        public void Success(long revision) { if (revision == Revision) { Applied=true; Attempts=0; } }
        public void Failure(long revision, DateTime now) { if (revision == Revision) { Attempts++; Due=now.AddSeconds(5); } }
    }
}
