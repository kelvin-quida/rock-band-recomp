// Stress test for rb1::EpochBarrier under heavy ABA / preemption pressure.
#include <chrono>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <thread>
#include <vector>

#include "../src/audio_sync.h"

int main() {
  rb1::EpochBarrier barrier0;
  rb1::EpochBarrier barrier1;
  constexpr std::uint8_t kMask = (1u << 4) | (1u << 5);  // CPUs 4 and 5
  constexpr unsigned kFrames = 10000;
  constexpr unsigned kBatches = 20;  // Even count, mirrors xa+128=20.

  auto run_thread = [&](std::uint8_t cpu, bool preempt_at_end) {
    for (unsigned frame = 0; frame < kFrames; ++frame) {
      barrier0.Wait(cpu, kMask);
      unsigned toggle = 1;
      for (unsigned batch = 0; batch < kBatches; ++batch) {
        if (toggle) {
          barrier1.Wait(cpu, kMask);
        } else {
          barrier0.Wait(cpu, kMask);
        }
        toggle ^= 1u;
      }
      if (preempt_at_end && (frame & 63u) == 0) {
        // Simulate OS preemption right between frame N's last barrier (barrier0)
        // and frame N+1's first barrier (also barrier0).
        std::this_thread::yield();
      }
    }
  };

  const auto start = std::chrono::steady_clock::now();
  std::thread master(run_thread, 4, false);
  std::thread worker(run_thread, 5, true);
  master.join();
  worker.join();
  const auto ms = std::chrono::duration_cast<std::chrono::milliseconds>(
                        std::chrono::steady_clock::now() - start)
                        .count();
  std::printf("EpochBarrier ABA stress passed: %u frames x %u batches in %lld ms\n",
              kFrames, kBatches, static_cast<long long>(ms));
  return 0;
}
