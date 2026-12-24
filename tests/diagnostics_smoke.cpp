// Standalone Windows x64 smoke test. Run in a scratch directory.
// The outer filter exits the test before Windows Error Reporting starts.
#include <windows.h>

#include <chrono>
#include <cstdio>
#include <new>

#include "../src/diagnostics.h"

using namespace rb1::diag;
LONG WINAPI TestFilter(EXCEPTION_POINTERS* e) {
  ExitProcess(e->ExceptionRecord->ExceptionCode == 0xe06d7363 ? 0 : 1);
}
int main() {
  SetUnhandledExceptionFilter(TestFilter);
  Start(true, 3);
  Mark("test");
  Asset("audio", "folder/test.mogg");
  Asset("scene_or_chart", "folder\\test.milo_xbox");
  constexpr unsigned loops = 1000000;
  const auto start = std::chrono::steady_clock::now();
  for (unsigned i = 0; i < loops; ++i) {
    Record(Op::BeginTiling, i);
    Record(Op::EndTiling, i);
    Record(Op::Present, i);
    Record(Op::Presented, 0);
  }
  double ns = std::chrono::duration<double, std::nano>(
                  std::chrono::steady_clock::now() - start)
                  .count() /
              loops;
  std::printf("Four events per iteration: %.2f ns\n", ns);
  std::fflush(stdout);
  Sleep(5500);
  Record(Op::Present, 1234);
  // Larger than the user address space, so no real memory pressure.
  volatile size_t impossible = size_t{1} << 60;
  void* p = ::operator new(impossible);
  ::operator delete(p);
  return 2;
}
