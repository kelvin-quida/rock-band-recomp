#pragma once
#include <windows.h>

namespace rb1 {
// Audio threads sleep between short jobs; give them precedence over
// background guest network polling on hosts with fewer cores than Xenon.
inline void PrioritizeAudioThread() {
  thread_local const bool applied =
      SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_ABOVE_NORMAL) != 0;
  (void)applied;
}
inline void DeprioritizeOfflineNetworkThread() {
  thread_local const bool applied =
      SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL) != 0;
  (void)applied;
}
}  // namespace rb1
