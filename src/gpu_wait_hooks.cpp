// The GPU wait's hook (gpu_wait.h), built into each Module's DLL. CMake sets TS4_GPU_POLL to the
// Module's copy of the poll: 830aa4d8 in Loader, 88296988 in Swing (r3 the wait's record; it
// idles for 32 db16cyc, checks the GPU for a hang and returns 1 to go on waiting).

#include <chrono>
#include <cstdint>

#include <immintrin.h>

#include <rex/hook.h>
#include <rex/thread.h>

#include "gpu_wait.h"

#define TS4_CONCAT_INNER(a, b) a##b
#define TS4_CONCAT(a, b) TS4_CONCAT_INNER(a, b)
#define TS4_DECLARE(function) DECLARE_REX_FUNC(function)
#define TS4_HOOK(function) REX_HOOK_RAW(function)

// Every caller stores the time base here before its first poll.
constexpr uint32_t kWaitStart = 20;

TS4_DECLARE(TS4_GPU_POLL);

TS4_HOOK(TS4_GPU_POLL) {
  using topspin4::gpu_wait::Clock;
  thread_local topspin4::gpu_wait::PollPacer pacer;
  const auto sleep = pacer.BeforePoll(REX_LOAD_U32(ctx.r3.u32 + kWaitStart), Clock::now());
  if (sleep.count() > 0) {
    rex::thread::PreciseSleep(sleep);
  } else {
    // About what 32 db16cyc idle for on the console (512 cycles at 3.2 GHz).
    for (int i = 0; i < 8; ++i) _mm_pause();
  }
  TS4_CONCAT(__imp__, TS4_GPU_POLL)(ctx, base);
}
