// Stress the actual packet scanner, tracker, observer and renderer replay.
// No game data or GPU required.
#include "../native_x_renderer/src/state.h"
#include <rex/graphics/register_file.h>
#include <algorithm>
#include <bit>
#include <cstdio>
#include <cstdlib>

using namespace native_x_renderer;
constexpr size_t words = rex::graphics::RegisterFile::kRegisterCount;
using Image = std::array<uint32_t, words>;

void Check(bool ok, const char* why) {
  if (!ok) {
    std::fprintf(stderr, "FAIL: %s\n", why);
    std::exit(1);
  }
}

int main(int argc, char**) {
  Profile profile{};
  auto& d = profile.device;
  d.vs_float_constants = 0;
  d.ps_float_constants = 4096;
  d.fetch_constants = 8192;
  d.bool_loop_constants = 8960;
  d.command_buffer_write = 10908;
  constexpr uint32_t dev = 4096, start = 32768;
  std::vector<uint32_t> mem(300000);
  auto* base = reinterpret_cast<uint8_t*>(mem.data());
  auto& pointer = mem[(dev + d.command_buffer_write) / 4];
  StateTracker tracker(profile);
  tracker.set_apply_locally(true);
  Image expected{}, rendered{};
  mem[dev / 4] = std::byteswap(expected[0x4000] = 0x12345678u);
  unsigned sequence = 0;
  auto packets = [&](unsigned count, uint32_t reg) {
    pointer = std::byteswap(start - 4);
    tracker.Enter(Call::kPresent, dev, base, false);
    unsigned p = start / 4;
    while (count) {
      unsigned n = std::min(count, 16384u);
      // Type 0, one register, different values. Every write breaks a run.
      mem[p++] = std::byteswap(((n - 1) << 16) | 0x8000u | reg);
      for (unsigned i = 0; i < n; ++i)
        mem[p++] = std::byteswap(expected[reg] = ++sequence);
      count -= n;
    }
    pointer = std::byteswap(4 * p - 4);
    tracker.Leave(Call::kPresent, base, false);
    Check(std::equal(expected.begin(), expected.end(), tracker.values()), "observer mismatch");
  };
  bool stress = argc > 1;
  std::vector<std::vector<uint32_t>> slots(stress ? 4096 : 64);
  size_t peak = 0, max_size = 0;
  for (unsigned pass = 0; pass < 2; ++pass) {
    size_t retained = 0;
    for (auto& slot : slots) {
      packets(stress ? 7100 : 195000, 0x2102);
      packets(3, words - 1); // late update after crossing the threshold
      tracker.TakeRecord(slot);
      retained += slot.capacity() * sizeof(uint32_t);
      max_size = std::max(max_size, slot.size());
      ApplyRecord(slot.data(), slot.size(), rendered.data());
      Check(rendered == expected, "snapshot replay mismatch");
    }
    peak = std::max(peak, retained);
  }
  std::vector<uint32_t> small;
  packets(1, 0x2001);
  tracker.TakeRecord(small);
  Check(small.size() == 3, "did not return to sparse mode");
  ApplyRecord(small.data(), small.size(), rendered.data());
  Check(rendered == expected, "sparse replay mismatch");
  tracker.TakeRecord(small);
  Check(small.empty(), "stale record");
  std::printf("slots=%zu writes=%u peak_retained_bytes=%zu max_words=%zu replay=OK\n",
              slots.size(), sequence, peak, max_size);
  Check(max_size <= words + 2, "unbounded record size");
  Check(peak <= slots.size() * 160 * 1024, "excessive retained capacity");
}
